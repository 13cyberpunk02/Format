namespace Format.Auth.Api;

/// <summary>
/// Язык сообщений для пользователя - по заголовку Accept-Language запроса, по умолчанию русский.
/// Так же, как Format.Layout.Lang в остальных сервисах: этому сервису библиотека раскладки не нужна.
/// </summary>
internal static class Lang
{
    private static readonly AsyncLocal<bool> English = new();

    public static void Use(string? acceptLanguage) =>
        English.Value = acceptLanguage is not null && acceptLanguage.TrimStart().StartsWith("en", StringComparison.OrdinalIgnoreCase);

    public static string T(string ru, string en) => English.Value ? en : ru;
}
