using RentADeveloper.ResXLocalization;
using System.Globalization;

namespace MicMute.Core.Localization;

/// <summary>
/// The language MicMute's interface is shown in. The text itself comes from Strings.resx and its
/// translations through ResXLocalization's <see cref="Localizer"/>; this adds what that can't know
/// with invariant globalization: the shipped languages, their own names and their direction.
/// </summary>
public static class InterfaceLanguage
{
    public const string DefaultCode = "en";

    /// <summary>Every shipped language, English first.</summary>
    public static IReadOnlyList<LanguageInfo> All { get; } =
    [
        new("en", "English", "English"),
        new("ar", "العربية", "Arabic", IsRightToLeft: true),
        new("de", "Deutsch", "German"),
        new("es", "Español", "Spanish"),
        new("fr", "Français", "French"),
        new("it", "Italiano", "Italian"),
        new("ja", "日本語", "Japanese"),
        new("ko", "한국어", "Korean"),
        new("pt-BR", "Português (Brasil)", "Portuguese (Brazil)"),
        new("ru", "Русский", "Russian"),
        new("tr", "Türkçe", "Turkish"),
        // Invariant globalization spells zh-Hans "zh-HANS", which no satellite matches; zh-CN keeps its case.
        new("zh-Hans", "简体中文", "Chinese (Simplified)", ResourceCulture: "zh-CN"),
    ];

    private static volatile LanguageInfo Selected = All[0];

    static InterfaceLanguage() => Localizer.Current.MessageFormatter = new IsolatingMessageFormatter();

    public static LanguageInfo Current => Selected;

    public static bool IsRightToLeft => Selected.IsRightToLeft;

    /// <summary>
    /// Switches to <paramref name="code"/> (a <see cref="LanguageInfo.Code"/>; unknown codes mean
    /// English) and returns whether it changed. Call it on the UI thread once windows exist: the
    /// localizer updates their bound text as it switches.
    /// </summary>
    public static bool Set(string? code)
    {
        var language = Find(code) ?? All[0];
        if (language == Selected)
        {
            return false;
        }

        Selected = language;
        Localizer.Current.CurrentCulture = language.Code == DefaultCode ? CultureInfo.InvariantCulture : new CultureInfo(language.Culture);
        return true;
    }

    public static LanguageInfo? Find(string? code) =>
        code is null ? null : All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
}