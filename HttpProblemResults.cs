using Esox.SharpAndRusty.Types;
using Microsoft.AspNetCore.Http;

namespace Esox.SharpAndRusty.AspNetCore.MinimalApi;

internal static class HttpProblemResults
{
    internal static string DescribeError<E>(E error) => error?.ToString() ?? "An error occurred.";

    internal static IResult FromError(Error? error) => error is null
        ? Results.Problem(detail: "An error occurred.", statusCode: StatusCodes.Status500InternalServerError)
        : error.ToResultProblemDetails();
}
