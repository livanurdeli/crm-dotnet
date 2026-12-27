namespace Crm.Application.Users;

// Dışarı açılan kullanıcı bilgisi. Şifre hash'i, güvenlik damgası gibi Identity alanları ASLA dönmez.
public record UserResponse(
    int Id,
    string Email,
    string FirstName,
    string LastName,
    string Role,
    int? ManagerId);    // Temsilcinin bağlı olduğu satış müdürü
