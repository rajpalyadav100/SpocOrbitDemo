using SpocOrbit.Platform.Infrastructure.Common.Security;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Verify_WithCorrectPassword_ReturnsTrue()
    {
        var hash = _hasher.Hash("Sup3r$ecret!");
        _hasher.Verify("Sup3r$ecret!", hash).Should().BeTrue();
    }

    [Fact]
    public void Verify_WithWrongPassword_ReturnsFalse()
    {
        var hash = _hasher.Hash("Sup3r$ecret!");
        _hasher.Verify("wrong", hash).Should().BeFalse();
    }

    [Fact]
    public void Hash_ProducesDifferentOutputPerCall_DueToSalt()
    {
        _hasher.Hash("same").Should().NotBe(_hasher.Hash("same"));
    }
}
