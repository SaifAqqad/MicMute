using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MicMute.App.Animations;
using MicMute.App.ViewModels;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using System.ComponentModel;
using Key = MicMute.Core.Hotkeys.Key;

namespace MicMute.App.Settings;

public partial class SettingsWindow : Window
{
    private SettingsViewModel? _model;
    private CancellationTokenSource? _pageAnimation;
    private bool _pageAnimationQueued;

    public SettingsWindow()
    {
        InitializeComponent();
        // The host rebuilds the window when the language changes, so this is read once.
        FlowDirection = InterfaceLanguage.IsRightToLeft ? Avalonia.Media.FlowDirection.RightToLeft : Avalonia.Media.FlowDirection.LeftToRight;
        SetUpTitleBar();
        DataContextChanged += OnDataContextChanged;
        // Tunnel so recording sees keys before focused controls do.
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKey, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnPointer, RoutingStrategies.Tunnel);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_model is not null)
        {
            _model.PropertyChanged -= OnModelPropertyChanged;
        }

        _model = DataContext as SettingsViewModel;
        if (_model is not null)
        {
            _model.PropertyChanged += OnModelPropertyChanged;
        }
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.Page) or nameof(SettingsViewModel.SelectedProfile))
        {
            // Hidden until the animation starts: otherwise the page is drawn once in its final
            // place first, which shows as a jump (most on the long App settings page).
            if (CurrentPage() is { } incoming)
            {
                incoming.Opacity = 0;
            }

            // Clicking a profile changes both properties: animate once, after the bindings have
            // shown the new page. Restarting mid-way is what makes motion look jumpy.
            if (!_pageAnimationQueued)
            {
                _pageAnimationQueued = true;
                Dispatcher.UIThread.Post(AnimatePageIn, DispatcherPriority.Loaded);
            }
        }
    }

    /// <summary>Scrolls back to the top and slides the newly shown page in.</summary>
    private void AnimatePageIn()
    {
        _pageAnimationQueued = false;
        if (CurrentPage() is not { } page)
        {
            return;
        }

        ContentScroller.Offset = default;
        _pageAnimation?.Cancel();
        _pageAnimation = new CancellationTokenSource();
        _ = Motion.PageInAsync(page, _pageAnimation.Token);
    }

    private Visual? CurrentPage() => _model?.Page switch
    {
        SettingsPage.General => GeneralPage,
        SettingsPage.Permissions => PermissionsPage,
        SettingsPage.About => AboutPage,
        _ => ProfilePage,
    };

    /// <summary>
    /// Set while a hotkey is being recorded. Keys typed into this window are forwarded too, so
    /// recording works even when the hotkey method can't see raw input (desktop shortcuts portal).
    /// </summary>
    internal static Action<Key, bool>? RecordingHandler { get; set; }

    /// <summary>
    /// The global listener often sees a key before the window does, so the Enter that ended a
    /// recording can still reach the window afterwards and press the focused Record button again.
    /// Key presses are ignored for this long after recording ends.
    /// </summary>
    private const int AfterRecordingMs = 400;

    private static long IgnoreKeysUntil;

    internal static void EndRecording()
    {
        RecordingHandler = null;
        IgnoreKeysUntil = Environment.TickCount64 + AfterRecordingMs;
    }

    private static void OnKey(object? sender, KeyEventArgs e)
    {
        if (RecordingHandler is not { } handler)
        {
            if (Environment.TickCount64 < IgnoreKeysUntil)
            {
                e.Handled = true;
            }

            return;
        }
        // Avalonia's PhysicalKey names follow the same W3C codes as MicMute's Key enum.
        if (Enum.TryParse<Key>(e.PhysicalKey.ToString(), out var key) && key != Key.Unknown)
        {
            handler(key, e.RoutedEvent == KeyDownEvent);
        }

        e.Handled = true;
    }

    private static void OnPointer(object? sender, PointerPressedEventArgs e)
    {
        if (RecordingHandler is not { } handler)
        {
            return;
        }

        var properties = e.GetCurrentPoint(null).Properties;
        if (properties.IsXButton1Pressed)
        {
            handler(Key.MouseX1, true);
        }
        else if (properties.IsXButton2Pressed)
        {
            handler(Key.MouseX2, true);
        }
        else if (properties.IsMiddleButtonPressed)
        {
            handler(Key.MouseMiddle, true);
        }
    }
}