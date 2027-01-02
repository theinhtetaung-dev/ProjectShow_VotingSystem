using Microsoft.AspNetCore.Authentication.Cookies;
using VotingSystem.MVC.Authentication;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<SessionAuthenticationFilter>();
});
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.IdleTimeout = TimeSpan.FromHours(8);
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<SessionAuthenticationFilter>();
builder.Services.AddTransient<ApiAuthorizationHandler>();
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization(options =>
{
    // New MVC actions are protected unless they use [AllowAnonymous].
    options.FallbackPolicy = options.DefaultPolicy;
});
var apiClient = builder.Services
    .AddHttpClient("VotingSystemApi", client =>
    {
        var baseUrl = builder.Configuration["ApiSettings:BaseUrl"] ??
            throw new InvalidOperationException("ApiSettings:BaseUrl is not configured.");
        client.BaseAddress = new Uri(baseUrl);
    })
    .AddHttpMessageHandler<ApiAuthorizationHandler>();

var authApiClient = builder.Services
    .AddHttpClient("VotingSystemAuthApi", client =>
    {
        var baseUrl = builder.Configuration["ApiSettings:BaseUrl"] ??
            throw new InvalidOperationException("ApiSettings:BaseUrl is not configured.");
        client.BaseAddress = new Uri(baseUrl);
    });

if (builder.Environment.IsDevelopment())
{
    // The local API uses the ASP.NET Core development certificate.
    apiClient.ConfigurePrimaryHttpMessageHandler(() =>
    {
        return new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
    });
    authApiClient.ConfigurePrimaryHttpMessageHandler(() =>
    {
        return new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
    });
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days.
    // Adjust this for production scenarios if needed.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseMiddleware<PermissionSyncMiddleware>();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=PublicVoting}/{action=Index}/{id?}");

app.Run();
