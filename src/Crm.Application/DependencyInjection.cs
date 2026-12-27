using Crm.Application.Activities;
using Crm.Application.Common.Events;
using Crm.Application.Common.Ownership;
using Crm.Application.Common.Security;
using Crm.Application.Companies;
using Crm.Application.Contacts;
using Crm.Application.Dashboard;
using Crm.Application.Deals;
using Crm.Application.Jobs;
using Crm.Application.Leads;
using Crm.Application.Notifications;
using Crm.Application.Quotes;
using Crm.Application.Imports;
using Crm.Application.Attachments;
using Crm.Application.Trash;
using Crm.Application.Products;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Application;

// Application katmanının servislerini tek çağrıyla kaydeder: Program.cs'te builder.Services.AddApplication().
// Program.cs her servisin adını bilmek zorunda kalmaz; yeni servis eklenince sadece burası değişir.
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Scoped = HTTP isteği başına bir örnek. Hepsi Scoped olan IAppDbContext'i kullandığı için
        // ondan uzun yaşayamazlar (Singleton olsalar "captive dependency" hatası olurdu; bkz. README).
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IContactService, ContactService>();
        services.AddScoped<IDealService, DealService>();
        services.AddScoped<IActivityService, ActivityService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ILeadService, LeadService>();
        services.AddScoped<ITrashService, TrashService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IQuoteService, QuoteService>();
        services.AddScoped<ICompanyExportService, CompanyExportService>();
        services.AddScoped<ICompanyBulkService, CompanyBulkService>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<CompanyImportJob>();
        services.AddScoped<IAttachmentService, AttachmentService>();

        // Arka plan işleri (Hangfire her çalıştırmada DI'dan yeni örnek alır)
        services.AddScoped<ActivityReminderJob>();
        services.AddScoped<OverdueDealsJob>();
        services.AddScoped<DailyAgendaJob>();

        // İstek içinde müdürün ekibini bir kez okuyup saklar → mutlaka Scoped (Singleton olsa herkes aynı kapsamı görürdü!)
        services.AddScoped<IAccessScopeProvider, AccessScopeProvider>();
        services.AddScoped<OwnerAssignment>();

        // Domain event handler'ları: IDomainEventHandler<T>'yi uygulayan her sınıfı bul ve kaydet (yeni handler = yeni sınıf, kayıt yok)
        var handlerTypes = typeof(DependencyInjection).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>))
                .Select(i => (Service: i, Implementation: t)));
        foreach (var (service, implementation) in handlerTypes)
            services.AddScoped(service, implementation);

        // Bu projedeki tüm AbstractValidator<T> sınıflarını IValidator<T> olarak kaydet.
        // Validator'lar durumsuz (state tutmaz) ama varsayılan Scoped; değiştirmeye gerek yok.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
