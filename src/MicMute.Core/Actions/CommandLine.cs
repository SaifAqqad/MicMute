using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using System.Text;

namespace MicMute.Core.Actions;

/// <summary>POSIX-shell-like argument splitting (quotes and backslash escapes, no expansion).</summary>
public static class CommandLine
{
    public static List<string> Split(string text)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inArg = false;
        char? quote = null;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quote is null && char.IsWhiteSpace(c))
            {
                if (inArg)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    inArg = false;
                }
                continue;
            }

            inArg = true;
            if (c == '\\' && quote != '\'' && i + 1 < text.Length)
            {
                current.Append(text[++i]);
            }
            else if (c is '"' or '\'' && quote is null)
            {
                quote = c;
            }
            else if (c == quote)
            {
                quote = null;
            }
            else
            {
                current.Append(c);
            }
        }

        if (inArg)
        {
            result.Add(current.ToString());
        }

        return result;
    }
}