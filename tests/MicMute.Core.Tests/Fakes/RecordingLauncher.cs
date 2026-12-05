using MicMute.Core.Actions;
using MicMute.Core.Config;
using MicMute.Core.Platform.Shell;
using System.Text;

namespace MicMute.Core.Tests.Fakes;

internal sealed class RecordingLauncher : IProcessLauncher
{
    private readonly SemaphoreSlim _ran = new(0);

    public List<string?> Inputs { get; } = [];

    public async Task<int?> RunAsync(string fileName, IReadOnlyList<string> arguments, string? rawArguments, IReadOnlyDictionary<string, string> environment, string? standardInput, TimeSpan timeout, CancellationToken cancellationToken)
    {
        await Task.Delay(Inputs.Count == 0 ? 30 : 0, cancellationToken);
        lock (Inputs)
        {
            Inputs.Add(standardInput);
        }

        _ran.Release();
        return 0;
    }

    public async Task WaitFor(int count)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.True(await _ran.WaitAsync(TimeSpan.FromSeconds(5)));
        }
    }
}