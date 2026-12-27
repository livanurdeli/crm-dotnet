namespace Crm.Api.Common.Results;

// Dosya yanıtlarının MIME türleri tek yerde (önceden controller'larda ayrı ayrı yazılıydı).
public static class ContentTypes
{
    public const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string Pdf = "application/pdf";
}
