using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.VisualStudio.TestPlatform.TestHost;

namespace Badil.Application.Tests.Api;

public sealed class PingErrorContractTests
{
    private readonly WebApplicationFactory<global::Program> _factory;

    public PingErrorContractTests()
    {
        _factory = new WebApplicationFactory<global::Program>();
    }
    [Fact]
    public async Task GetPing_WhenNameIsInvalid_Returns400WithFieldErrors()
    {
        // Arrange
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/api/ping?name=");
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        Assert.Equal("VALIDATION_ERROR", root.GetProperty("code").GetString());
        Assert.Equal(
            "One or more validation errors occurred.",
            root.GetProperty("message").GetString());

        var validationErrors = root.GetProperty("validationErrors");
        Assert.True(validationErrors.TryGetProperty("Name", out var nameErrors));
        Assert.Equal(JsonValueKind.Array, nameErrors.ValueKind);
        Assert.True(nameErrors.GetArrayLength() > 0);

        Assert.False(root.TryGetProperty("status", out _));
        Assert.False(root.TryGetProperty("traceId", out _));
        Assert.False(body.Contains("StackTrace", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetPing_WhenHandlerThrows_Returns500WithoutExceptionDetails()
    {
        // Arrange
        await using var factory = new ThrowingPingApiFactory();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/api/ping?name=Ahmed");
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        Assert.Equal(
            "INTERNAL_SERVER_ERROR",
            root.GetProperty("code").GetString());
        Assert.Equal(
            "An unexpected error occurred.",
            root.GetProperty("message").GetString());
        Assert.Equal(
            JsonValueKind.Object,
            root.GetProperty("validationErrors").ValueKind);
        Assert.Empty(root.GetProperty("validationErrors").EnumerateObject());

        Assert.False(body.Contains(
            "Sensitive internal test exception detail",
            StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains(
            "InvalidOperationException",
            StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains(" at ", StringComparison.Ordinal));
    }
}
