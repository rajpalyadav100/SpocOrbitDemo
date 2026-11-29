using FluentAssertions;
using SpocOrbit.Platform.Application.Queries.ExportStructuredData;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-07: the export accepts only the issues and entities scopes, and each scope applies only its own list's filter rules.</summary>
public sealed class ExportStructuredDataRequestValidatorTests
{
    private static bool IsValid(string scope, string? status = null, string? format = null) =>
        new ExportStructuredDataRequestValidator().Validate(new ExportStructuredDataRequest
        {
            WebsiteId = Guid.NewGuid(), AuditId = Guid.NewGuid(), Scope = scope, Status = status, Format = format
        }).IsValid;

    [Theory]
    [InlineData("issues", "Ignored", null)]
    [InlineData("entities", null, "Microdata")]
    public void Validate_ScopeWithItsOwnFilters_Passes(string scope, string? status, string? format) => IsValid(scope, status, format).Should().BeTrue();

    [Theory]
    [InlineData("pages", null, null)]
    [InlineData("issues", "Pending", null)]
    [InlineData("entities", null, "Rdfa")]
    public void Validate_UnknownScopeOrFilterValue_Fails(string scope, string? status, string? format) => IsValid(scope, status, format).Should().BeFalse();
}
