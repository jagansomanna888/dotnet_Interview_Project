using ShopFlow.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Features;

namespace ShopFlow.Api.Authorization;

/// <summary>
/// RESOURCE-BASED authorization (Handbook §13.3): the decision depends on the data being accessed,
/// not only on who the caller is. A South manager may ship South orders but not North orders.
/// </summary>
/// <remarks>
/// <c>AuthorizationHandler&lt;TRequirement, TResource&gt;</c> is only called when the controller passes an
/// <see cref="OrderDetailsDto"/> to <c>IAuthorizationService.AuthorizeAsync</c>. A <c>[Authorize]</c> attribute
/// cannot do this because attributes run BEFORE the order is loaded.
/// Registered as a singleton (it has no state), see <c>AddApiServices</c>.
/// </remarks>
public sealed class SameRegionAuthorizationHandler : AuthorizationHandler<SameRegionRequirement, OrderDetailsDto>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, SameRegionRequirement requirement, OrderDetailsDto order)
    {
        // We read the claim directly: JwtBearer runs with MapInboundClaims = false, so the claim is named "role".
        var role = context.User.FindFirst(ShopFlowClaims.Role)?.Value;
        var region = context.User.FindFirst(ShopFlowClaims.Region)?.Value;

        if (role == Roles.Admin)
        {
            context.Succeed(requirement); // admins see every region
        }
        else if (role == Roles.Manager &&
                 string.Equals(region, order.Region, StringComparison.OrdinalIgnoreCase))
        {
            context.Succeed(requirement);
        }
        // Not calling Succeed = requirement not met. We do not call Fail(), so another handler could still succeed.

        return Task.CompletedTask;
    }
}
