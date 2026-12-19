using System.Text.Json;
using Esox.SharpAndRusty.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Esox.SharpAndRusty.AspNetCore.Tests;

public class JsonConvertersTests
{
    private readonly JsonSerializerOptions _options;

    public JsonConvertersTests()
    {
        _options = new JsonSerializerOptions();
        // Use factories instead of direct converters
        _options.Converters.Add(new OptionJsonConverterFactory());
        _options.Converters.Add(new ResultJsonConverterFactory());
        _options.Converters.Add(new ExtendedResultJsonConverterFactory());
    }

    #region Option<T> Serialization

    [Fact]
    public void Option_NullReference_SerializesToNull()
    {
        Option<string>? option = null;

        Assert.Equal("null", JsonSerializer.Serialize(option, _options));
        Assert.Equal("{\"Value\":null}", JsonSerializer.Serialize(new NullableOptionContainer { Value = null }, _options));
    }

    [Fact]
    public void Option_SomeNull_SerializesToNull_AndDeserializesAsNone()
    {
        Option<string?> option = new Option<string?>.Some(null);

        var json = JsonSerializer.Serialize(option, _options);

        Assert.Equal("null", json);
        Assert.IsType<Option<string?>.None>(JsonSerializer.Deserialize<Option<string?>>(json, _options));
    }

    [Fact]
    public void Option_Writer_WithMismatchedOptionType_ThrowsJsonException()
    {
        var converter = new OptionJsonConverter<int>();
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);

