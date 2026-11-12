using System.Security.Cryptography;
using System.Text;
using Format.Layout;

namespace Format.Print.Api.Printing;

/// <summary>
/// Листы, которые уходят на офисный принтер одним заданием - одним многостраничным документом.
///
/// Зачем: если каждый лист отправлять отдельным заданием, принтер печатает их как отдельные документы.
/// Тогда две копии выходят стопкой «1, 1, 2, 2…» вместо «1, 2… 1, 2…», а между листами может
/// вклиниться чужое задание. Одним документом листы идут подряд, в своём порядке и с разбором по копиям.
/// </summary>
public sealed record OfficeBatch(DrawingFormat Format, int Copies, IReadOnlyList<OfficeJob> Pages)
{
    /// <summary>
    /// По этому ключу повтор заказа узнаёт уже отправленное.
    /// Один лист - ключ прежнего вида, чтобы заказы, созданные до объединения, повторялись как раньше.
    /// </summary>
    public string Key => Pages.Count == 1
        ? PageKey(Pages[0].DrawingId)
        : $"office:{Format.Name}:{Copies}:{Pages.Count}:{Fingerprint()}";

    public static string PageKey(Guid drawingId) => $"office:{drawingId}";

    /// <summary>
    /// Собрать листы в задания: подряд идущие листы одного формата с одинаковым числом копий - вместе.
    /// Порядок листов не меняется. Листы из already (уже напечатанные по отдельности) пропускаются.
    /// </summary>
    public static IReadOnlyList<OfficeBatch> Group(
        IEnumerable<OfficeJob> jobs, IReadOnlySet<string>? alreadySentPages = null)
    {
        var batches = new List<OfficeBatch>();
        var current = new List<OfficeJob>();

        foreach (var job in jobs)
        {
            if (alreadySentPages?.Contains(PageKey(job.DrawingId)) == true)
                continue;

            if (current.Count > 0 && (current[0].Format != job.Format || current[0].Copies != job.Copies))
            {
                batches.Add(new OfficeBatch(current[0].Format, current[0].Copies, current));
                current = [];
            }

            current.Add(job);
        }

        if (current.Count > 0)
            batches.Add(new OfficeBatch(current[0].Format, current[0].Copies, current));

        return batches;
    }

    /// <summary>Короткий отпечаток состава и порядка листов: сами идентификаторы в ключ не поместятся.</summary>
    private string Fingerprint()
    {
        var ids = string.Join(',', Pages.Select(p => p.DrawingId.ToString("N")));
        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(ids)))[..24];
    }
}
