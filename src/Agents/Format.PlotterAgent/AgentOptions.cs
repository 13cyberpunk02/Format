namespace Format.PlotterAgent;

public sealed class AgentOptions
{
    /// <summary>Адрес сайта, например https://192.168.0.10/. Слеш в конце не обязателен.</summary>
    public string ServerUrl { get; set; } = "";

    /// <summary>
    /// SHA-256 отпечаток сертификата сайта (hex, без пробелов). Нужен для самоподписанного сертификата
    /// из deploy/certs: служба доверяет ровно этому сертификату. Пусто - обычная проверка Windows.
    /// </summary>
    public string CertificateThumbprint { get; set; } = "";

    /// <summary>Ключ службы - содержимое deploy/secrets/PlotterAgent__Key на сервере.</summary>
    public string Key { get; set; } = "";

    /// <summary>Файл с ключом, если ключ не задан прямо. Относительный путь - от папки службы.</summary>
    public string KeyFile { get; set; } = "agent.key";

    /// <summary>Имя принтера в Windows.</summary>
    public string PrinterName { get; set; } = "Canon TM-300";

    /// <summary>Ширина рулона для драйвера: вариант JobRollWidth из его настроек.</summary>
    public string RollWidth { get; set; } = "Roll36inch";

    /// <summary>Как часто спрашивать сервер о новых листах.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Как часто сообщать серверу о листе, пока он в очереди Windows.</summary>
    public TimeSpan ReportInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Папка для скачанных листов. Пусто - %ProgramData%\Format\PlotterAgent.</summary>
    public string WorkDirectory { get; set; } = "";
}
