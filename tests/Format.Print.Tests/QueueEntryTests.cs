using Format.Print.Api.Data;
using Format.Print.Api.Printing;

namespace Format.Print.Tests;

public class QueueEntryTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();

    private static PrintOrder Order(OrderStatus status, params PrintJob[] jobs) => new()
    {
        Id = Guid.NewGuid(),
        Number = 1005,
        Status = status,
        Title = "Генплан, секретный корпус",
        CreatedById = Owner,
        CreatedByName = "Иванов Иван",
        CreatedByDepartment = "Отдел генплана",
        CreatedAt = DateTimeOffset.UtcNow,
        SheetCount = 7,
        OfficeJobCount = 2,
        TotalRollLengthMm = 5400,
        Jobs = [.. jobs],
    };

    private static PrintJob Job(string printer, JobStatus status, int copies = 1) => new()
    {
        Id = Guid.NewGuid(),
        Key = Guid.NewGuid().ToString(),
        Printer = printer,
        Description = "Лист",
        Copies = copies,
        Status = status,
    };

    [Fact]
    public void Someone_elses_order_shows_who_and_how_much_but_not_what()
    {
        var entry = QueueEntryDto.From(Order(OrderStatus.Queued), Stranger);

        Assert.False(entry.IsMine);
        Assert.Equal("Иванов Иван", entry.CreatedByName);
        Assert.Equal("Отдел генплана", entry.CreatedByDepartment);
        Assert.Equal(1005, entry.Number);

        // Ни названия, ни идентификатора: по этим данным чужой заказ нельзя открыть или отменить
        Assert.Null(entry.Title);
        Assert.Null(entry.OrderId);
    }

    [Fact]
    public void Own_order_can_be_opened()
    {
        var order = Order(OrderStatus.Queued);
        var entry = QueueEntryDto.From(order, Owner);

        Assert.True(entry.IsMine);
        Assert.Equal(order.Id, entry.OrderId);
        Assert.Equal(order.Title, entry.Title);
    }

    [Theory]
    [InlineData(OrderStatus.Queued)]
    [InlineData(OrderStatus.Processing)]
    public void Order_not_yet_sent_counts_planned_work(OrderStatus status)
    {
        var entry = QueueEntryDto.From(Order(status), Stranger);

        Assert.Equal(7, entry.PlotterSheetsLeft);
        Assert.Equal(2, entry.OfficeJobsLeft);
    }

    [Fact]
    public void Printing_order_counts_only_what_is_still_in_printer_queues()
    {
        var order = Order(
            OrderStatus.Printing,
            Job("plotter", JobStatus.Completed, copies: 3),
            Job("plotter", JobStatus.Pending, copies: 2),
            Job("plotter", JobStatus.Pending),
            Job("office", JobStatus.Completed),
            Job("office", JobStatus.Pending, copies: 5),
            Job("plotter", JobStatus.Replaced, copies: 4));

        var entry = QueueEntryDto.From(order, Stranger);

        // Листы плоттера считаем с копиями, документы офисного принтера - штуками
        Assert.Equal(3, entry.PlotterSheetsLeft);
        Assert.Equal(1, entry.OfficeJobsLeft);
    }

    [Fact]
    public void Order_already_finished_on_one_printer_leaves_its_queue()
    {
        var order = Order(
            OrderStatus.Printing,
            Job("office", JobStatus.Completed),
            Job("plotter", JobStatus.Pending));

        var entry = QueueEntryDto.From(order, Stranger);

        Assert.Equal(0, entry.OfficeJobsLeft);
        Assert.Equal(1, entry.PlotterSheetsLeft);
    }
}
