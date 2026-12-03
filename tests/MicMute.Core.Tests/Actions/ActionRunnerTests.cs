using System.Text;
using MicMute.Core.Actions;
using MicMute.Core.Config;
using MicMute.Core.Platform;

namespace MicMute.Core.Tests.Actions;

public class ActionRunnerTests
{
    private static readonly ActionContext s_muted = new("Headset Microphone", "Headset Microphone (Razer)", MicState.Muted, true);

    [Fact]
    public void SubstitutesV1Variables()
    {
        var text = s_muted.Substitute("${microphone.name}|${microphone.fullName}|${microphone.state}|${microphone.isMuted}|${microphone.hotkeyTriggered}");

        Assert.Equal("Headset Microphone|Headset Microphone (Razer)|Muted|true|true", text);
        Assert.Equal("Online", (s_muted with { State = MicState.Online }).StateText);
        Assert.Equal("false", (s_muted with { HotkeyTriggered = false }).Environment["MICMUTE_HOTKEY_TRIGGERED"]);
    }

    [Fact]
    public void PowershellUsesEncodedCommandLikeV1()
    {
        var command = ActionRunner.BuildCommand(new PowershellActionConfig { Script = "Write-Host '${microphone.state}'" }, s_muted)!.Value;

        var encoded = command.Args[^1];
        Assert.Equal("-EncodedCommand", command.Args[^2]);
        Assert.Equal("& {\r\nWrite-Host 'Muted'\r\n}", Encoding.Unicode.GetString(Convert.FromBase64String(encoded)));
        Assert.Contains("-NoProfile", command.Args);
    }

    [Fact]
    public void ShellScriptsArePassedOnStdin()
    {
        var command = ActionRunner.BuildCommand(new ShellActionConfig { Shell = "bash", Script = "echo \"${microphone.state}\"" }, s_muted)!.Value;

        Assert.Equal("bash", command.File);
        Assert.Equal("echo \"Muted\"", command.StdIn);
    }

    [Fact]
    public void ProgramArgumentsAreSubstituted()
    {
        var command = ActionRunner.BuildCommand(new ProgramActionConfig { Program = "/usr/bin/notify-send", Args = "\"MicMute\" '${microphone.name} ${microphone.state}'" }, s_muted)!.Value;

        if (OperatingSystem.IsWindows())
            Assert.Equal("\"MicMute\" 'Headset Microphone Muted'", command.RawArgs);
        else
            Assert.Equal(["MicMute", "Headset Microphone Muted"], command.Args);
    }

    [Fact]
    public void EmptyActionsAreSkipped()
    {
        Assert.Null(ActionRunner.BuildCommand(new ProgramActionConfig(), s_muted));
        Assert.Null(ActionRunner.BuildCommand(new ShellActionConfig { Script = " " }, s_muted));
    }

    [Theory]
    [InlineData("a b  c", new[] { "a", "b", "c" })]
    [InlineData("\"a b\" c", new[] { "a b", "c" })]
    [InlineData("'it''s' x", new[] { "its", "x" })]
    [InlineData("a\\ b", new[] { "a b" })]
    [InlineData("--name=\"Head set\"", new[] { "--name=Head set" })]
    [InlineData("", new string[0])]
    public void SplitsCommandLines(string text, string[] expected) => Assert.Equal(expected, CommandLine.Split(text));

    [Fact]
    public async Task RunsProcessActionsInOrder()
    {
        var launcher = new RecordingLauncher();
        using var runner = new ActionRunner(launcher, _ => null);
        var action = new ShellActionConfig { Shell = "bash", Script = "echo ${microphone.state}" };

        runner.Run([action], s_muted);
        runner.Run([action], s_muted with { State = MicState.Online });
        await launcher.WaitFor(2);

        Assert.Equal(["echo Muted", "echo Online"], launcher.Inputs);
    }

    [Fact]
    public void AuraSyncFallsBackToOpenRgb()
    {
        var openRgb = new FakeLighting("OpenRGB");
        using var runner = new ActionRunner(new RecordingLauncher(), kind => kind == "OpenRGB" ? openRgb : new FakeLighting("AuraSync") { IsAvailable = false });

        runner.Run([new AuraSyncActionConfig { MuteColor = "#FF0000", UnmuteColor = "#00FF00" }], s_muted);

        Assert.Equal(["#FF0000"], openRgb.Colors);
    }

    private sealed class RecordingLauncher : IProcessLauncher
    {
        private readonly SemaphoreSlim _ran = new(0);

        public List<string?> Inputs { get; } = [];

        public async Task<int?> RunAsync(string fileName, IReadOnlyList<string> arguments, string? rawArguments, IReadOnlyDictionary<string, string> environment, string? standardInput, TimeSpan timeout, CancellationToken cancellationToken)
        {
            await Task.Delay(Inputs.Count == 0 ? 30 : 0, cancellationToken);
            lock (Inputs)
                Inputs.Add(standardInput);
            _ran.Release();
            return 0;
        }

        public async Task WaitFor(int count)
        {
            for (var i = 0; i < count; i++)
                Assert.True(await _ran.WaitAsync(TimeSpan.FromSeconds(5)));
        }
    }

    private sealed class FakeLighting(string kind) : ILightingService
    {
        public string Kind => kind;

        public bool IsAvailable { get; set; } = true;

        public bool IsPaused { get; set; }

        public List<string> Colors { get; } = [];

        public void SetColor(string hexColor, string? deviceFilter = null) => Colors.Add(hexColor);

        public void Reset()
        {
        }

        public void Dispose()
        {
        }
    }
}
