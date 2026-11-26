using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using MySqlConnector;
using SalesAnalysis.API.DB;
using SalesAnalysis.API.Model;

namespace SalesAnalysis.API.Services
{
    public interface ICsvImportService
    {
        Task<(int loaded, int failed, List<string> errors)> ImportAsync(
            string filePath,
            bool appendMode,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Streams a CSV file row-by-row using CsvHelper, resolves normalized lookup tables
    /// (Categories, Regions, PaymentMethods, Customers, Products), and inserts Orders
    /// in transactional batches into MariaDB using MySqlConnector.
    /// </summary>
    public class CsvImportService : ICsvImportService
    {
        private readonly DbConnection _dbFactory;
        private readonly ILogger<CsvImportService> _logger;
        private const int BatchSize = 1000;

        public CsvImportService(
            DbConnection dbFactory,
            ILogger<CsvImportService> logger)
        {
            _dbFactory = dbFactory;
            _logger = logger;
        }

        public static ValidatedOrderRow ValidateAndNormalize(SalesCsvRecord record)
        {
            if (record.OrderId <= 0)
                throw new InvalidDataException("Invalid or missing Order ID.");
            if (string.IsNullOrWhiteSpace(record.ProductId))
                throw new InvalidDataException("Missing Product ID.");
            if (string.IsNullOrWhiteSpace(record.ProductName))
                throw new InvalidDataException("Missing Product Name.");
            if (string.IsNullOrWhiteSpace(record.CustomerId))
                throw new InvalidDataException("Missing Customer ID.");
            if (string.IsNullOrWhiteSpace(record.Category))
                throw new InvalidDataException("Missing Category.");
            if (string.IsNullOrWhiteSpace(record.Region))
                throw new InvalidDataException("Missing Region.");
            if (string.IsNullOrWhiteSpace(record.PaymentMethod))
                throw new InvalidDataException("Missing Payment Method.");
            if (record.QuantitySold <= 0)
                throw new InvalidDataException($"QuantitySold must be > 0, got {record.QuantitySold}.");
            if (record.UnitPrice < 0)
                throw new InvalidDataException($"UnitPrice must be >= 0, got {record.UnitPrice}.");
            if (record.Discount < 0 || record.Discount > 1)
                throw new InvalidDataException($"Discount must be between 0 and 1, got {record.Discount}.");
            if (record.ShippingCost < 0)
                throw new InvalidDataException($"ShippingCost must be >= 0, got {record.ShippingCost}.");
            if (!DateTime.TryParseExact(
                    record.DateOfSale,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var saleDate))
            {
                throw new InvalidDataException($"Cannot parse DateOfSale '{record.DateOfSale}'. Expected yyyy-MM-dd.");
            }

            return new ValidatedOrderRow(
                OrderId: record.OrderId,
                ProductExternalId: record.ProductId.Trim(),
                ProductName: record.ProductName.Trim(),
                CategoryName: record.Category.Trim(),
                CustomerExternalId: record.CustomerId.Trim(),
                CustomerName: record.CustomerName.Trim(),
                CustomerEmail: record.CustomerEmail.Trim().ToLowerInvariant(),
                CustomerAddress: record.CustomerAddress.Trim(),
                RegionName: record.Region.Trim(),
                PaymentMethodName: record.PaymentMethod.Trim(),
                DateOfSale: saleDate.Date,
                QuantitySold: record.QuantitySold,
                UnitPrice: record.UnitPrice,
                Discount: record.Discount,
                ShippingCost: record.ShippingCost);
        }

        public async Task<(int loaded, int failed, List<string> errors)> ImportAsync(
            string filePath,
            bool appendMode,
            CancellationToken cancellationToken = default)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"CSV file not found: {filePath}");

            await using var conn = await _dbFactory.CreateConnectionWithRetryAsync(cancellationToken);

            if (!appendMode)
            {
                _logger.LogInformation("Full-replace mode: clearing existing Orders table.");
                await using var deleteCmd = new MySqlCommand("DELETE FROM Orders", conn);
                await deleteCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            var categories = await LoadLookupAsync(conn, "SELECT Id, Name FROM Categories", cancellationToken);
            var regions = await LoadLookupAsync(conn, "SELECT Id, Name FROM Regions", cancellationToken);
            var paymentMethods = await LoadLookupAsync(conn, "SELECT Id, Name FROM PaymentMethods", cancellationToken);
            var customers = await LoadLookupAsync(conn, "SELECT Id, ExternalId FROM Customers", cancellationToken);
            var products = await LoadLookupAsync(conn, "SELECT Id, ExternalId FROM Products", cancellationToken);

            int loaded = 0;
            int failed = 0;
            var errors = new List<string>();
            var batch = new List<OrderInsertRow>(BatchSize);

            var csvConfig = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                MissingFieldFound = null,
                BadDataFound = null,
                TrimOptions = TrimOptions.Trim
            };

            using var reader = new StreamReader(filePath);
            using var csv = new CsvReader(reader, csvConfig);

            await foreach (var record in csv.GetRecordsAsync<SalesCsvRecord>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rowNum = csv.Context.Parser?.Row ?? 0;

                try
                {
                    var row = ValidateAndNormalize(record);

                    int categoryId = await GetOrInsertSimpleLookupAsync(conn, categories, "Categories", "Name", row.CategoryName, cancellationToken);
                    int regionId = await GetOrInsertSimpleLookupAsync(conn, regions, "Regions", "Name", row.RegionName, cancellationToken);
                    int paymentMethodId = await GetOrInsertSimpleLookupAsync(conn, paymentMethods, "PaymentMethods", "Name", row.PaymentMethodName, cancellationToken);
                    int customerId = await GetOrInsertCustomerAsync(conn, customers, row, cancellationToken);
                    int productId = await GetOrInsertProductAsync(conn, products, row, categoryId, cancellationToken);

                    batch.Add(new OrderInsertRow(
                        row.OrderId,
                        productId,
                        customerId,
                        regionId,
                        paymentMethodId,
                        row.DateOfSale,
                        row.QuantitySold,
                        row.UnitPrice,
                        row.Discount,
                        row.ShippingCost));

                    if (batch.Count >= BatchSize)
                    {
                        loaded += await FlushBatchAsync(conn, batch, appendMode, cancellationToken);
                        batch.Clear();
                        _logger.LogDebug("Flushed batch. Total loaded so far: {Loaded}", loaded);
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    var msg = $"Row {rowNum}: {ex.Message}";
                    errors.Add(msg);
                    _logger.LogWarning("CSV import error — {Error}", msg);

                    if (failed > 1000)
                    {
                        errors.Add("Too many errors; aborting import.");
                        break;
                    }
                }
            }

            if (batch.Count > 0)
            {
                loaded += await FlushBatchAsync(conn, batch, appendMode, cancellationToken);
            }

            return (loaded, failed, errors);
        }

        private static async Task<Dictionary<string, int>> LoadLookupAsync(
            MySqlConnection conn,
            string sql,
            CancellationToken ct)
        {
            var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            await using var cmd = new MySqlCommand(sql, conn);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                dict[r.GetString(1)] = r.GetInt32(0);
            }
            return dict;
        }

