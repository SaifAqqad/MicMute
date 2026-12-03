using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Platform.Windows.Audio;
using MicMute.Platform.Windows.Input;
using MicMute.Platform.Windows.Shell;

namespace MicMute.Platform.Windows;

public readonly record struct DisplayInfo(string DeviceName, string Id, string LegacyId);
