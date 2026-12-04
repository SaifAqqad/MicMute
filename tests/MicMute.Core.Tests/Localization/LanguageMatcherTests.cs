using MicMute.Core.Localization;

namespace MicMute.Core.Tests.Localization;

public sealed class LanguageMatcherTests
{
    [Theory]
    [InlineData("ar-JO", "ar")]
    [InlineData("ar_JO.UTF-8", "ar")]
    [InlineData("de_DE.UTF-8@euro", "de")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt_PT", "pt-BR")]
    [InlineData("zh-Hans-CN", "zh-Hans")]
    [InlineData("zh_CN", "zh-Hans")]
    [InlineData("zh", "zh-Hans")]
    [InlineData("en-GB", "en")]
    [InlineData("JA", "ja")]
    public void MatchesTheLanguage(string preference, string expected) =>
        Assert.Equal(expected, LanguageMatcher.Match([preference])?.Code);

    [Theory]
    [InlineData("zh-TW")]
    [InlineData("zh-Hant-HK")]
    [InlineData("C")]
    [InlineData("POSIX")]
    [InlineData("sw-KE")]
    [InlineData("")]
    public void LeavesUntranslatedLanguagesToTheDefault(string preference) =>
        Assert.Null(LanguageMatcher.Match([preference]));

    [Fact]
    public void TakesTheFirstPreferenceWithATranslation() =>
        Assert.Equal("fr", LanguageMatcher.Match(["sw-KE", "zh-TW", "fr-CA", "de-DE"])?.Code);

    [Fact]
    public void ReadsPosixVariablesInGettextOrder()
    {
        var env = new Dictionary<string, string?> { ["LANGUAGE"] = "fr:de", ["LC_ALL"] = null, ["LC_MESSAGES"] = "ar_JO.UTF-8", ["LANG"] = "en_US.UTF-8" };
        Assert.Equal(["fr", "de", "ar_JO.UTF-8"], LanguageMatcher.FromPosixEnvironment(env.GetValueOrDefault));
    }

    [Fact]
    public void IgnoresLanguageListUnderTheCLocale()
    {
        var env = new Dictionary<string, string?> { ["LANGUAGE"] = "fr", ["LANG"] = "C" };
        Assert.Null(LanguageMatcher.Match(LanguageMatcher.FromPosixEnvironment(env.GetValueOrDefault)));
    }
}