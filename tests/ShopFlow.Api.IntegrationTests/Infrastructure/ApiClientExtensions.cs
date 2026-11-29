using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Auth;

namespace ShopFlow.Api.IntegrationTests.Infrastructure;

/// <summary>The users created by <c>DatabaseInitializer</c>; tests log in with these instead of creating accounts.</summary>
public enum SeededUser
{
    Admin,
    ManagerSouth,
    ManagerNorth,
    Customer
}

/// <summary>Shared JSON settings: camelCase (web defaults) and enums as strings, exactly like the API (Handbook §12.2).</summary>
public static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}

/// <summary>Minimal ProblemDetails (RFC 9457) shape; own record so the tests do not depend on MVC's serializer converters.</summary>
public sealed record ProblemBody(string? Title, int? Status, string? Detail);

/// <summary>ValidationProblemDetails shape: the <c>errors</c> dictionary maps a field name to its messages.</summary>
public sealed record ValidationProblemBody(string? Title, int? Status, Dictionary<string, string[]> Errors);

/// <summary>Helpers that log in through the REAL login endpoint and build authenticated HttpClients (Handbook §17.3).</summary>
public static class ApiClientExtensions
{
    private static readonly Dictionary<SeededUser, (string Email, string Password)> Credentials = new()
    {
        [SeededUser.Admin] = ("admin@shopflow.local", "Admin@12345"),
        [SeededUser.ManagerSouth] = ("manager.south@shopflow.local", "Manager@12345"),
        [SeededUser.ManagerNorth] = ("manager.north@shopflow.local", "Manager@12345"),
        [SeededUser.Customer] = ("customer@shopflow.local", "Customer@12345")
    };

    /// <summary>POSTs to /api/v1/auth/login and returns the tokens. Fails the test if login does not return 200.</summary>
    public static async Task<AuthResponse> LoginAsync(this HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginCommand(email, password), ApiJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options))!;
    }

    /// <summary>Registers a brand-new Customer (unique e-mail) and returns the tokens of that account.</summary>
    public static async Task<AuthResponse> RegisterNewCustomerAsync(this HttpClient client, string region = "South")
    {
        var email = $"user-{Guid.NewGuid():N}@shopflow.test";
        var command = new RegisterUserCommand(email, "Test Customer", TestPassword, region);
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", command, ApiJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options))!;
    }

    /// <summary>A password that satisfies the registration rules (upper, lower, digit, special, 8+ chars).</summary>
    public const string TestPassword = "Str0ng!Passw0rd";

    /// <summary>Returns a client that sends the seeded user's JWT. The login happens once per test run (cached).</summary>
    public static async Task<HttpClient> CreateClientAs(this ShopFlowApiFactory factory, SeededUser user)
    {
        var login = await factory.LoginCache.GetOrAdd(user, u => new Lazy<Task<AuthResponse>>(() =>
        {
            var (email, password) = Credentials[u];
            return factory.CreateClient().LoginAsync(email, password);
        })).Value;

        return factory.CreateClientWithToken(login.AccessToken);
    }

    /// <summary>A client carrying the given bearer token.</summary>
    public static HttpClient CreateClientWithToken(this ShopFlowApiFactory factory, string accessToken)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>Reads a JSON body with the shared options; fails with a clear message when the body is empty.</summary>
    public static async Task<T> ReadJsonAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(ApiJson.Options)
        ?? throw new InvalidOperationException($"Response body was empty, expected {typeof(T).Name}.");
}
