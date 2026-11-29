namespace ShopFlow.Application.Abstractions.Services;

/// <summary>
/// Names of the claims we put inside the JWT. Shared by the token creator (Infrastructure)
/// and the token reader (Api <c>CurrentUser</c>) so the strings never drift apart.
/// </summary>
/// <remarks>
/// JwtBearer is configured with <c>MapInboundClaims = false</c>, so these short names
/// arrive unchanged instead of being renamed to long XML-style claim types.
/// </remarks>
public static class ShopFlowClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string FullName = "name";
    public const string Role = "role";
    public const string Region = "region";
}