        Assert.Throws<JsonException>(() => converter.Write(writer, new Option<string>.Some("invalid"), _options));
    }

    [Fact]
    public void Option_Some_SerializesToValue()
    {
        // Arrange
        var option = new Option<string>.Some("hello world");

        // Act
        var json = JsonSerializer.Serialize(option, _options);

        // Assert
        Assert.Equal("\"hello world\"", json);
    }

    [Fact]
    public void Option_None_SerializesToNull()
    {
        // Arrange
        var option = new Option<string>.None();

        // Act
        var json = JsonSerializer.Serialize(option, _options);

        // Assert
        Assert.Equal("null", json);
    }

    [Fact]
    public void Option_Some_Int_SerializesCorrectly()
    {
        // Arrange
        var option = new Option<int>.Some(42);

        // Act
        var json = JsonSerializer.Serialize(option, _options);

        // Assert
        Assert.Equal("42", json);
    }

    [Fact]
    public void Option_None_Int_SerializesToNull()
    {
        // Arrange
        var option = new Option<int>.None();

        // Act
        var json = JsonSerializer.Serialize(option, _options);

        // Assert
        Assert.Equal("null", json);
    }

    [Fact]
    public void Option_Some_Object_SerializesCorrectly()
    {
        // Arrange
        var user = new { Name = "John", Age = 30 };
        var option = new Option<object>.Some(user);

        // Act
        var json = JsonSerializer.Serialize(option, _options);

        // Assert
        Assert.Contains("\"Name\":\"John\"", json);
        Assert.Contains("\"Age\":30", json);
    }

    [Fact]
    public void Option_Deserialize_Null_To_None()
    {
        // Arrange
        var json = "null";

        // Act
        var option = JsonSerializer.Deserialize<Option<string>>(json, _options);

        // Assert
        Assert.IsType<Option<string>.None>(option);
    }

    [Fact]
    public void Option_Deserialize_Value_To_Some()
    {
        // Arrange
        var json = "\"test value\"";

        // Act
        var option = JsonSerializer.Deserialize<Option<string>>(json, _options);

        // Assert
        var some = Assert.IsType<Option<string>.Some>(option);
        Assert.Equal("test value", some.Value);
    }

    [Fact]
    public void Option_Deserialize_Null_Property_To_None()
    {
        // Arrange
        var json = "{\"Name\":\"Test User\",\"Email\":null}";

        // Act
        var model = JsonSerializer.Deserialize<OptionContainer>(json, _options);

        // Assert
        Assert.NotNull(model);
        Assert.Equal("Test User", model.Name);
        Assert.IsType<Option<string>.None>(model.Email);
    }

    [Fact]
    public void Option_Deserialize_Value_Property_To_Some()
    {
        // Arrange
        var json = "{\"Name\":\"Test User\",\"Email\":\"test@example.com\"}";

        // Act
        var model = JsonSerializer.Deserialize<OptionContainer>(json, _options);

        // Assert
        Assert.NotNull(model);
        Assert.Equal("Test User", model.Name);
        var some = Assert.IsType<Option<string>.Some>(model.Email);
        Assert.Equal("test@example.com", some.Value);
    }

    #endregion

    #region Result<T, E> Serialization

    [Fact]
    public void Result_Ok_SerializesToValue()
    {
        // Arrange
        var result = Result<string, string>.Ok("success");

        // Act
        var json = JsonSerializer.Serialize(result, _options);

        // Assert
        Assert.Equal("\"success\"", json);
    }

    [Fact]
    public void Result_Err_ThrowsJsonException()
    {
        // Arrange
        var result = Result<string, string>.Err("error");

        // Act & Assert
        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Serialize(result, _options));
        Assert.Contains("error", exception.Message);
    }

    [Fact]
    public void Result_Ok_Int_SerializesCorrectly()
    {
        // Arrange
        var result = Result<int, string>.Ok(123);

        // Act
        var json = JsonSerializer.Serialize(result, _options);

        // Assert
        Assert.Equal("123", json);
    }

    [Fact]
    public void Result_Deserialize_Value_To_Ok()
    {
        // Arrange
        var json = "\"deserialized value\"";

        // Act
        var result = JsonSerializer.Deserialize<Result<string, string>>(json, _options);

        // Assert
        Assert.Equal(Result<string, string>.Ok("deserialized value"), result);
    }

    #endregion

    #region ExtendedResult<T, E> Serialization

    [Fact]
    public void ExtendedResult_Ok_SerializesToValue()
    {
        // Arrange
        var result = ExtendedResult<string, string>.Ok("success");

        // Act
        var json = JsonSerializer.Serialize(result, _options);

        // Assert
        Assert.Equal("\"success\"", json);
    }

    [Fact]
    public void ExtendedResult_Err_ThrowsJsonException()
    {
        // Arrange
        var result = ExtendedResult<string, string>.Err("error");

        // Act & Assert
        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Serialize(result, _options));
        Assert.Contains("error", exception.Message);
    }

    [Fact]
    public void ExtendedResult_Ok_Object_SerializesCorrectly()
    {
        // Arrange
        var data = new { Id = 1, Name = "Test" };
        var result = ExtendedResult<object, string>.Ok(data);

        // Act
        var json = JsonSerializer.Serialize(result, _options);

        // Assert
        Assert.Contains("\"Id\":1", json);
        Assert.Contains("\"Name\":\"Test\"", json);
    }

    [Fact]
    public void ExtendedResult_Deserialize_Value_To_Ok()
    {
        // Arrange
        var json = "\"extended result\"";

        // Act
        var result = JsonSerializer.Deserialize<ExtendedResult<string, string>>(json, _options);

        // Assert
        Assert.Equal(ExtendedResult<string, string>.Ok("extended result"), result);
    }

    #endregion

    #region Integration Tests

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddSharpAndRusty_JsonConverterSelection_ConfiguresMvcAndHttp(bool useCore)
    {
        var services = new ServiceCollection();
        services.AddSharpAndRusty(options => options.EnableJsonConverters = !useCore);
        if (useCore)
        {
            services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
                options.JsonSerializerOptions.Converters.Add(new Esox.SharpAndRusty.Json.EsoxJsonConverterFactory()));
            services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
                options.SerializerOptions.Converters.Add(new Esox.SharpAndRusty.Json.EsoxJsonConverterFactory()));
        }
        using var provider = services.BuildServiceProvider();
        var mvc = provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>>().Value.JsonSerializerOptions;
        var http = provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value.SerializerOptions;

        foreach (var options in new[] { mvc, http })
        {
            Option<int> some = new Option<int>.Some(42);
            Option<string?> someNull = new Option<string?>.Some(null);
            Option<string?> none = new Option<string?>.None();
            Assert.Equal(useCore ? "{\"case\":\"some\",\"value\":42}" : "42", JsonSerializer.Serialize(some, options));
            Assert.Equal(useCore ? "{\"case\":\"some\",\"value\":null}" : "null", JsonSerializer.Serialize(someNull, options));
            Assert.Equal(useCore ? "{\"case\":\"none\"}" : "null", JsonSerializer.Serialize(none, options));
            Assert.Equal(useCore ? "{\"case\":\"ok\",\"value\":42}" : "42", JsonSerializer.Serialize(Result<int, string>.Ok(42), options));
            var error = Result<int, string>.Err("invalid");
            if (useCore)
            {
                var errorJson = JsonSerializer.Serialize(error, options);
                Assert.Equal("{\"case\":\"err\",\"value\":\"invalid\"}", errorJson);
                Assert.Equal(error, JsonSerializer.Deserialize<Result<int, string>>(errorJson, options));
                Assert.IsType<Option<string?>.Some>(JsonSerializer.Deserialize<Option<string?>>(JsonSerializer.Serialize(someNull, options), options));
            }
            else
            {
                Assert.Throws<JsonException>(() => JsonSerializer.Serialize(error, options));
            }
        }
    }

    [Fact]
    public void Complex_Object_With_Option_SerializesCorrectly()
    {
        // Arrange
        var obj = new
        {
            Id = 1,
            Name = "Test User",
            Email = new Option<string>.Some("test@example.com"),
            Phone = new Option<string>.None()
        };

        // Act
        var json = JsonSerializer.Serialize(obj, _options);

        // Assert
        Assert.Contains("\"Id\":1", json);
        Assert.Contains("\"Name\":\"Test User\"", json);
        Assert.Contains("\"Email\":\"test@example.com\"", json);
        Assert.Contains("\"Phone\":null", json);
    }

    [Fact]
    public void ApiResponse_With_Result_SerializesCorrectly()
    {
        // Arrange
        var response = new
        {
            Success = true,
            Data = Result<object, string>.Ok(new { Id = 1, Name = "John Doe" }),
            Timestamp = DateTime.UtcNow
        };

        // Act
        var json = JsonSerializer.Serialize(response, _options);

        // Assert
        Assert.Contains("\"Success\":true", json);
        Assert.Contains("\"Data\":{", json);
        Assert.Contains("\"Id\":1", json);
        Assert.Contains("\"Name\":\"John Doe\"", json);
    }

    #endregion
}


public class OptionContainer
{
    public string Name { get; set; } = string.Empty;
    public Option<string> Email { get; set; } = new Option<string>.None();
}

public class NullableOptionContainer
{
    public Option<string>? Value { get; set; }
}

