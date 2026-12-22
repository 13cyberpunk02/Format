using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Format.Print.Api.Printing;

/// <summary>
/// Печать плоттера через службу на ПК с драйвером Canon (см. src/Agents/Format.PlotterAgent).
/// Сервис не отправляет листы плоттера в CUPS, а держит их в спуле, пока служба их не заберёт.
/// </summary>
public sealed class PlotterAgentOptions
{
    /// <summary>true - листы плоттера печатает служба на ПК, false - CUPS (HP-GL/2).</summary>
    public bool Enabled { get; set; }

    /// <summary>Общий ключ службы: она передаёт его в заголовке X-Agent-Key. Docker-секрет PlotterAgent__Key.</summary>
    public string Key { get; set; } = "";

    /// <summary>Как ПК печати называется в интерфейсе.</summary>
    public string DisplayName { get; set; } = "Canon TM-300";

    /// <summary>Сколько служба может молчать, прежде чем ПК считается выключенным.</summary>
    public TimeSpan OfflineAfter { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Сколько ждать вестей о листе, который служба забрала (пока лист печатается, она сообщает о нём
    /// каждые полминуты). Дольше - лист помечается упавшим, чтобы пользователь проверил, что вышло,
    /// и при необходимости повторил. Сам повторно не печатается.
    /// </summary>
    public TimeSpan ResultTimeout { get; set; } = TimeSpan.FromHours(2);
}

/// <summary>Когда служба на ПК последний раз выходила на связь. Хранится в памяти: после перезапуска - до первого опроса.</summary>
public sealed class PlotterAgentPresence(TimeProvider time, IOptions<PlotterAgentOptions> options)
{
    private long _lastSeenTicks;

    public void Touch() => Interlocked.Exchange(ref _lastSeenTicks, time.GetUtcNow().UtcTicks);

    public DateTimeOffset? LastSeen
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastSeenTicks);
            return ticks == 0 ? null : new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }

    public bool IsOnline => LastSeen is { } seen && time.GetUtcNow() - seen <= options.Value.OfflineAfter;

    /// <summary>Ключ из запроса совпадает с настроенным. Пустой ключ в настройках не пускает никого.</summary>
    public bool IsValidKey(string? key)
    {
        var expected = options.Value.Key.Trim();
        if (expected.Length == 0 || string.IsNullOrEmpty(key))
            return false;

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(expected));
    }
}
