using MySqlConnector;
using SalesAnalysis.API.Exceptions;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SalesAnalysis.API.Middleware
{
    /// <summary>
    /// Global exception handler for the API pipeline.
    /// Formats unhandled exceptions into RFC 7807 ProblemDetails and maps MySqlException codes.
    /// </summary>
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;
        private readonly IHostEnvironment _env;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false
        };

        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger, IHostEnvironment env)
        {
            _next = next;
            _logger = logger;
            _env = env;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                _logger.LogInformation("Request cancelled by client: {Method} {Path}", context.Request.Method, context.Request.Path);
                context.Response.StatusCode = 499;
            }
            catch (Exception ex)
            {
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            if (context.Response.HasStarted)
            {
                _logger.LogWarning("Response already started for {Method} {Path}", context.Request.Method, context.Request.Path);
                return;
            }

            var (status, code, message, fieldErrors) = CategorizeException(exception);
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

            if ((int)status >= 500)
            {
                _logger.LogError(exception, "Unhandled server error [{StatusCode}] on {Method} {Path} (TraceId: {TraceId}): {Message}",
                    (int)status, context.Request.Method, context.Request.Path, traceId, exception.Message);
            }
            else
            {
                _logger.LogWarning("Client error [{StatusCode}:{Code}] on {Method} {Path} (TraceId: {TraceId}): {Message}",
                    (int)status, code, context.Request.Method, context.Request.Path, traceId, message);
            }

            var problem = new ProblemDetailsDto
            {
                Type = $"https://httpstatuses.com/{(int)status}",
                Title = code,
                Status = (int)status,
                Detail = message,
                Instance = context.Request.Path,
                TraceId = traceId,
                Errors = fieldErrors
            };

            if (_env.IsDevelopment() && (int)status >= 500)
            {
                problem.Detail = $"{message} | Dev Details: {exception.Message}";
            }

            context.Response.Clear();
            context.Response.StatusCode = (int)status;
            context.Response.ContentType = "application/problem+json";

            await JsonSerializer.SerializeAsync(context.Response.Body, problem, JsonOptions);
        }

        private static (HttpStatusCode Status, string Code, string Message, IDictionary<string, string[]>? FieldErrors) CategorizeException(Exception ex)
        {
            return ex switch
            {
                ValidationException valEx =>
                    (HttpStatusCode.BadRequest, valEx.Code, valEx.Message, valEx.Errors),

                AppException appEx =>
                    (appEx.StatusCode, appEx.Code, appEx.Message, appEx.Errors),

                MySqlException sqlEx =>
                    MapMySqlException(sqlEx),

                FileNotFoundException fnfEx =>
                    (HttpStatusCode.BadRequest, "file_not_found", fnfEx.Message, null),

                KeyNotFoundException =>
                    (HttpStatusCode.NotFound, "not_found", ex.Message.Length > 0 ? ex.Message : "The requested resource was not found.", null),

                ArgumentNullException argNullEx =>
                    (HttpStatusCode.BadRequest, "validation", $"Missing required field: {argNullEx.ParamName}.",
                        new Dictionary<string, string[]> { { argNullEx.ParamName ?? "field", new[] { "This field is required." } } }),

                ArgumentException argEx =>
                    (HttpStatusCode.BadRequest, "validation", argEx.Message, null),

                BadHttpRequestException badHttpEx =>
                    (HttpStatusCode.BadRequest, "bad_request", badHttpEx.Message, null),

                _ =>
                    (HttpStatusCode.InternalServerError, "server_error", "An unexpected error occurred on the server.", null)
            };
        }

        private static (HttpStatusCode Status, string Code, string Message, IDictionary<string, string[]>? FieldErrors) MapMySqlException(MySqlException sqlEx)
        {
            return sqlEx.Number switch
            {
                1062 => (HttpStatusCode.Conflict, "conflict", "A record with this unique identifier already exists.", null),
                1451 => (HttpStatusCode.Conflict, "conflict", "This record cannot be deleted because other records depend on it.", null),
                1452 => (HttpStatusCode.BadRequest, "bad_request", "The referenced related record does not exist.", null),
                1644 => (HttpStatusCode.BadRequest, "validation", sqlEx.Message, null),
                0 or 1042 or 1045 or 2002 or 2003 =>
                    (HttpStatusCode.ServiceUnavailable, "database_unavailable", "The MariaDB service is temporarily unavailable.", null),
                _ => (HttpStatusCode.InternalServerError, "database_error", "A database error occurred while processing your request.", null)
            };
        }
    }

    public class ProblemDetailsDto
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "";

        [JsonPropertyName("title")]
        public string Title { get; set; } = "";

        [JsonPropertyName("status")]
        public int Status { get; set; }

        [JsonPropertyName("detail")]
        public string Detail { get; set; } = "";

        [JsonPropertyName("instance")]
        public string? Instance { get; set; }

        [JsonPropertyName("traceId")]
        public string? TraceId { get; set; }

        [JsonPropertyName("errors")]
        public IDictionary<string, string[]>? Errors { get; set; }
    }
}

