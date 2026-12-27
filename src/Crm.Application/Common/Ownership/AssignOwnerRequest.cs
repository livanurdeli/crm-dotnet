using FluentValidation;

namespace Crm.Application.Common.Ownership;

// PUT /api/companies/{id}/owner ve PUT /api/deals/{id}/owner gövdesi: kaydı başka temsilciye ata.
public record AssignOwnerRequest(int OwnerId);

public class AssignOwnerRequestValidator : AbstractValidator<AssignOwnerRequest>
{
    public AssignOwnerRequestValidator() => RuleFor(x => x.OwnerId).GreaterThan(0);
}
