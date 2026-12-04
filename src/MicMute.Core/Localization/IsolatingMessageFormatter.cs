using RentADeveloper.ResXLocalization;
using System.Globalization;

namespace MicMute.Core.Localization;

/// <summary>
/// <see cref="StringFormatMessageFormatter"/>, but in a right-to-left language text arguments are
/// wrapped in Unicode first-strong isolates, so a Latin name or a version such as "2.0.0-alpha.1"
/// keeps its own order inside the sentence instead of being reordered with it. Numbers are left
/// alone: they read correctly in either direction. MicMute's texts use positional placeholders
/// only, so arguments are passed on by position.
/// </summary>
public sealed class IsolatingMessageFormatter : IMessageFormatter
{
    private const string FirstStrongIsolate = "\u2068";

    private const string PopDirectionalIsolate = "\u2069";

    public string Format(string pattern, MessageArguments arguments, CultureInfo culture)
    {
        if (InterfaceLanguage.IsRightToLeft && arguments.Count > 0)
        {
            arguments = MessageArguments.FromValues(
            [
                .. arguments.OrderBy(a => a.Position).Select(a => a.Value is string text ? FirstStrongIsolate + text + PopDirectionalIsolate : a.Value),
            ]);
        }

        return StringFormatMessageFormatter.Instance.Format(pattern, arguments, culture);
    }
}