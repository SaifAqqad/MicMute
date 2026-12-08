using CommunityToolkit.Mvvm.ComponentModel;

namespace MicMute.App.ViewModels;

/// <summary>A zone chip under a chosen OpenRGB device.</summary>
public sealed class OpenRgbZoneViewModel(string name, bool selected, Action toggled) : ObservableObject
{
    private bool _isSelected = selected;

    public string Name { get; } = name;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                toggled();
            }
        }
    }

    /// <summary>Sets the selection without reporting it, for changes the device makes itself.</summary>
    internal void Reset(bool selected) => SetProperty(ref _isSelected, selected, nameof(IsSelected));
}