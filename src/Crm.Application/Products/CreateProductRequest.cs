namespace Crm.Application.Products;

public record CreateProductRequest(
    string Name,
    decimal UnitPrice,          // KDV hariç
    decimal VatRate);           // Yüzde: 20 = %20
