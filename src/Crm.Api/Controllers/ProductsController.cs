using Crm.Api.Common.Results;
using Crm.Api.Common.Security;
using Crm.Application.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Crm.Api.Common.Performance;

namespace Crm.Api.Controllers;

// Ürün kataloğu: giriş yapan herkes okur, sadece Admin yazar (policy-based authorization).
[ApiController]
[Route("api/products")]
public class ProductsController(IProductService products, IOutputCacheStore outputCache) : ControllerBase
{
    // Output cache: herkese aynı liste → yanıtın kendisi 5 dk saklanır, ürün değişince temizlenir
    [HttpGet]
    [OutputCache(PolicyName = PerformanceExtensions.ProductsCachePolicy)]
    public async Task<IReadOnlyList<ProductResponse>> GetAll(CancellationToken ct)
        => await products.GetAllAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductResponse>> GetById(int id, CancellationToken ct)
        => (await products.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]       // Admin değilse 403 (action hiç çalışmaz)
    public async Task<ActionResult<ProductResponse>> Create(CreateProductRequest request, CancellationToken ct)
    {
        var created = await products.CreateAsync(request, ct);
        await outputCache.EvictByTagAsync(PerformanceExtensions.ProductsCacheTag, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Update(int id, UpdateProductRequest request, CancellationToken ct)
    {
        var result = await products.UpdateAsync(id, request, ct);
        if (result.IsSuccess)
            await outputCache.EvictByTagAsync(PerformanceExtensions.ProductsCacheTag, ct);
        return result.ToActionResult(this);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await products.DeleteAsync(id, ct);
        if (result.IsSuccess)
            await outputCache.EvictByTagAsync(PerformanceExtensions.ProductsCacheTag, ct);
        return result.ToActionResult(this);
    }
}
