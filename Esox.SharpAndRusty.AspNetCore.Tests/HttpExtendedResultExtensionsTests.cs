using Esox.SharpAndRusty.Types;
using Esox.SharpAndRusty.AspNetCore.MinimalApi;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Esox.SharpAndRusty.AspNetCore.MinimalApi.Tests;

public class HttpExtendedResultExtensionsTests
{
    [Theory]
    [InlineData(null, "An error occurred.")]
    [InlineData("failure", "failure")]
    public void ExtendedResult_WithNullableError_UsesExpectedProblemDetail(string? error, string expectedDetail)
    {
        var result = ExtendedResult<int, string?>.Err(error);
        var unit = ExtendedResult<Unit, string?>.Err(error);
        var responses = new (IResult Result, int Status)[]
        {
            (result.ToResult(), StatusCodes.Status400BadRequest),
            (result.ToResult(StatusCodes.Status422UnprocessableEntity), StatusCodes.Status422UnprocessableEntity),
            (result.ToCreatedResult("/resource", StatusCodes.Status409Conflict), StatusCodes.Status409Conflict),
            (unit.ToNoContentResult(StatusCodes.Status503ServiceUnavailable), StatusCodes.Status503ServiceUnavailable)
        };

        foreach (var (response, status) in responses)
        {
            var problem = Assert.IsType<ProblemHttpResult>(response);
            Assert.Equal(status, problem.StatusCode);
            Assert.Equal(expectedDetail, problem.ProblemDetails.Detail);
        }
    }

    [Fact]
    public void ExtendedResult_WithNullErrorObject_UsesGenericProblem()
    {
        var result = ExtendedResult<int, Error>.Err(null!);
        var unit = ExtendedResult<Unit, Error>.Err(null!);
        var badRequest = Assert.IsType<ProblemHttpResult>(result.ToResult());
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
        Assert.Equal("An error occurred.", badRequest.ProblemDetails.Detail);

        IResult[] responses =
        [
            result.ToCreatedResult(value => $"/resource/{value}"),
            result.ToAcceptedResult(),
            unit.ToNoContentResult()
        ];
        foreach (var response in responses)
        {
            var problem = Assert.IsType<ProblemHttpResult>(response);
            Assert.Equal(StatusCodes.Status500InternalServerError, problem.StatusCode);
            Assert.Equal("An error occurred.", problem.ProblemDetails.Detail);
        }
    }

    [Fact]
    public void ExtendedResult_ToResult_ReturnsOkForSuccess()
    {
        var result = ExtendedResult<string, string>.Ok("success");

        var httpResult = result.ToResult();

        var okResult = Assert.IsType<Ok<string>>(httpResult);
        Assert.Equal("success", okResult.Value);
    }

