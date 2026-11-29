namespace SpocOrbit.Platform.Application.Models.Websites;

// ---- API inputs ----
public sealed record CreateWebsiteInput(string Name, string Url);
public sealed record UpdateWebsiteInput(string? Name, string? Url, string? Status, string? RenderMode = null);

// ---- API outputs ----
public sealed record WebsiteSummary(
    Guid Id,
    string Name,
    string Url,
    string Status,
    string VerificationStatus,
    string RenderMode,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

// ---- Dapper read row ----
public sealed class WebsiteRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int Status { get; set; }
    public int VerificationStatus { get; set; }
    public int RenderMode { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
