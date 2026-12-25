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

    /// <summary>
    /// Адрес плоттера для SNMP (только чтение). По нему служба узнаёт, допечатан ли последний лист: Windows
    /// отдаёт задание плоттеру за секунды, а печатается оно дольше. Пусто - не ждать плоттер.
    /// </summary>
    public string PlotterAddress { get; set; } = "";

    public string SnmpCommunity { get; set; } = "public";

    /// <summary>
    /// Тексты на экране плоттера, когда он свободен, через «;». Другой текст (например, «нет бумаги») значит,
    /// что плоттер ждёт оператора. Пусто - не сверять экран.
    /// </summary>
    public string ReadyDisplay { get; set; } = "Ready to print.;Sleeping.";

    /// <summary>Сколько плоттер должен простоять свободным, чтобы лист считался допечатанным.</summary>
    public TimeSpan IdleConfirm { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Если плоттер так и не взялся за лист (не стал занятым) за это время - считаем, что лист вышел.</summary>
    public TimeSpan StartTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Сколько листов держать в очереди Windows сразу. Плоттер берёт их подряд, без прочистки головки
    /// между листами. 1 - по одному листу, как раньше.
    /// </summary>
    public int MaxInFlight { get; set; } = 10;

    /// <summary>
    /// Разрешение, с которым служба сама превращает тяжёлый лист в картинку перед отправкой в драйвер.
    /// Чертежи из AutoCAD с SHX-текстом - десятки тысяч линий: векторами драйвер Canon обрабатывает их
    /// минутами и оставляет в очереди Windows зависшее задание. 0 - всегда векторами.
    /// </summary>
    public int RasterDpi { get; set; } = 300;

    /// <summary>Сколько объектов на странице ещё печатать векторами; больше - картинкой (<see cref="RasterDpi"/>).</summary>
    public int VectorObjectLimit { get; set; } = 1000;

    /// <summary>Папка для скачанных листов. Пусто - %ProgramData%\Format\PlotterAgent.</summary>
    public string WorkDirectory { get; set; } = "";
}