    [Fact]
    public void ExtendedResult_ToResult_UsesProvidedStatusCodeForError()
    {
        var result = ExtendedResult<string, string>.Err("failure");

        var httpResult = result.ToResult(StatusCodes.Status422UnprocessableEntity);

        var problemResult = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, problemResult.StatusCode);
    }

    [Fact]
    public void ExtendedResult_ToResult_InvokesSuccessHandler()
    {
        var result = ExtendedResult<string, string>.Ok("success");
        var handledValue = string.Empty;

        var httpResult = result.ToResult(
            value =>
            {
                handledValue = value;
                return Results.Accepted("/handled");
            },
            _ => Results.BadRequest());

        Assert.Equal("success", handledValue);
        Assert.IsType<Accepted>(httpResult);
    }

    [Fact]
    public void ExtendedResult_ToResult_InvokesErrorHandler()
    {
        var result = ExtendedResult<string, string>.Err("failure");
        var handledError = string.Empty;

        var httpResult = result.ToResult(
            _ => Results.Ok(),
            error =>
            {
                handledError = error;
                return Results.BadRequest();
            });

        Assert.Equal("failure", handledError);
        Assert.IsType<BadRequest>(httpResult);
    }

    [Fact]
    public void ExtendedResult_ToCreatedResult_ReturnsCreatedForSuccess()
    {
        var result = ExtendedResult<string, string>.Ok("created");

        var httpResult = result.ToCreatedResult("/resources/1");

        var createdResult = Assert.IsType<Created<string>>(httpResult);
        Assert.Equal("/resources/1", createdResult.Location);
        Assert.Equal("created", createdResult.Value);
    }

    [Fact]
    public void ExtendedResult_ToCreatedResult_UsesProvidedStatusCodeForError()
    {
        var result = ExtendedResult<string, string>.Err("failure");

        var httpResult = result.ToCreatedResult("/resources/1", StatusCodes.Status500InternalServerError);

        var problemResult = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status500InternalServerError, problemResult.StatusCode);
    }

    [Fact]
    public void ExtendedResultWithError_ToResult_UsesBadRequestForError()
    {
        var error = Error.New("Not found", ErrorKind.NotFound);
        var result = ExtendedResult<string, Error>.Err(error);

        var httpResult = result.ToResult();

        var problemResult = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status400BadRequest, problemResult.StatusCode);
    }

    [Fact]
    public void ExtendedResultWithError_ToCreatedResult_UsesLocationSelectorForSuccess()
    {
        var result = ExtendedResult<int, Error>.Ok(42);

        var httpResult = result.ToCreatedResult(value => $"/resources/{value}");

        var createdResult = Assert.IsType<Created<int>>(httpResult);
        Assert.Equal("/resources/42", createdResult.Location);
        Assert.Equal(42, createdResult.Value);
    }

    [Fact]
    public void ExtendedResultWithError_ToCreatedResult_MapsErrorToProblemResponse()
    {
        var error = Error.New("Not found", ErrorKind.NotFound);
        var result = ExtendedResult<int, Error>.Err(error);

        var httpResult = result.ToCreatedResult(value => $"/resources/{value}");

        var problemResult = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status404NotFound, problemResult.StatusCode);
    }

    [Theory]
    [InlineData("/jobs/1")]
    [InlineData(null)]
    public void ExtendedResultWithError_ToAcceptedResult_ReturnsAcceptedForSuccess(string? location)
    {
        var result = ExtendedResult<string, Error>.Ok("accepted");

        var httpResult = result.ToAcceptedResult(location);

        var acceptedResult = Assert.IsType<Accepted<string>>(httpResult);
        Assert.Equal(location ?? string.Empty, acceptedResult.Location);
        Assert.Equal("accepted", acceptedResult.Value);
    }

    [Fact]
    public void ExtendedResultWithError_ToAcceptedResult_MapsErrorToProblemResponse()
    {
        var error = Error.New("Invalid request", ErrorKind.InvalidInput);
        var result = ExtendedResult<string, Error>.Err(error);

        var httpResult = result.ToAcceptedResult("/jobs/1");

        var problemResult = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status400BadRequest, problemResult.StatusCode);
    }

    [Fact]
    public void ExtendedResultOfUnit_ToNoContentResult_ReturnsNoContentForSuccess()
    {
        var result = ExtendedResult<Unit, string>.Ok(Unit.Value);

        var httpResult = result.ToNoContentResult();

        Assert.IsType<NoContent>(httpResult);
    }

    [Fact]
    public void ExtendedResultOfUnit_ToNoContentResult_UsesProvidedStatusCodeForError()
    {
        var result = ExtendedResult<Unit, string>.Err("failure");

        var httpResult = result.ToNoContentResult(StatusCodes.Status503ServiceUnavailable);

        var problemResult = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, problemResult.StatusCode);
    }

    [Fact]
    public void ExtendedResultOfUnitWithError_ToNoContentResult_MapsErrorToProblemResponse()
    {
        var error = Error.New("Not found", ErrorKind.NotFound);
        var result = ExtendedResult<Unit, Error>.Err(error);

        var httpResult = result.ToNoContentResult();

        var problemResult = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status404NotFound, problemResult.StatusCode);
    }
}