        private static async Task<int> GetOrInsertSimpleLookupAsync(
            MySqlConnection conn,
            Dictionary<string, int> cache,
            string tableName,
            string columnName,
            string value,
            CancellationToken ct)
        {
            if (cache.TryGetValue(value, out var id)) return id;

            await using var cmd = new MySqlCommand(
                $"INSERT IGNORE INTO {tableName} ({columnName}) VALUES (@val); SELECT Id FROM {tableName} WHERE {columnName} = @val;",
                conn);
            cmd.Parameters.AddWithValue("@val", value);
            id = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
            cache[value] = id;
            return id;
        }

        private static async Task<int> GetOrInsertCustomerAsync(
            MySqlConnection conn,
            Dictionary<string, int> cache,
            ValidatedOrderRow row,
            CancellationToken ct)
        {
            if (cache.TryGetValue(row.CustomerExternalId, out var id)) return id;

            await using var cmd = new MySqlCommand(
                @"INSERT IGNORE INTO Customers (ExternalId, Name, Email, Address)
                  VALUES (@extId, @name, @email, @addr);
                  SELECT Id FROM Customers WHERE ExternalId = @extId;",
                conn);
            cmd.Parameters.AddWithValue("@extId", row.CustomerExternalId);
            cmd.Parameters.AddWithValue("@name", row.CustomerName);
            cmd.Parameters.AddWithValue("@email", row.CustomerEmail);
            cmd.Parameters.AddWithValue("@addr", row.CustomerAddress);
            id = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
            cache[row.CustomerExternalId] = id;
            return id;
        }

