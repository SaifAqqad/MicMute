using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using MicMute.Core.Migration;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

public enum SettingsPage
{
    Profile,
    General,
    Controllers,
    Permissions,
    About,
}