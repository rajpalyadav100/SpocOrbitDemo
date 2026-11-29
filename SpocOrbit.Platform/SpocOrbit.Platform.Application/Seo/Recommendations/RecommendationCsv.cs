using System.Text;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Seo.Recommendations;

/// <summary>BE-ON-011: writes the recommendation export as UTF-8 CSV. Every text cell goes through <see cref="RecommendationContract.CsvCell"/> (quoting + formula neutralization).</summary>
public static class RecommendationCsv
{
    public static async Task WriteAsync(IReadOnlyList<RecommendationListItemDto> rows, Stream stream, CancellationToken ct)
    {
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
        await writer.WriteLineAsync("Page URL,Recommendation,Type,Priority,Status,Source,Updated").ConfigureAwait(false);
        foreach (var r in rows)
        {
            ct.ThrowIfCancellationRequested();
            await writer.WriteLineAsync(string.Join(',', RecommendationContract.CsvCell(r.PageUrl), RecommendationContract.CsvCell(r.Title), RecommendationContract.CsvCell(r.Type),
                RecommendationContract.CsvCell(r.Priority), RecommendationContract.CsvCell(r.Status), RecommendationContract.CsvCell(r.Source),
                RecommendationContract.CsvCell(r.UpdatedAt.UtcDateTime.ToString("u")))).ConfigureAwait(false);
        }
        await writer.FlushAsync(ct).ConfigureAwait(false);
    }
}
