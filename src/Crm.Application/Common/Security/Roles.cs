namespace Crm.Application.Common.Security;

// Sistemdeki roller. Her kullanıcının tam olarak BİR rolü vardır.
public static class Roles
{
    public const string Admin = "Admin";                // Her şeyi görür, kullanıcıları yönetir
    public const string SalesManager = "SalesManager";  // Kendi ve ekibindeki temsilcilerin kayıtlarını görür
    public const string SalesRep = "SalesRep";          // Sadece sahibi olduğu kayıtları görür

    public static readonly string[] All = [Admin, SalesManager, SalesRep];
}
