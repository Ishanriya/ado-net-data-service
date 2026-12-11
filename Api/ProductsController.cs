using AdoNetDataService.Data;
using AdoNetDataService.Models;
using AdoNetDataService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AdoNetDataService.Api;

[ApiController]
[Route("api/products")]
[Produces("application/json")]
public sealed class ProductsController(ProductRepository repository, ProductCache cache) : ControllerBase
{
    /// <summary>Read-heavy, disconnected page loaded through SqlDataAdapter/DataSet and cached in memory.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<Product>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<Product>> GetPage([FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        if (page < 1) return BadRequest(new ProblemDetails { Title = "page must be at least 1." });
        if (pageSize is < 1 or > 100) return BadRequest(new ProblemDetails { Title = "pageSize must be between 1 and 100." });
        return Ok(cache.GetPage(page, pageSize, () => repository.GetPageDisconnected(page, pageSize)));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(Product), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Product>> GetById(int id, CancellationToken cancellationToken)
    {
        if (id < 1) return BadRequest();
        var product = await cache.GetProductAsync(id, () => repository.GetByIdAsync(id, cancellationToken));
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPost]
    [ProducesResponseType(typeof(Product), StatusCodes.Status201Created)]
    public async Task<ActionResult<Product>> Create(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var product = await repository.CreateAsync(request, cancellationToken);
        cache.Invalidate(product.Id);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(Product), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Product>> Update(int id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        if (id < 1) return BadRequest();
        var product = await repository.UpdateAsync(id, request, cancellationToken);
        if (product is null) return NotFound();
        cache.Invalidate(id);
        return Ok(product);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (id < 1) return BadRequest();
        if (!await repository.DeleteAsync(id, cancellationToken)) return NotFound();
        cache.Invalidate(id);
        return NoContent();
    }

    [HttpPost("{id:int}/inventory-adjustments")]
    [ProducesResponseType(typeof(InventoryChangeResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InventoryChangeResult>> ChangeInventory(
        int id, ChangeInventoryRequest request, CancellationToken cancellationToken)
    {
        if (id < 1 || request.QuantityChange == 0) return BadRequest(new ProblemDetails { Title = "Provide a valid product ID and a non-zero quantity change." });
        var result = await repository.ChangeInventoryAsync(id, request.QuantityChange, request.Reason, cancellationToken);
        if (!result.ProductFound) return NotFound();
        if (!result.Succeeded) return Conflict(new { error = "The change would make stock negative.", currentStock = result.NewStockQuantity });
        cache.Invalidate(id);
        return Ok(result);
    }
}
