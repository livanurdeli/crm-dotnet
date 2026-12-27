using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;

namespace Crm.Application.Leads;

public interface ILeadService
{
    Task<PagedResult<LeadResponse>> GetPageAsync(LeadListQuery query, CancellationToken ct);
    Task<Result<LeadResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<LeadResponse> CreateAsync(CreateLeadRequest request, CancellationToken ct);
    Task<Result> UpdateAsync(int id, UpdateLeadRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(int id, CancellationToken ct);
    Task<Result<ConvertLeadResponse>> ConvertAsync(int id, ConvertLeadRequest request, CancellationToken ct);
}
