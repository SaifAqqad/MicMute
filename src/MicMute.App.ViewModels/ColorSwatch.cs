using CommunityToolkit.Mvvm.Input;

namespace MicMute.App.ViewModels;

/// <summary>A preset color button for a lighting action.</summary>
/// <param name="Hex">"#RRGGBB".</param>
/// <param name="Name">Tooltip; the hex code unless the color has a name ("Off").</param>
public sealed record ColorSwatch(string Hex, string Name, bool IsSelected, IRelayCommand Pick);