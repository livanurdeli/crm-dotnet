using Crm.Application.Common.Results;
using Microsoft.AspNetCore.Identity;

namespace Crm.Infrastructure.Identity;

// Identity'nin IdentityResult hatalarını Application'ın Error tipine çevirir (servisler aynı biçimi kullansın).
internal static class IdentityErrors
{
    public static Error ToBusinessRule(IdentityResult result) =>
        Error.BusinessRule(string.Join(" ", result.Errors.Select(e => e.Description)));
}
