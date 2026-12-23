using System.Net.Sockets;
using System.Text;

namespace Format.PlotterAgent;

/// <summary>Что плоттер сообщает о себе: занят ли он и что написано у него на экране.</summary>
/// <param name="Busy">true - печатает или разогревается (hrPrinterStatus printing или warmup).</param>
/// <param name="Display">Текст на экране плоттера, например «Ready to print.».</param>
public sealed record PlotterState(bool Busy, string? Display);

/// <summary>
/// Состояние плоттера по SNMP v1 (только чтение): hrPrinterStatus из HOST-RESOURCES-MIB и первая строка
/// экрана из Printer MIB. Windows отдаёт задание плоттеру за пару секунд, а дальше лист ждёт во внутренней
/// очереди плоттера - узнать, допечатан ли он, можно только у самого плоттера.
/// </summary>
public sealed class PlotterSnmp(string host, string community)
{
    private const string PrinterStatusOid = "1.3.6.1.2.1.25.3.5.1.1.1";
    private const string DisplayOid = "1.3.6.1.2.1.43.16.5.1.2.1.1";
    // hrPrinterStatus: 1 other (у TM-300 - спящий режим), 3 idle, 4 printing, 5 warmup
    private const int Printing = 4, Warmup = 5;

    /// <summary>Спросить плоттер. null - не ответил.</summary>
    public async Task<PlotterState?> GetStateAsync(CancellationToken ct)
    {
        try
        {
            using var udp = new UdpClient();
            udp.Connect(host, 161);
            await udp.SendAsync(BuildGet(community, [PrinterStatusOid, DisplayOid]), ct);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            var reply = await udp.ReceiveAsync(timeout.Token);

            var values = ParseValues(reply.Buffer);
            if (values.Count < 2 || values[0] is not int status)
                return null;

            return new PlotterState(status is Printing or Warmup, (values[1] as string)?.Trim());
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    // --- Минимальный BER для одного GET-запроса ---

    private static byte[] BuildGet(string community, IEnumerable<string> oids)
    {
        var bindings = Sequence(0x30, oids.Select(o => Sequence(0x30, Oid(o), [0x05, 0x00])).ToArray());
        var pdu = Sequence(0xA0, Integer(1), Integer(0), Integer(0), bindings);
        return Sequence(0x30, Integer(0), Tlv(0x04, Encoding.ASCII.GetBytes(community)), pdu);
    }

    private static byte[] Sequence(byte tag, params byte[][] parts) => Tlv(tag, parts.SelectMany(p => p).ToArray());

    private static byte[] Integer(int value)
    {
        var bytes = new List<byte>();
        do { bytes.Insert(0, (byte)(value & 0xFF)); value >>= 8; } while (value > 0);
        if ((bytes[0] & 0x80) != 0) bytes.Insert(0, 0);
        return Tlv(0x02, [.. bytes]);
    }

    private static byte[] Oid(string oid)
    {
        var parts = oid.Split('.').Select(int.Parse).ToArray();
        var bytes = new List<byte> { (byte)(40 * parts[0] + parts[1]) };
        foreach (var part in parts.Skip(2))
        {
            var chunk = new List<byte> { (byte)(part & 0x7F) };
            for (var v = part >> 7; v > 0; v >>= 7)
                chunk.Insert(0, (byte)((v & 0x7F) | 0x80));
            bytes.AddRange(chunk);
        }
        return Tlv(0x06, [.. bytes]);
    }

    private static byte[] Tlv(byte tag, byte[] value)
    {
        var length = value.Length switch
        {
            < 0x80 => new[] { (byte)value.Length },
            < 0x100 => [0x81, (byte)value.Length],
            _ => [0x82, (byte)(value.Length >> 8), (byte)value.Length],
        };
        return [tag, .. length, .. value];
    }

    /// <summary>Значения привязок «OID = значение» по порядку: int для целых, string для строк.</summary>
    private static List<object> ParseValues(byte[] buffer)
    {
        var values = new List<object>();
        Walk(buffer, 0, buffer.Length, values);
        return values;
    }

    private static void Walk(byte[] buffer, int offset, int end, List<object> values)
    {
        var children = new List<(byte Tag, int Start, int Stop)>();
        while (offset < end)
        {
            var tag = buffer[offset];
            int length = buffer[offset + 1], header = 2;
            if ((length & 0x80) != 0)
            {
                var count = length & 0x7F;
                length = 0;
                for (var i = 0; i < count; i++)
                    length = length * 256 + buffer[offset + 2 + i];
                header = 2 + count;
            }

            var start = offset + header;
            var stop = Math.Min(start + length, end);
            children.Add((tag, start, stop));
            offset = stop;
        }

        // Привязка: ровно два элемента, первый - OID
        if (children.Count == 2 && children[0].Tag == 0x06)
        {
            var (tag, start, stop) = children[1];
            if (tag == 0x02)
            {
                var number = 0;
                for (var i = start; i < stop; i++)
                    number = number * 256 + buffer[i];
                values.Add(number);
            }
            else if (tag == 0x04)
            {
                values.Add(Encoding.UTF8.GetString(buffer, start, stop - start));
            }
            return;
        }

        foreach (var (tag, start, stop) in children)
        {
            if (tag is 0x30 or 0xA2)
                Walk(buffer, start, stop, values);
        }
    }
}
