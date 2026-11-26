using System.Reflection;
using System.Text.Json;
using Microsoft.OpenApi;
using SalesAnalysis.API.BackgroundServices;
using SalesAnalysis.API.DB;
using SalesAnalysis.API.Helpers;
using SalesAnalysis.API.Middleware;
using SalesAnalysis.API.Services;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// 1. Serilog Setup (Console + Daily Rolling File in Logs/)
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("System", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.File("Logs/app-log-.txt", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30)
    .CreateLogger();

builder.Host.UseSerilog();

var config = builder.Configuration;

// 2. Controllers & JSON Options
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableUtcDateTimeJsonConverter());
    });

// 3. MariaDB Singleton Connection Pool (MySqlConnector)
var connectionString = config.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
builder.Services.AddSingleton(new DbConnection(connectionString));

// 4. Application Services
builder.Services.AddScoped<ICsvImportService, CsvImportService>();
builder.Services.AddScoped<IDataRefreshService, DataRefreshService>();
builder.Services.AddScoped<IRevenueService, RevenueService>();

// 5. Daily Background Refresh Scheduler
builder.Services.AddHostedService<ScheduledRefreshService>();

// 6. Swagger / OpenAPI (Swashbuckle)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sales Analysis API",
        Version = "v1",
        Description = "RESTful API for historical sales ingestion and revenue analytics powered by .NET 10, MySqlConnector, and MariaDB."
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
        c.IncludeXmlComments(xmlPath);
});

var app = builder.Build();

// 7. Middleware Pipeline
app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Sales Analysis API v1");
    c.RoutePrefix = "swagger";
});

app.UseSerilogRequestLogging();

app.UseRouting();
app.MapControllers();

try
{
    Log.Information("SalesAnalysis API starting...");
    await app.RunAsync();
}
finally
{
    await Log.CloseAndFlushAsync();
}
