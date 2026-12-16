using GCraft.Core.Instances;
using Xunit;

namespace GCraft.Core.Tests;

public sealed class GameInstanceTests
{
    [Theory]
    [InlineData("Mi mundo 1")]
    [InlineData("Exploración_2-A")]
    [InlineData("A")]
    public void AcceptsDisplayNames(string name) => Assert.True(GameInstance.IsValidName(name));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("___")]
    [InlineData(" Mundo")]
    [InlineData("Mundo ")]
    [InlineData("..\\otra")]
    [InlineData("A/B")]
    [InlineData("C:datos")]
    [InlineData("a\nb")]
    public void RejectsInvalidNames(string? name) => Assert.False(GameInstance.IsValidName(name));

    [Fact]
    public void LimitsNameLength()
    {
        Assert.True(GameInstance.IsValidName(new string('A', 48)));
        Assert.False(GameInstance.IsValidName(new string('A', 49)));
    }
}
