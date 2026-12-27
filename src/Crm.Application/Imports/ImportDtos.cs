using Crm.Domain.Entities;
using Crm.Domain.Enums;

namespace Crm.Application.Imports;

public record ImportJobResponse(
    int Id, string Kind, string FileName, bool DryRun, ImportStatus Status,
    int TotalRows, int SucceededRows, int FailedRows, int CreatedContacts,
    IReadOnlyList<ImportRowError> Errors, bool ErrorsTruncated, string? FailureReason,
    DateTime CreatedAt, DateTime? StartedAt, DateTime? CompletedAt)
{
    public static ImportJobResponse From(ImportJob j, int maxErrors = 100) => new(
        j.Id, j.Kind, j.FileName, j.DryRun, j.Status, j.TotalRows, j.SucceededRows, j.FailedRows, j.CreatedContacts,
        j.Errors.Take(maxErrors).ToList(), j.Errors.Count > maxErrors || j.Errors.Count >= ImportJob.MaxStoredErrors,
        j.FailureReason, j.CreatedAt, j.StartedAt, j.CompletedAt);
}

// Excel şablonunun sütunları. Başlıklar Türkçe, sıra önemsiz (başlık adına göre okunur); * zorunlu.
public static class CompanyImportColumns
{
    public const string Name = "Firma Adı";
    public const string Industry = "Sektör";
    public const string TaxNumber = "Vergi No";
    public const string Phone = "Telefon";
    public const string Address = "Adres";
    public const string ContactFirstName = "Kişi Adı";
    public const string ContactLastName = "Kişi Soyadı";
    public const string ContactTitle = "Kişi Unvanı";
    public const string ContactEmail = "Kişi E-posta";
    public const string ContactPhone = "Kişi Telefon";

    public static readonly string[] All =
        [Name, Industry, TaxNumber, Phone, Address, ContactFirstName, ContactLastName, ContactTitle, ContactEmail, ContactPhone];
}
