# Sales Analysis API

A .NET 10 Web API for loading historical sales CSV data into MariaDB and running revenue analytics via REST endpoints and Swagger UI.

## Prerequisites

- **.NET 10 SDK** (10.0.x or later)
- **Visual Studio 2022 / 2026** (or VS Code / JetBrains Rider)
- **MariaDB** (10.5 or newer)
- **HeidiSQL** or **DBeaver** (any MariaDB GUI client to run the SQL setup scripts)

## Project Structure

- **SalesAnalysis.API/Controllers** - `DataRefreshController` (on-demand refresh) and `RevenueController` (revenue analytics)
- **SalesAnalysis.API/Services** - `CsvImportService`, `DataRefreshService`, and `RevenueService`
- **SalesAnalysis.API/Model** - Request/response models and `SalesCsvRecord` mapping
- **SalesAnalysis.API/DB** - `DbConnection` factory using `MySqlConnector` with connection pooling and retry
- **SalesAnalysis.API/Database** - `AllTables.sql` (normalized schema) and `AllStoredProcedures.sql` (revenue & log procedures)
- **SalesAnalysis.API/BackgroundServices** - `ScheduledRefreshService` for daily scheduled CSV refresh
- **SalesAnalysis.API/Middleware** - `GlobalExceptionMiddleware` for consistent JSON error responses
- **SalesAnalysis.API/Exceptions** - Custom exception classes
- **SalesAnalysis.API/Helpers** - UTC JSON date/time converters
- **SalesAnalysis.API/Data** - Sample `sales.csv` file
- **SalesAnalysis.Tests** - xUnit unit tests for CSV validation and API controllers

## How to Run (Step by Step)

### 1. Set up the MariaDB Database
1. Open **HeidiSQL** (or **DBeaver** / your MariaDB client) and connect to your MariaDB server.
2. Open and run `SalesAnalysis.API/Database/AllTables.sql` to create the `sales_analysis` database and all normalized tables.
3. Open and run `SalesAnalysis.API/Database/AllStoredProcedures.sql` to create all stored procedures.

### 2. Configure Database & CSV Settings
Open `SalesAnalysis.API/appsettings.json` and update your MariaDB connection string and CSV settings:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=3307;Database=sales_analysis;User=root;Password=12345678;Pooling=true;MinimumPoolSize=2;MaximumPoolSize=20;ConnectionTimeout=30;"
  },
  "DataImport": {
    "CsvFilePath": "Data/sales.csv",
    "AppendMode": false,
    "ScheduledRefreshHourUtc": 2
  }
}
```

### 3. Prepare the CSV File
Copy your historical sales CSV file into `SalesAnalysis.API/Data/sales.csv` (or keep the sample file provided).

Expected column headers:
`Order ID, Product ID, Customer ID, Product Name, Category, Region, Date of Sale, Quantity Sold, Unit Price, Discount, Shipping Cost, Payment Method, Customer Name, Customer Email, Customer Address`

### 4. Start the API
1. Open `SalesAnalysis.slnx` in **Visual Studio**.
2. Set `SalesAnalysis.API` as the Startup Project.
3. Press **F5** (or click the **Run** button).
4. Open your browser to `/swagger` (for example, `https://localhost:<port>/swagger` or `http://localhost:<port>/swagger`).

### 5. Load CSV Data & Test Endpoints in Swagger UI
1. In Swagger UI, expand **DataRefresh** -> `POST /api/data-refresh/trigger`.
2. Click **Try it out**, leave `{}` as the request body (or specify a custom `csvFilePath` and `appendMode`), and click **Execute**.
3. Once loaded, test any endpoint under **Revenue** directly from Swagger UI (for example, `from = 2023-01-01`, `to = 2024-12-31`).

### 6. Run Unit Tests
In Visual Studio, open **Test** -> **Test Explorer** and click **Run All Tests**.

---

## API Reference

All endpoints accept and return JSON. Date parameters use `yyyy-MM-dd` format.

| Route | Method | Body / Query Parameters | Description | Sample Response |
|---|---|---|---|---|
| `/api/data-refresh/trigger` | `POST` | Body (optional): `{"csvFilePath":"Data/sales.csv","appendMode":false}` | Triggers an immediate CSV import into MariaDB | `{"id":1,"startedAt":"2026-11-26T05:21:26Z","finishedAt":"2026-11-26T05:21:27Z","status":"Success","rowsLoaded":10,"rowsFailed":0,"errorMessage":null,"sourceFile":"sales.csv"}` |
| `/api/revenue/total` | `GET` | Query: `from`, `to` | Total revenue for a date range | `{"totalRevenue":8284.62,"from":"2023-01-01T00:00:00Z","to":"2024-12-31T00:00:00Z"}` |
| `/api/revenue/by-product` | `GET` | Query: `from`, `to` | Revenue grouped by product (descending) | `{"items":[{"productId":"P456","productName":"iPhone 15 Pro","revenue":3767.10}],"from":"2023-01-01T00:00:00Z","to":"2024-12-31T00:00:00Z"}` |
| `/api/revenue/by-category` | `GET` | Query: `from`, `to` | Revenue grouped by category (descending) | `{"items":[{"category":"Electronics","revenue":6961.69},{"category":"Shoes","revenue":909.00}],"from":"2023-01-01T00:00:00Z","to":"2024-12-31T00:00:00Z"}` |
| `/api/revenue/by-region` | `GET` | Query: `from`, `to` | Revenue grouped by region (descending) | `{"items":[{"region":"Asia","revenue":3052.10}],"from":"2023-01-01T00:00:00Z","to":"2024-12-31T00:00:00Z"}` |
| `/api/revenue/trend` | `GET` | Query: `from`, `to`, `granularity` (`monthly`, `quarterly`, or `yearly`) | Revenue trend over time | `{"granularity":"quarterly","items":[{"year":2023,"month":null,"quarter":4,"revenue":324.00}],"from":"2023-01-01T00:00:00Z","to":"2024-12-31T00:00:00Z"}` |

---

## Design & Performance Notes

- **Direct MariaDB Access (`MySqlConnector` + Stored Procedures):** Avoids ORM change-tracking overhead during bulk CSV loads and keeps revenue aggregations fast inside compiled stored procedures.
- **Streaming + Batch Inserts:** `CsvImportService` reads the CSV row-by-row instead of loading the entire file into memory, caches dimension IDs (`Categories`, `Regions`, `PaymentMethods`, `Customers`, `Products`), and writes `Orders` in 1,000-row transactions.
- **Duplicate Handling:** When `appendMode` is `true`, `INSERT IGNORE INTO Orders` uses the unique index on `ExternalOrderId` to skip duplicates at the database level.
- **Background Refresh & Logging:** `ScheduledRefreshService` runs once daily at the configured UTC hour, and every refresh run is recorded in `DataRefreshLogs` as well as daily log files under `Logs/`.
