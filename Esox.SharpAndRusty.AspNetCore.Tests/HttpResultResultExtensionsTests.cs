using Esox.SharpAndRusty.AspNetCore.MinimalApi;
using Esox.SharpAndRusty.Types;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace Esox.SharpAndRusty.AspNetCore.MinimalApi.Tests;

public class HttpResultResultExtensionsTests
{
    [Theory]
    [InlineData(null, "An error occurred.")]
    [InlineData("failure", "failure")]
    public void Result_WithNullableError_UsesExpectedProblemDetail(string? error, string expectedDetail)
    {
        var result = Result<int, string?>.Err(error);
        var unit = Result<Unit, string?>.Err(error);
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
    public void Result_WithNullErrorObject_UsesGenericProblemForMappedOverloads()
    {
        var result = Result<int, Error>.Err(null!);
        var unit = Result<Unit, Error>.Err(null!);
        IResult[] responses =
        [
            result.ToCreatedResult(),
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResultWithError_ToCreatedResult_ReturnsCreatedResponse(bool useSelector)
    {
        var result = Result<int, Error>.Ok(42);
        var httpResult = useSelector
            ? result.ToCreatedResult(value => $"/resources/{value}")
            : result.ToCreatedResult();
        var created = Assert.IsType<Created<int>>(httpResult);
        Assert.Equal(42, created.Value);
        Assert.Equal(useSelector ? "/resources/42" : null, created.Location);

        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();

        await httpResult.ExecuteAsync(context);

        Assert.Equal(StatusCodes.Status201Created, context.Response.StatusCode);
        Assert.Equal(useSelector, context.Response.Headers.ContainsKey("Location"));
        if (useSelector)
        {
            Assert.Equal("/resources/42", context.Response.Headers.Location.ToString());
        }
        context.Response.Body.Position = 0;
        Assert.Equal(42, await JsonSerializer.DeserializeAsync<int>(context.Response.Body));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResultWithError_ToCreatedResult_MapsErrorWithoutInvokingSelector(bool useSelector)
    {
        var error = Error.New("Not found", ErrorKind.NotFound);
        var result = Result<int, Error>.Err(error);
        var selectorCalled = false;
        var httpResult = useSelector
            ? result.ToCreatedResult(value => { selectorCalled = true; return $"/resources/{value}"; })
            : result.ToCreatedResult();

        var problem = Assert.IsType<ProblemHttpResult>(httpResult);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
        Assert.Equal(error.ToProblemDetailsObject().Detail, problem.ProblemDetails.Detail);
        Assert.False(selectorCalled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResultWithError_ToCreatedResult_WithNullSelector_Throws(bool success)
    {
        var result = success
            ? Result<int, Error>.Ok(42)
            : Result<int, Error>.Err(Error.New("Not found", ErrorKind.NotFound));
        Func<int, string> selector = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => result.ToCreatedResult(selector));

        Assert.Equal("locationSelector", exception.ParamName);
    }

    [Fact]
    public void Result_ToCreatedResult_WithFixedLocationAndCustomErrorStatus_PreservesBehavior()
    {
        var success = Result<int, string>.Ok(42).ToCreatedResult("/resources/42");
        var failure = Result<int, string>.Err("invalid").ToCreatedResult("/resources/42", StatusCodes.Status422UnprocessableEntity);

        var created = Assert.IsType<Created<int>>(success);
        Assert.Equal("/resources/42", created.Location);
        Assert.Equal(42, created.Value);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, Assert.IsType<ProblemHttpResult>(failure).StatusCode);
    }

    [Fact]
    public void Result_ToNoContentResult_OnlyAcceptsUnitSuccessValues()
    {
        var methods = typeof(HttpResultResultExtensions).GetMethods()
            .Where(method => method.Name == "ToNoContentResult")
            .ToArray();

        Assert.Equal(2, methods.Length);
        Assert.All(methods, method =>
        {
            var receiver = method.GetParameters()[0].ParameterType;
            Assert.Equal(typeof(Result<,>), receiver.GetGenericTypeDefinition());
            Assert.Equal(typeof(Unit), receiver.GetGenericArguments()[0]);
        });
    }

    [Fact]
    public void ResultOfUnit_ToNoContentResult_UsesProvidedStatusCodeForError()
    {
        var success = Result<Unit, string>.Ok(Unit.Value).ToNoContentResult();
        var failure = Result<Unit, string>.Err("invalid").ToNoContentResult(StatusCodes.Status422UnprocessableEntity);

        Assert.IsType<NoContent>(success);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, Assert.IsType<ProblemHttpResult>(failure).StatusCode);
    }

    [Fact]
    public void ResultOfUnitWithError_ToNoContentResult_MapsErrorToProblemResponse()
    {
        var success = Result<Unit, Error>.Ok(Unit.Value).ToNoContentResult();
        var failure = Result<Unit, Error>.Err(Error.New("Not found", ErrorKind.NotFound)).ToNoContentResult();

        Assert.IsType<NoContent>(success);
        Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ProblemHttpResult>(failure).StatusCode);
    }
}
