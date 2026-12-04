namespace MicMute.Core.Localization;

/// <summary>Picks the shipped language that best fits the user's system language preferences.</summary>
public static class LanguageMatcher
{
    /// <summary>
    /// The first preference MicMute has a translation for, or null. Takes BCP 47 tags (<c>ar-JO</c>,
    /// <c>zh-Hans-CN</c>) or POSIX locales (<c>ar_JO.UTF-8</c>, <c>zh_CN</c>); an exact match beats a
    /// same-language one (<c>pt-PT</c> gets <c>pt-BR</c>).
    /// </summary>
    public static LanguageInfo? Match(IEnumerable<string> preferences)
    {
        foreach (var preference in preferences)
        {
            var tag = Normalize(preference);
            if (tag is null)
            {
                continue;
            }

            if (InterfaceLanguage.Find(tag) is { } exact)
            {
                return exact;
            }

            var parts = tag.Split('-');
            var language = parts[0];
            if (language == "zh")
            {
                // Traditional Chinese readers are better served by English than by Simplified.
                if (IsTraditionalChinese(parts))
                {
                    continue;
                }

                return InterfaceLanguage.Find("zh-Hans");
            }

            if (InterfaceLanguage.All.FirstOrDefault(l => l.Code.Split('-')[0].Equals(language, StringComparison.OrdinalIgnoreCase)) is { } sameLanguage)
            {
                return sameLanguage;
            }
        }

        return null;
    }

    /// <summary>
    /// The POSIX locale variables in priority order (gettext's: LANGUAGE's list, then LC_ALL,
    /// LC_MESSAGES, LANG). LANGUAGE only counts when the locale isn't "C", as gettext does.
    /// </summary>
    public static IReadOnlyList<string> FromPosixEnvironment(Func<string, string?> getVariable)
    {
        var locale = new[] { "LC_ALL", "LC_MESSAGES", "LANG" }.Select(getVariable).FirstOrDefault(v => !string.IsNullOrEmpty(v));
        var result = new List<string>();
        if (Normalize(locale) is not null && getVariable("LANGUAGE") is { Length: > 0 } list)
        {
            result.AddRange(list.Split(':', StringSplitOptions.RemoveEmptyEntries));
        }

        if (locale is not null)
        {
            result.Add(locale);
        }

        return result;
    }

    /// <summary><c>ar_JO.UTF-8@euro</c> → <c>ar-JO</c>; null for <c>C</c> / <c>POSIX</c> / empty.</summary>
    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var tag = value.Trim();
        var cut = tag.IndexOfAny(['.', '@']);
        if (cut >= 0)
        {
            tag = tag[..cut];
        }

        tag = tag.Replace('_', '-');
        return tag.Length == 0 || tag.Equals("C", StringComparison.OrdinalIgnoreCase) || tag.Equals("POSIX", StringComparison.OrdinalIgnoreCase) ? null : tag;
    }

    private static bool IsTraditionalChinese(string[] parts) =>
        parts.Skip(1).Any(p => p.Equals("Hant", StringComparison.OrdinalIgnoreCase)
            || p.Equals("TW", StringComparison.OrdinalIgnoreCase)
            || p.Equals("HK", StringComparison.OrdinalIgnoreCase)
            || p.Equals("MO", StringComparison.OrdinalIgnoreCase))
        && !parts.Skip(1).Any(p => p.Equals("Hans", StringComparison.OrdinalIgnoreCase));
}