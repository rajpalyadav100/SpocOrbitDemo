using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Problems;
using SpocOrbit.Platform.Application.Queries.GetProblemDashboard;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-PROB-001: the request caps (page size, offset, search length, filter values) and the wording of the
/// server-generated change explanation. Both are pure, so no database is involved.</summary>
public class ProblemDashboardRulesTests
{
    private static readonly GetProblemDashboardRequestValidator Validator = new();

    [Fact]
    public void Validator_DefaultRequest_IsValid()
    {
        Validator.Validate(new GetProblemDashboardRequest()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validator_PageSizeAboveTheCap_IsRejected()
    {
        var result = Validator.Validate(new GetProblemDashboardRequest { PageSize = 101 });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GetProblemDashboardRequest.PageSize));
    }

    [Fact]
    public void Validator_OffsetBeyondTenThousand_IsRejectedWithTheDocumentedCode()
    {
        var result = Validator.Validate(new GetProblemDashboardRequest { Page = 500, PageSize = 25 });

        result.Errors.Should().Contain(e => e.ErrorMessage.StartsWith("PROBLEMS.OFFSET_TOO_LARGE"));
    }

    [Fact]
    public void Validator_LastPageWithinTheOffsetCap_IsAccepted()
    {
        // (401 - 1) * 25 = 10,000 → still allowed.
        Validator.Validate(new GetProblemDashboardRequest { Page = 401, PageSize = 25 }).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("a", false)]
    [InlineData("ab", true)]
    public void Validator_SearchLength_NeedsAtLeastTwoCharacters(string search, bool valid)
    {
        Validator.Validate(new GetProblemDashboardRequest { Search = search }).IsValid.Should().Be(valid);
    }

    [Fact]
    public void Validator_UnknownChangeStatusAndSortKey_AreRejected()
    {
        var result = Validator.Validate(new GetProblemDashboardRequest { Changes = "New,Imaginary", Sort = "-nonsense" });

        result.Errors.Select(e => e.PropertyName).Should().Contain(new[]
        {
            nameof(GetProblemDashboardRequest.Changes), nameof(GetProblemDashboardRequest.Sort)
        });
    }

    [Fact]
    public void ToFilters_ParsesCommaSeparatedFilters_AndLeavesOthersEmpty()
    {
        var websiteId = Guid.NewGuid();
        var request = new GetProblemDashboardRequest
        {
            WebsiteIds = $"{websiteId}", Severities = "Error,Warning", Changes = "New,Regressed", Search = "  checkout "
        };

        var filters = request.ToFilters("-severity");

        filters.WebsiteIds.Should().Equal(websiteId);
        filters.Severities.Should().HaveCount(2);
        filters.Changes.Should().Equal("New", "Regressed");
        filters.WorkflowStatuses.Should().BeEmpty();
        filters.Search.Should().Be("checkout");
        filters.Sort.Should().Be("-severity");
    }

    [Fact]
    public void ChangeExplanation_Regressed_MentionsWhenItWasLastAbsent()
    {
        var seen = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var history = new List<ProblemHistoryRow>
        {
            new() { CompletedAt = seen, Detected = "Detected" },
            new() { CompletedAt = seen.AddDays(-7), Detected = "NotDetected" }
        };

        var text = ChangeExplanations.Build("Regressed", seen.AddDays(-90), seen, 1, history);

        text.Should().Be("Came back in the scan on 1 Nov 2026. It was last absent on 25 Oct 2026.");
    }

    [Fact]
    public void ChangeExplanation_NotRechecked_SaysTheResultIsFromAnEarlierScan()
    {
        var seen = new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero);

        var text = ChangeExplanations.Build("NotRechecked", seen.AddDays(-30), seen, 2, new List<ProblemHistoryRow>());

        text.Should().Contain("wasn't checked").And.Contain("25 Oct 2026");
    }
}
