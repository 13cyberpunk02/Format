using System.Text.Json.Serialization;
using Format.Layout;
using Format.Print.Api.Composition;
using Format.Print.Api.Cups;
using Format.Print.Api.Data;
using Format.Print.Api.Printing;
using Format.Print.Api.Storage;
using Format.Security;
using Format.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.AddFormatDefaults();

builder.Services.AddOpenApi();

builder.Services.AddFormatAuthentication(builder.Configuration);
builder.Services.AddHttpContextAccessor();

builder.Services.AddDbContext<PrintDbContext>(options =>
    options
        .UseNpgsql(builder.Configuration.GetConnectionString("Print"))
        .UseSnakeCaseNamingConvention());

builder.Services.Configure<SpoolOptions>(builder.Configuration.GetSection("Spool"));
builder.Services.AddSingleton<Spool>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Раскладка
builder.Services.AddSingleton(builder.Configuration.GetSection("Plotter").Get<PlotterSettings>() ?? new PlotterSettings());
builder.Services.AddSingleton<LayoutPlanner>();
builder.Services.AddSingleton<SheetComposer>();
builder.Services.AddSingleton<DocumentMerger>();
builder.Services.AddSingleton<DrawingFitter>();
builder.Services.AddScoped<OrderProcessor>();
builder.Services.AddHostedService<PrintQueueWorker>();
builder.Services.AddScoped<JobTracker>();
builder.Services.AddHostedService<JobTrackingWorker>();
builder.Services.AddScoped<SpoolCleaner>();
builder.Services.AddHostedService<SpoolCleanupWorker>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<PrinterStatusService>();
builder.Services.Configure<PlotterAgentOptions>(builder.Configuration.GetSection("PlotterAgent"));
builder.Services.AddSingleton<PlotterAgentPresence>();
builder.Services.Configure<PickupOptions>(builder.Configuration.GetSection("Pickup"));

// Сервис хранения - от имени пользователя
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
builder.Services.AddTransient<ForwardUserTokenHandler>();
builder.Services
    .AddHttpClient<StorageClient>((services, http) =>
    {
        var storage = services.GetRequiredService<IOptions<StorageOptions>>().Value;
        http.BaseAddress = new Uri(storage.BaseUrl);
    })
    .AddHttpMessageHandler<ForwardUserTokenHandler>();

builder.Services.Configure<CupsOptions>(builder.Configuration.GetSection("Cups"));

builder.Services.AddHttpClient<CupsClient>((services, http) =>
{
    var cups = services.GetRequiredService<IOptions<CupsOptions>>().Value;
    http.BaseAddress = new Uri(cups.BaseUrl);
    http.Timeout = TimeSpan.FromMinutes(5);
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Язык сообщений об ошибках - из заголовка Accept-Language, который ставит интерфейс
app.Use((context, next) =>
{
    Lang.Use(context.Request.Headers.AcceptLanguage);
    return next();
});

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapPrintEndpoints();
app.MapStatusEndpoints();
app.MapAgentEndpoints();

await app.MigrateDatabaseAsync<PrintDbContext>();
app.Run();