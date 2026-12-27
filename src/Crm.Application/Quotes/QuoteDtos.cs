using System.Linq.Expressions;
using Crm.Application.Common.Paging;
using Crm.Domain.Enums;
using FluentValidation;

namespace Crm.Application.Quotes;

public record QuoteItemRequest(int? ProductId, string? Description, decimal Quantity, decimal? UnitPrice, decimal? VatRate, decimal DiscountRate);

// POST /api/quotes — ProductId verilen kalemde açıklama, fiyat ve KDV boşsa üründen alınır
public record CreateQuoteRequest(int DealId, int? ContactId, DateOnly? ValidUntil, string? Notes, IReadOnlyList<QuoteItemRequest> Items);

// PUT /api/quotes/{id} — sadece taslak
public record UpdateQuoteRequest(int? ContactId, DateOnly ValidUntil, string? Notes, IReadOnlyList<QuoteItemRequest> Items, uint? Version);

public record SendQuoteRequest(string? To, string? Message);
public record RejectQuoteRequest(string? Reason);

public record QuoteItemResponse(int LineNo, int? ProductId, string Description, decimal Quantity, decimal UnitPrice,
    decimal DiscountRate, decimal VatRate, decimal LineGross, decimal LineDiscount, decimal LineNet, decimal LineVat, decimal LineTotal);

public record VatLine(decimal Rate, decimal Base, decimal Vat);

public record QuoteResponse(
    int Id, string Number, QuoteStatus Status, int DealId, string DealTitle, int CompanyId, string CompanyName,
    int? ContactId, string? ContactName, string? ContactEmail, string Currency, DateOnly IssueDate, DateOnly ValidUntil, string? Notes,
    decimal Subtotal, decimal DiscountTotal, decimal NetTotal, decimal VatTotal, decimal GrandTotal,
    IReadOnlyList<VatLine> VatBreakdown, IReadOnlyList<QuoteItemResponse> Items,
    DateTime? SentAt, DateTime? RespondedAt, string? RejectionReason, DateTime CreatedAt, uint Version);

public record QuoteListItemResponse(int Id, string Number, QuoteStatus Status, int DealId, string CompanyName,
    string Currency, decimal GrandTotal, DateOnly IssueDate, DateOnly ValidUntil);

public sealed class QuoteListQuery : PageQuery
{
    public int? DealId { get; init; }
    public QuoteStatus? Status { get; init; }
}

public class QuoteItemRequestValidator : AbstractValidator<QuoteItemRequest>
{
    public QuoteItemRequestValidator()
    {
        RuleFor(x => x.Description).NotEmpty().When(x => x.ProductId is null)
            .WithMessage("Katalog dışı kalemde açıklama zorunlu.");
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Quantity).GreaterThan(0).PrecisionScale(18, 3, true);
        RuleFor(x => x.UnitPrice).NotNull().When(x => x.ProductId is null).WithMessage("Katalog dışı kalemde birim fiyat zorunlu.");
        // Nullable alanda kural doğrudan "x.UnitPrice" üzerine: null ise atlanır, hata anahtarı "Items[0].UnitPrice" olur
        // ("x.UnitPrice!.Value" yazsaydık anahtar "Items[0].UnitPrice.Value" olurdu; birim test yakaladı).
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.UnitPrice!.Value).PrecisionScale(18, 2, true).OverridePropertyName(nameof(QuoteItemRequest.UnitPrice))
            .When(x => x.UnitPrice is not null);
        RuleFor(x => x.VatRate).InclusiveBetween(0m, 100m);
        RuleFor(x => x.DiscountRate).InclusiveBetween(0, 100).PrecisionScale(5, 2, true);
    }
}

// Create ve Update'in ortak gövde kuralları (not, kalem sayısı, her kalemin kuralları)
internal static class QuoteRules
{
    public const int MaxItems = 200;

    public static void AddQuoteBodyRules<T>(this AbstractValidator<T> v,
        Expression<Func<T, string?>> notes, Expression<Func<T, IEnumerable<QuoteItemRequest>>> items)
    {
        v.RuleFor(notes).MaximumLength(2000);
        v.RuleFor(items).NotEmpty().WithMessage("En az bir kalem olmalı.")
            .Must(i => i is null || i.Count() <= MaxItems).WithMessage($"Bir teklifte en fazla {MaxItems} kalem olabilir.");
        v.RuleForEach(items).SetValidator(new QuoteItemRequestValidator());
    }
}

public class CreateQuoteRequestValidator : AbstractValidator<CreateQuoteRequest>
{
    public CreateQuoteRequestValidator()
    {
        RuleFor(x => x.DealId).GreaterThan(0);
        this.AddQuoteBodyRules(x => x.Notes, x => x.Items);
    }
}

public class UpdateQuoteRequestValidator : AbstractValidator<UpdateQuoteRequest>
{
    public UpdateQuoteRequestValidator()
    {
        // Önceden güncellemede 200 kalem sınırı yoktu: oluşturmada reddedilen istek PUT ile geçebiliyordu
        this.AddQuoteBodyRules(x => x.Notes, x => x.Items);
        RuleFor(x => x.Version).NotNull().WithMessage("Version zorunlu: teklifi okuduğunuzdaki 'version' değerini gönderin.");
    }
}

public class SendQuoteRequestValidator : AbstractValidator<SendQuoteRequest>
{
    public SendQuoteRequestValidator()
    {
        RuleFor(x => x.To).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.To));
        RuleFor(x => x.Message).MaximumLength(2000);
    }
}

public class QuoteListQueryValidator : AbstractValidator<QuoteListQuery>
{
    public QuoteListQueryValidator() => this.AddPagingRules([]);
}
