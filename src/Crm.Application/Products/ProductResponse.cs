using Crm.Domain.Entities;

namespace Crm.Application.Products;

public record ProductResponse(int Id, string Name, decimal UnitPrice, decimal VatRate, DateTime CreatedAt)
{
    public static ProductResponse FromEntity(Product p) =>
        new(p.Id, p.Name, p.UnitPrice, p.VatRate, p.CreatedAt);
}
