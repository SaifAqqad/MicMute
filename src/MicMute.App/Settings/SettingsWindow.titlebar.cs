using Avalonia;
using MicMute.App.Controls;

namespace MicMute.App.Settings;

/// <summary>
/// The title bar drawn inside the window (see <see cref="WindowChrome"/>), so the sidebar runs up
/// to the top edge.
/// </summary>
public partial class SettingsWindow
{
    private WindowChrome _chrome = null!;

    private void SetUpTitleBar()
    {
        _chrome = new WindowChrome(this, Root, TitleBar, WindowOutline, LayOutTitleBar);
        _chrome.Apply();
    }

    /// <summary>
    /// Moves the sidebar or the page below the title bar where window buttons would cover them, and
    /// keeps everything out of a drawn window frame.
    /// </summary>
    private void LayOutTitleBar(Thickness margin)
    {
        var top = margin.Top;
        var sidebarOnLeft = Root.FlowDirection == Avalonia.Media.FlowDirection.LeftToRight;
        var overSidebar = top > 0 && (sidebarOnLeft ? _chrome.ButtonsLeft : _chrome.ButtonsRight);
        var overContent = top > 0 && (sidebarOnLeft ? _chrome.ButtonsRight : _chrome.ButtonsLeft);
        Body.Margin = new Thickness(margin.Left, 0, margin.Right, margin.Bottom);
        SidebarPanel.Margin = new Thickness(14, Math.Max(18, overSidebar ? top : 0), 14, 14);
        ContentScroller.Margin = new Thickness(0, overContent ? top : 0, 0, 0);
        ContentStack.Margin = new Thickness(40, overContent ? 8 : Math.Max(28, top), 40, 40);
    }
}