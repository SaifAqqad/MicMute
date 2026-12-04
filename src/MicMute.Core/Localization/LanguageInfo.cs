namespace MicMute.Core.Localization;

/// <summary>A language MicMute's interface is translated into.</summary>
/// <param name="Code">BCP 47 tag stored in the config ("ar", "pt-BR", "zh-Hans").</param>
/// <param name="NativeName">The language's name in itself, as the language picker lists it.</param>
/// <param name="EnglishName">The language's name in English.</param>
/// <param name="IsRightToLeft">Laid out right to left (Arabic).</param>
/// <param name="ResourceCulture">
/// The culture of its <c>Strings.&lt;culture&gt;.resx</c>, when that differs from <paramref name="Code"/>.
/// </param>
public sealed record LanguageInfo(string Code, string NativeName, string EnglishName, bool IsRightToLeft = false, string? ResourceCulture = null)
{
    /// <summary>The culture its resources are looked up with.</summary>
    public string Culture => ResourceCulture ?? Code;
}