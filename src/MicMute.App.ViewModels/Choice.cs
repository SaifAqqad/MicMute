using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Config;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

public sealed record Choice<T>(T Value, string Label, string? Description = null)
{
    public override string ToString() => Label;
}