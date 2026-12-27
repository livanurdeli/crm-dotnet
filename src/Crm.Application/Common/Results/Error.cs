namespace Crm.Application.Common.Results;

// Beklenen (iş akışının parçası olan) hata türleri. Api katmanı bunları HTTP durum kodlarına çevirir
// (bkz. Crm.Api/Common/Results/ResultExtensions.cs). Application HTTP bilmez; sadece "ne tür bir hata" olduğunu söyler.
public enum ErrorType
{
    Validation,     // 400 — biçim hatası (ör. Identity'nin şifre kuralları)
    Unauthorized,   // 401 — kimlik doğrulanamadı (yanlış şifre, geçersiz token)
    Forbidden,      // 403 — kim olduğun belli ama bu kayda yetkin yok
    NotFound,       // 404 — URL'deki kayıt yok
    Conflict,       // 409 — mevcut durumla çakışma (aynı vergi no, fırsatı olan firmayı silme)
    BusinessRule    // 422 — iş kuralı ihlali (gövdedeki referans yok veya tutarsız)
}

// Bir hatanın türü + kullanıcıya gösterilecek mesajı. Validation'da alan bazında ayrıntı da taşıyabilir.
public sealed record Error(
    ErrorType Type,
    string Message,
    IReadOnlyDictionary<string, string[]>? Details = null)
{
    public static Error NotFound(string entityName, object key) =>
        new(ErrorType.NotFound, $"{entityName} bulunamadı (id: {key}).");

    public static Error Forbidden(string message = "Bu kayıt üzerinde yetkiniz yok.") =>
        new(ErrorType.Forbidden, message);

    public static Error Conflict(string message) => new(ErrorType.Conflict, message);
    public static Error BusinessRule(string message) => new(ErrorType.BusinessRule, message);
    public static Error Unauthorized(string message) => new(ErrorType.Unauthorized, message);

    public static Error Validation(IReadOnlyDictionary<string, string[]> details) =>
        new(ErrorType.Validation, "İstek doğrulamadan geçemedi.", details);
}
