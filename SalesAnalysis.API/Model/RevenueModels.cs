namespace SalesAnalysis.API.Model
{
    public record TotalRevenueResponse(decimal TotalRevenue, DateTime From, DateTime To);

    public record RevenueByProductItem(string ProductId, string ProductName, decimal Revenue);
    public record RevenueByProductResponse(IEnumerable<RevenueByProductItem> Items, DateTime From, DateTime To);

    public record RevenueByCategoryItem(string Category, decimal Revenue);
    public record RevenueByCategoryResponse(IEnumerable<RevenueByCategoryItem> Items, DateTime From, DateTime To);

    public record RevenueByRegionItem(string Region, decimal Revenue);
    public record RevenueByRegionResponse(IEnumerable<RevenueByRegionItem> Items, DateTime From, DateTime To);

    public record RevenueTrendItem(int Year, int? Month, int? Quarter, decimal Revenue);
    public record RevenueTrendResponse(string Granularity, IEnumerable<RevenueTrendItem> Items, DateTime From, DateTime To);
}

