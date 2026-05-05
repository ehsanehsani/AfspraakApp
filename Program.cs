using AfspraakApp.Api;
using AfspraakApp.Data;
using AfspraakApp.Models;
using AfspraakApp.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "Data");
Directory.CreateDirectory(dataDir);
var dbPath = Path.Combine(dataDir, "afspraken.db");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AppointmentService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.SlidingExpiration = true;
        // So /api/* returns JSON 401/403 instead of redirecting to the login page (Swagger + Postman).
        options.Events.OnRedirectToLogin = async ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { fout = "Niet ingelogd. Gebruik POST /api/authenticatie/login." });
                return;
            }

            ctx.Response.Redirect(ctx.RedirectUri);
        };
        options.Events.OnRedirectToAccessDenied = async ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { fout = "Geen rechten voor deze API." });
                return;
            }

            ctx.Response.Redirect(ctx.RedirectUri);
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole(Roles.Admin));
});

builder.Services.AddRazorPages();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Afspraak API",
        Version = "v1",
        Description = """
            Nederlandse URL-paden. **Swagger** blijft beschikbaar op `/swagger` (ook uitgelogd).

            **Inloggen voor API:** `POST /api/authenticatie/login` — daarna gebruikt de browser (en Swagger 'Try it out') de sessie-cookie.

            **Lezen (overzicht):** `GET /api/afspraken` — **eigen** afspraken (patient/arts) of **alle** afspraken (ingelogd als **admin**). Verder: `GET /api/afspraken/alles` (zelfde als admin op `/afspraken`), `GET /api/afspraken/dokter/{id}` (publiek), `GET /api/dokters/{id}/afspraken`, `GET /api/afspraken/patient/{patientId}`, `GET /api/afspraken/een/{id}`, `GET /api/patienten` (admin).
            """,
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    await DbInitializer.InitializeAsync(db, app.Configuration, logger);
}

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Afspraak API v1");
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapDutchApi();

app.Run();
