using System.Security.Claims;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Controllers;

[Authorize(Roles = DynamicPermissionFilter.AdminRole)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RoleController(
    RoleManager<IdentityRole> roleManager,
    UserManager<IdentityUser> userManager,
    ApplicationDbContext db,
    IActionDescriptorCollectionProvider actions) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await roleManager.Roles.OrderBy(role => role.Name).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Create(string? roleName)
    {
        var name = roleName?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60)
        {
            return Notice(nameof(Index), "Tên vai trò phải có từ 1 đến 60 ký tự.", true);
        }
        return Report(nameof(Index), await roleManager.CreateAsync(new IdentityRole(name)), "Đã tạo vai trò.");
    }

    [HttpPost]
    public async Task<IActionResult> Edit(string id, string? roleName)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null) return NotFound();
        if (role.Name == DynamicPermissionFilter.AdminRole)
            return Notice(nameof(Index), "Không thể đổi tên vai trò Admin.", true);
        var name = roleName?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60)
            return Notice(nameof(Index), "Tên vai trò phải có từ 1 đến 60 ký tự.", true);
        role.Name = name;
        return Report(nameof(Index), await roleManager.UpdateAsync(role), "Đã cập nhật vai trò.");
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null) return NotFound();
        if (role.Name == DynamicPermissionFilter.AdminRole)
            return Notice(nameof(Index), "Không thể xóa vai trò Admin.", true);
        return Report(nameof(Index), await roleManager.DeleteAsync(role), "Đã xóa vai trò.");
    }

    [HttpGet]
    public async Task<IActionResult> Users()
    {
        var users = await userManager.Users.OrderBy(user => user.Email).ToListAsync();
        var memberships = await (
            from member in db.UserRoles
            join role in db.Roles on member.RoleId equals role.Id
            select new { member.UserId, role.Name }).ToListAsync();
        var rolesByUser = memberships.ToLookup(item => item.UserId, item => item.Name!);
        return View(users.Select(user => new UserRolesViewModel(
            user.Id, user.Email ?? user.UserName ?? "", rolesByUser[user.Id].OrderBy(name => name).ToList())).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> AssignRoles(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return NotFound();
        var available = await roleManager.Roles.OrderBy(role => role.Name).Select(role => role.Name!).ToListAsync();
        var assigned = await userManager.GetRolesAsync(user);
        ViewBag.UserId = user.Id;
        ViewBag.Email = user.Email ?? user.UserName;
        return View(available.Select(name => new RoleCheckboxViewModel(name, assigned.Contains(name))).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> AssignRoles(string userId, List<string>? selectedRoles)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return NotFound();
        var selected = (selectedRoles ?? []).ToHashSet(StringComparer.Ordinal);
        var valid = await roleManager.Roles.Select(role => role.Name!).ToListAsync();
        if (!selected.IsSubsetOf(valid))
            return Notice(nameof(Users), "Danh sách vai trò không hợp lệ. Vui lòng tải lại.", true);
        var current = await userManager.GetRolesAsync(user);
        if (current.Contains(DynamicPermissionFilter.AdminRole) &&
            !selected.Contains(DynamicPermissionFilter.AdminRole) &&
            (userManager.GetUserId(User) == user.Id ||
             (await userManager.GetUsersInRoleAsync(DynamicPermissionFilter.AdminRole)).Count <= 1))
            return Notice(nameof(Users), "Không thể gỡ quyền Admin của tài khoản đang đăng nhập hoặc quản trị viên cuối cùng.", true);

        var added = await userManager.AddToRolesAsync(user, selected.Except(current));
        if (!added.Succeeded) return Report(nameof(Users), added, "");
        var removed = await userManager.RemoveFromRolesAsync(user, current.Except(selected));
        if (!removed.Succeeded) return Report(nameof(Users), removed, "");
        await transaction.CommitAsync();
        return Notice(nameof(Users), "Đã cập nhật vai trò.");
    }

    [HttpGet]
    public async Task<IActionResult> ManagePermissions(string roleId)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null) return NotFound();
        if (role.Name == DynamicPermissionFilter.AdminRole) return RedirectToAction(nameof(Index));
        var allowed = DynamicPermissionFilter.GetControllerActions(actions);
        var assigned = (await roleManager.GetClaimsAsync(role))
            .Where(claim => claim.Type == DynamicPermissionFilter.ClaimType)
            .Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        ViewBag.RoleId = role.Id;
        ViewBag.RoleName = role.Name;
        return View(allowed.Select(item => new PermissionCheckboxViewModel(item.Key, item.Label, assigned.Contains(item.Key))).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> ManagePermissions(string roleId, List<string>? selectedPermissions)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null) return NotFound();
        if (role.Name == DynamicPermissionFilter.AdminRole)
            return Notice(nameof(Index), "Vai trò Admin luôn có đầy đủ quyền.", true);
        var allowed = DynamicPermissionFilter.GetControllerActions(actions).Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        var selected = (selectedPermissions ?? []).ToHashSet(StringComparer.Ordinal);
        if (!selected.IsSubsetOf(allowed))
            return Notice(nameof(Index), "Danh sách quyền không hợp lệ. Vui lòng tải lại.", true);
        var existing = (await roleManager.GetClaimsAsync(role))
            .Where(claim => claim.Type == DynamicPermissionFilter.ClaimType && allowed.Contains(claim.Value))
            .DistinctBy(claim => claim.Value).ToList();
        foreach (var claim in existing.Where(claim => !selected.Contains(claim.Value)))
        {
            var result = await roleManager.RemoveClaimAsync(role, claim);
            if (!result.Succeeded) return Report(nameof(Index), result, "");
        }
        foreach (var permission in selected.Except(existing.Select(claim => claim.Value)))
        {
            var result = await roleManager.AddClaimAsync(role, new Claim(DynamicPermissionFilter.ClaimType, permission));
            if (!result.Succeeded) return Report(nameof(Index), result, "");
        }
        await transaction.CommitAsync();
        return Notice(nameof(Index), "Đã lưu quyền truy cập.");
    }

    private IActionResult Report(string action, IdentityResult result, string success)
    {
        if (result.Succeeded) return Notice(action, success);
        var message = string.Join(" ", result.Errors.Select(error => error.Description));
        return Notice(action, string.IsNullOrEmpty(message) ? "Không thể lưu thay đổi." : message, true);
    }

    private IActionResult Notice(string action, string message, bool error = false)
    {
        TempData[error ? "Error" : "Success"] = message;
        return RedirectToAction(action);
    }
}

public sealed record UserRolesViewModel(string UserId, string Email, IReadOnlyList<string> Roles);
public sealed record RoleCheckboxViewModel(string RoleName, bool IsSelected);
public sealed record PermissionCheckboxViewModel(string Permission, string Label, bool IsSelected);
