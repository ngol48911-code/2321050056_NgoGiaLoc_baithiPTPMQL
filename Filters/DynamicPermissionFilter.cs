using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Filters;

public sealed class DynamicPermissionFilter(ApplicationDbContext db, UserManager<IdentityUser> userManager) : IAsyncActionFilter
{
    public const string AdminRole = "Admin";
    public const string ClaimType = "Permission";

    public static IReadOnlyList<(string Key, string Label)> GetControllerActions(IActionDescriptorCollectionProvider provider)
    {
        return provider.ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Where(item => item.ControllerName is not ("Home" or "Admin"))
            .Select(item => ($"{item.ControllerName}.{item.ActionName}", $"{item.ControllerName} · {item.ActionName}"))
            .Distinct()
            .OrderBy(item => item.Item1, StringComparer.OrdinalIgnoreCase)
            .Select(item => (item.Item1, item.Item2))
            .ToList();
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor descriptor ||
            descriptor.ControllerName is "Home" or "Admin" ||
            context.HttpContext.User.IsInRole(AdminRole) ||
            context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            await next();
            return;
        }

        var userId = userManager.GetUserId(context.HttpContext.User);
        var permission = $"{descriptor.ControllerName}.{descriptor.ActionName}";
        var allowed = await (
            from membership in db.UserRoles
            join claim in db.RoleClaims on membership.RoleId equals claim.RoleId
            where membership.UserId == userId && claim.ClaimType == ClaimType && claim.ClaimValue == permission
            select claim.Id).AnyAsync(context.HttpContext.RequestAborted);

        if (!allowed)
        {
            context.Result = new ForbidResult();
            return;
        }

        await next();
    }
}
