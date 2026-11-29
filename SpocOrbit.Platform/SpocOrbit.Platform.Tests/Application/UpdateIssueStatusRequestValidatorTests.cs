using FluentAssertions;
using SpocOrbit.Platform.Application.Commands.UpdateContentIssueStatus;
using SpocOrbit.Platform.Application.Commands.UpdateIssueReviewStatus;
using SpocOrbit.Platform.Application.Commands.UpdateLinksImagesIssueStatus;
using SpocOrbit.Platform.Application.Commands.UpdateMetadataIssueStatus;
using SpocOrbit.Platform.Application.Commands.UpdateSeoFindingStatus;
using SpocOrbit.Platform.Application.Commands.UpdateSitemapIssueStatus;
using SpocOrbit.Platform.Application.Commands.UpdateStructuredDataIssueStatus;
using SpocOrbit.Platform.Application.Commands.UpdateTechnicalFindingStatus;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-18: every status endpoint accepts the same unified status set (Open, InReview, Accepted, Ignored, Fixed). Links &amp; Images and Structured
/// Data (and, GAP-24, Metadata, Technical SEO and Sitemaps; GAP-34, Content Analysis) also accept the GAP-10 per-audit IgnoredThisRun. Resolved stays reserved for a passed verification (the SEO endpoint lets it through so the handler
/// can record the attempt and answer 409).</summary>
public sealed class UpdateIssueStatusRequestValidatorTests
{
    private static bool SeoValid(string status) => new UpdateSeoFindingStatusRequestValidator().Validate(new UpdateSeoFindingStatusRequest
    {
        WebsiteId = Guid.NewGuid(), FindingId = Guid.NewGuid(), Status = status
    }).IsValid;

    private static bool ContentValid(string status) => new UpdateContentIssueStatusRequestValidator().Validate(new UpdateContentIssueStatusRequest
    {
        WebsiteId = Guid.NewGuid(), AuditId = Guid.NewGuid(), IssueId = Guid.NewGuid(), Status = status
    }).IsValid;

    private static bool LinksImagesValid(string status) => new UpdateLinksImagesIssueStatusRequestValidator().Validate(new UpdateLinksImagesIssueStatusRequest
    {
        WebsiteId = Guid.NewGuid(), AuditId = Guid.NewGuid(), IssueId = Guid.NewGuid(), Status = status
    }).IsValid;

    private static bool StructuredDataValid(string status) => new UpdateStructuredDataIssueStatusRequestValidator().Validate(new UpdateStructuredDataIssueStatusRequest
    {
        WebsiteId = Guid.NewGuid(), AuditId = Guid.NewGuid(), IssueId = Guid.NewGuid(), Status = status
    }).IsValid;

    // GAP-24
    private static bool MetadataValid(string status) => new UpdateMetadataIssueStatusRequestValidator().Validate(new UpdateMetadataIssueStatusRequest
    {
        WebsiteId = Guid.NewGuid(), AuditId = Guid.NewGuid(), IssueId = Guid.NewGuid(), Status = status
    }).IsValid;

    private static bool TechnicalValid(string status) => new UpdateTechnicalFindingStatusRequestValidator().Validate(new UpdateTechnicalFindingStatusRequest
    {
        WebsiteId = Guid.NewGuid(), CrawlJobId = Guid.NewGuid(), FindingId = Guid.NewGuid(), Status = status
    }).IsValid;

    private static bool SitemapValid(string status) => new UpdateSitemapIssueStatusRequestValidator().Validate(new UpdateSitemapIssueStatusRequest
    {
        WebsiteId = Guid.NewGuid(), CrawlJobId = Guid.NewGuid(), IssueId = Guid.NewGuid(), Status = status
    }).IsValid;

    private static bool LifecycleValid(string status) => new UpdateIssueReviewStatusRequestValidator().Validate(new UpdateIssueReviewStatusRequest
    {
        WebsiteId = Guid.NewGuid(), FindingId = Guid.NewGuid(), ReviewStatus = status
    }).IsValid;

    [Theory]
    [InlineData("Open")]
    [InlineData("InReview")]
    [InlineData("accepted")]
    [InlineData("Ignored")]
    [InlineData("fixed")]
    public void Validate_UnifiedStatus_PassesOnEveryEndpoint(string status)
    {
        SeoValid(status).Should().BeTrue();
        ContentValid(status).Should().BeTrue();
        LinksImagesValid(status).Should().BeTrue();
        StructuredDataValid(status).Should().BeTrue();
        MetadataValid(status).Should().BeTrue();
        TechnicalValid(status).Should().BeTrue();
        SitemapValid(status).Should().BeTrue();
        LifecycleValid(status).Should().BeTrue();
    }

    [Fact]
    public void Validate_IgnoredThisRun_PassesOnlyOnTheGap10Endpoints()
    {
        LinksImagesValid("IgnoredThisRun").Should().BeTrue();
        StructuredDataValid("IgnoredThisRun").Should().BeTrue();
        MetadataValid("IgnoredThisRun").Should().BeTrue();
        TechnicalValid("IgnoredThisRun").Should().BeTrue();
        SitemapValid("IgnoredThisRun").Should().BeTrue();
        ContentValid("IgnoredThisRun").Should().BeTrue(); // GAP-34
        LifecycleValid("IgnoredThisRun").Should().BeFalse();
    }

    [Fact]
    public void Validate_Resolved_FailsExceptOnSeoWhichAnswers409()
    {
        ContentValid("Resolved").Should().BeFalse();
        LinksImagesValid("Resolved").Should().BeFalse();
        StructuredDataValid("Resolved").Should().BeFalse();
        MetadataValid("Resolved").Should().BeFalse();
        TechnicalValid("Resolved").Should().BeFalse();
        SitemapValid("Resolved").Should().BeFalse();
        LifecycleValid("Resolved").Should().BeFalse();
        SeoValid("Resolved").Should().BeTrue();
    }
}
