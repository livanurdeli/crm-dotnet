using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;

namespace Crm.Application.Contacts;

public interface IContactService
{
    Task<PagedResult<ContactResponse>> GetPageAsync(ContactListQuery query, CancellationToken ct);
    Task<Result<IReadOnlyList<ContactResponse>>> GetByCompanyAsync(int companyId, CancellationToken ct);
    Task<Result<ContactResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<Result<ContactResponse>> CreateAsync(CreateContactRequest request, CancellationToken ct);
    Task<Result> UpdateAsync(int id, UpdateContactRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(int id, CancellationToken ct);
}
