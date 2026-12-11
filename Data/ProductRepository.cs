using System.Data;
using AdoNetDataService.Models;
using Microsoft.Data.SqlClient;

namespace AdoNetDataService.Data;

/// <summary>ADO.NET repository using connected commands for writes and point reads,
/// plus a disconnected DataSet snapshot for paged catalog reads.</summary>
public sealed class ProductRepository(IConfiguration configuration)
{
    private readonly string _connectionString = configuration.GetConnectionString("ProductDb")
        ?? throw new InvalidOperationException("ConnectionStrings:ProductDb is not configured.");

    public async Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Id, Sku, Name, Description, Price, StockQuantity, CreatedUtc
            FROM dbo.Products
            WHERE Id = @Id;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadProduct(reader) : null;
    }

    /// <summary>Uses SqlDataAdapter.Fill to load a disconnected page into a DataSet.
    /// The connection is closed before the returned objects are consumed.</summary>
    public IReadOnlyList<Product> GetPageDisconnected(int page, int pageSize)
    {
        const string sql = """
            SELECT Id, Sku, Name, Description, Price, StockQuantity, CreatedUtc
            FROM dbo.Products
            ORDER BY Id
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        using var connection = new SqlConnection(_connectionString);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Offset", SqlDbType.Int).Value = checked((page - 1) * pageSize);
        command.Parameters.Add("@PageSize", SqlDbType.Int).Value = pageSize;
        using var adapter = new SqlDataAdapter(command);
        var dataSet = new DataSet("ProductPage");
        adapter.Fill(dataSet, "Products");

        var table = dataSet.Tables["Products"]!;
        return table.Rows.Cast<DataRow>().Select(row => new Product(
            Id: row.Field<int>("Id"),
            Sku: row.Field<string>("Sku")!,
            Name: row.Field<string>("Name")!,
            Description: row.Field<string?>("Description"),
            Price: row.Field<decimal>("Price"),
            StockQuantity: row.Field<int>("StockQuantity"),
            CreatedUtc: DateTime.SpecifyKind(row.Field<DateTime>("CreatedUtc"), DateTimeKind.Utc)))
            .ToArray();
    }

    public async Task<Product> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.Products (Sku, Name, Description, Price, StockQuantity)
            OUTPUT INSERTED.Id, INSERTED.Sku, INSERTED.Name, INSERTED.Description,
                   INSERTED.Price, INSERTED.StockQuantity, INSERTED.CreatedUtc
            VALUES (@Sku, @Name, @Description, @Price, @StockQuantity);
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        AddProductParameters(command, request.Sku, request.Name, request.Description, request.Price, request.StockQuantity);
        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return ReadProduct(reader);
    }

    public async Task<Product?> UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.Products
            SET Sku = @Sku, Name = @Name, Description = @Description,
                Price = @Price, StockQuantity = @StockQuantity
            OUTPUT INSERTED.Id, INSERTED.Sku, INSERTED.Name, INSERTED.Description,
                   INSERTED.Price, INSERTED.StockQuantity, INSERTED.CreatedUtc
            WHERE Id = @Id;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        AddProductParameters(command, request.Sku, request.Name, request.Description, request.Price, request.StockQuantity);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadProduct(reader) : null;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = "DELETE FROM dbo.Products WHERE Id = @Id;";
        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        await connection.OpenAsync(cancellationToken);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    /// <summary>Atomically adjusts stock and writes its audit row. Either both
    /// table changes commit, or neither does.</summary>
    public async Task<InventoryChangeResult> ChangeInventoryAsync(
        int productId, int quantityChange, string reason, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try
        {
            const string lockSql = "SELECT StockQuantity FROM dbo.Products WITH (UPDLOCK, HOLDLOCK) WHERE Id = @Id;";
            int? currentStock;
            await using (var lockCommand = new SqlCommand(lockSql, connection, transaction))
            {
                lockCommand.Parameters.Add("@Id", SqlDbType.Int).Value = productId;
                var value = await lockCommand.ExecuteScalarAsync(cancellationToken);
                currentStock = value is null or DBNull ? null : Convert.ToInt32(value);
            }

            if (currentStock is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new InventoryChangeResult(ProductFound: false, Succeeded: false, NewStockQuantity: null);
            }

            var newStock = checked(currentStock.Value + quantityChange);
            if (newStock < 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new InventoryChangeResult(ProductFound: true, Succeeded: false, NewStockQuantity: currentStock);
            }

            const string updateSql = "UPDATE dbo.Products SET StockQuantity = @StockQuantity WHERE Id = @Id;";
            await using (var updateCommand = new SqlCommand(updateSql, connection, transaction))
            {
                updateCommand.Parameters.Add("@StockQuantity", SqlDbType.Int).Value = newStock;
                updateCommand.Parameters.Add("@Id", SqlDbType.Int).Value = productId;
                await updateCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            const string auditSql = """
                INSERT INTO dbo.InventoryMovements (ProductId, QuantityChange, Reason)
                VALUES (@ProductId, @QuantityChange, @Reason);
                """;
            await using (var auditCommand = new SqlCommand(auditSql, connection, transaction))
            {
                auditCommand.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;
                auditCommand.Parameters.Add("@QuantityChange", SqlDbType.Int).Value = quantityChange;
                auditCommand.Parameters.Add("@Reason", SqlDbType.NVarChar, 250).Value = reason;
                await auditCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new InventoryChangeResult(ProductFound: true, Succeeded: true, NewStockQuantity: newStock);
        }
        catch
        {
            try { await transaction.RollbackAsync(CancellationToken.None); }
            catch { /* Preserve the original database failure if rollback also fails. */ }
            throw;
        }
    }

    private static void AddProductParameters(SqlCommand command, string sku, string name,
        string? description, decimal price, int stockQuantity)
    {
        command.Parameters.Add("@Sku", SqlDbType.NVarChar, 50).Value = sku.Trim();
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 200).Value = name.Trim();
        command.Parameters.Add("@Description", SqlDbType.NVarChar, 2000).Value = (object?)description?.Trim() ?? DBNull.Value;
        var priceParameter = command.Parameters.Add("@Price", SqlDbType.Decimal);
        priceParameter.Precision = 18;
        priceParameter.Scale = 2;
        priceParameter.Value = price;
        command.Parameters.Add("@StockQuantity", SqlDbType.Int).Value = stockQuantity;
    }

    private static Product ReadProduct(SqlDataReader reader) => new(
        Id: reader.GetInt32(0),
        Sku: reader.GetString(1),
        Name: reader.GetString(2),
        Description: reader.IsDBNull(3) ? null : reader.GetString(3),
        Price: reader.GetDecimal(4),
        StockQuantity: reader.GetInt32(5),
        CreatedUtc: DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc));
}
