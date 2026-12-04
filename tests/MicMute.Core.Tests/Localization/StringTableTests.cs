using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MicMute.Core.Tests.Localization;

/// <summary>
/// Keeps Strings.resx, its translations and the code in step: every English string is used, every
/// translation is complete and keeps the placeholders, and every language resolves at run time.
/// (Keys the code uses are checked by the compiler through the generated StringsKeys.) Lookups use
/// their own <see cref="Localizer"/>, so other tests keep seeing English.
/// </summary>
public sealed partial class StringTableTests
{
    private static readonly string Directory = Path.Combine(RepoRoot(), "src", "MicMute.Core", "Localization");

    private static readonly IReadOnlyDictionary<string, string> English = ReadResx("Strings.resx");

    public static TheoryData<string> Translations => [.. InterfaceLanguage.All.Where(l => l.Code != InterfaceLanguage.DefaultCode).Select(l => l.Code)];

    [Theory]
    [MemberData(nameof(Translations))]
    public void TranslationHasOnlyKnownKeys(string code)
    {
        var unknown = Translation(code).Keys.Where(k => !English.ContainsKey(k)).ToList();
        Assert.True(unknown.Count == 0, $"{code} has keys English doesn't: {string.Join(", ", unknown)}");
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void TranslationIsComplete(string code)
    {
        var table = Translation(code);
        var missing = English.Keys.Where(k => !table.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, $"{code} is missing: {string.Join(", ", missing)}");
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void TranslationKeepsPlaceholders(string code)
    {
        foreach (var (key, text) in Translation(code))
        {
            Assert.True(Placeholders(English[key]).SetEquals(Placeholders(text)), $"{code} \"{key}\": \"{text}\" must use the same placeholders as \"{English[key]}\"");
            if (Placeholders(English[key]).Count > 0)
            {
                _ = string.Format(CultureInfo.InvariantCulture, text, 1, 2); // throws on a malformed format
            }
        }
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void TranslationResolvesAtRunTime(string code)
    {
        // Catches satellites that are built but never found, as zh-Hans is with invariant globalization.
        var language = InterfaceLanguage.Find(code)!;
        var localizer = new Localizer { CurrentCulture = new CultureInfo(language.Culture) };
        Assert.Equal(Translation(code)["tray.quit"], localizer.Get(StringsKeys.tray_quit));
    }

    [Fact]
    public void EnglishIsTheFallback()
    {
        var localizer = new Localizer { CurrentCulture = CultureInfo.InvariantCulture };
        Assert.Equal(English["tray.quit"], localizer.Get(StringsKeys.tray_quit));
        Assert.Equal("Profile: Work", localizer.Get(StringsKeys.status_profile, MessageArguments.FromValues("Work")));
    }

    [Fact]
    public void EveryEnglishStringIsUsed()
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in System.IO.Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".axaml", StringComparison.Ordinal))
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            used.UnionWith(KeyUsePattern().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value));
        }

        var unused = English.Keys.Where(k => !used.Contains(k.Replace('.', '_'))).Order(StringComparer.Ordinal).ToList();
        Assert.True(unused.Count == 0, $"Strings.resx has unused strings: {string.Join(", ", unused)}");
    }

    private static IReadOnlyDictionary<string, string> Translation(string code) =>
        ReadResx($"Strings.{InterfaceLanguage.Find(code)!.Culture}.resx");

    private static Dictionary<string, string> ReadResx(string name) =>
        XDocument.Load(Path.Combine(Directory, name)).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? string.Empty, StringComparer.Ordinal);

    private static HashSet<string> Placeholders(string text) =>
        PlaceholderPattern().Matches(text).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex(@"StringsKeys\.(\w+)")]
    private static partial Regex KeyUsePattern();

    [GeneratedRegex(@"\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex PlaceholderPattern();

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MicMute.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MicMute.slnx not found above " + AppContext.BaseDirectory);
    }
}