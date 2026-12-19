using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Esox.SharpAndRusty.AspNetCore.MinimalApi;
using Esox.SharpAndRusty.Types;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Esox.SharpAndRusty.AspNetCore.Tests.Integration;

public class RequestPipelineTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task ExceptionResponse_HidesDetailsAndIncludesTraceIdentifier()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/failure");
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("integration-trace", json.RootElement.GetProperty("trace_id").GetString());
        Assert.Equal("/failure", json.RootElement.GetProperty("instance").GetString());
        Assert.DoesNotContain("private exception detail", body);
        Assert.DoesNotContain("stackTrace", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExceptionAfterResponseStarts_PropagatesOriginalException()
    {
        var observed = new TaskCompletionSource<(Exception Exception, bool Started)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var original = new InvalidOperationException("stream failure");
        using var server = CreateServer(observed, original);
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/stream", HttpCompletionOption.ResponseHeadersRead);
        var captured = await observed.Task.WaitAsync(Timeout);
        var readException = await Record.ExceptionAsync(() => response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(captured.Started);
        Assert.Same(original, captured.Exception);
        Assert.NotNull(readException);
    }

    [Fact]
    public async Task AbortedRequest_PropagatesCancellationWithoutErrorResponse()
    {
        var observed = new TaskCompletionSource<(Exception Exception, bool Started)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var server = CreateServer(observed, entered: entered);
        using var client = server.CreateClient();
        using var cancellation = new CancellationTokenSource();
        var request = client.GetAsync("/cancel", cancellation.Token);
        await entered.Task.WaitAsync(Timeout);

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        var captured = await observed.Task.WaitAsync(Timeout);
        Assert.IsAssignableFrom<OperationCanceledException>(captured.Exception);
        Assert.False(captured.Started);
    }

    [Theory]
    [InlineData("/binding/author", true, 0)]
    [InlineData("/binding/author?page=abc", true, 1)]
    public async Task OptionalAuthor_RemainsNoneDespiteUnrelatedErrors(string url, bool expectedNone, int errorCount)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        using var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);

        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        Assert.Equal(expectedNone, json.RootElement.GetProperty("isNone").GetBoolean());
        Assert.Equal(errorCount, json.RootElement.GetProperty("errorCount").GetInt32());
        var errors = json.RootElement.GetProperty("errors");
        if (errorCount == 1)
        {
            Assert.Single(errors.EnumerateObject());
            Assert.Equal(1, errors.GetProperty("page").GetArrayLength());
        }
        else
        {
            Assert.Empty(errors.EnumerateObject());
        }
    }

    [Fact]
    public async Task InvalidOptionalParameter_ProducesSingleValidationError()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/binding/number?value=abc");
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);

        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        Assert.Equal(1, json.RootElement.GetProperty("errorCount").GetInt32());
        var errors = json.RootElement.GetProperty("errors");
        Assert.Single(errors.EnumerateObject());
        Assert.Equal(1, errors.GetProperty("value").GetArrayLength());
    }

    [Theory]
    [InlineData("/created", "/resources/42")]
    [InlineData("/created-without-location", null)]
    public async Task CreatedResult_Returns201LocationAndValue(string path, string? location)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        using var response = await client.PostAsync(path, null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(location, response.Headers.Location?.OriginalString);
        Assert.Equal(42, await response.Content.ReadFromJsonAsync<int>());
    }

    [Fact]
    public async Task NullableError_ReturnsProblemWithoutThrowing()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/nullable-error");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("An error occurred.", json.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task MvcNullError_ReturnsGenericProblemResponse()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/binding/null-error");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(500, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("An error occurred.", json.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task NullOuterOption_WritesJsonNull()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/null-option");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("value").ValueKind);
    }

    private static TestServer CreateServer(
        TaskCompletionSource<(Exception Exception, bool Started)>? observed = null,
        Exception? streamException = null,
        TaskCompletionSource? entered = null)
    {
        var builder = new WebHostBuilder()
            .UseEnvironment(Environments.Production)
            .ConfigureServices(services =>
            {
                services.AddSharpAndRusty();
                services.AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
                    .AddApplicationPart(typeof(BindingController).Assembly);
            })
            .Configure(app =>
            {
                app.Use(async (context, next) =>
                {
                    context.TraceIdentifier = "integration-trace";
                    try
                    {
                        await next();
                    }
                    catch (Exception exception)
                    {
                        observed?.TrySetResult((exception, context.Response.HasStarted));
                        throw;
                    }
                });
                app.UseResultMiddleware();
                app.UseRouting();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapControllers();
                    endpoints.MapGet("/failure", (HttpContext _) => throw new InvalidOperationException("private exception detail"));
                    endpoints.MapGet("/stream", async context =>
                    {
                        await context.Response.WriteAsync("partial");
                        await context.Response.Body.FlushAsync();
                        throw streamException ?? new InvalidOperationException("stream failure");
                    });
                    endpoints.MapGet("/cancel", async context =>
                    {
                        entered?.TrySetResult();
                        await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, context.RequestAborted);
                    });
                    endpoints.MapPost("/created", () => HttpResultResultExtensions.ToCreatedResult(Result<int, Error>.Ok(42), value => $"/resources/{value}"));
                    endpoints.MapPost("/created-without-location", () => HttpResultResultExtensions.ToCreatedResult(Result<int, Error>.Ok(42)));
                    endpoints.MapGet("/nullable-error", () => Result<int, string?>.Err(null).ToResult(StatusCodes.Status422UnprocessableEntity));
                    endpoints.MapGet("/null-option", () => Results.Json(new NullOptionResponse()));
                });
            });
        return new TestServer(builder);
    }

    public sealed class NullOptionResponse
    {
        public Option<string>? Value { get; set; }
    }
}

[Route("binding")]
public class BindingController : ControllerBase
{
    [HttpGet("author")]
    public IActionResult Author([FromQuery] int page, [FromQuery] Option<string> author) =>
        Ok(new { IsNone = author is Option<string>.None, ErrorCount = ModelState.ErrorCount, Errors = GetErrors() });

    [HttpGet("number")]
    public IActionResult Number([FromQuery] Option<int> value) =>
        Ok(new { ErrorCount = ModelState.ErrorCount, Errors = GetErrors() });

    [HttpGet("null-error")]
    public IActionResult NullError() => Result<int, Error>.Err(null!).ToActionResult();

    private Dictionary<string, string[]> GetErrors() => ModelState
        .Where(entry => entry.Value?.Errors.Count > 0)
        .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());
}
