using System.Linq.Expressions;
using Crm.Domain.Entities;

namespace Crm.Application.Contacts;

public record ContactResponse(
    int Id,
    string FirstName,
    string LastName,
    string? Title,
    string? Email,
    string? Phone,
    int CompanyId,
    string CompanyName,
    DateTime CreatedAt)
{
    // Projection: EF bu ifadeyi SQL'e çevirir → sadece gereken kolonlar SELECT edilir,
    // firma adı için JOIN atılır; entity hiç yüklenmez, Include gerekmez.
    // (FromEntity metodu yerine Expression: metot SQL'e çevrilemez, ifade ağacı çevrilebilir.)
    public static readonly Expression<Func<Contact, ContactResponse>> Projection = c =>
        new ContactResponse(c.Id, c.FirstName, c.LastName, c.Title, c.Email, c.Phone,
                            c.CompanyId, c.Company.Name, c.CreatedAt);
}
