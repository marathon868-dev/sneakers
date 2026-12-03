using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SneakerStore.Data;
using SneakerStore.Services;

var builder = WebApplication.CreateBuilder(args);

var culture = new CultureInfo("ru-RU");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var connectionStrings = builder.Configuration.GetSection("ConnectionStrings");
var postgresConnection = connectionStrings["Postgres"] ??
    "Host=localhost;Port=5432;Database=sneakerstore;Username=postgres;Password=postgres";
var sqliteConnection = connectionStrings["Sqlite"] ?? "Data Source=App_Data/sneakerstore.db";
var providerSetting = builder.Configuration["Database:Provider"] ?? "Auto";

static bool CanConnectToPostgres(string connectionString)
{
    try
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Database = "postgres",
            Timeout = 2,
            CommandTimeout = 2
        };

        using var connection = new NpgsqlConnection(builder.ConnectionString);
        connection.Open();
        return true;
    }
    catch
    {
        return false;
    }
}

var usePostgres = providerSetting.Equals("Postgres", StringComparison.OrdinalIgnoreCase) ||
    (providerSetting.Equals("Auto", StringComparison.OrdinalIgnoreCase) && CanConnectToPostgres(postgresConnection));

if (!usePostgres)
{
    var sqlitePath = sqliteConnection.Replace("Data Source=", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
    var directory = Path.GetDirectoryName(Path.GetFullPath(sqlitePath));
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (usePostgres)
    {
        options.UseNpgsql(postgresConnection);
    }
    else
    {
        options.UseSqlite(sqliteConnection);
    }
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromDays(7);
    options.Cookie.Name = "sneakerstore.session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "sneakerstore.auth";
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<DataSeeder>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
}
else
{
    app.UseDeveloperExceptionPage();
}

app.UseStatusCodePagesWithReExecute("/status-code", "?code={0}");
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var seeder = scope.ServiceProvider.GetRequiredService<DataSeeder>();
        await seeder.SeedAsync();
        logger.LogInformation("Хранилище данных: {Provider}", usePostgres ? "PostgreSQL" : "SQLite (резервный режим)");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Не удалось подготовить базу данных при запуске.");
    }
}

app.Run();
