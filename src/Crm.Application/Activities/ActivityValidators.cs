using FluentValidation;

namespace Crm.Application.Activities;

internal static class ActivityRules
{
    // JSON'daki tarih "Z" veya "+03:00" içermezse DateTimeKind.Unspecified gelir: saatin hangi dilimde olduğu belirsizdir.
    // Tahmin etmek yerine reddediyoruz (Npgsql de timestamptz kolonuna Unspecified yazmayı reddeder).
    public static IRuleBuilderOptions<T, DateTime> HasTimeZone<T>(this IRuleBuilder<T, DateTime> rule) =>
        rule.Must(d => d.Kind != DateTimeKind.Unspecified)
            .WithMessage("Tarih saat dilimiyle gönderilmeli (ör. 2027-01-10T09:00:00Z veya 2027-01-10T12:00:00+03:00).");
}

public class CreateActivityRequestValidator : AbstractValidator<CreateActivityRequest>
{
    public CreateActivityRequestValidator()
    {
        RuleFor(x => x.CompanyId).GreaterThan(0);
        RuleFor(x => x.Type).NotNull().IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.DueAt).HasTimeZone();
    }
}

public class UpdateActivityRequestValidator : AbstractValidator<UpdateActivityRequest>
{
    public UpdateActivityRequestValidator()
    {
        RuleFor(x => x.Type).NotNull().IsInEnum();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.DueAt).HasTimeZone();
    }
}
