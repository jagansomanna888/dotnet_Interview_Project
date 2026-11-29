using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ShopFlow.Api.IntegrationTests.Infrastructure;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Auth;

namespace ShopFlow.Api.IntegrationTests.Tests;

/// <summary>
/// Proves the authentication flow end to end (Handbook §13.2): login with a seeded user, rejection of a wrong password
/// without leaking details, self-registration (always a Customer), refresh-token ROTATION (a refresh token works once),
/// and that invalid input is answered with a 400 ValidationProblemDetails.
/// </summary>
[Collection("api")]
public sealed class AuthTests(ShopFlowApiFactory factory)
{
    [Fact]
    public async Task Login_SeededCustomerWithCorrectPassword_Returns200WithTokens()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginCommand("customer@shopflow.local", "Customer@12345"), ApiJson.Options);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.ReadJsonAsync<AuthResponse>();
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));
        Assert.Equal("customer@shopflow.local", auth.User.Email);
        Assert.Equal("Customer", auth.User.Role);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401ProblemDetails()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginCommand("customer@shopflow.local", "Wrong@12345"), ApiJson.Options);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync<ProblemBody>();
        Assert.Equal(401, problem.Status);
    }

    [Fact]
    public async Task Me_AfterRegister_ReturnsNewUserWithCustomerRole()
    {
        var client = factory.CreateClient();
        var registered = await client.RegisterNewCustomerAsync("North");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", registered.AccessToken);
        var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.ReadJsonAsync<UserDto>();
        Assert.Equal(registered.User.Email, me.Email);
        Assert.Equal("Customer", me.Role);
        Assert.Equal("North", me.Region);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_OldRefreshTokenReused_Returns401AfterRotation()
    {
        var client = factory.CreateClient();
        var registered = await client.RegisterNewCustomerAsync();
        var command = new RefreshTokenCommand(registered.RefreshToken);

        var first = await client.PostAsJsonAsync("/api/v1/auth/refresh", command, ApiJson.Options);
        var second = await client.PostAsJsonAsync("/api/v1/auth/refresh", command, ApiJson.Options);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var rotated = await first.ReadJsonAsync<AuthResponse>();
        Assert.NotEqual(registered.RefreshToken, rotated.RefreshToken);   // a NEW refresh token was issued
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);      // the old one is revoked
    }

    [Fact]
    public async Task Register_InvalidPayload_Returns400WithErrorsDictionary()
    {
        var client = factory.CreateClient();
        var invalid = new RegisterUserCommand("not-an-email", "", "weak", "Mars");

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", invalid, ApiJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.ReadJsonAsync<ValidationProblemBody>();
        Assert.Equal(400, problem.Status);
        Assert.NotEmpty(problem.Errors);
        // FluentValidation reports property names ("Email"); be tolerant about the casing of the key.
        Assert.Contains(problem.Errors.Keys, k => k.Equals("Email", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(problem.Errors.Keys, k => k.Equals("Password", StringComparison.OrdinalIgnoreCase));
    }
}
