namespace Crm.Application.Companies;

// PUT /api/companies/{id} gövdesi. Şimdilik Create ile aynı alanlar, ama ayrı tutuyoruz:
// ileride ikisi farklılaşabilir (ör. güncellemede değiştirilemeyen bir alan) ve biri diğerini etkilemesin.
public record UpdateCompanyRequest(
    string Name,
    string? Industry,
    string? TaxNumber,
    string? Phone,
    string? Address);
