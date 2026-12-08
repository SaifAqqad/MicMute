using MicMute.Core.Actions;
using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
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

    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    [InlineData("PowerShell.exe")]
    public void PowershellUsesEncodedCommandLikeV1(string shell)
    {
        var command = ActionRunner.BuildCommand(new ShellActionConfig { Shell = shell, Script = "Write-Host '${microphone.state}'" }, MutedContext)!.Value;

        var encoded = command.Args[^1];
        Assert.Equal("-EncodedCommand", command.Args[^2]);
        Assert.Equal("& {\r\nWrite-Host 'Muted'\r\n}", Encoding.Unicode.GetString(Convert.FromBase64String(encoded)));
        Assert.Contains("-NoProfile", command.Args);
        Assert.Null(command.StdIn);
    }

    [Fact]
    public void PowershellIsWindowsPowershellOnWindowsAndPwshElsewhere()
    {
        string File(string shell) => ActionRunner.BuildCommand(new ShellActionConfig { Shell = shell, Script = "exit" }, MutedContext)!.Value.File;

        Assert.Equal("pwsh", File("pwsh"));
        if (OperatingSystem.IsWindows())
        {
            Assert.EndsWith(@"WindowsPowerShell\v1.0\powershell.exe", File("powershell"), StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Equal("pwsh", File("powershell"));
        }

        Assert.Equal("/opt/microsoft/powershell/7/pwsh", File("/opt/microsoft/powershell/7/pwsh"));
    }

    [Fact]
    public void AnEmptyShellIsCmdOnWindowsAndShElsewhere()
    {
        var command = ActionRunner.BuildCommand(new ShellActionConfig { Script = "echo hi" }, MutedContext)!.Value;

        Assert.Equal(OperatingSystem.IsWindows() ? "cmd.exe" : "sh", command.File);
    }

    [Fact]
    public void OldPowershellActionsStillRun()
    {
        var command = ActionRunner.BuildCommand(new PowershellActionConfig { Script = "Write-Host hi", Edition = PowershellEdition.Pwsh }, MutedContext)!.Value;

        Assert.Equal("pwsh", command.File);
        Assert.Equal("-EncodedCommand", command.Args[^2]);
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

    [Fact]
    public void SendsEveryOpenRgbActionAsOneSet()
    {
        var openRgb = new FakeLighting("OpenRGB");
        using var runner = new ActionRunner(new RecordingLauncher(), kind => kind == "OpenRGB" ? openRgb : null);

        runner.Run(
        [
            new OpenRgbActionConfig { MuteColor = "#FF0000" },
            new OpenRgbActionConfig { MuteColor = "#0000FF", Devices = [new() { Name = "Keyboard", Zones = ["Logo"] }] },
            new OpenRgbActionConfig { MuteColor = "#00FF00", Enabled = false },
        ], MutedContext);

        var set = Assert.Single(openRgb.Sets);
        Assert.Equal(["#FF0000", "#0000FF"], set.Select(r => r.Color));
        Assert.Equal("Keyboard", Assert.Single(set[1].Devices!).Name);
        Assert.Equal(["Logo"], set[1].Devices![0].Zones!);
    }

    [Fact]
    public void ARunWithoutOpenRgbActionsLetsTheColorsGo()
    {
        var openRgb = new FakeLighting("OpenRGB");
        using var runner = new ActionRunner(new RecordingLauncher(), kind => kind == "OpenRGB" ? openRgb : null);

        runner.Run([], MutedContext);

        Assert.Empty(Assert.Single(openRgb.Sets));
    }

    [Fact]
    public void PausedLightingGetsNothing()
    {
        var openRgb = new FakeLighting("OpenRGB") { IsPaused = true };
        using var runner = new ActionRunner(new RecordingLauncher(), kind => kind == "OpenRGB" ? openRgb : null);

        runner.Run([new OpenRgbActionConfig()], MutedContext);

        Assert.Empty(openRgb.Sets);
    }
}