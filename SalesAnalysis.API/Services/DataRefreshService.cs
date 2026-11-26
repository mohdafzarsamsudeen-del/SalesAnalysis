using System.Data;
using MySqlConnector;
using SalesAnalysis.API.DB;
using SalesAnalysis.API.Model;

namespace SalesAnalysis.API.Services
{
    public interface IDataRefreshService
    {
        Task<RefreshLogResponse> RefreshAsync(string csvFilePath, bool appendMode, CancellationToken cancellationToken = default);
    }

    public class DataRefreshService : IDataRefreshService
    {
        private readonly ICsvImportService _csvImport;
        private readonly DbConnection _dbFactory;
        private readonly ILogger<DataRefreshService> _logger;

        public DataRefreshService(
            ICsvImportService csvImport,
            DbConnection dbFactory,
            ILogger<DataRefreshService> logger)
        {
            _csvImport = csvImport;
            _dbFactory = dbFactory;
            _logger = logger;
        }

        public async Task<RefreshLogResponse> RefreshAsync(
            string csvFilePath,
            bool appendMode,
            CancellationToken cancellationToken = default)
        {
            var sourceFile = Path.GetFileName(csvFilePath);
            var startedLog = await StartLogAsync(sourceFile, cancellationToken);

            _logger.LogInformation(
                "Data refresh started. LogId={LogId}, File={File}, Mode={Mode}",
                startedLog.Id, csvFilePath, appendMode ? "Append" : "FullReplace");

            string status;
            int? rowsLoaded = null;
            int? rowsFailed = null;
            string? errorMessage = null;

            try
            {
                var (loaded, failed, errors) = await _csvImport.ImportAsync(csvFilePath, appendMode, cancellationToken);
                rowsLoaded = loaded;
                rowsFailed = failed;
                status = failed > 0 ? "PartialSuccess" : "Success";
                if (errors.Count > 0)
                    errorMessage = string.Join("; ", errors.Take(20));

                _logger.LogInformation(
                    "Data refresh completed. LogId={LogId} Loaded={Loaded} Failed={Failed}",
                    startedLog.Id, loaded, failed);
            }
            catch (Exception ex)
            {
                status = "Failed";
                errorMessage = ex.Message;
                _logger.LogError(ex, "Data refresh failed. LogId={LogId}", startedLog.Id);
            }

            return await FinishLogAsync(startedLog.Id, status, rowsLoaded, rowsFailed, errorMessage);
        }

        private async Task<RefreshLogResponse> StartLogAsync(string sourceFile, CancellationToken ct)
        {
            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync(ct);
            await using var cmd = new MySqlCommand("sp_DataRefresh_Start", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("p_SourceFile", sourceFile);

            await using var r = await cmd.ExecuteReaderAsync(ct);
            await r.ReadAsync(ct);
            return MapLog(r);
        }

        private async Task<RefreshLogResponse> FinishLogAsync(
            int id,
            string status,
            int? rowsLoaded,
            int? rowsFailed,
            string? errorMessage)
        {
            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync(CancellationToken.None);
            await using var cmd = new MySqlCommand("sp_DataRefresh_Finish", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("p_Id", id);
            cmd.Parameters.AddWithValue("p_Status", status);
            cmd.Parameters.AddWithValue("p_RowsLoaded", (object?)rowsLoaded ?? DBNull.Value);
            cmd.Parameters.AddWithValue("p_RowsFailed", (object?)rowsFailed ?? DBNull.Value);
            cmd.Parameters.AddWithValue("p_ErrorMessage", (object?)errorMessage ?? DBNull.Value);

            await using var r = await cmd.ExecuteReaderAsync(CancellationToken.None);
            await r.ReadAsync(CancellationToken.None);
            return MapLog(r);
        }

        private static RefreshLogResponse MapLog(MySqlDataReader r) => new(
            Id: r.GetInt32("Id"),
            StartedAt: DateTime.SpecifyKind(r.GetDateTime("StartedAt"), DateTimeKind.Utc),
            FinishedAt: r.IsDBNull("FinishedAt") ? null : DateTime.SpecifyKind(r.GetDateTime("FinishedAt"), DateTimeKind.Utc),
            Status: r.GetString("Status"),
            RowsLoaded: r.IsDBNull("RowsLoaded") ? null : r.GetInt32("RowsLoaded"),
            RowsFailed: r.IsDBNull("RowsFailed") ? null : r.GetInt32("RowsFailed"),
            ErrorMessage: r.IsDBNull("ErrorMessage") ? null : r.GetString("ErrorMessage"),
            SourceFile: r.GetString("SourceFile"));
    }
}
