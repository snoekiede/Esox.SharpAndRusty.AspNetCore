using Esox.SharpAndRusty.AspNetCore.Middleware;
using Esox.SharpAndRusty.Types;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text;
using System.Text.Json;

namespace Esox.SharpAndRusty.AspNetCore.Tests.Middleware;

public class ResultMiddlewareTests
{
    #region Constructor Tests

    [Fact]
    public void Constructor_WithNullNext_ThrowsArgumentNullException()
    {
        // Arrange
        var logger = NullLogger<ResultMiddleware>.Instance;

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => new ResultMiddleware(null!, logger));
    }

    [Fact]
    public void Constructor_WithNullLogger_ThrowsArgumentNullException()
    {
        // Arrange
        RequestDelegate next = _ => Task.CompletedTask;

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => new ResultMiddleware(next, null!));
    }

    [Fact]
    public void Constructor_WithNullOptions_DoesNotThrow()
    {
        // Arrange
        Task Next(HttpContext _) => Task.CompletedTask;
        var logger = NullLogger<ResultMiddleware>.Instance;

        // Act
        var middleware = new ResultMiddleware(Next, logger);

        // Assert
        Assert.NotNull(middleware);
    }

    [Fact]
    public void Constructor_WithValidParameters_CreatesInstance()
    {
        // Arrange
        Task Next(HttpContext _) => Task.CompletedTask;
        var logger = NullLogger<ResultMiddleware>.Instance;
        var options = new ResultMiddlewareOptions();

        // Act
        var middleware = new ResultMiddleware(Next, logger, options);

        // Assert
        Assert.NotNull(middleware);
    }

    #endregion

    #region InvokeAsync Tests

    [Fact]
    public async Task InvokeAsync_WhenNoException_CallsNext()
    {
        // Arrange
        var nextCalled = false;

        Task Next(HttpContext _)
        {
            nextCalled = true;
            return Task.CompletedTask;
        }

        var logger = NullLogger<ResultMiddleware>.Instance;
        var middleware = new ResultMiddleware(Next, logger);
        var context = new DefaultHttpContext();

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_WhenExceptionThrown_HandlesException()
    {
        // Arrange
        Task Next(HttpContext _) => throw new InvalidOperationException("Test error");
        var logger = new TestLogger<ResultMiddleware>();
        var options = new ResultMiddlewareOptions { IncludeExceptionDetails = true };
        var middleware = new ResultMiddleware(Next, logger, options);
        var context = new DefaultHttpContext
        {
            Response =
            {
                Body = new MemoryStream()
            }
        };

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        Assert.True(logger.ErrorLogged);
    }

    [Fact]
    public async Task InvokeAsync_WhenResponseHasStarted_RethrowsWithoutChangingResponse()
    {
        var exception = new InvalidOperationException("streaming failed");
        Task Next(HttpContext _) => throw exception;
        var logger = new TestLogger<ResultMiddleware>();
        var middleware = new ResultMiddleware(Next, logger);
        var context = new DefaultHttpContext();
        var body = new MemoryStream(Encoding.UTF8.GetBytes("partial response"));
        var headers = new HeaderDictionary { ["X-Original"] = "value" };
        var responseFeature = new Mock<IHttpResponseFeature>();
        responseFeature.SetupGet(feature => feature.HasStarted).Returns(true);
        responseFeature.SetupProperty(feature => feature.StatusCode, StatusCodes.Status202Accepted);
        responseFeature.SetupProperty(feature => feature.Headers, headers);
        context.Features.Set(responseFeature.Object);
        context.Response.Body = body;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));

        Assert.Same(exception, thrown);
        Assert.True(logger.ErrorLogged);
        Assert.Equal(StatusCodes.Status202Accepted, context.Response.StatusCode);
        Assert.Equal("value", context.Response.Headers["X-Original"].ToString());
        Assert.Equal("partial response", Encoding.UTF8.GetString(body.ToArray()));
    }

    [Fact]
    public async Task InvokeAsync_WhenResponseHasNotStarted_ClearsPreviousResponse()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Response.StatusCode = StatusCodes.Status202Accepted;
        context.Response.Headers["X-Original"] = "value";
        await context.Response.WriteAsync("partial response");
        Task Next(HttpContext _) => throw new InvalidOperationException("failed");
        var options = new ResultMiddlewareOptions { IncludeExceptionDetails = false };
        var middleware = new ResultMiddleware(Next, NullLogger<ResultMiddleware>.Instance, options);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        Assert.False(context.Response.Headers.ContainsKey("X-Original"));
        context.Response.Body.Position = 0;
        var responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        using var document = JsonDocument.Parse(responseBody);
        Assert.True(document.RootElement.TryGetProperty("title", out _));
        Assert.DoesNotContain("partial response", responseBody);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvokeAsync_WhenRequestAborted_RethrowsCancellationWithoutHandling(bool taskCanceled)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        OperationCanceledException exception = taskCanceled
            ? new TaskCanceledException("request canceled")
            : new OperationCanceledException("request canceled");
        Task Next(HttpContext _) => throw exception;
        var filterCalled = false;
        var options = new ResultMiddlewareOptions { HandleException = _ => { filterCalled = true; return true; } };
        var logger = new TestLogger<ResultMiddleware>();
        var middleware = new ResultMiddleware(Next, logger, options);
        var context = new DefaultHttpContext { RequestAborted = cancellation.Token };

        var thrown = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => middleware.InvokeAsync(context));

        Assert.Same(exception, thrown);
        Assert.False(filterCalled);
        Assert.False(logger.ErrorLogged);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenCancellationIsNotFromAbortedRequest_HandlesException()
    {
        Task Next(HttpContext _) => throw new OperationCanceledException("operation canceled");
        var logger = new TestLogger<ResultMiddleware>();
        var middleware = new ResultMiddleware(Next, logger);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.True(logger.ErrorLogged);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        Assert.NotEqual(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenExceptionHandled_WritesProblemDetailsResponse()
    {
        // Arrange
        Task Next(HttpContext _) => throw new InvalidOperationException("Test error");
        var logger = NullLogger<ResultMiddleware>.Instance;
        var middleware = new ResultMiddleware(Next, logger);
        var context = new DefaultHttpContext
        {
            Response =
            {
                Body = new MemoryStream()
            }
        };

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        
        Assert.NotEmpty(responseBody);
        var problemDetails = JsonSerializer.Deserialize<Dictionary<string, object>>(responseBody, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        
        Assert.NotNull(problemDetails);
        Assert.True(problemDetails.ContainsKey("title"));
    }

    [Fact]
    public async Task InvokeAsync_WithProductionDefaults_DoesNotExposeExceptionDetails()
    {
        // Arrange
        const string secret = "database-password-should-not-leak";
        Task Next(HttpContext _) => throw new InvalidOperationException(secret);
        var logger = NullLogger<ResultMiddleware>.Instance;
        var middleware = new ResultMiddleware(Next, logger, ResultMiddlewareOptions.Production());
        var context = new DefaultHttpContext
        {
            Response =
            {
                Body = new MemoryStream()
            }
        };

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.DoesNotContain(secret, responseBody, StringComparison.Ordinal);
        Assert.DoesNotContain("StackTrace", responseBody, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvokeAsync_ExposesStackTraceOnlyWhenConfigured(bool includeStackTrace)
    {
        Task Next(HttpContext _) => throw new InvalidOperationException("Test error");
        var options = new ResultMiddlewareOptions { IncludeStackTrace = includeStackTrace };
        var middleware = new ResultMiddleware(Next, NullLogger<ResultMiddleware>.Instance, options);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(includeStackTrace, document.RootElement.TryGetProperty("stackTrace", out var stackTrace));
        if (includeStackTrace)
        {
            Assert.False(string.IsNullOrWhiteSpace(stackTrace.GetString()));
        }
    }

    [Fact]
    public async Task InvokeAsync_WithWriteIndented_WritesFormattedJson()
    {
        // Arrange
        Task Next(HttpContext _) => throw new InvalidOperationException("Test error");
        var logger = NullLogger<ResultMiddleware>.Instance;
        var options = new ResultMiddlewareOptions { WriteIndented = true };
        var middleware = new ResultMiddleware(Next, logger, options);
        var context = new DefaultHttpContext
        {
            Response =
            {
                Body = new MemoryStream()
            }
        };

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        
        Assert.Contains("\n", responseBody); // Indented JSON should have newlines
    }

    [Fact]
    public async Task InvokeAsync_WithHandleExceptionFilter_FiltersExceptions()
    {
        // Arrange
        var exceptionThrown = false;

        Task Next(HttpContext _)
        {
            exceptionThrown = true;
            throw new ArgumentException("Test error");
        }

        var logger = NullLogger<ResultMiddleware>.Instance;
        var options = new ResultMiddlewareOptions
        {
            HandleException = ex => ex is InvalidOperationException
        };
        var middleware = new ResultMiddleware(Next, logger, options);
        var context = new DefaultHttpContext();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => middleware.InvokeAsync(context));
        Assert.True(exceptionThrown);
    }

    [Fact]
    public async Task InvokeAsync_AddsTraceIdToResponse()
    {
        // Arrange
        Task Next(HttpContext _) => throw new InvalidOperationException("Test error");
        var logger = NullLogger<ResultMiddleware>.Instance;
        var middleware = new ResultMiddleware(Next, logger);
        var context = new DefaultHttpContext
        {
            Response =
            {
                Body = new MemoryStream()
            },
            TraceIdentifier = "test-trace-id"
        };

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("test-trace-id", document.RootElement.GetProperty("trace_id").GetString());
        Assert.Equal("about:blank", document.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task InvokeAsync_WithCustomMetadata_DoesNotExposeItOrOverrideTraceId()
    {
        Task Next(HttpContext _) => throw new InvalidOperationException("Test error");
        var options = new ResultMiddlewareOptions
        {
            CustomMetadataProvider = (_, error) => error
                .WithMetadata("secret", "private-value")
                .WithMetadata("trace_id", "untrusted-trace")
        };
        var middleware = new ResultMiddleware(Next, NullLogger<ResultMiddleware>.Instance, options);
        var context = new DefaultHttpContext { TraceIdentifier = "actual-trace" };
        context.Response.Body = new MemoryStream();
        context.Request.Path = "/api/test";

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("actual-trace", document.RootElement.GetProperty("trace_id").GetString());
        Assert.Equal("/api/test", document.RootElement.GetProperty("instance").GetString());
        Assert.False(document.RootElement.TryGetProperty("secret", out _));
        Assert.DoesNotContain("private-value", document.RootElement.GetRawText());
        Assert.DoesNotContain("untrusted-trace", document.RootElement.GetRawText());
    }

    [Fact]
    public async Task InvokeAsync_AddsRequestPathToResponse()
    {
        // Arrange
        Task Next(HttpContext _) => throw new InvalidOperationException("Test error");
        var logger = NullLogger<ResultMiddleware>.Instance;
        var middleware = new ResultMiddleware(Next, logger);
        var context = new DefaultHttpContext
        {
            Response =
            {
                Body = new MemoryStream()
            },
            Request =
            {
                Path = "/api/test"
            }
        };

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var responseBody = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("/api/test", responseBody);
    }

    [Fact]
    public async Task InvokeAsync_WithNotSupportedException_Maps501()
    {
        // Arrange
        Task Next(HttpContext _) => throw new NotSupportedException("Not supported");
        var logger = NullLogger<ResultMiddleware>.Instance;
        var options = new ResultMiddlewareOptions { IncludeExceptionDetails = true };
        var middleware = new ResultMiddleware(Next, logger, options);
        var context = new DefaultHttpContext
        {
            Response =
            {
                Body = new MemoryStream()
            }
        };

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(StatusCodes.Status501NotImplemented, context.Response.StatusCode);
    }

    #endregion

    #region Helper Classes

    private class TestLogger<T> : ILogger<T>
    {
        public bool ErrorLogged { get; private set; }

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                ErrorLogged = true;
            }
        }

        private class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new NullScope();
            public void Dispose() { }
        }
    }

    #endregion
}

public class ResultMiddlewareOptionsTests
{
    #region Property Tests

    [Fact]
    public void IncludeExceptionDetails_DefaultValue_IsFalse()
    {
        var options = new ResultMiddlewareOptions();

        Assert.False(options.IncludeExceptionDetails);
    }

    [Fact]
    public void IncludeStackTrace_DefaultValue_IsFalse()
    {
        // Arrange
        var options = new ResultMiddlewareOptions();

        // Assert
        Assert.False(options.IncludeStackTrace);
    }

    [Fact]
    public void IncludeFileInfo_DefaultValue_IsFalse()
    {
        // Arrange
        var options = new ResultMiddlewareOptions();

        // Assert
        Assert.False(options.IncludeFileInfo);
    }

    [Fact]
    public void WriteIndented_DefaultValue_IsFalse()
    {
        // Arrange
        var options = new ResultMiddlewareOptions();

        // Assert
        Assert.False(options.WriteIndented);
    }

    [Fact]
    public void HandleException_DefaultValue_ReturnsTrue()
    {
        // Arrange
        var options = new ResultMiddlewareOptions();

        // Assert
        Assert.True(options.HandleException(new Exception()));
    }

    [Fact]
    public void CustomMetadataProvider_DefaultValue_IsNull()
    {
        // Arrange
        var options = new ResultMiddlewareOptions();

        // Assert
        Assert.Null(options.CustomMetadataProvider);
    }

    [Fact]
    public void IncludeStackTrace_CanBeSet()
    {
        // Arrange
        var options = new ResultMiddlewareOptions { IncludeStackTrace = true };

        // Assert
        Assert.True(options.IncludeStackTrace);
    }

    [Fact]
    public void HandleException_CanBeSet()
    {
        // Arrange
        var options = new ResultMiddlewareOptions
        {
            HandleException = ex => ex is InvalidOperationException
        };

        // Assert
        Assert.True(options.HandleException(new InvalidOperationException()));
        Assert.False(options.HandleException(new ArgumentException()));
    }

    #endregion

    #region Development Tests

    [Fact]
    public void Development_ReturnsOptionsForDevelopment()
    {
        // Act
        var options = ResultMiddlewareOptions.Development();

        // Assert
        Assert.True(options.IncludeStackTrace);
        Assert.True(options.IncludeFileInfo);
        Assert.True(options.WriteIndented);
    }

    [Fact]
    public void Development_HandleException_ReturnsTrue()
    {
        // Act
        var options = ResultMiddlewareOptions.Development();

        // Assert
        Assert.True(options.HandleException(new Exception()));
    }

    #endregion

    #region Production Tests

    [Fact]
    public void Production_ReturnsOptionsForProduction()
    {
        // Act
        var options = ResultMiddlewareOptions.Production();

        // Assert
        Assert.False(options.IncludeStackTrace);
        Assert.False(options.IncludeFileInfo);
        Assert.False(options.WriteIndented);
    }

    [Fact]
    public void Production_HasCustomMetadataProvider()
    {
        // Act
        var options = ResultMiddlewareOptions.Production();

        // Assert
        Assert.NotNull(options.CustomMetadataProvider);
    }

    [Fact]
    public void Production_CustomMetadataProvider_AddsRequestId()
    {
        // Arrange
        var options = ResultMiddlewareOptions.Production();
        var context = new DefaultHttpContext { TraceIdentifier = "test-trace" };
        var error = Error.New("Test", ErrorKind.InvalidOperation);

        // Act
        var updatedError = options.CustomMetadataProvider!(context, error);

        // Assert
        Assert.NotNull(updatedError);
    }

    #endregion
}
