using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Platform.Windows.Input;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace MicMute.Platform.Windows;

public readonly record struct DisplayInfo(string DeviceName, string Id, string LegacyId);