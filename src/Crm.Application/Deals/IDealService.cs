using Crm.Application.Common.Ownership;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;

namespace Crm.Application.Deals;

public interface IDealService
{
    Task<PagedResult<DealResponse>> GetPageAsync(DealListQuery query, CancellationToken ct);
    Task<Result<IReadOnlyList<DealResponse>>> GetByCompanyAsync(int companyId, CancellationToken ct);
    Task<Result<DealResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<Result<DealResponse>> CreateAsync(CreateDealRequest request, CancellationToken ct);
    Task<Result> UpdateAsync(int id, UpdateDealRequest request, CancellationToken ct);
    Task<Result<DealResponse>> ChangeStageAsync(int id, ChangeDealStageRequest request, CancellationToken ct);
    Task<Result<IReadOnlyList<DealStageHistoryResponse>>> GetHistoryAsync(int id, CancellationToken ct);
    Task<DealBoardResponse> GetBoardAsync(DealBoardQuery query, CancellationToken ct);
    Task<Result> AssignOwnerAsync(int id, AssignOwnerRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(int id, CancellationToken ct);
}
