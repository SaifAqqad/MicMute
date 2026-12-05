using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeTray : ITrayService
{
    public TrayState? Last { get; private set; }

    public bool IsAvailable => true;

    public event Action<string, bool>? ItemInvoked;

    public event Action? Activated;

    public void Update(TrayState state) => Last = state;

    public void Invoke(string id, bool alternate = false) => ItemInvoked?.Invoke(id, alternate);

    public void Click() => Activated?.Invoke();

    public TrayMenuItem? Find(string id) => Flatten(Last?.Menu ?? []).FirstOrDefault(i => i.Id == id);

    private static IEnumerable<TrayMenuItem> Flatten(IEnumerable<TrayMenuItem> items) =>
        items.SelectMany(i => new[] { i }.Concat(Flatten(i.Children ?? [])));

    public void Dispose()
    {
    }
}