using Format.Print.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Format.Print.Api.Printing;

/// <summary>Лист, который служба на ПК должна напечатать.</summary>
public sealed record AgentJobDto(Guid Id, string Name, int Copies, bool Monochrome);

/// <summary>
/// Что служба сообщает о листе: printing (с сообщением драйвера, например «Нет бумаги»),
/// completed или failed (с причиной).
/// </summary>
public sealed record AgentJobReport(string State, string? Message);

/// <summary>Ответ на сообщение о листе: true - заказ отменили, печать нужно остановить.</summary>
public sealed record AgentJobReply(bool Cancelled);

/// <summary>
/// Адреса для службы печати на ПК с драйвером Canon. Пользовательского входа нет:
/// служба передаёт общий ключ в заголовке X-Agent-Key.
/// </summary>
public static class AgentEndpoints
{
    public const string KeyHeader = "X-Agent-Key";

    public static IEndpointRouteBuilder MapAgentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/print/agent")
            .AllowAnonymous()
            .AddEndpointFilter(async (context, next) =>
            {
                var http = context.HttpContext;
                var presence = http.RequestServices.GetRequiredService<PlotterAgentPresence>();

                if (!presence.IsValidKey(http.Request.Headers[KeyHeader]))
                    return Results.Unauthorized();

                presence.Touch();
                return await next(context);
            });

        group.MapPost("/jobs/next", TakeNext);
        group.MapGet("/jobs/{id:guid}/file", GetFile);
        group.MapPost("/jobs/{id:guid}/state", Report);

        return app;
    }

    /// <summary>Забрать самый старый лист, который ждёт ПК. 204 - ждущих листов нет.</summary>
    private static async Task<IResult> TakeNext(
        PrintDbContext db, TimeProvider time, ILogger<PlotterAgentPresence> logger, CancellationToken ct)
    {
        var now = time.GetUtcNow();

        // Условный UPDATE: лист достаётся одному опросу, даже если их пришло два сразу
        var ids = await db.Database.SqlQuery<Guid>($"""
            UPDATE jobs
            SET agent_taken_at = {now}
            WHERE id = (
                SELECT id FROM jobs
                WHERE status = 'Pending' AND sheet_file IS NOT NULL AND agent_taken_at IS NULL
                ORDER BY created_at
                FOR UPDATE SKIP LOCKED
                LIMIT 1)
            RETURNING id AS "Value"
            """).ToListAsync(ct);

        if (ids.Count == 0)
            return Results.NoContent();

        var job = await db.Jobs.AsNoTracking().FirstAsync(j => j.Id == ids[0], ct);
        var order = await db.Orders.AsNoTracking()
            .Where(o => o.Id == job.OrderId)
            .Select(o => new { o.Number, o.Monochrome })
            .FirstAsync(ct);

        logger.LogInformation("Лист {JobId} заказа ПЧ-{Number} забран службой на ПК", job.Id, order.Number);

        return Results.Ok(new AgentJobDto(job.Id, $"ПЧ-{order.Number}: {job.Description}", job.Copies, order.Monochrome));
    }

    private static async Task<IResult> GetFile(Guid id, PrintDbContext db, Spool spool, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, ct);

        if (job is not { SheetFile: not null, AgentTakenAt: not null, Status: JobStatus.Pending })
            return Results.NotFound();

        var path = Path.Combine(spool.OrderDirectory(job.OrderId), job.SheetFile);
        return File.Exists(path)
            ? Results.File(path, "application/pdf", enableRangeProcessing: false)
            : Results.NotFound();
    }

    private static async Task<IResult> Report(
        Guid id,
        AgentJobReport report,
        PrintDbContext db,
        Spool spool,
        TimeProvider time,
        ILogger<PlotterAgentPresence> logger,
        CancellationToken ct)
    {
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == id && j.SheetFile != null, ct);
        if (job is null)
            return Results.NotFound();

        // Заказ отменили или лист уже закрыт по тайм-ауту - служба должна остановиться
        if (job.Status != JobStatus.Pending)
            return Results.Ok(new AgentJobReply(Cancelled: job.Status == JobStatus.Cancelled));

        var message = string.IsNullOrWhiteSpace(report.Message) ? null : Truncate(report.Message.Trim(), 450);

        switch (report.State)
        {
            case "printing":
                // Служба на связи и лист у неё: отодвигаем тайм-аут, сколько бы ни шла печать
                job.AgentTakenAt = time.GetUtcNow();
                job.StateMessage = message;
                break;

            case "completed":
                job.Status = JobStatus.Completed;
                job.CompletedAt = time.GetUtcNow();
                job.StateMessage = null;
                break;

            case "failed":
                job.Status = JobStatus.Failed;
                job.CompletedAt = time.GetUtcNow();
                job.StateMessage = null;
                job.Error = $"Печать на ПК плоттера не удалась: {message ?? "причина не указана"}";
                break;

            default:
                return Results.BadRequest();
        }

        await db.SaveChangesAsync(ct);

        if (job.Status != JobStatus.Pending)
        {
            logger.LogInformation("Лист {JobId}: {State} {Message}", job.Id, report.State, message);

            if (job.Status == JobStatus.Completed)
            {
                var path = Path.Combine(spool.OrderDirectory(job.OrderId), job.SheetFile!);
                File.Delete(path);
            }
        }

        return Results.Ok(new AgentJobReply(Cancelled: false));
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];
}