        private static async Task<int> GetOrInsertProductAsync(
            MySqlConnection conn,
            Dictionary<string, int> cache,
            ValidatedOrderRow row,
            int categoryId,
            CancellationToken ct)
        {
            if (cache.TryGetValue(row.ProductExternalId, out var id)) return id;

            await using var cmd = new MySqlCommand(
                @"INSERT IGNORE INTO Products (ExternalId, Name, CategoryId)
                  VALUES (@extId, @name, @catId);
                  SELECT Id FROM Products WHERE ExternalId = @extId;",
                conn);
            cmd.Parameters.AddWithValue("@extId", row.ProductExternalId);
            cmd.Parameters.AddWithValue("@name", row.ProductName);
            cmd.Parameters.AddWithValue("@catId", categoryId);
            id = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
            cache[row.ProductExternalId] = id;
            return id;
        }

        private static async Task<int> FlushBatchAsync(
            MySqlConnection conn,
            List<OrderInsertRow> batch,
            bool appendMode,
            CancellationToken ct)
        {
            if (batch.Count == 0) return 0;

            var sb = new StringBuilder();
            sb.Append(appendMode ? "INSERT IGNORE INTO Orders " : "INSERT INTO Orders ");
            sb.Append("(ExternalOrderId, ProductId, CustomerId, RegionId, PaymentMethodId, DateOfSale, QuantitySold, UnitPrice, Discount, ShippingCost) VALUES ");

            await using var tx = await conn.BeginTransactionAsync(ct);
            await using var cmd = new MySqlCommand { Connection = conn, Transaction = tx };

            for (int i = 0; i < batch.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append($"(@o{i},@p{i},@c{i},@r{i},@pm{i},@d{i},@q{i},@u{i},@dc{i},@sc{i})");

                var row = batch[i];
                cmd.Parameters.AddWithValue($"@o{i}", row.ExternalOrderId);
                cmd.Parameters.AddWithValue($"@p{i}", row.ProductId);
                cmd.Parameters.AddWithValue($"@c{i}", row.CustomerId);
                cmd.Parameters.AddWithValue($"@r{i}", row.RegionId);
                cmd.Parameters.AddWithValue($"@pm{i}", row.PaymentMethodId);
                cmd.Parameters.AddWithValue($"@d{i}", row.DateOfSale.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue($"@q{i}", row.QuantitySold);
                cmd.Parameters.AddWithValue($"@u{i}", row.UnitPrice);
                cmd.Parameters.AddWithValue($"@dc{i}", row.Discount);
                cmd.Parameters.AddWithValue($"@sc{i}", row.ShippingCost);
            }

            cmd.CommandText = sb.ToString();
            int affected = await cmd.ExecuteNonQueryAsync(ct);
            await tx.CommitAsync(ct);
            return affected;
        }

        private sealed record OrderInsertRow(
            long ExternalOrderId,
            int ProductId,
            int CustomerId,
            int RegionId,
            int PaymentMethodId,
            DateTime DateOfSale,
            int QuantitySold,
            decimal UnitPrice,
            decimal Discount,
            decimal ShippingCost);
    }
}
