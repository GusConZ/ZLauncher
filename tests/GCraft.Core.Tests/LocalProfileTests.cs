using GCraft.Core.Profiles;
using Xunit;

namespace GCraft.Core.Tests;

public sealed class LocalProfileTests
{
    [Theory]
    [InlineData("A_1")]
    [InlineData("Player_123456789")]
    public void PreservesValidNames(string input)
    {
        Assert.True(LocalProfileName.TryCreate(input, out var name));
        Assert.Equal(input, name.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("Player_1234567890")]
    [InlineData(" abc")]
    [InlineData("abc ")]
    [InlineData("../abc")]
    [InlineData("abc\n")]
    [InlineData("niño")]
    [InlineData("a-b")]
    public void RejectsInvalidNamesWithoutModifyingThem(string? input)
    {
        Assert.False(LocalProfileName.TryCreate(input, out var name));
        Assert.Null(name);
    }

    [Fact]
    public void RechecksPermissionForEveryProfile()
    {
        Assert.True(LocalProfileName.TryCreate("Player_1", out var name));
        var policy = new TestPolicy();

        Assert.Null(LocalProfile.CreateIfAllowed(name, policy));
        policy.AllowedName = name.Value;
        Assert.Same(name, LocalProfile.CreateIfAllowed(name, policy)?.Name);
        policy.AllowedName = "Player_2";
        Assert.Null(LocalProfile.CreateIfAllowed(name, policy));
    }

    private sealed class TestPolicy : ILocalProfilePolicy
    {
        public string? AllowedName { get; set; }
        public bool Allows(LocalProfileName name) => name.Value == AllowedName;
    }
}
