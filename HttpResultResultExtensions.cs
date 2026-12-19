using Esox.SharpAndRusty.Types;
using Esox.SharpAndRusty.AspNetCore;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Esox.SharpAndRusty.AspNetCore.MinimalApi
{
    /// <summary>
    /// Provides extension methods for converting <see cref="Result{T, E}"/> values to ASP.NET Core HTTP results.
    /// </summary>
    public static class HttpResultResultExtensions
    {
        extension<T,E>(Result<T,E> result) {
            /// <summary>
            /// Converts the result to an HTTP result, using an OK response for success and a problem response for failure.
            /// </summary>
            /// <param name="errorStatusCode">The HTTP status code to use when the result is a failure.</param>
            /// <returns>An OK result containing the success value, or a problem result containing the error.</returns>
            public IResult ToResult(int errorStatusCode = StatusCodes.Status400BadRequest)
            {
                return result.Match<IResult>(
                    success: value => Results.Ok(value),
                    failure: error => Results.Problem(detail: HttpProblemResults.DescribeError(error), statusCode: errorStatusCode)
                );
            }

            /// <summary>
            /// Converts the result to an HTTP result, using the error's status code for a problem response.
            /// </summary>
            /// <returns>An OK result containing the success value, or a problem result containing the error.</returns>
            public IResult ToResult()
            {
                return result.Match<IResult>(
                    success: value => Results.Ok(value),
                    failure: error => Results.Problem(detail: HttpProblemResults.DescribeError(error), statusCode: StatusCodes.Status400BadRequest)
                );
            }

            /// <summary>
            /// Converts the result by invoking the callback corresponding to its state.
            /// </summary>
            /// <param name="onSuccess">The callback used to convert a success value.</param>
            /// <param name="onError">The callback used to convert an error value.</param>
            /// <returns>The HTTP result returned by the applicable callback.</returns>
            public IResult ToResult(Func<T,IResult> onSuccess,Func<E, IResult> onError)
            {
                return result.Match<IResult>(
                    success: value => onSuccess(value),
                    failure: error => onError(error)
                );
            }

            /// <summary>
            /// Converts the result to a created response, using a problem response for failure.
            /// </summary>
            /// <param name="location">The URI of the newly created resource.</param>
            /// <param name="errorStatusCode">The HTTP status code to use when the result is a failure.</param>
            /// <returns>A created result containing the success value, or a problem result containing the error.</returns>
            public IResult ToCreatedResult(string location, int errorStatusCode = StatusCodes.Status400BadRequest)
            {
                return result.Match<IResult>(
                    success: value => Results.Created(location, value),
                    failure: error => Results.Problem(detail: HttpProblemResults.DescribeError(error), statusCode: errorStatusCode)
                );
            }

            


        }

        extension<T>(Result<T, Error> result)
        {
            /// <summary>
            /// Converts the result to a created response without a location, using the error's status code for failure.
            /// </summary>
            /// <returns>A created result containing the success value, or a problem result containing the error.</returns>
            public IResult ToCreatedResult()
            {
                return result.Match<IResult>(
                    success: value => Results.Created((string?)null, value),
                    failure: error => HttpProblemResults.FromError(error)
                );
            }

            /// <summary>
            /// Converts the result to a created response whose location is selected from the success value.
            /// </summary>
            /// <param name="locationSelector">A function that returns the created resource's URI for a success value.</param>
            /// <returns>A created result containing the success value, or a problem result containing the error.</returns>
            public IResult ToCreatedResult(Func<T, string> locationSelector)
            {
                ArgumentNullException.ThrowIfNull(locationSelector);

                return result.Match<IResult>(
                    success: value => Results.Created(locationSelector(value), value),
                    failure: error => HttpProblemResults.FromError(error)
                );
            }
        }

        extension<E>(Result<Unit,E> result)
        {
            /// <summary>
            /// Converts the result to a no-content response, using a problem response for failure.
            /// </summary>
            /// <param name="errorStatusCode">The HTTP status code to use when the result is a failure.</param>
            /// <returns>A no-content result for success, or a problem result containing the error.</returns>
            public IResult ToNoContentResult(int errorStatusCode = StatusCodes.Status400BadRequest)
            {
                return result.Match<IResult>(
                    success: _ => Results.NoContent(),
                    failure: error => Results.Problem(detail: HttpProblemResults.DescribeError(error), statusCode: errorStatusCode)
                );
            }
        }

        extension(Result<Unit,Error> result)
        {
            /// <summary>
            /// Converts the result to a no-content response, using the error's status code for a problem response.
            /// </summary>
            /// <returns>A no-content result for success, or a problem result containing the error.</returns>
            public IResult ToNoContentResult()
            {
                return result.Match<IResult>(
                    success: _ => Results.NoContent(),
                    failure: error => HttpProblemResults.FromError(error)
                );
            }
        }

        extension<T>(Result<T,Error> result)
        {
            /// <summary>
            /// Converts the result to an accepted response, using the error's status code for a problem response.
            /// </summary>
            /// <param name="location">The URI that will process the accepted request, if any.</param>
            /// <returns>An accepted result containing the success value, or a problem result containing the error.</returns>
            public IResult ToAcceptedResult(string? location = null)
            {
                return result.Match<IResult>(
                    success: value => location is not null
                        ? Results.Accepted(location, value)
                        : Results.Accepted(string.Empty, value),
                    failure: error => HttpProblemResults.FromError(error)
                );
            }
        }



    }

}
