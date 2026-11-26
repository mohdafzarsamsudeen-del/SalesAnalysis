using System.Data;
using MySqlConnector;
using SalesAnalysis.API.DB;
using SalesAnalysis.API.Model;

namespace SalesAnalysis.API.Services
{
    public interface IRevenueService
    {
        Task<TotalRevenueResponse> GetTotalRevenueAsync(DateTime from, DateTime to);
        Task<RevenueByProductResponse> GetRevenueByProductAsync(DateTime from, DateTime to);
        Task<RevenueByCategoryResponse> GetRevenueByCategoryAsync(DateTime from, DateTime to);
        Task<RevenueByRegionResponse> GetRevenueByRegionAsync(DateTime from, DateTime to);
        Task<RevenueTrendResponse> GetRevenueTrendAsync(DateTime from, DateTime to, string granularity);
    }

    public class RevenueService : IRevenueService
    {
        private readonly DbConnection _dbFactory;
        public RevenueService(DbConnection dbFactory) => _dbFactory = dbFactory;

        public async Task<TotalRevenueResponse> GetTotalRevenueAsync(DateTime from, DateTime to)
        {
            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync();
            await using var cmd = new MySqlCommand("sp_Revenue_Total", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("p_From", from.Date);
            cmd.Parameters.AddWithValue("p_To", to.Date);

            var result = await cmd.ExecuteScalarAsync();
            var total = result is null or DBNull ? 0m : Convert.ToDecimal(result);
            return new TotalRevenueResponse(total, from, to);
        }

        public async Task<RevenueByProductResponse> GetRevenueByProductAsync(DateTime from, DateTime to)
        {
            var items = new List<RevenueByProductItem>();
            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync();
            await using var cmd = new MySqlCommand("sp_Revenue_ByProduct", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("p_From", from.Date);
            cmd.Parameters.AddWithValue("p_To", to.Date);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                items.Add(new RevenueByProductItem(
                    r.GetString("ProductId"),
                    r.GetString("ProductName"),
                    r.GetDecimal("Revenue")));
            }
            return new RevenueByProductResponse(items, from, to);
        }

        public async Task<RevenueByCategoryResponse> GetRevenueByCategoryAsync(DateTime from, DateTime to)
        {
            var items = new List<RevenueByCategoryItem>();
            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync();
            await using var cmd = new MySqlCommand("sp_Revenue_ByCategory", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("p_From", from.Date);
            cmd.Parameters.AddWithValue("p_To", to.Date);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                items.Add(new RevenueByCategoryItem(
                    r.GetString("Category"),
                    r.GetDecimal("Revenue")));
            }
            return new RevenueByCategoryResponse(items, from, to);
        }

        public async Task<RevenueByRegionResponse> GetRevenueByRegionAsync(DateTime from, DateTime to)
        {
            var items = new List<RevenueByRegionItem>();
            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync();
            await using var cmd = new MySqlCommand("sp_Revenue_ByRegion", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("p_From", from.Date);
            cmd.Parameters.AddWithValue("p_To", to.Date);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                items.Add(new RevenueByRegionItem(
                    r.GetString("Region"),
                    r.GetDecimal("Revenue")));
            }
            return new RevenueByRegionResponse(items, from, to);
        }

        public async Task<RevenueTrendResponse> GetRevenueTrendAsync(DateTime from, DateTime to, string granularity)
        {
            granularity = granularity.ToLowerInvariant();
            if (granularity is not ("monthly" or "quarterly" or "yearly"))
                throw new ArgumentException($"Invalid granularity '{granularity}'. Use monthly, quarterly, or yearly.");

            var items = new List<RevenueTrendItem>();
            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync();
            await using var cmd = new MySqlCommand("sp_Revenue_Trend", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("p_From", from.Date);
            cmd.Parameters.AddWithValue("p_To", to.Date);
            cmd.Parameters.AddWithValue("p_Granularity", granularity);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                items.Add(new RevenueTrendItem(
                    r.GetInt32("Year"),
                    r.IsDBNull("Month") ? null : r.GetInt32("Month"),
                    r.IsDBNull("Quarter") ? null : r.GetInt32("Quarter"),
                    r.GetDecimal("Revenue")));
            }
            return new RevenueTrendResponse(granularity, items, from, to);
        }
    }
}
