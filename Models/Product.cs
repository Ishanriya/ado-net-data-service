namespace AdoNetDataService.Models;

public sealed record Product(
    int Id,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    int StockQuantity,
    DateTime CreatedUtc);

public sealed class CreateProductRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(50)]
    public string Sku { get; init; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(200)]
    public string Name { get; init; } = string.Empty;

    [System.ComponentModel.DataAnnotations.StringLength(2000)]
    public string? Description { get; init; }

    [System.ComponentModel.DataAnnotations.Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Price { get; init; }

    [System.ComponentModel.DataAnnotations.Range(0, int.MaxValue)]
    public int StockQuantity { get; init; }
}

public sealed class UpdateProductRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(50)]
    public string Sku { get; init; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(200)]
    public string Name { get; init; } = string.Empty;

    [System.ComponentModel.DataAnnotations.StringLength(2000)]
    public string? Description { get; init; }

    [System.ComponentModel.DataAnnotations.Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Price { get; init; }

    [System.ComponentModel.DataAnnotations.Range(0, int.MaxValue)]
    public int StockQuantity { get; init; }
}

public sealed class ChangeInventoryRequest
{
    [System.ComponentModel.DataAnnotations.Range(-1000000, 1000000)]
    public int QuantityChange { get; init; }

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(250)]
    public string Reason { get; init; } = string.Empty;
}

public sealed record InventoryChangeResult(bool ProductFound, bool Succeeded, int? NewStockQuantity);
