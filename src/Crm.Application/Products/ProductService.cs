using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Results;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Products;

public class ProductService(IAppDbContext db) : IProductService
{
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken ct)
    {
        var products = await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        return products.Select(ProductResponse.FromEntity).ToList();
    }

    public async Task<Result<ProductResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct);
        return product is null ? Error.NotFound("Ürün", id) : ProductResponse.FromEntity(product);
    }

    public async Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken ct)
    {
        var product = new Product
        {
            Name = request.Name.Trim(),
            UnitPrice = request.UnitPrice,
            VatRate = request.VatRate
            // CreatedAt/CreatedBy: AuditInterceptor doldurur
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return ProductResponse.FromEntity(product);
    }

    public async Task<Result> UpdateAsync(int id, UpdateProductRequest request, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct);
        if (product is null)
            return Error.NotFound("Ürün", id);

        product.Name = request.Name.Trim();
        product.UnitPrice = request.UnitPrice;
        product.VatRate = request.VatRate;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        // Ürün soft delete değil (silinince gerçekten gider), ama Remove ile siliyoruz ki audit log'a düşsün
        var product = await db.Products.FindAsync([id], ct);
        if (product is null)
            return Error.NotFound("Ürün", id);
        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
