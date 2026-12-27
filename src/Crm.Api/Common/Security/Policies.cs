namespace Crm.Api.Common.Security;

// Policy adları. Policy = "bu endpoint'e kim girebilir?" kuralının adlandırılmış hâli; tanımları SecurityExtensions'ta.
// [Authorize(Roles = "Admin")] yerine policy kullanmak: kural değişince (ör. "müdürler de ürün ekleyebilsin")
// controller'lara dokunmadan tek yerden değişir.
public static class Policies
{
    public const string AdminOnly = nameof(AdminOnly);              // Ürün yazma, kullanıcı yönetimi
    public const string CanAssignOwner = nameof(CanAssignOwner);    // Kayıt sahibini değiştirme: müdür + admin
    public const string OwnsResource = nameof(OwnsResource);        // Resource-based: bu kayda erişebilir mi?
}
