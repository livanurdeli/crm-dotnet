using Crm.Application.Auditing;
using Crm.Application.Common.Ownership;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;

namespace Crm.Application.Companies;

// Firma işlemlerinin sözleşmesi. Controller bu interface'e bağımlıdır, somut sınıfa değil (Dependency Inversion).
// Beklenen hatalar (bulunamadı, yetki yok, çakışma) exception değil Result olarak döner.
public interface ICompanyService
{
    // Listeler hata vermez: görebildiklerin (filtreli, sıralı, sayfalı)
    Task<PagedResult<CompanyListItemResponse>> GetPageAsync(CompanyListQuery query, CancellationToken ct);
    Task<CursorPage<CompanyListItemResponse>> GetFeedAsync(CompanyFeedQuery query, CancellationToken ct);
    Task<Result<CompanyDetailResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<Result<CompanyResponse>> CreateAsync(CreateCompanyRequest request, CancellationToken ct);
    Task<Result> UpdateAsync(int id, UpdateCompanyRequest request, CancellationToken ct);
    Task<Result> AssignOwnerAsync(int id, AssignOwnerRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(int id, CancellationToken ct);
    Task<Result<IReadOnlyList<AuditEntryResponse>>> GetHistoryAsync(int id, CancellationToken ct);
}
