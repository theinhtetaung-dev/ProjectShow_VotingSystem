using Serilog;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.DataProtection;
using VotingSystem.DataAccess.AppDbContextModels;
using VotingSystem.Domain.Features;
using VotingSystem.Domain.Features.Auth;
using VotingSystem.WebAPI.Controllers;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting Voting System Web API");

    var builder = WebApplication.CreateBuilder(args);

    var webRootPath = Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
    Directory.CreateDirectory(Path.Combine(webRootPath, "uploads", "projects"));
    builder.Environment.WebRootPath = webRootPath;

    builder.Host.UseSerilog((context, services, configuration) =>
    {
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext();
    });

    // Add services to the container.
    builder.Services
        .AddControllers()
        .AddApplicationPart(typeof(EventController).Assembly);
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    builder.Services
        .AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, ".keys")));
    builder.AddDomain();

    var app = builder.Build();

    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("RequestId", httpContext.TraceIdentifier);
        };
    });

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.MapSwagger("/openapi/{documentName}.json")
            .AllowAnonymous();
        app.MapScalarApiReference(options =>
        {
            options.WithTitle("Voting System API");
        })
            .AllowAnonymous();
    }

    // MVC uses the local HTTP endpoint during development. Redirecting
    // that request to another scheme/port can drop its Bearer header.
    if (!app.Environment.IsDevelopment())
    {
        app.UseHttpsRedirection();
    }

    app.UseStaticFiles();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapGet("/health", () =>
    {
        return Results.Ok(new
        {
            status = "Healthy",
            service = "Voting System API",
            utcTime = DateTime.UtcNow
        });
    })
        .AllowAnonymous();

    app.MapControllers();

    using (var scope = app.Services.CreateScope())
    {
        try
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await RbacPermissionSeeder.EnsureSeededAsync(dbContext);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "RBAC permission catalog seeding skipped at startup.");
        }
    }

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Voting System Web API terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
