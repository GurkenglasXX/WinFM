using WinFM.Core.Overview;

namespace WinFM.Tests;

public class SingleHitTests
{
    [Fact]
    public void TypingDownToOneHit_Opens() => Assert.True(SingleHit.ShouldOpen("no", "not", hits: 1));

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void NoneOrSeveralHits_DoNotOpen(int hits) => Assert.False(SingleHit.ShouldOpen("no", "not", hits));

    [Fact]
    public void DeletingCharacters_DoesNotOpen() => Assert.False(SingleHit.ShouldOpen("notx", "not", hits: 1));

    [Theory]
    [InlineData("n", "")]
    [InlineData("", " ")]
    public void BlankQuery_DoesNotOpen(string before, string now) => Assert.False(SingleHit.ShouldOpen(before, now, hits: 1));
}
