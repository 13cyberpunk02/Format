namespace Format.Layout;

/// <summary>
/// Язык сообщений для пользователя: ru (по умолчанию) или en. Сервис ставит его в начале каждого
/// запроса по заголовку Accept-Language - его присылает интерфейс. Хранится в AsyncLocal, а не в
/// CultureInfo: в образах chiseled глобализация инвариантная и культуры ru/en не создаются.
/// </summary>
public static class Lang
{
    private static readonly AsyncLocal<bool> English = new();

    public static bool IsEnglish => English.Value;

    /// <summary>Язык текущего запроса по значению Accept-Language: «en», «en-GB,en;q=0.9» → английский.</summary>
    public static void Use(string? acceptLanguage) =>
        English.Value = acceptLanguage is not null && acceptLanguage.TrimStart().StartsWith("en", StringComparison.OrdinalIgnoreCase);

    public static string T(string ru, string en) => IsEnglish ? en : ru;
}
