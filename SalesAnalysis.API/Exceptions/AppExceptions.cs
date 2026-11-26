using System.Net;

namespace SalesAnalysis.API.Exceptions
{
    public class AppException : Exception
    {
        public HttpStatusCode StatusCode { get; }
        public string Code { get; }
        public IDictionary<string, string[]>? Errors { get; }

        public AppException(
            string message,
            HttpStatusCode statusCode = HttpStatusCode.BadRequest,
            string code = "bad_request",
            IDictionary<string, string[]>? errors = null)
            : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            Errors = errors;
        }
    }

    public class ValidationException : AppException
    {
        public ValidationException(string message, IDictionary<string, string[]> errors)
            : base(message, HttpStatusCode.BadRequest, "validation", errors) { }

        public ValidationException(string field, string error)
            : base("Validation failed.", HttpStatusCode.BadRequest, "validation", new Dictionary<string, string[]>
            {
                { field, new[] { error } }
            }) { }
    }
}
