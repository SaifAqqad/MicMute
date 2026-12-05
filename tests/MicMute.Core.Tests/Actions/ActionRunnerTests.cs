using MicMute.Core.Actions;
using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Tests.Fakes;
using System.Text;

namespace MicMute.Core.Tests.Actions;

public class ActionRunnerTests
{
    private static readonly ActionContext MutedContext = new("Headset Microphone", "Headset Microphone (Razer)", MicState.Muted, true);

    [Fact]
    public void SubstitutesV1Variables()
    {
        var text = MutedContext.Substitute("${microphone.name}|${microphone.fullName}|${microphone.state}|${microphone.isMuted}|${microphone.hotkeyTriggered}");

        Assert.Equal("Headset Microphone|Headset Microphone (Razer)|Muted|true|true", text);
        Assert.Equal("Online", (MutedContext with { State = MicState.Online }).StateText);
        Assert.Equal("false", (MutedContext with { HotkeyTriggered = false }).Environment["MICMUTE_HOTKEY_TRIGGERED"]);
    }

    [Fact]
    public void PowershellUsesEncodedCommandLikeV1()
    {
        var command = ActionRunner.BuildCommand(new PowershellActionConfig { Script = "Write-Host '${microphone.state}'" }, MutedContext)!.Value;

        var encoded = command.Args[^1];
        Assert.Equal("-EncodedCommand", command.Args[^2]);
        Assert.Equal("& {\r\nWrite-Host 'Muted'\r\n}", Encoding.Unicode.GetString(Convert.FromBase64String(encoded)));
        Assert.Contains("-NoProfile", command.Args);
    }

    [Fact]
    public void ShellScriptsArePassedOnStdin()
    {
        var command = ActionRunner.BuildCommand(new ShellActionConfig { Shell = "bash", Script = "echo \"${microphone.state}\"" }, MutedContext)!.Value;

        Assert.Equal("bash", command.File);
        Assert.Equal("echo \"Muted\"", command.StdIn);
    }

    [Fact]
    public void ProgramArgumentsAreSubstituted()
    {
        var command = ActionRunner.BuildCommand(new ProgramActionConfig { Program = "/usr/bin/notify-send", Args = "\"MicMute\" '${microphone.name} ${microphone.state}'" }, MutedContext)!.Value;

        if (OperatingSystem.IsWindows())
        {
            Assert.Equal("\"MicMute\" 'Headset Microphone Muted'", command.RawArgs);
        }
        else
        {
            Assert.Equal(["MicMute", "Headset Microphone Muted"], command.Args);
        }
    }

    [Fact]
    public void EmptyActionsAreSkipped()
    {
        Assert.Null(ActionRunner.BuildCommand(new ProgramActionConfig(), MutedContext));
        Assert.Null(ActionRunner.BuildCommand(new ShellActionConfig { Script = " " }, MutedContext));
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

        runner.Run([action], MutedContext);
        runner.Run([action], MutedContext with { State = MicState.Online });
        await launcher.WaitFor(2);

        Assert.Equal(["echo Muted", "echo Online"], launcher.Inputs);
    }

    [Fact]
    public void AuraSyncFallsBackToOpenRgb()
    {
        var openRgb = new FakeLighting("OpenRGB");
        using var runner = new ActionRunner(new RecordingLauncher(), kind => kind == "OpenRGB" ? openRgb : new FakeLighting("AuraSync") { IsAvailable = false });

        runner.Run([new AuraSyncActionConfig { MuteColor = "#FF0000", UnmuteColor = "#00FF00" }], MutedContext);

        Assert.Equal(["#FF0000"], openRgb.Colors);
    }
}