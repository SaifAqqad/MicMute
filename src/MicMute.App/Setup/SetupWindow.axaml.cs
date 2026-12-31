using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using MicMute.App.Animations;
using MicMute.App.Controls;
using MicMute.App.ViewModels;
using MicMute.Core.Localization;
using System.ComponentModel;

namespace MicMute.App.Setup;

/// <summary>
/// The first-run setup: a step list beside one page at a time, with Back and Continue below. Built
/// like the settings window (same title bar and key recording), so a hotkey can be recorded here.
/// </summary>
public partial class SetupWindow : Window
{
    private readonly WindowChrome _chrome;
    private SetupViewModel? _model;
    private CancellationTokenSource? _pageAnimation;

    public SetupWindow()
    {
        InitializeComponent();
        // Mirror the client area so the window buttons keep their desktop layout.
        Root.FlowDirection = InterfaceLanguage.IsRightToLeft ? Avalonia.Media.FlowDirection.RightToLeft : Avalonia.Media.FlowDirection.LeftToRight;
        _chrome = new WindowChrome(this, Root, TitleBar, WindowOutline, LayOutTitleBar);
        _chrome.Apply();
        RecordingInput.Attach(this);
        DataContextChanged += OnDataContextChanged;
        Activated += (_, _) => _model?.Settings.UpdateChangedPermissions();
    }

    /// <summary>Moves the step list or the page below the title bar where window buttons would cover them.</summary>
    private void LayOutTitleBar(Thickness margin)
    {
        var top = margin.Top;
        var sidebarOnLeft = Root.FlowDirection == Avalonia.Media.FlowDirection.LeftToRight;
        var overSidebar = top > 0 && (sidebarOnLeft ? _chrome.ButtonsLeft : _chrome.ButtonsRight);
        var overContent = top > 0 && (sidebarOnLeft ? _chrome.ButtonsRight : _chrome.ButtonsLeft);
        Body.Margin = new Thickness(margin.Left, 0, margin.Right, margin.Bottom);
        SidebarPanel.Margin = new Thickness(14, Math.Max(18, overSidebar ? top : 0), 14, 14);
        ContentPanel.Margin = new Thickness(0, overContent ? top : 0, 0, 0);
        Pages.Margin = new Thickness(40, overContent ? 8 : Math.Max(28, top), 40, 28);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_model is not null)
        {
            _model.PropertyChanged -= OnModelPropertyChanged;
        }

        _model = DataContext as SetupViewModel;
        if (_model is not null)
        {
            _model.PropertyChanged += OnModelPropertyChanged;
        }
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SetupViewModel.Step) || CurrentPage() is not { } page)
        {
            return;
        }

        // Hidden until the animation starts, so the page isn't drawn once in its final place first.
        page.Opacity = 0;
        Dispatcher.UIThread.Post(() => AnimatePageIn(page), DispatcherPriority.Loaded);
    }

    /// <summary>Scrolls back to the top and slides the newly shown page in.</summary>
    private void AnimatePageIn(Visual page)
    {
        ContentScroller.Offset = default;
        _pageAnimation?.Cancel();
        _pageAnimation = new CancellationTokenSource();
        _ = Motion.PageInAsync(page, _pageAnimation.Token);
    }

    private Visual? CurrentPage() => _model?.Step switch
    {
        SetupStep.Welcome => WelcomePage,
        SetupStep.Permissions => PermissionsPage,
        SetupStep.Microphone => MicrophonePage,
        SetupStep.Hotkey => HotkeyPage,
        SetupStep.Feedback => FeedbackPage,
        SetupStep.Startup => StartupPage,
        SetupStep.Done => DonePage,
        _ => null,
    };
}