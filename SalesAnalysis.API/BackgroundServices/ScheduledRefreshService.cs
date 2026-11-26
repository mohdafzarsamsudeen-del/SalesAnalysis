using SalesAnalysis.API.Services;

namespace SalesAnalysis.API.BackgroundServices
{
    /// <summary>
    /// Runs a daily scheduled data refresh at the configured time (UTC).
    /// Uses IServiceScopeFactory to resolve scoped services safely from a singleton HostedService.
    /// </summary>
    public class ScheduledRefreshService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ScheduledRefreshService> _logger;

        public ScheduledRefreshService(
            IServiceScopeFactory scopeFactory,
            IConfiguration configuration,
            ILogger<ScheduledRefreshService> logger)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("ScheduledRefreshService started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                var delay = CalculateDelayToNextRun();
                _logger.LogInformation("Next scheduled refresh in {Hours:F1} hours.", delay.TotalHours);

                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (TaskCanceledException)
                {
                    break;
                }

                var csvPath = _configuration["DataImport:CsvFilePath"];
                if (string.IsNullOrWhiteSpace(csvPath))
                {
                    _logger.LogWarning("DataImport:CsvFilePath not configured. Skipping scheduled refresh.");
                    continue;
                }

                var appendMode = _configuration.GetValue<bool>("DataImport:AppendMode", false);

                try
                {
                    _logger.LogInformation("Starting scheduled data refresh. File={File}", csvPath);
                    using var scope = _scopeFactory.CreateScope();
                    var refreshService = scope.ServiceProvider.GetRequiredService<IDataRefreshService>();
                    await refreshService.RefreshAsync(csvPath, appendMode, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Scheduled data refresh encountered an unhandled error.");
                }
            }

            _logger.LogInformation("ScheduledRefreshService stopped.");
        }

        private TimeSpan CalculateDelayToNextRun()
        {
            var refreshHour = _configuration.GetValue<int>("DataImport:ScheduledRefreshHourUtc", 2);
            var now = DateTime.UtcNow;
            var nextRun = new DateTime(now.Year, now.Month, now.Day, refreshHour, 0, 0, DateTimeKind.Utc);
            if (nextRun <= now) nextRun = nextRun.AddDays(1);
            return nextRun - now;
        }
    }
}
