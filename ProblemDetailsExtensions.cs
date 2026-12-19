using Esox.SharpAndRusty.Types;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Esox.SharpAndRusty.AspNetCore;

/// <summary>
/// Provides extension methods for converting Error types to RFC 7807 ProblemDetails responses.
/// </summary>
public static class ProblemDetailsExtensions
{
    internal const string NullErrorDetail = "An error occurred.";

    extension(Error error)
    {
        /// <summary>
        /// Converts an Error to an IActionResult with RFC 7807 ProblemDetails format.
        /// The HTTP status code is automatically determined from the ErrorKind; a null error produces a generic 500 response.
        /// </summary>
        /// <param name="error">The error to convert.</param>
        /// <returns>An ObjectResult containing a ProblemDetails instance.</returns>
        public IActionResult ToProblemDetails()
        {
            if (error is null)
            {
                var fallback = TypedResults.Problem(detail: NullErrorDetail, statusCode: StatusCodes.Status500InternalServerError);
                return new ObjectResult(fallback.ProblemDetails) { StatusCode = StatusCodes.Status500InternalServerError };
            }

            var statusCode = error.Kind.ToStatusCode();
            var problemDetails = error.ToProblemDetailsObject();
            problemDetails.Status = statusCode;

            return new ObjectResult(problemDetails)
            {
                StatusCode = statusCode
            };
        }

        public IResult ToResultProblemDetails()
        {
            var statusCode = error.Kind.ToStatusCode();
            var problemDetails = error.ToProblemDetailsObject();
            problemDetails.Status = statusCode;
            return Results.Problem(
                detail: problemDetails.Detail,
                statusCode: statusCode,
                title: problemDetails.Title,
                type: problemDetails.Type
            );
        }

        /// <summary>
        /// Converts an Error to a ProblemDetails object.
        /// </summary>
        /// <param name="error">The error to convert.</param>
        /// <returns>A ProblemDetails instance.</returns>
        public ProblemDetails ToProblemDetailsObject()
        {
            var problemDetails = new ProblemDetails
            {
                Title = error.Kind.ToTitle(),
                Detail = GetErrorMessages(error),
                Status = error.Kind.ToStatusCode(),
                Type = error.Kind.ToRfc7807Type()
            };

            return problemDetails;
        }

    }

    extension(ErrorKind kind)
    {
        /// <summary>
        /// Maps an ErrorKind to an appropriate HTTP status code.
        /// </summary>
        /// <param name="kind">The error kind.</param>
        /// <returns>The corresponding HTTP status code.</returns>
        public int ToStatusCode()
        {
            return kind switch
            {
                ErrorKind.NotFound => StatusCodes.Status404NotFound,
                ErrorKind.PermissionDenied => StatusCodes.Status403Forbidden,
                ErrorKind.ConnectionRefused => StatusCodes.Status503ServiceUnavailable,
                ErrorKind.ConnectionReset => StatusCodes.Status503ServiceUnavailable,
                ErrorKind.Timeout => StatusCodes.Status408RequestTimeout,
                ErrorKind.Interrupted => ExtendedStatusCodes.Status499ClientClosedRequest, // Client Closed Request (non-standard but widely used)
                ErrorKind.InvalidInput => StatusCodes.Status400BadRequest,
                ErrorKind.NotSupported => StatusCodes.Status501NotImplemented,
                ErrorKind.InvalidOperation => StatusCodes.Status400BadRequest,
                ErrorKind.Io => StatusCodes.Status500InternalServerError,
                ErrorKind.ParseError => StatusCodes.Status400BadRequest,
                ErrorKind.ResourceExhausted => StatusCodes.Status429TooManyRequests,
                ErrorKind.AlreadyExists => StatusCodes.Status409Conflict,
                ErrorKind.InvalidState => StatusCodes.Status400BadRequest,
                _ => StatusCodes.Status500InternalServerError
            };
        }

        /// <summary>
        /// Maps an ErrorKind to a human-readable title for ProblemDetails.
        /// </summary>
        /// <param name="kind">The error kind.</param>
        /// <returns>A descriptive title.</returns>
        public string ToTitle()
        {
            return kind switch
            {
                ErrorKind.NotFound => "Not Found",
                ErrorKind.PermissionDenied => "Forbidden",
                ErrorKind.ConnectionRefused => "Service Unavailable",
                ErrorKind.ConnectionReset => "Service Unavailable",
                ErrorKind.Timeout => "Request Timeout",
                ErrorKind.Interrupted => "Request Cancelled",
                ErrorKind.InvalidInput => "Bad Request",
                ErrorKind.NotSupported => "Not Implemented",
                ErrorKind.InvalidOperation => "Bad Request",
                ErrorKind.Io => "Internal Server Error",
                ErrorKind.ParseError => "Bad Request",
                ErrorKind.ResourceExhausted => "Too Many Requests",
                ErrorKind.AlreadyExists => "Conflict",
                ErrorKind.InvalidState => "Invalid State",
                _ => "Internal Server Error"
            };
        }

        /// <summary>
        /// Returns the generic RFC problem type URI for an ErrorKind.
        /// </summary>
        /// <param name="kind">The error kind.</param>
        /// <returns>The URI about:blank.</returns>
        public string ToRfc7807Type()
        {
            return "about:blank";
        }
    }

    private static string GetErrorMessages(Error error)
    {
        var messages = new List<string>();
        for (Error? current = error; current != null; current = current.Source)
        {
            messages.Add($"{current.Kind}: {current.Message}");
        }

        return string.Join(Environment.NewLine, messages);
    }
}

/// <summary>
/// Extension status codes not in the standard ASP.NET Core StatusCodes class.
/// </summary>
public static class ExtendedStatusCodes
{
    /// <summary>
    /// HTTP status code 499 - Client Closed Request (Nginx extension).
    /// Used when the client closes the connection before the server finishes processing.
    /// </summary>
    public const int Status499ClientClosedRequest = 499;
}