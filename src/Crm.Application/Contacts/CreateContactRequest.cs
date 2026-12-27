namespace Crm.Application.Contacts;

// POST /api/contacts — kişi hangi firmaya ait olduğu belirtilerek oluşturulur.
public record CreateContactRequest(
    int CompanyId,
    string FirstName,
    string LastName,
    string? Title,
    string? Email,
    string? Phone);
