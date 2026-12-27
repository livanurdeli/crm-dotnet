using Crm.Application.Common.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Crm.Api.Common.Results;

// Application'ın Result'ını HTTP yanıtına çeviren köprü. Hata türü → durum kodu eşlemesi TEK yerde.
// Controller'lar: return (await service.GetByIdAsync(id, ct)).ToActionResult(this);
public static class ResultExtensions
{
    // Başarılıysa 200 + değer
    public static ActionResult<T> ToActionResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess ? controller.Ok(result.Value) : controller.ToProblem(result.Error!);

    // Başarılıysa özel yanıt (ör. 201 CreatedAtAction)
    public static ActionResult<T> ToActionResult<T>(this Result<T> result, ControllerBase controller, Func<T, ActionResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : controller.ToProblem(result.Error!);

    // Değer yerine başka bir yanıt (dosya indirme: File(...), 202 Accepted...) dönen action'lar için.
    // Önceden controller'larda "result.ToActionResult(this).Result!" ile hata yanıtı elle çıkarılıyordu.
    public static IActionResult ToResponse<T>(this Result<T> result, ControllerBase controller, Func<T, IActionResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : controller.ToProblem(result.Error!);

    // Değer dönmeyen işlemler (PUT, DELETE): başarılıysa 204
    public static IActionResult ToActionResult(this Result result, ControllerBase controller) =>
        result.IsSuccess ? controller.NoContent() : controller.ToProblem(result.Error!);

    private static ActionResult ToProblem(this ControllerBase controller, Error error)
    {
        if (error.Type == ErrorType.Validation && error.Details is not null)
        {
            var modelState = new ModelStateDictionary();
            foreach (var (field, messages) in error.Details)
                foreach (var message in messages)
                    modelState.AddModelError(field, message);
            return controller.ValidationProblem(title: error.Message, modelStateDictionary: modelState);
        }

        var (status, title) = error.Type switch
        {
            ErrorType.Validation => (StatusCodes.Status400BadRequest, "İstek doğrulamadan geçemedi."),
            ErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Kimlik doğrulanamadı"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Yetkiniz yok"),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Kayıt bulunamadı"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Kayıt çakışması"),
            ErrorType.BusinessRule => (StatusCodes.Status422UnprocessableEntity, "İş kuralı ihlali"),
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu")
        };
        // Problem(): ProblemDetailsFactory ile üretir → diğer hatalarla aynı biçim (type, title, status, detail, traceId)
        return controller.Problem(detail: error.Message, statusCode: status, title: title);
    }
}
