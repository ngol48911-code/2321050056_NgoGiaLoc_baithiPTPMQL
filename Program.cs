using _2321050056_NgoGiaLoc_baithiPTPMQL.Data;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Filters;
using _2321050056_NgoGiaLoc_baithiPTPMQL.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.AddService<DynamicPermissionFilter>();
});
builder.Services.AddRazorPages();
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:DefaultConnection.");
builder.Services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.User.RequireUniqueEmail = true;
})
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.AccessDeniedPath = "/Home/Status/403";
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.AddScoped<DynamicPermissionFilter>();
builder.Services.AddScoped<ExamResultService>();
builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddTransient<IEmailSender, EmailSender>();
builder.Services.AddMemoryCache();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
    const string adminRole = "Admin";
    if (!await roleManager.RoleExistsAsync(adminRole))
    {
        EnsureIdentitySuccess(await roleManager.CreateAsync(new IdentityRole(adminRole)));
    }

    var email = app.Configuration["BootstrapAdmin:Email"]?.Trim();
    if (string.IsNullOrWhiteSpace(email))
    {
        email = "admin@humg.edu.vn";
    }
    var password = app.Configuration["BootstrapAdmin:Password"];
    if (string.IsNullOrEmpty(password))
    {
        password = "Admin@123";
    }
    var admin = await userManager.FindByEmailAsync(email);
    if (admin is null)
    {
        admin = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        EnsureIdentitySuccess(await userManager.CreateAsync(admin, password));
    }
    if (!await userManager.IsInRoleAsync(admin, adminRole))
    {
        EnsureIdentitySuccess(await userManager.AddToRoleAsync(admin, adminRole));
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapRazorPages();

app.Run();

static void EnsureIdentitySuccess(IdentityResult result)
{
    if (!result.Succeeded)
    {
        throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }
}
