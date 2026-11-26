using Microsoft.AspNetCore.Mvc;
using SalesAnalysis.API.Model;
using SalesAnalysis.API.Services;

namespace SalesAnalysis.API.Controllers
{
    /// <summary>Revenue analysis endpoints.</summary>
    [ApiController]
    [Route("api/revenue")]
    [Produces("application/json")]
    public class RevenueController : ControllerBase
    {
        private readonly IRevenueService _service;
        public RevenueController(IRevenueService service) => _service = service;

        /// <summary>Get total revenue for a date range.</summary>
        [HttpGet("total")]
        [ProducesResponseType(typeof(TotalRevenueResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetTotal([FromQuery] DateTime from, [FromQuery] DateTime to)
        {
            if (!ValidateRange(from, to, out var err)) return BadRequest(err);
            return Ok(await _service.GetTotalRevenueAsync(from, to));
        }

        /// <summary>Get total revenue broken down by product.</summary>
        [HttpGet("by-product")]
        [ProducesResponseType(typeof(RevenueByProductResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetByProduct([FromQuery] DateTime from, [FromQuery] DateTime to)
        {
            if (!ValidateRange(from, to, out var err)) return BadRequest(err);
            return Ok(await _service.GetRevenueByProductAsync(from, to));
        }

        /// <summary>Get total revenue broken down by category.</summary>
        [HttpGet("by-category")]
        [ProducesResponseType(typeof(RevenueByCategoryResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetByCategory([FromQuery] DateTime from, [FromQuery] DateTime to)
        {
            if (!ValidateRange(from, to, out var err)) return BadRequest(err);
            return Ok(await _service.GetRevenueByCategoryAsync(from, to));
        }

        /// <summary>Get total revenue broken down by region.</summary>
        [HttpGet("by-region")]
        [ProducesResponseType(typeof(RevenueByRegionResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetByRegion([FromQuery] DateTime from, [FromQuery] DateTime to)
        {
            if (!ValidateRange(from, to, out var err)) return BadRequest(err);
            return Ok(await _service.GetRevenueByRegionAsync(from, to));
        }

        /// <summary>Get revenue trend over time (monthly, quarterly, or yearly).</summary>
        [HttpGet("trend")]
        [ProducesResponseType(typeof(RevenueTrendResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetTrend(
            [FromQuery] DateTime from,
            [FromQuery] DateTime to,
            [FromQuery] string granularity = "monthly")
        {
            if (!ValidateRange(from, to, out var err)) return BadRequest(err);

            var valid = new[] { "monthly", "quarterly", "yearly" };
            if (!valid.Contains(granularity.ToLowerInvariant()))
                return BadRequest(new ErrorResponse("Invalid granularity. Use monthly, quarterly, or yearly."));

            return Ok(await _service.GetRevenueTrendAsync(from, to, granularity));
        }

        private static bool ValidateRange(DateTime from, DateTime to, out ErrorResponse? error)
        {
            if (from > to)
            {
                error = new ErrorResponse("'from' must be before or equal to 'to'.");
                return false;
            }
            error = null;
            return true;
        }
    }
}
