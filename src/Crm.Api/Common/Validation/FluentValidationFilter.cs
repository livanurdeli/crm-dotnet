using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Crm.Api.Common.Validation;

// Her controller action'ı çalışmadan ÖNCE devreye giren global filtre (Program.cs'te kaydedildi).
// Action'a gelen her parametre için DI'da bir IValidator<T> var mı bakar; varsa doğrular,
// geçersizse action hiç çalışmadan 400 ValidationProblemDetails döner.
// Sonuç: controller'larda tek satır doğrulama kodu yok, yeni bir DTO + validator eklemek yeterli.
// Model binding hataları (bozuk JSON, "abc" gelen sayı alanı) da ModelState'te olduğu için onları da burada döndürüyoruz
// (Program.cs'te [ApiController]'ın otomatik 400'ü kapatıldı).
public class FluentValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var services = context.HttpContext.RequestServices;

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
                continue;

            // Ör. argüman CreateCompanyRequest ise IValidator<CreateCompanyRequest> aranır
            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (services.GetService(validatorType) is not IValidator validator)
                continue;   // int id, CancellationToken gibi validator'ı olmayan parametreler

            var result = await validator.ValidateAsync(
                new ValidationContext<object>(argument), context.HttpContext.RequestAborted);

            foreach (var error in result.Errors)
                context.ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
        }

        if (!context.ModelState.IsValid)
        {
            // JSON okunurken oluşan hataların anahtarı "$.alanAdi" biçimindedir ve mesajı İngilizce sabittir
            // ("The input was not valid."). Bunları anlaşılır Türkçe bir mesajla değiştiriyoruz.
            foreach (var (key, entry) in context.ModelState)
            {
                if (!key.StartsWith('$') || entry.Errors.Count == 0)
                    continue;
                entry.Errors.Clear();
                entry.Errors.Add(key == "$"
                    ? "Gövde geçerli bir JSON değil."
                    : $"'{key[2..]}' alanı okunamadı: JSON bozuk veya değer tipi yanlış (ör. sayı yerine metin, tanımsız enum).");
            }

            // ProblemDetailsFactory: [ApiController]'ın kendi 400'leriyle birebir aynı biçim (type, title, traceId)
            var factory = services.GetRequiredService<ProblemDetailsFactory>();
            var problem = factory.CreateValidationProblemDetails(
                context.HttpContext, context.ModelState, title: "İstek doğrulamadan geçemedi.");
            context.Result = new ObjectResult(problem) { StatusCode = problem.Status };
            return;         // next() çağrılmaz → action çalışmaz
        }

        await next();
    }
}
