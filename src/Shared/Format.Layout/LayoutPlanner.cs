namespace Format.Layout;

public sealed class LayoutPlanner(PlotterSettings settings)
{
    /// <summary>
    /// Если сторона листа отличается от формата не больше чем на столько, считаем её ровно по формату:
    /// это погрешность экспорта в PDF, а не настоящее отклонение.
    /// </summary>
    public const double SnapMm = 2;

    /// <summary>
    /// Один экземпляр чертежа в раскладке. Формат задаёт правила (клеить ли, вкладывать ли),
    /// а Short и Long - сколько места лист реально займёт на рулоне.
    /// </summary>
    private readonly record struct Piece(Guid Id, DrawingFormat Format, double Short, double Long);

    public PrintPlan Plan(IEnumerable<PrintItem> items)
    {
        var officeJobs = new List<OfficeJob>();
        var sheets = new List<PlotterSheet>();
        var leftovers = new List<Piece>();

        foreach (var (piece, copies) in Normalize(items))
        {
            // Правило 1: A4 и A3 - на офисный принтер
            if (piece.Format.IsOffice)
            {
                officeJobs.Add(new OfficeJob(piece.Id, piece.Format, copies));
                continue;
            }

            EnsureFitsRoll(piece);

            var singles = copies;

            // Правило 3: дубли одного чертежа - парами на один лист
            if (CanPairDuplicates(piece))
            {
                for (var i = 0; i < copies / 2; i++)
                    sheets.Add(SideBySide(SheetKind.DuplicatePair, piece, piece));

                singles = copies % 2;
            }

            // Оставшиеся одиночные экземпляры ждут nesting
            for (var i = 0; i < singles; i++)
                leftovers.Add(piece);
        }

        // Правила 4 и 2: nesting разных чертежей, остальное - по одному листу
        sheets.AddRange(NestOrSingle(leftovers));

        return new PrintPlan(officeJobs, sheets);
    }

    /// <summary>Можно ли повернуть так, чтобы длинная сторона легла поперёк рулона.</summary>
    public bool IsRotatable(DrawingFormat format) => IsRotatable(Nominal(Guid.Empty, format));

    /// <summary>Расход рулона на один экземпляр, напечатанный отдельно.</summary>
    public double SingleCost(DrawingFormat format) => SingleCost(Nominal(Guid.Empty, format));

    private bool IsRotatable(Piece piece) => piece.Long <= settings.PrintableWidth;

    private double SingleCost(Piece piece) => (IsRotatable(piece) ? piece.Short : piece.Long) + EndMargins;

    /// <summary>Сколько добавляется к длине каждого куска рулона ради полей у краёв.</summary>
    private double EndMargins => settings.LeadMargin + settings.TrailMargin;

    private IEnumerable<PlotterSheet> NestOrSingle(List<Piece> leftovers)
    {
        // Не из белого списка - сразу на отдельные листы
        foreach (var piece in leftovers.Where(x => !CanNest(x)))
            yield return SingleSheet(piece);

        // Из белого списка - группируем по короткой стороне формата (297 и 420)
        var groups = leftovers
            .Where(CanNest)
            .GroupBy(x => x.Format.ShortSide);

        foreach (var group in groups)
        {
            // Самые длинные - первыми: соседи по списку дают максимальную экономию
            var sorted = group.OrderByDescending(x => x.Long).ToList();

            var i = 0;
            while (i < sorted.Count)
            {
                if (i + 1 < sorted.Count && ShouldNest(sorted[i], sorted[i + 1]))
                {
                    yield return SideBySide(SheetKind.Nested, sorted[i], sorted[i + 1]);
                    i += 2;
                }
                else
                {
                    yield return SingleSheet(sorted[i]);
                    i++;
                }
            }
        }
    }

    private bool CanNest(Piece piece) => piece.Format.AllowNesting && FitsSideBySide(piece, piece);

    private bool ShouldNest(Piece a, Piece b) =>
        a.Id != b.Id
        && FitsSideBySide(a, b)
        && NestingSaving(a, b) > 0;

    /// <summary>Сколько рулона экономит склейка двух чертежей по сравнению с раздельной печатью.</summary>
    private double NestingSaving(Piece a, Piece b) =>
        SingleCost(a) + SingleCost(b) - (Math.Max(a.Long, b.Long) + EndMargins);

    /// <summary>Помещаются ли два чертежа рядом, короткими сторонами поперёк рулона.</summary>
    private bool FitsSideBySide(Piece a, Piece b) =>
        a.Short + settings.Gap + b.Short <= settings.PrintableWidth;

