using MicMute.Core.Commands;

namespace MicMute.Core.Tests.Commands;

public class CommandLineParserTests
{
    [Fact]
    public void ParsesV1LaunchArguments()
    {
        var options = CommandLineParser.Parse(["/profile=profile 1", "/noUI", "/debug", "/logFile=MicMute.log"]);

        Assert.Equal("profile 1", options.Profile);
        Assert.True(options.Debug);
        Assert.Equal("MicMute.log", options.LogFile);
        Assert.Contains("/noUI", options.Ignored);
        Assert.Null(options.Command);
    }

    [Fact]
    public void ReportsAMistypedCommandButNotOtherLaunchArguments()
    {
        var options = CommandLineParser.Parse(["--debug", "toogle", "-psn_0_12345"]);

        Assert.Null(options.Command);
        Assert.Equal("toogle", options.UnknownCommand);
        Assert.Contains("-psn_0_12345", options.Ignored);
        Assert.Null(CommandLineParser.Parse(["-psn_0_12345", "/noUI"]).UnknownCommand);
    }

    [Fact]
    public void ParsesNewLaunchArguments()
    {
        var options = CommandLineParser.Parse(["--profile", "Gaming", "--debug", "--log-file=/tmp/m.log", "--background"]);

        Assert.Equal("Gaming", options.Profile);
        Assert.True(options.Debug);
        Assert.Equal("/tmp/m.log", options.LogFile);
        Assert.True(options.Background);
    }

    [Fact]
    public void ParsesCommandsWithOptions()
    {
        var options = CommandLineParser.Parse(["ptt", "press", "--mic", "1", "--mic=default", "--no-delay", "--timeout", "3000"]);

        var command = options.Command!;
        Assert.Equal(["ptt", "press"], command.Words);
        Assert.Equal(["1", "default"], command.GetAll("mic"));
        Assert.True(command.Has("no-delay"));
        Assert.Equal("3000", command.Get("timeout"));
    }

    [Fact]
    public void KeepsUnixPathsAndQuotedOsdText()
    {
        var options = CommandLineParser.Parse(["--config", "/home/me/micmute.json", "osd", "Hello world", "--state", "muted"]);

        Assert.Equal("/home/me/micmute.json", options.ConfigPath);
        Assert.Equal(["osd", "Hello world"], options.Command!.Words);
        Assert.Equal("muted", options.Command.Get("state"));
    }

    [Fact]
    public void RecognizesNoStartAndHelp()
    {
        Assert.True(CommandLineParser.Parse(["toggle", "--no-start"]).NoStart);
        Assert.True(CommandLineParser.Parse(["--help"]).ShowHelp);
        Assert.True(CommandLineParser.Parse(["--version"]).ShowVersion);
    }
}