# ADO.NET Data Service

ASP.NET Core Web API demonstrating connected ADO.NET CRUD, a disconnected `SqlDataAdapter`/`DataSet` read path, a two-table SQL transaction, and configurable in-memory caching.

## Requirements

- .NET 10 SDK
- SQL Server or SQL Server Express

## Set up

1. Run `sql/schema.sql` in SQL Server Management Studio or `sqlcmd`.
2. If needed, change `ConnectionStrings:ProductDb` in `appsettings.json`. Prefer a local user-secrets value for credentials rather than committing a password.
3. In this folder, run `dotnet restore`, then `dotnet run`.
4. Open the local address printed by ASP.NET Core in the terminal.

The cache expiration values are in `appsettings.json`: `ProductListSeconds` and `ProductByIdSeconds`. Successful writes invalidate the affected product entry and cached pages.

## Endpoints

| Method | Route | Behavior |
| --- | --- | --- |
| GET | `/api/products?page=1&pageSize=25` | Cached disconnected page from `SqlDataAdapter`/`DataSet` |
| GET | `/api/products/{id}` | Cached connected point read |
| POST | `/api/products` | Insert product with parameterized `SqlCommand` |
| PUT | `/api/products/{id}` | Update product with parameterized `SqlCommand` |
| DELETE | `/api/products/{id}` | Delete product |
| POST | `/api/products/{id}/inventory-adjustments` | Update stock and insert audit row in one transaction |

Example create body:

```json
{
  "sku": "TRI-004",
  "name": "Travel Tripod",
  "description": "Aluminum tripod",
  "price": 89.95,
  "stockQuantity": 10
}
```

Example inventory adjustment body:

```json
{
  "quantityChange": -2,
  "reason": "Order fulfillment"
}
```

`quantityChange` may be positive or negative. The transaction locks the product row, rejects a result below zero, updates `Products`, records `InventoryMovements`, then commits both or rolls both back.
