using System.Net.Mail;

namespace Format.Auth.Api.Users;

public sealed class UserPolicyOptions
{
    /// <summary>Разрешённый домен почты, например "company.ru". Пусто - любой.</summary>
    public string? AllowedEmailDomain { get; set; }
}

public static class UserRules
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    /// <summary>Проверяет уже нормализованную почту. Возвращает текст ошибки или null.</summary>
    public static string? ValidateEmail(string email, UserPolicyOptions options)
    {
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
            return Lang.T("Некорректный адрес почты.", "Invalid e-mail address.");

        var domain = options.AllowedEmailDomain;
        if (!string.IsNullOrWhiteSpace(domain) && !address.Host.Equals(domain, StringComparison.OrdinalIgnoreCase))
            return Lang.T($"Разрешены только адреса @{domain}.", $"Only @{domain} addresses are allowed.");

        return null;
    }

    public static string? ValidatePassword(string? password, string email)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            return Lang.T($"Пароль должен быть не короче {MinPasswordLength} символов.", $"The password must be at least {MinPasswordLength} characters long.");

        if (password.Length > MaxPasswordLength)
            return Lang.T($"Пароль должен быть не длиннее {MaxPasswordLength} символов.", $"The password must be at most {MaxPasswordLength} characters long.");

        var localPart = email.Split('@')[0];
        if (password.Equals(email, StringComparison.OrdinalIgnoreCase) ||
            password.Equals(localPart, StringComparison.OrdinalIgnoreCase))
            return Lang.T("Пароль не должен совпадать с почтой.", "The password must not be the same as the e-mail.");

        return null;
    }

    public static string? ValidateDisplayName(string? displayName) =>
        string.IsNullOrWhiteSpace(displayName) ? Lang.T("Укажите ФИО.", "Enter the full name.") :
        displayName.Trim().Length > 200 ? Lang.T("ФИО слишком длинное.", "The full name is too long.") :
        null;
    
    public static string? ValidateDepartment(string? department) =>
        string.IsNullOrWhiteSpace(department) ? Lang.T("Укажите отдел.", "Enter the department.") :
        department.Trim().Length > 200 ? Lang.T("Название отдела слишком длинное.", "The department name is too long.") :
        null;
}