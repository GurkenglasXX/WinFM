using WinFM.Core.Windows;

namespace WinFM.Tests;

public class WindowActivatorTests
{
    private sealed class FakeBackend : IActivationBackend
    {
        public bool Minimized;
        public string? SucceedsWith;
        public nint Current;
        public readonly List<string> Calls = [];

        public bool IsMinimized(nint handle) => Minimized;
        public void Restore(nint handle) { Calls.Add("restore"); Minimized = false; }
        public nint GetForeground() => Current;
        public void SetForeground(nint handle) => Try("direct", handle);
        public void SetForegroundAttached(nint handle) => Try("attach", handle);
        public void SetForegroundAfterInput(nint handle) => Try("input", handle);

        private void Try(string name, nint handle)
        {
            Calls.Add(name);
            if (name == SucceedsWith) Current = handle;
        }
    }

    [Fact]
    public void DirectSuccess_StopsAfterFirstAttempt()
    {
        var backend = new FakeBackend { SucceedsWith = "direct" };

        var result = new WindowActivator(backend).Activate(7);

        Assert.Equal(ActivationMethod.Direct, result);
        Assert.Equal(["direct"], backend.Calls);
    }

    [Fact]
    public void DirectFails_FallsBackToAttachThreadInput()
    {
        var backend = new FakeBackend { SucceedsWith = "attach" };

        var result = new WindowActivator(backend).Activate(7);

        Assert.Equal(ActivationMethod.AttachThreadInput, result);
        Assert.Equal(["direct", "attach"], backend.Calls);
    }

    [Fact]
    public void AttachFails_FallsBackToSyntheticInput()
    {
        var backend = new FakeBackend { SucceedsWith = "input" };

        var result = new WindowActivator(backend).Activate(7);

        Assert.Equal(ActivationMethod.SyntheticInput, result);
        Assert.Equal(["direct", "attach", "input"], backend.Calls);
    }

    [Fact]
    public void AllAttemptsFail_ReturnsFailed()
    {
        var backend = new FakeBackend();

        var result = new WindowActivator(backend).Activate(7);

        Assert.Equal(ActivationMethod.Failed, result);
        Assert.Equal(["direct", "attach", "input"], backend.Calls);
    }

    [Fact]
    public void MinimizedWindow_IsRestoredBeforeActivation()
    {
        var backend = new FakeBackend { Minimized = true, SucceedsWith = "direct" };

        new WindowActivator(backend).Activate(7);

        Assert.Equal(["restore", "direct"], backend.Calls);
    }

    [Fact]
    public void AlreadyForegroundButMinimized_IsStillRestored()
    {
        var backend = new FakeBackend { Minimized = true, Current = 7 };

        var result = new WindowActivator(backend).Activate(7);

        Assert.Equal(ActivationMethod.Direct, result);
        Assert.Equal(["restore", "direct"], backend.Calls);
    }

    [Fact]
    public void ForegroundOfOtherWindow_DoesNotCountAsSuccess()
    {
        var backend = new FakeBackend { Current = 99 };

        var result = new WindowActivator(backend).Activate(7);

        Assert.Equal(ActivationMethod.Failed, result);
    }
}
