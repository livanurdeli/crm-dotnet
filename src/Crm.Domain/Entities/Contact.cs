using Crm.Domain.Common;

namespace Crm.Domain.Entities;

// Contact = Firmada çalışan, iletişim kurduğumuz kişi. Her kişi bir firmaya bağlıdır (N-1).
public class Contact : SoftDeletableEntity
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Title { get; set; }          // Unvan (ör. Satın Alma Müdürü)
    public string? Email { get; set; }
    public string? Phone { get; set; }

    public int CompanyId { get; set; }          // Foreign key → companies.id (zorunlu: int, nullable değil)
    public Company Company { get; set; } = null!;  // Navigation; EF doldurur. "null!" = derleyiciye "bunu EF dolduracak" demek

    public List<Deal> Deals { get; set; } = [];             // Bu kişinin muhatap olduğu fırsatlar
    public List<Activity> Activities { get; set; } = [];
}
