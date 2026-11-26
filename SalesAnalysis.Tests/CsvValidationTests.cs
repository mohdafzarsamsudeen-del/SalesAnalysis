using SalesAnalysis.API.Model;
using SalesAnalysis.API.Services;
using Xunit;

namespace SalesAnalysis.Tests;

public class CsvValidationTests
{
    private static SalesCsvRecord CreateValidRecord() => new()
    {
        OrderId = 1001,
        ProductId = " P123 ",
        CustomerId = " C456 ",
        ProductName = " UltraBoost Running Shoes ",
        Category = " Shoes ",
        Region = " North America ",
        DateOfSale = "2023-12-15",
        QuantitySold = 2,
        UnitPrice = 180.00m,
        Discount = 0.10m,
        ShippingCost = 10.00m,
        PaymentMethod = " Credit Card ",
        CustomerName = " John Smith ",
        CustomerEmail = " JohnSmith@Email.COM ",
        CustomerAddress = " 123 Main St, Anytown, CA 12345 "
    };

    [Fact]
    public void ValidateAndNormalize_ValidRecord_TrimsAndNormalizesFields()
    {
        var row = CsvImportService.ValidateAndNormalize(CreateValidRecord());

        Assert.Equal(1001, row.OrderId);
        Assert.Equal("P123", row.ProductExternalId);
        Assert.Equal("C456", row.CustomerExternalId);
        Assert.Equal("UltraBoost Running Shoes", row.ProductName);
        Assert.Equal("Shoes", row.CategoryName);
        Assert.Equal("North America", row.RegionName);
        Assert.Equal("Credit Card", row.PaymentMethodName);
        Assert.Equal("johnsmith@email.com", row.CustomerEmail);
        Assert.Equal(new DateTime(2023, 12, 15), row.DateOfSale);
        Assert.Equal(2, row.QuantitySold);
        Assert.Equal(180.00m, row.UnitPrice);
        Assert.Equal(0.10m, row.Discount);
        Assert.Equal(10.00m, row.ShippingCost);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ValidateAndNormalize_InvalidOrderId_Throws(long orderId)
    {
        var rec = CreateValidRecord();
        rec.OrderId = orderId;
        Assert.Throws<InvalidDataException>(() => CsvImportService.ValidateAndNormalize(rec));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidateAndNormalize_InvalidQuantity_Throws(int qty)
    {
        var rec = CreateValidRecord();
        rec.QuantitySold = qty;
        Assert.Throws<InvalidDataException>(() => CsvImportService.ValidateAndNormalize(rec));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void ValidateAndNormalize_DiscountOutOfRange_Throws(double discount)
    {
        var rec = CreateValidRecord();
        rec.Discount = (decimal)discount;
        Assert.Throws<InvalidDataException>(() => CsvImportService.ValidateAndNormalize(rec));
    }

    [Fact]
    public void ValidateAndNormalize_InvalidDateFormat_Throws()
    {
        var rec = CreateValidRecord();
        rec.DateOfSale = "15/12/2023";
        Assert.Throws<InvalidDataException>(() => CsvImportService.ValidateAndNormalize(rec));
    }

    [Fact]
    public void ValidateAndNormalize_MissingCategory_Throws()
    {
        var rec = CreateValidRecord();
        rec.Category = "   ";
        Assert.Throws<InvalidDataException>(() => CsvImportService.ValidateAndNormalize(rec));
    }
}
