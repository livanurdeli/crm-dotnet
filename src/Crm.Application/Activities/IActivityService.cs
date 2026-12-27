using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;

namespace Crm.Application.Activities;

public interface IActivityService
{
    Task<PagedResult<ActivityResponse>> GetPageAsync(ActivityListQuery query, CancellationToken ct);
    Task<Result<IReadOnlyList<ActivityResponse>>> GetByCompanyAsync(int companyId, CancellationToken ct);
    Task<Result<ActivityResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<Result<ActivityResponse>> CreateAsync(CreateActivityRequest request, CancellationToken ct);
    Task<Result> UpdateAsync(int id, UpdateActivityRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(int id, CancellationToken ct);
}
