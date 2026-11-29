using Microsoft.AspNetCore.Authorization;

namespace ShopFlow.Api.Authorization;

/// <summary>
/// Marker requirement: "the caller must belong to the same region as the resource".
/// A requirement only carries data; the logic lives in <see cref="SameRegionAuthorizationHandler"/> (Handbook §13.3).
/// </summary>
public sealed class SameRegionRequirement : IAuthorizationRequirement;
