using SpocOrbit.Platform.Application.Core;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public class PageRequestTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    public void Page_ClampsBelowOne_ToOne(int input, int expected)
    {
        new PageRequest { Page = input }.Page.Should().Be(expected);
    }

    [Theory]
    [InlineData(0, 25)]      // below minimum → default
    [InlineData(-10, 25)]
    [InlineData(25, 25)]
    [InlineData(200, 200)]   // at the max
    [InlineData(500, 200)]   // above the max → clamped down, never trusts the client for large pages
    public void PageSize_ClampsToSafeRange(int input, int expected)
    {
        new PageRequest { PageSize = input }.PageSize.Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 25, 0)]
    [InlineData(2, 25, 25)]
    [InlineData(3, 50, 100)]
    public void Offset_ComputedFromPageAndPageSize(int page, int pageSize, int expectedOffset)
    {
        new PageRequest { Page = page, PageSize = pageSize }.Offset.Should().Be(expectedOffset);
    }

    [Fact]
    public void PagedResult_TotalPagesAndNavigation_ComputeCorrectly()
    {
        var result = new PagedResult<int>(Items: new[] { 1, 2, 3 }, Page: 2, PageSize: 25, TotalCount: 60);

        result.TotalPages.Should().Be(3);
        result.HasNext.Should().BeTrue();
        result.HasPrevious.Should().BeTrue();
    }

    [Fact]
    public void PagedResult_LastPage_HasNoNext()
    {
        var result = new PagedResult<int>(Items: Array.Empty<int>(), Page: 3, PageSize: 25, TotalCount: 60);

        result.HasNext.Should().BeFalse();
        result.HasPrevious.Should().BeTrue();
    }
}
