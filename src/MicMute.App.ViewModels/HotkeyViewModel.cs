using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
using System.Collections.ObjectModel;

namespace MicMute.App.ViewModels;

/// <summary>
/// A recordable hotkey: keycap display, Record/Stop with a 3-second window, option toggles. Keys
/// or controller buttons, whichever comes first; the other kind is ignored until the next recording.
/// </summary>
public sealed partial class HotkeyViewModel : ObservableObject
{
    private const int RecordSeconds = 3;
    private readonly ISettingsHost _host;
    private readonly Action<HotkeyDefinition?> _apply;
    private readonly List<Key> _recorded = [];
    private IDisposable? _recording;
    private int _session;
    private CancellationTokenSource? _countdown;

    public HotkeyViewModel(ISettingsHost host, string label, HotkeyDefinition? hotkey, Action<HotkeyDefinition?> apply)
    {
        _host = host;
        _apply = apply;
        Label = label;
        Hotkey = hotkey;
        Refresh();
    }

    [ObservableProperty]
    public partial string Label { get; set; }

    public HotkeyDefinition? Hotkey { get; private set; }

    public ObservableCollection<Keycap> Keycaps { get; } = [];

    [ObservableProperty]
    public partial bool IsRecording { get; set; }

    [ObservableProperty]
    public partial int SecondsLeft { get; set; }

    [ObservableProperty]
    public partial string? Warning { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    /// <summary>The inverse of <see cref="HotkeyDefinition.Passthrough"/>: users notice the blocking, so the box names it.</summary>
    [ObservableProperty]
    public partial bool BlockKeys { get; set; } = true;

    [ObservableProperty]
    public partial bool Wildcard { get; set; }

    public bool HasHotkey => Hotkey is { IsEmpty: false };

    /// <summary>A controller hotkey: blocking and modifier options don't apply to it.</summary>
    public bool IsGamepad => IsRecording ? _recorded.Count > 0 && KeyInfo.IsGamepad(_recorded[0]) : Hotkey?.IsGamepad == true;

    /// <summary>A v1 hotkey that couldn't be converted and must be recorded again.</summary>
    public string? LegacyToReRecord => Hotkey is { IsEmpty: true, Legacy: { } legacy } ? legacy : null;

    public string Placeholder => Localizer.Current.Get(
        !IsRecording ? StringsKeys.hotkey_notSet
        : _host.GetGamepads().Count > 0 ? StringsKeys.hotkey_pressKeysOrButtons
        : StringsKeys.hotkey_pressKeys);

    private bool _suppressApply;

    private void Refresh()
    {
        _suppressApply = true;
        Keycaps.Clear();
        if (Hotkey is { IsEmpty: false } hk)
        {
            foreach (var key in hk.Keys)
            {
                Keycaps.Add(Keycap.For(key, hk.Gamepad ?? GamepadLayout.Generic, _host.KeyStyle));
            }
        }
        BlockKeys = !(Hotkey?.Passthrough ?? false);
        Wildcard = Hotkey?.Wildcard ?? false;
        Warning = Hotkey is { IsEmpty: false } h ? _host.ExplainUnsupported(h) : null;
        OnPropertyChanged(nameof(HasHotkey));
        OnPropertyChanged(nameof(IsGamepad));
        OnPropertyChanged(nameof(LegacyToReRecord));
        _suppressApply = false;
    }

    partial void OnBlockKeysChanged(bool value) => ApplyOptions();

    partial void OnWildcardChanged(bool value) => ApplyOptions();

    private void ApplyOptions()
    {
        if (_suppressApply || Hotkey is not { IsEmpty: false } hk)
        {
            return;
        }

        Set(HotkeyRecorder.WithOptions(hk, passthrough: !BlockKeys, Wildcard));
    }

    private void Set(HotkeyDefinition? hotkey)
    {
        Hotkey = hotkey;
        Refresh();
        _apply(hotkey);
    }

    [RelayCommand]
    private void ToggleRecording()
    {
        if (IsRecording)
        {
            StopRecording(commit: true);
        }
        else
        {
            StartRecording();
        }
    }

    private void StartRecording()
    {
        _recorded.Clear();
        Error = null;
        Keycaps.Clear();
        IsRecording = true;
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(IsGamepad));
        SecondsLeft = RecordSeconds;

        // Keys arrive from two sources (the global listener and the window), so a late copy of the
        // key that ended this recording mustn't act on the next one.
        var session = ++_session;
        _recording = _host.StartRecording((key, down) =>
        {
            if (session != _session || !IsRecording || !down || !HotkeyRecorder.IsRecordable(key))
            {
                return;
            }

            // Enter and Esc always control recording, so they never end up in the hotkey.
            if (key is Key.Enter or Key.NumpadEnter or Key.Escape)
            {
                StopRecording(commit: key != Key.Escape);
                return;
            }

            var gamepad = KeyInfo.IsGamepad(key);
            if (_recorded.Contains(key)
                || (_recorded.Count > 0 && gamepad != KeyInfo.IsGamepad(_recorded[0]))
                || _recorded.Count >= (gamepad ? HotkeyRecorder.MaxGamepadButtons : 5))
            {
                return;
            }

            _recorded.Add(key);
            SecondsLeft = RecordSeconds; // count from the last key, leaving time for Enter or Esc

            // Show sides the way they'll be saved: "Right Shift" alone, "Ctrl" in a combination.
            Keycaps.Clear();
            var layout = _host.RecordedGamepadLayout;
            foreach (var pressed in _recorded)
            {
                Keycaps.Add(Keycap.For(HotkeyRecorder.KeepsSides(_recorded) ? pressed : KeyInfo.ToNeutral(pressed), layout, _host.KeyStyle));
            }

            OnPropertyChanged(nameof(IsGamepad));
        });

        _countdown = new CancellationTokenSource();
        _ = CountdownAsync(_countdown.Token);
    }

    private async Task CountdownAsync(CancellationToken token)
    {
        try
        {
            while (SecondsLeft > 0)
            {
                await Task.Delay(1000, token);
                SecondsLeft--;
            }
            StopRecording(commit: true);
        }
        catch (TaskCanceledException)
        {
        }
    }

    private void StopRecording(bool commit)
    {
        if (!IsRecording)
        {
            return;
        }

        _countdown?.Cancel();
        _recording?.Dispose();
        _recording = null;
        IsRecording = false;
        OnPropertyChanged(nameof(Placeholder));

        if (!commit || _recorded.Count == 0)
        {
            Refresh();
            return;
        }

        var hotkey = HotkeyRecorder.TryBuild(_recorded, new RecorderOptions(!BlockKeys, Wildcard, _host.RecordedGamepadLayout), out var error);
        if (hotkey is null)
        {
            Error = error;
            Refresh();
            return;
        }

        Set(hotkey);
    }

    [RelayCommand]
    private void Clear()
    {
        Error = null;
        Set(null);
    }
}