using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

public enum SettingsPage
{
    Profile,
    General,
    Permissions,
    About,
}