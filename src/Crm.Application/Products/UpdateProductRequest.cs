namespace Crm.Application.Products;

public record UpdateProductRequest(
    string Name,
    decimal UnitPrice,
    decimal VatRate);