    private bool CanPairDuplicates(Piece piece) =>
        piece.Format.AllowDuplicatePair
        && FitsSideBySide(piece, piece)
        && (!settings.PairOnlyIfSaves || piece.Long + EndMargins < 2 * SingleCost(piece));

    /// <summary>
    /// Объединяет строки заказа по чертежу: если один чертёж указан дважды, копии складываются.
    /// </summary>
    private IEnumerable<(Piece Piece, int Copies)> Normalize(IEnumerable<PrintItem> items)
    {
        foreach (var group in items.GroupBy(i => i.DrawingId))
        {
            var first = group.First();

            if (group.Any(i => i.Format != first.Format))
                throw new ArgumentException($"Чертёж {group.Key} указан в заказе с разными форматами.");

            if (group.Any(i => i.Copies < 1))
                throw new ArgumentException($"Чертёж {group.Key}: количество копий должно быть не меньше 1.");

            yield return (ToPiece(first), group.Sum(i => i.Copies));
        }
    }

    private static Piece Nominal(Guid id, DrawingFormat format) => new(id, format, format.ShortSide, format.LongSide);

    /// <summary>
    /// Место под лист - по его настоящему размеру: скан может быть заметно больше или меньше формата.
    /// Размер неизвестен - берём формат как есть.
    /// </summary>
    private Piece ToPiece(PrintItem item)
    {
        if (item.WidthMm is not { } width || item.HeightMm is not { } height)
            return Nominal(item.DrawingId, item.Format);

        // Скан с белыми полями шире печатной ширины (913 мм при 908): место - по печатной ширине, чертёж
        // печатается 1:1 по центру, а за её пределами остаются только белые поля скана
        var shortSide = Snap(Math.Min(width, height), item.Format.ShortSide);
        if (shortSide > settings.PrintableWidth && shortSide <= settings.RollWidth
            && item.Format.ShortSide <= settings.PrintableWidth)
            shortSide = settings.PrintableWidth;

        return new Piece(
            item.DrawingId,
            item.Format,
            shortSide,
            Snap(Math.Max(width, height), item.Format.LongSide));
    }

    /// <summary>Мелкое отличие от формата не считаем; настоящее - округляем вверх до целого миллиметра.</summary>
    private static double Snap(double actual, double nominal) =>
        Math.Abs(actual - nominal) <= SnapMm ? nominal : Math.Ceiling(actual);

    private void EnsureFitsRoll(Piece piece)
    {
        if (piece.Short > settings.PrintableWidth)
            throw new InvalidOperationException(
                $"Лист формата {piece.Format.Name} ({piece.Short:0}×{piece.Long:0} мм) не помещается на рулон. " +
                "Он должен был быть отклонён при загрузке.");
    }

    private PlotterSheet SingleSheet(Piece piece)
    {
        var rotate = IsRotatable(piece);

        // Повёрнут: длинная сторона поперёк рулона, короткая вдоль
        var width = rotate ? piece.Long : piece.Short;
        var length = rotate ? piece.Short : piece.Long;

        var x = (settings.RollWidth - width) / 2;

        return new PlotterSheet(
            settings.RollWidth,
            length + EndMargins,
            rotate ? SheetKind.Rotated : SheetKind.Single,
            [new Placement(piece.Id, piece.Format, x, settings.LeadMargin, width, length)]);
    }

    /// <summary>
    /// Два чертежа в книжной ориентации, короткими сторонами рядом.
    /// Длина листа - по более длинному; более короткий центрируется по длине.
    /// </summary>
    private PlotterSheet SideBySide(SheetKind kind, Piece left, Piece right)
    {
        var contentLength = Math.Max(left.Long, right.Long);
        var usedWidth = left.Short + settings.Gap + right.Short;
        var x0 = (settings.RollWidth - usedWidth) / 2;

        return new PlotterSheet(settings.RollWidth, contentLength + EndMargins, kind,
        [
            new Placement(left.Id, left.Format,
                X: x0,
                Y: settings.LeadMargin + (contentLength - left.Long) / 2,
                Width: left.Short,
                Height: left.Long),

            new Placement(right.Id, right.Format,
                X: x0 + left.Short + settings.Gap,
                Y: settings.LeadMargin + (contentLength - right.Long) / 2,
                Width: right.Short,
                Height: right.Long),
        ]);
    }
}
