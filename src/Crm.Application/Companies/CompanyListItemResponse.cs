namespace Crm.Application.Companies;

// GET /api/companies listesindeki her satır: firma + kaç kişisi ve kaç açık fırsatı var.
// OpenDealCount sadece kullanıcının görebildiği fırsatları sayar.
// Sayılar SQL'de COUNT alt sorgusuyla hesaplanır (tek sorgu); firmaların kişilerini tek tek yüklemeyiz (N+1 olmaz).
// Alt sorgular sadece LIMIT'ten sonra kalan satırlar (sayfadaki 20 firma) için çalışır.
public record CompanyListItemResponse(
    int Id,
    string Name,
    string? Industry,
    string? Phone,
    int OwnerId,
    int ContactCount,
    int OpenDealCount,
    DateTime CreatedAt);
