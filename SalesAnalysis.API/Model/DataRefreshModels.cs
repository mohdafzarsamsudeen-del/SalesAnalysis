namespace SalesAnalysis.API.Model
{
    public record TriggerRefreshRequest(string? CsvFilePath = null, bool? AppendMode = null);

    public record RefreshLogResponse(
        int Id,
        DateTime StartedAt,
        DateTime? FinishedAt,
        string Status,
        int? RowsLoaded,
        int? RowsFailed,
        string? ErrorMessage,
        string SourceFile);

    public record ErrorResponse(string Error, string? Details = null);
}

