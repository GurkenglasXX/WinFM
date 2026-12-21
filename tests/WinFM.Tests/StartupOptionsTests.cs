using WinFM.Core;

namespace WinFM.Tests;

public class StartupOptionsTests
{
    [Fact]
    public void NoArguments_MeansNoExitTimer()
    {
        Assert.Null(StartupOptions.Parse([]).ExitAfter);
    }

    [Fact]
    public void ExitAfter_IsParsedAsSeconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), StartupOptions.Parse(["--exit-after", "30"]).ExitAfter);
    }

    [Fact]
    public void ShowOnStart_IsRecognized()
    {
        Assert.True(StartupOptions.Parse(["--show"]).ShowOnStart);
    }

    [Fact]
    public void SettingsOnStart_IsRecognized()
    {
        Assert.True(StartupOptions.Parse(["--settings"]).SettingsOnStart);
        Assert.False(StartupOptions.Parse([]).SettingsOnStart);
    }

    [Theory]
    [InlineData("--exit-after")]
    [InlineData("--exit-after", "abc")]
    [InlineData("--exit-after", "-5")]
    public void InvalidExitAfter_IsIgnored(params string[] args)
    {
        Assert.Null(StartupOptions.Parse(args).ExitAfter);
    }
}
