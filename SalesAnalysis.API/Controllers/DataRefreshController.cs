using Microsoft.AspNetCore.Mvc;
using SalesAnalysis.API.Model;
using SalesAnalysis.API.Services;

namespace SalesAnalysis.API.Controllers
{
    /// <summary>Data refresh trigger and audit log endpoints.</summary>
    [ApiController]
    [Route("api/data-refresh")]
    [Produces("application/json")]
    public class DataRefreshController : ControllerBase
    {
        private readonly IDataRefreshService _refreshService;
        private readonly IConfiguration _config;

        public DataRefreshController(IDataRefreshService refreshService, IConfiguration config)
        {
            _refreshService = refreshService;
            _config = config;
        }

        /// <summary>
        /// Trigger an immediate CSV data refresh into MariaDB.
        /// If CsvFilePath is omitted, DataImport:CsvFilePath from appsettings.json is used.
        /// </summary>
        [HttpPost("trigger")]
        [ProducesResponseType(typeof(RefreshLogResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Trigger([FromBody] TriggerRefreshRequest? request = null)
        {
            var csvPath = !string.IsNullOrWhiteSpace(request?.CsvFilePath)
                ? request.CsvFilePath
                : _config["DataImport:CsvFilePath"] ?? string.Empty;

            if (string.IsNullOrWhiteSpace(csvPath))
                return BadRequest(new ErrorResponse("CsvFilePath must be provided in the request body or configured in appsettings."));

            var appendMode = request?.AppendMode ?? _config.GetValue<bool>("DataImport:AppendMode", false);
            var log = await _refreshService.RefreshAsync(csvPath, appendMode, HttpContext.RequestAborted);
            return Ok(log);
        }
    }
}
