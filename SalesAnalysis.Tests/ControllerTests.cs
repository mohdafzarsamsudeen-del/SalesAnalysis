using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using SalesAnalysis.API.Controllers;
using SalesAnalysis.API.Model;
using SalesAnalysis.API.Services;
using Xunit;

namespace SalesAnalysis.Tests;

public class ControllerTests
{
    private readonly DateTime _from = new(2024, 1, 1);
    private readonly DateTime _to = new(2024, 12, 31);

    [Fact]
    public async Task RevenueController_GetTotal_InvalidRange_ReturnsBadRequest()
    {
        var controller = new RevenueController(new StubRevenueService());
        var result = await controller.GetTotal(_to, _from);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task RevenueController_GetTotal_ValidRange_ReturnsOk()
    {
        var controller = new RevenueController(new StubRevenueService());
        var result = await controller.GetTotal(_from, _to);
        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<TotalRevenueResponse>(ok.Value);
        Assert.Equal(1234.56m, payload.TotalRevenue);
    }

    [Fact]
    public async Task RevenueController_GetByProduct_ValidRange_ReturnsOk()
    {
        var controller = new RevenueController(new StubRevenueService());
        var result = await controller.GetByProduct(_from, _to);
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task RevenueController_GetByCategory_ValidRange_ReturnsOk()
    {
        var controller = new RevenueController(new StubRevenueService());
        var result = await controller.GetByCategory(_from, _to);
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task RevenueController_GetByRegion_ValidRange_ReturnsOk()
    {
        var controller = new RevenueController(new StubRevenueService());
        var result = await controller.GetByRegion(_from, _to);
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task RevenueController_GetTrend_InvalidGranularity_ReturnsBadRequest()
    {
        var controller = new RevenueController(new StubRevenueService());
        var result = await controller.GetTrend(_from, _to, "weekly");
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task DataRefreshController_Trigger_UsesConfigFallbackWhenBodyEmpty()
    {
        var stubRefresh = new StubDataRefreshService();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DataImport:CsvFilePath"] = "Data/sales.csv",
                ["DataImport:AppendMode"] = "true"
            })
            .Build();

        var controller = new DataRefreshController(stubRefresh, config)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.Trigger(new TriggerRefreshRequest());
        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("Data/sales.csv", stubRefresh.LastCsvPath);
        Assert.True(stubRefresh.LastAppendMode);
    }

    private sealed class StubRevenueService : IRevenueService
    {
        public Task<TotalRevenueResponse> GetTotalRevenueAsync(DateTime from, DateTime to) =>
            Task.FromResult(new TotalRevenueResponse(1234.56m, from, to));
        public Task<RevenueByProductResponse> GetRevenueByProductAsync(DateTime from, DateTime to) =>
            Task.FromResult(new RevenueByProductResponse(Array.Empty<RevenueByProductItem>(), from, to));
        public Task<RevenueByCategoryResponse> GetRevenueByCategoryAsync(DateTime from, DateTime to) =>
            Task.FromResult(new RevenueByCategoryResponse(Array.Empty<RevenueByCategoryItem>(), from, to));
        public Task<RevenueByRegionResponse> GetRevenueByRegionAsync(DateTime from, DateTime to) =>
            Task.FromResult(new RevenueByRegionResponse(Array.Empty<RevenueByRegionItem>(), from, to));
        public Task<RevenueTrendResponse> GetRevenueTrendAsync(DateTime from, DateTime to, string granularity) =>
            Task.FromResult(new RevenueTrendResponse(granularity, Array.Empty<RevenueTrendItem>(), from, to));
    }

    private sealed class StubDataRefreshService : IDataRefreshService
    {
        public string? LastCsvPath { get; private set; }
        public bool LastAppendMode { get; private set; }

        public Task<RefreshLogResponse> RefreshAsync(string csvFilePath, bool appendMode, CancellationToken cancellationToken = default)
        {
            LastCsvPath = csvFilePath;
            LastAppendMode = appendMode;
            return Task.FromResult(new RefreshLogResponse(1, DateTime.UtcNow, DateTime.UtcNow, "Success", 10, 0, null, "sales.csv"));
        }
    }
}
