using FluentAssertions;
using SpocOrbit.Platform.Application.Commands.ChangePassword;
using SpocOrbit.Platform.Application.Commands.ResetPassword;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>UTH-001: the shared password policy and confirmation rules, as enforced for both Reset Password and Change Password (AC10).</summary>
public sealed class PasswordValidatorsTests
{
    private const string Strong = "NewPassword123!";

    [Theory]
    [InlineData("Sh0rt!", "Be at least 8 characters long.")]
    [InlineData("newpassword123!", "Include at least one uppercase letter (A-Z).")]
    [InlineData("NEWPASSWORD123!", "Include at least one lowercase letter (a-z).")]
    [InlineData("NewPassword!!!", "Include at least one number (0-9).")]
    [InlineData("NewPassword123", "Include at least one special character (e.g. !@#$%).")]
    public void BothValidators_PasswordMissingARule_FailWithThatRulesMessage(string password, string expected)
    {
        var reset = new ResetPasswordRequestValidator().Validate(new ResetPasswordRequest { Token = "t", NewPassword = password, ConfirmPassword = password });
        var change = new ChangePasswordRequestValidator().Validate(new ChangePasswordRequest { CurrentPassword = "Old1!", NewPassword = password, ConfirmPassword = password });

        reset.Errors.Select(e => e.ErrorMessage).Should().Contain(expected);
        change.Errors.Select(e => e.ErrorMessage).Should().Contain(expected);
    }

    [Fact]
    public void BothValidators_StrongMatchingPassword_Pass()
    {
        new ResetPasswordRequestValidator().Validate(new ResetPasswordRequest { Token = "t", NewPassword = Strong, ConfirmPassword = Strong })
            .IsValid.Should().BeTrue();
        new ChangePasswordRequestValidator().Validate(new ChangePasswordRequest { CurrentPassword = "OldPassword123!", NewPassword = Strong, ConfirmPassword = Strong })
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void BothValidators_ConfirmationMismatch_Fail()
    {
        var reset = new ResetPasswordRequestValidator().Validate(new ResetPasswordRequest { Token = "t", NewPassword = Strong, ConfirmPassword = Strong + "x" });
        var change = new ChangePasswordRequestValidator().Validate(new ChangePasswordRequest { CurrentPassword = "OldPassword123!", NewPassword = Strong, ConfirmPassword = Strong + "x" });

        reset.Errors.Should().ContainSingle(e => e.PropertyName == nameof(ResetPasswordRequest.ConfirmPassword) && e.ErrorMessage == "Passwords do not match.");
        change.Errors.Should().ContainSingle(e => e.PropertyName == nameof(ChangePasswordRequest.ConfirmPassword) && e.ErrorMessage == "Passwords do not match.");
    }
}
