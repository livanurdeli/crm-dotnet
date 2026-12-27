using Microsoft.AspNetCore.Identity;

namespace Crm.Infrastructure.Identity;

// Identity'nin hazır hata mesajları İngilizce ("Passwords must have at least one digit").
// API'nin geri kalanıyla tutarlı olsun diye kullanıcıya görünen mesajları Türkçeleştiriyoruz.
public class TurkishIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Şifre en az {length} karakter olmalı.");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Şifre en az bir rakam içermeli.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Şifre en az bir küçük harf içermeli.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Şifre en az bir büyük harf içermeli.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "Şifre en az bir sembol içermeli (ör. ! . * -).");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), $"Şifre en az {uniqueChars} farklı karakter içermeli.");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), $"{email} adresiyle kayıtlı bir kullanıcı zaten var.");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), $"{userName} adresiyle kayıtlı bir kullanıcı zaten var.");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), $"'{email}' geçerli bir e-posta adresi değil.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), $"'{userName}' geçerli bir kullanıcı adı değil.");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
