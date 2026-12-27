using Crm.Application.Common.Results;

namespace Crm.Application.Products;

// Ürün kataloğu herkese açık (okuma); yazma işlemleri Api'de "AdminOnly" policy ile korunur.
public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken ct);
    Task<Result<ProductResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken ct);
    Task<Result> UpdateAsync(int id, UpdateProductRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(int id, CancellationToken ct);
}
