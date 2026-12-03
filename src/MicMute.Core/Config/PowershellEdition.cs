using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public enum PowershellEdition
{
    /// <summary>Windows PowerShell 5.1 on Windows, pwsh elsewhere.</summary>
    Auto,

    /// <summary>Windows PowerShell 5.1 (powershell.exe).</summary>
    WindowsPowershell,

    /// <summary>PowerShell 7+ (pwsh).</summary>
    Pwsh,
}
