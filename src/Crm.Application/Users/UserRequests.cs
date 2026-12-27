using Crm.Application.Common.Security;
using FluentValidation;

namespace Crm.Application.Users;

// PUT /api/users/{id}/role — sadece Admin
public record ChangeRoleRequest(string Role);

// PUT /api/users/{id}/manager — sadece Admin. null = müdürden ayır
public record SetManagerRequest(int? ManagerId);

public class ChangeRoleRequestValidator : AbstractValidator<ChangeRoleRequest>
{
    public ChangeRoleRequestValidator() =>
        RuleFor(x => x.Role)
            .Must(r => Roles.All.Contains(r))
            .WithMessage($"Rol şunlardan biri olmalı: {string.Join(", ", Roles.All)}.");
}

public class SetManagerRequestValidator : AbstractValidator<SetManagerRequest>
{
    public SetManagerRequestValidator() => RuleFor(x => x.ManagerId).GreaterThan(0).When(x => x.ManagerId is not null);
}
