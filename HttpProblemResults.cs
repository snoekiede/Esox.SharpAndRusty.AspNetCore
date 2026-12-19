using Esox.SharpAndRusty.Types;
using Microsoft.AspNetCore.Http;

namespace Esox.SharpAndRusty.AspNetCore.MinimalApi;

internal static class HttpProblemResults
{
    internal static string DescribeError<E>(E error) => error?.ToString() ?? ProblemDetailsExtensions.NullErrorDetail;

    internal static IResult FromError(Error? error) => error is null
        ? Results.Problem(detail: ProblemDetailsExtensions.NullErrorDetail, statusCode: StatusCodes.Status500InternalServerError)
        : error.ToResultProblemDetails();
}
