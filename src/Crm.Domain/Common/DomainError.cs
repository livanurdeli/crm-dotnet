namespace Crm.Domain.Common;

// Domain kuralı ihlali. Domain, Application'daki Result/Error tiplerini bilmez (bağımlılık içeri doğru akar);
// kendi küçük hata tipini döner, Application bunu Error.BusinessRule'a (422) çevirir.
public sealed record DomainError(string Message);
