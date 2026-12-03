using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Ipc;
using System.Runtime.CompilerServices;

namespace MicMute.Core.Tests.Ipc;

public sealed class ControlChannelTests : IDisposable
{
    private readonly string _dir = Path.Combine("/tmp", "mm-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task RoundTripsCommandsAndStreams()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // pipe name is global; covered by the Windows smoke test
        }

        var paths = AppPaths.InDirectory(_dir);
        using var server = new ControlServer(paths, Handle);
        Assert.True(server.Start());

        // A second instance can't take over the channel.
        using (var second = new ControlServer(paths, Handle))
        {
            Assert.False(second.Start());
        }

        await using (var stream = ControlChannel.Connect(paths, TimeSpan.FromSeconds(1)))
        {
            var responses = new List<CommandResponse>();
            await foreach (var r in ControlChannel.SendAsync(stream, new CommandRequest { Words = ["status"] }, TestContext.Current.CancellationToken))
            {
                responses.Add(r);
            }

            Assert.Equal("ok:status", Assert.Single(responses).Output);
        }

        await using (var stream = ControlChannel.Connect(paths, TimeSpan.FromSeconds(1)))
        {
            var outputs = new List<string?>();
            await foreach (var r in ControlChannel.SendAsync(stream, new CommandRequest { Words = ["watch"] }, TestContext.Current.CancellationToken))
            {
                outputs.Add(r.Output);
            }

            Assert.Equal(["1", "2", "3"], outputs);
        }
    }

    private static async IAsyncEnumerable<CommandResponse> Handle(CommandRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        if (request.Verb == "watch")
        {
            for (var i = 1; i <= 3; i++)
            {
                await Task.Delay(10, ct);
                yield return CommandResponse.Ok(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            yield break;
        }
        yield return CommandResponse.Ok("ok:" + request.Verb);
    }
}