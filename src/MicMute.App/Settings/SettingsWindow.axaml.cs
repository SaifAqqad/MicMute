using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using MicMute.App.Animations;
using MicMute.App.Controls;
using MicMute.App.ViewModels;
using MicMute.Core.Localization;
using System.ComponentModel;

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
        RecordingInput.Attach(this);
        Activated += (_, _) => _model?.UpdateChangedPermissions();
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
}