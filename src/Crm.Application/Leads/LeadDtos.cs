using System.Linq.Expressions;
using Crm.Application.Common.Paging;
using Crm.Domain.Entities;
using Crm.Domain.Enums;

namespace Crm.Application.Leads;

public record LeadResponse(
    int Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string CompanyName,
    string? Title,
    string? Source,
    string? Notes,
    LeadStatus Status,
    int OwnerId,
    DateTime CreatedAt,
    DateTime? ConvertedAt,
    int? ConvertedCompanyId,
    int? ConvertedContactId,
    int? ConvertedDealId)
{
    public static readonly Expression<Func<Lead, LeadResponse>> Projection = l =>
        new LeadResponse(l.Id, l.FirstName, l.LastName, l.Email, l.Phone, l.CompanyName, l.Title, l.Source, l.Notes,
                         l.Status, l.OwnerId, l.CreatedAt, l.ConvertedAt, l.ConvertedCompanyId, l.ConvertedContactId, l.ConvertedDealId);
}

public record CreateLeadRequest(
    string FirstName, string LastName, string? Email, string? Phone,
    string CompanyName, string? Title, string? Source, string? Notes);

public record UpdateLeadRequest(
    string FirstName, string LastName, string? Email, string? Phone,
    string CompanyName, string? Title, string? Source, string? Notes, LeadStatus? Status);

// POST /api/leads/{id}/convert
// - ExistingCompanyId verilirse yeni firma açılmaz, kişi o firmaya eklenir (aynı firmadan ikinci lead)
// - Deal verilirse fırsat da açılır
public record ConvertLeadRequest(
    int? ExistingCompanyId,
    string? Industry,
    string? TaxNumber,
    ConvertLeadDeal? Deal);

public record ConvertLeadDeal(string Title, decimal Amount, string? Currency, DateOnly? ExpectedCloseDate);

public record ConvertLeadResponse(int LeadId, int CompanyId, int ContactId, int? DealId);

// GET /api/leads?status=New&search=&ownerId=&sort=-createdAt&page=1
public sealed class LeadListQuery : PageQuery
{
    public static readonly string[] SortFields = ["createdAt", "companyName", "lastName"];

    public LeadStatus? Status { get; init; }
    public string? Search { get; init; }        // Ad soyad, firma adı, e-posta
    public int? OwnerId { get; init; }
}
