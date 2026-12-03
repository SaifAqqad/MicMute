using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MicMute.App.Views;
using MicMute.Core.Config;
using MicMute.Core.Platform;

namespace MicMute.App.Services.Feedback;

/// <summary><see cref="IOsdService"/> on top of <see cref="OsdWindow"/>; safe to call from any thread.</summary>
internal sealed class AvaloniaOsd : IOsdService
{
    private OsdWindow? _window;

    public bool HasSystemOsd => false;

    private OsdWindow Window => _window ??= new OsdWindow();

    public void Show(OsdRequest request) => Dispatcher.UIThread.Post(() => Window.ShowMessage(request));

    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme) =>
        Dispatcher.UIThread.InvokeAsync(() => Window.PickPositionAsync(current, darkTheme));

    public void Dispose() => Dispatcher.UIThread.Post(() => _window?.Close());
}