using System.Security.Cryptography;
using Format.PlotterAgent;
using Microsoft.Extensions.Options;

// Проверка печати без сервера: Format.PlotterAgent.exe print-file <файл.pdf> [--printer "Имя"] [--mono] [--copies N] [--dpi N, 0 - векторы]
if (args.Length >= 2 && args[0] == "print-file")
    return PrintFile(args);

// Что плоттер сообщает о себе по SNMP: Format.PlotterAgent.exe plotter-status [адрес]
// Сколько объектов на страницах PDF: Format.PlotterAgent.exe pdf-objects <файл.pdf>
if (args.Length >= 2 && args[0] == "pdf-objects")
{
    using var pdf = new PdfDocument(File.ReadAllBytes(args[1]));
    for (var i = 0; i < pdf.PageCount; i++)
        Console.WriteLine($"Страница {i + 1}: объектов {pdf.CountObjects(i, int.MaxValue - 1)}");
    return 0;
}

if (args.Length >= 1 && args[0] == "plotter-status")
{
    var address = args.Length > 1 ? args[1] : "192.168.0.3";
    var state = await new PlotterSnmp(address, "public").GetStateAsync(CancellationToken.None);
    Console.WriteLine(state is null
        ? $"Плоттер {address} не ответил по SNMP."
        : $"Плоттер {address}: {(state.Busy ? "занят" : "свободен")}, на экране: {state.Display}");
    return state is null ? 1 : 0;
}

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    // Служба Windows запускается из System32 - настройки и ключ ищем рядом с exe
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Services.AddWindowsService(service => service.ServiceName = "FormatPlotterAgent");
builder.Services.Configure<AgentOptions>(builder.Configuration.GetSection("Agent"));
builder.Services.AddSingleton<SheetPrinter>();
builder.Services.AddHostedService<PlotterWorker>();

builder.Services
    .AddHttpClient<ServerClient>((services, http) =>
    {
        var agent = services.GetRequiredService<IOptions<AgentOptions>>().Value;
        if (string.IsNullOrWhiteSpace(agent.ServerUrl))
            throw new InvalidOperationException("Не указан адрес сайта: Agent:ServerUrl в appsettings.json.");

        http.BaseAddress = new Uri(agent.ServerUrl.TrimEnd('/') + "/");
        http.Timeout = TimeSpan.FromMinutes(10);
        http.DefaultRequestHeaders.Add(ServerClient.KeyHeader, ReadKey(agent));
    })
    .ConfigurePrimaryHttpMessageHandler(services =>
    {
        var thumbprint = services.GetRequiredService<IOptions<AgentOptions>>().Value.CertificateThumbprint
            .Replace(" ", "").Replace(":", "");

        var handler = new HttpClientHandler();
        if (thumbprint.Length > 0)
        {
            // Самоподписанный сертификат сайта: доверяем ровно ему, по отпечатку
            handler.ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                certificate is not null &&
                string.Equals(certificate.GetCertHashString(HashAlgorithmName.SHA256),
                    thumbprint, StringComparison.OrdinalIgnoreCase);
        }

        return handler;
    });

builder.Build().Run();
return 0;

static string ReadKey(AgentOptions agent)
{
    if (!string.IsNullOrWhiteSpace(agent.Key))
        return agent.Key.Trim();

    var path = Path.IsPathRooted(agent.KeyFile) ? agent.KeyFile : Path.Combine(AppContext.BaseDirectory, agent.KeyFile);
    if (!File.Exists(path))
        throw new InvalidOperationException($"Нет ключа службы: положите его в {path} (PlotterAgent__Key с сервера).");

    return File.ReadAllText(path).Trim();
}

static int PrintFile(string[] args)
{
    var options = new AgentOptions();
    var copies = 1;
    var monochrome = false;

    for (var i = 2; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--printer": options.PrinterName = args[++i]; break;
            case "--mono": monochrome = true; break;
            case "--copies": copies = int.Parse(args[++i]); break;
            case "--dpi": options.RasterDpi = int.Parse(args[++i]); break;
        }
    }

    using var loggers = LoggerFactory.Create(logging => logging.AddSimpleConsole());
    var printer = new SheetPrinter(Options.Create(options), loggers.CreateLogger<SheetPrinter>());
    var jobId = printer.Print(Path.GetFullPath(args[1]), $"Format test: {Path.GetFileName(args[1])}", copies, monochrome);

    Console.WriteLine(jobId is null
        ? "Отправлено в очередь Windows, но задание в ней не найдено."
        : $"Отправлено в очередь Windows, задание {jobId}.");
    return 0;
}

