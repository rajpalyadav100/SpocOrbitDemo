using SpocOrbit.Platform.Domain.Constants;

namespace SpocOrbit.Platform.Application.Core;

/// <summary>Standard pagination input, clamped to safe bounds.</summary>
public record PageRequest
{
    private readonly int _page = 1;
    private readonly int _pageSize = PlatformDefaults.DefaultPageSize;

    public int Page
    {
        get => _page;
        init => _page = value < 1 ? 1 : value;
    }

    public int PageSize
    {
        get => _pageSize;
        init => _pageSize = value switch
        {
            < 1 => PlatformDefaults.DefaultPageSize,
            > PlatformDefaults.MaxPageSize => PlatformDefaults.MaxPageSize,
            _ => value
        };
    }

    public int Offset => (Page - 1) * PageSize;
}
