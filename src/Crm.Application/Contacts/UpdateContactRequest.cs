namespace Crm.Application.Contacts;

// PUT /api/contacts/{id} — Create'ten farkı: CompanyId yok. Kişinin firması sonradan değiştirilemez
// (başka firmaya geçen kişi yeni kayıt olarak açılır; eski firmadaki geçmişi bozulmaz).
public record UpdateContactRequest(
    string FirstName,
    string LastName,
    string? Title,
    string? Email,
    string? Phone);
