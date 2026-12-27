using System.Net;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Email;
using Crm.Application.Common.Paging;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Quotes;

public interface IQuoteService
{
    Task<PagedResult<QuoteListItemResponse>> GetPageAsync(QuoteListQuery query, CancellationToken ct);
    Task<Result<QuoteResponse>> GetByIdAsync(int id, CancellationToken ct);
    Task<Result<QuoteResponse>> CreateAsync(CreateQuoteRequest request, CancellationToken ct);
    Task<Result<QuoteResponse>> UpdateAsync(int id, UpdateQuoteRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(int id, CancellationToken ct);
    Task<Result<(string FileName, byte[] Content)>> GetPdfAsync(int id, CancellationToken ct);
    Task<Result<QuoteResponse>> SendAsync(int id, SendQuoteRequest request, CancellationToken ct);
    Task<Result<QuoteResponse>> AcceptAsync(int id, CancellationToken ct);
    Task<Result<QuoteResponse>> RejectAsync(int id, RejectQuoteRequest request, CancellationToken ct);
}

// Teklif fırsata bağlıdır; kim görür/düzenler sorusunu FIRSATIN sahibi belirler.
public sealed class QuoteService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAccessScopeProvider scopes,
    IResourceAuthorizer authorizer,
    IQuoteNumberGenerator numbers,
    IQuotePdfRenderer pdf,
    IEmailSender email,
    TimeProvider clock) : IQuoteService
{
    private const int DefaultValidityDays = 30;

    public async Task<PagedResult<QuoteListItemResponse>> GetPageAsync(QuoteListQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var quotes = db.Quotes.AsNoTracking();
        if (!scope.All)
        {
            var ownerIds = scope.OwnerIds;
            quotes = quotes.Where(q => ownerIds.Contains(q.Deal.OwnerId));
        }
        if (query.DealId is { } dealId)
            quotes = quotes.Where(q => q.DealId == dealId);
        if (query.Status is { } status)
            quotes = quotes.Where(q => q.Status == status);
        return await quotes.OrderByDescending(q => q.IssueDate).ThenByDescending(q => q.Id)
            .Select(q => new QuoteListItemResponse(q.Id, q.Number, q.Status, q.DealId, q.Deal.Company.Name,
                                                   q.Currency, q.GrandTotal, q.IssueDate, q.ValidUntil))
            .ToPagedResultAsync(query, ct);
    }

    public async Task<Result<QuoteResponse>> GetByIdAsync(int id, CancellationToken ct)
    {
        var quote = await LoadAsync(id, tracking: false, ct);
        if (quote is null)
            return Error.NotFound("Teklif", id);
        if (!await authorizer.CanAccessAsync(quote.Deal.OwnerId, ct))
            return Error.Forbidden();
        return ToResponse(quote);
    }

    public async Task<Result<QuoteResponse>> CreateAsync(CreateQuoteRequest request, CancellationToken ct)
    {
        var deal = await db.Deals.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.DealId, ct);
        if (deal is null)
            return Error.BusinessRule($"Fırsat bulunamadı (id: {request.DealId}).");
        if (!await authorizer.CanAccessAsync(deal.OwnerId, ct))
            return Error.Forbidden($"Fırsat (id: {request.DealId}) üzerinde yetkiniz yok.");
        if (deal.IsClosed)
            return Error.BusinessRule("Kapanmış fırsat için teklif oluşturulamaz.");
        if (await CheckContactAsync(request.ContactId ?? deal.ContactId, deal.CompanyId, ct) is { } contactError)
            return contactError;
        var itemsResult = await BuildItemsAsync(request.Items, ct);
        if (!itemsResult.IsSuccess)
            return itemsResult.Error!;

        var today = Today();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var number = await numbers.NextAsync(today.Year, ct);       // Aynı transaction: geri alınırsa numara da geri alınır
        var quote = Quote.Create(number, deal.Id, request.ContactId ?? deal.ContactId, deal.Currency, today,
                                 request.ValidUntil ?? today.AddDays(DefaultValidityDays), request.Notes?.Trim(), itemsResult.Value);
        db.Quotes.Add(quote);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetByIdAsync(quote.Id, ct);
    }

    public async Task<Result<QuoteResponse>> UpdateAsync(int id, UpdateQuoteRequest request, CancellationToken ct)
    {
        var quote = await LoadAsync(id, tracking: true, ct);
        if (quote is null)
            return Error.NotFound("Teklif", id);
        if (!await authorizer.CanAccessAsync(quote.Deal.OwnerId, ct))
            return Error.Forbidden();
        if (await CheckContactAsync(request.ContactId, quote.Deal.CompanyId, ct) is { } contactError)
            return contactError;
        var itemsResult = await BuildItemsAsync(request.Items, ct);
        if (!itemsResult.IsSuccess)
            return itemsResult.Error!;

        db.Entry(quote).Property(q => q.Version).OriginalValue = request.Version!.Value;
        if (quote.Update(request.ContactId, request.ValidUntil, request.Notes?.Trim(), itemsResult.Value) is { } error)
            return Error.BusinessRule(error.Message);
        await db.SaveChangesAsync(ct);          // Eski kalemler koleksiyondan çıkarıldı → EF onları siler (orphan delete)
        return await GetByIdAsync(id, ct);
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken ct)
    {
        var quote = await LoadAsync(id, tracking: true, ct);
        if (quote is null)
            return Error.NotFound("Teklif", id);
        if (!await authorizer.CanAccessAsync(quote.Deal.OwnerId, ct))
            return Error.Forbidden();
        if (quote.Status != Domain.Enums.QuoteStatus.Draft)
            return Error.Conflict("Sadece taslak teklif silinebilir; gönderilmiş teklif kayıt olarak kalmalı.");
        db.Quotes.Remove(quote);                // Soft delete
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<(string FileName, byte[] Content)>> GetPdfAsync(int id, CancellationToken ct)
    {
        var result = await GetByIdAsync(id, ct);
        if (!result.IsSuccess)
            return result.Error!;
        return ($"{result.Value.Number}.pdf", pdf.Render(result.Value));
    }

    // PDF'i üret, müşteriye e-postayla gönder, durumu "Gönderildi" yap. E-posta başarısız olursa durum değişmez.
    public async Task<Result<QuoteResponse>> SendAsync(int id, SendQuoteRequest request, CancellationToken ct)
    {
        var quote = await LoadAsync(id, tracking: true, ct);
        if (quote is null)
            return Error.NotFound("Teklif", id);
        if (!await authorizer.CanAccessAsync(quote.Deal.OwnerId, ct))
            return Error.Forbidden();

        var to = string.IsNullOrWhiteSpace(request.To) ? quote.Contact?.Email : request.To.Trim();
        if (to is null)
            return Error.BusinessRule("Teklifin muhatabının e-postası yok; 'to' alanında bir adres verin.");
        if (quote.MarkSent(clock.GetUtcNow().UtcDateTime) is { } error)
            return Error.BusinessRule(error.Message);

        var response = ToResponse(quote);
        var body = $"<p>Sayın {WebUtility.HtmlEncode(response.ContactName ?? response.CompanyName)},</p>"
                 + (string.IsNullOrWhiteSpace(request.Message) ? "" : $"<p>{WebUtility.HtmlEncode(request.Message)}</p>")
                 + $"<p><b>{response.Number}</b> numaralı teklifimiz ektedir. Toplam: <b>{response.GrandTotal:N2} {response.Currency}</b> (KDV dahil), "
                 + $"geçerlilik: {response.ValidUntil:dd.MM.yyyy}.</p><p>Saygılarımızla.</p>";
        await email.SendAsync(new EmailMessage(to, $"Teklif {response.Number}", body,
            [new EmailAttachment($"{response.Number}.pdf", "application/pdf", pdf.Render(response))]), ct);

        await db.SaveChangesAsync(ct);          // Önce e-posta: gönderilemezse exception → durum Sent olarak kaydedilmez
        return await GetByIdAsync(id, ct);
    }

    // Müşterinin kabulünü temsilci kaydeder. Fırsat, QuoteAcceptedEvent üzerinden (outbox) otomatik "Kazanıldı" olur.
    public async Task<Result<QuoteResponse>> AcceptAsync(int id, CancellationToken ct)
    {
        var quote = await LoadAsync(id, tracking: true, ct);
        if (quote is null)
            return Error.NotFound("Teklif", id);
        if (!await authorizer.CanAccessAsync(quote.Deal.OwnerId, ct))
            return Error.Forbidden();
        if (quote.Accept(currentUser.Id, Today(), clock.GetUtcNow().UtcDateTime) is { } error)
            return Error.BusinessRule(error.Message);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<Result<QuoteResponse>> RejectAsync(int id, RejectQuoteRequest request, CancellationToken ct)
    {
        var quote = await LoadAsync(id, tracking: true, ct);
        if (quote is null)
            return Error.NotFound("Teklif", id);
        if (!await authorizer.CanAccessAsync(quote.Deal.OwnerId, ct))
            return Error.Forbidden();
        if (quote.Reject(request.Reason, clock.GetUtcNow().UtcDateTime) is { } error)
            return Error.BusinessRule(error.Message);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    // ---------- yardımcılar ----------

    private async Task<Quote?> LoadAsync(int id, bool tracking, CancellationToken ct)
    {
        // Kalemler (koleksiyon) + fırsat, firma, kişi (tekil) tek SQL'de JOIN ile gelir. Teklif başına birkaç düzine kalem için sorun değil.
        IQueryable<Quote> query = db.Quotes.Include(q => q.Items).Include(q => q.Deal).ThenInclude(d => d.Company).Include(q => q.Contact);
        if (!tracking)
            query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(q => q.Id == id, ct);
    }

    private async Task<Error?> CheckContactAsync(int? contactId, int companyId, CancellationToken ct) =>
        contactId is null || await db.Contacts.AnyAsync(c => c.Id == contactId && c.CompanyId == companyId, ct)
            ? null
            : Error.BusinessRule($"Kişi (id: {contactId}) bulunamadı veya fırsatın firmasına ait değil.");

    // Kalemleri kur: ürün seçildiyse boş bırakılan açıklama/fiyat/KDV katalogdan gelir (o anki değer, sonra değişmez)
    private async Task<Result<List<QuoteItem>>> BuildItemsAsync(IReadOnlyList<QuoteItemRequest> items, CancellationToken ct)
    {
        var productIds = items.Where(i => i.ProductId is not null).Select(i => i.ProductId!.Value).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var missing = productIds.Where(id => !products.ContainsKey(id)).ToArray();
        if (missing.Length > 0)
            return Error.BusinessRule($"Ürün bulunamadı (id: {string.Join(", ", missing)}).");

        return items.Select(i =>
        {
            var product = i.ProductId is { } pid ? products[pid] : null;
            return new QuoteItem
            {
                ProductId = i.ProductId,
                Description = (string.IsNullOrWhiteSpace(i.Description) ? product!.Name : i.Description).Trim(),
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice ?? product!.UnitPrice,
                VatRate = i.VatRate ?? product?.VatRate ?? 20m,
                DiscountRate = i.DiscountRate
            };
        }).ToList();
    }

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Istanbul).DateTime);
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    private static QuoteResponse ToResponse(Quote q) => new(
        q.Id, q.Number, q.Status, q.DealId, q.Deal.Title, q.Deal.CompanyId, q.Deal.Company.Name,
        q.ContactId, q.Contact is null ? null : q.Contact.FirstName + " " + q.Contact.LastName, q.Contact?.Email,
        q.Currency, q.IssueDate, q.ValidUntil, q.Notes,
        q.Subtotal, q.DiscountTotal, q.NetTotal, q.VatTotal, q.GrandTotal,
        q.VatBreakdown().Select(v => new VatLine(v.Rate, v.Base, v.Vat)).ToList(),
        q.Items.OrderBy(i => i.LineNo).Select(i => new QuoteItemResponse(i.LineNo, i.ProductId, i.Description, i.Quantity, i.UnitPrice,
            i.DiscountRate, i.VatRate, i.LineGross, i.LineDiscount, i.LineNet, i.LineVat, i.LineTotal)).ToList(),
        q.SentAt, q.RespondedAt, q.RejectionReason, q.CreatedAt, q.Version);
}
