using System.Net;
using System.Net.Http.Json;

namespace Format.PlotterAgent;

/// <summary>Лист с сервера (см. AgentEndpoints в сервисе печати).</summary>
public sealed record AgentJob(Guid Id, string Name, int Copies, bool Monochrome);

public sealed record AgentJobReply(bool Cancelled);

/// <summary>Адреса сервиса печати для службы: /api/print/agent/...</summary>
public sealed class ServerClient(HttpClient http)
{
    public const string KeyHeader = "X-Agent-Key";

    /// <summary>Забрать следующий лист. null - листов нет.</summary>
    public async Task<AgentJob?> TakeNextAsync(CancellationToken ct)
    {
        using var response = await http.PostAsync("api/print/agent/jobs/next", content: null, ct);
        EnsureSuccess(response);

        return response.StatusCode == HttpStatusCode.NoContent
            ? null
            : await response.Content.ReadFromJsonAsync<AgentJob>(ct);
    }

    public async Task DownloadAsync(Guid jobId, string path, CancellationToken ct)
    {
        using var response = await http.GetAsync($"api/print/agent/jobs/{jobId}/file", HttpCompletionOption.ResponseHeadersRead, ct);
        EnsureSuccess(response);

        await using var file = File.Create(path);
        await response.Content.CopyToAsync(file, ct);
    }

    /// <summary>Сообщить о листе: printing / completed / failed. Возвращает, не отменили ли заказ.</summary>
    public async Task<AgentJobReply> ReportAsync(Guid jobId, string state, string? message, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync($"api/print/agent/jobs/{jobId}/state", new { state, message }, ct);

        // Лист пропал с сервера (заказ удалили) - печатать его больше незачем
        if (response.StatusCode == HttpStatusCode.NotFound)
            return new AgentJobReply(Cancelled: true);

        EnsureSuccess(response);
        return await response.Content.ReadFromJsonAsync<AgentJobReply>(ct) ?? new AgentJobReply(false);
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new HttpRequestException("Сервер не принял ключ службы: проверьте agent.key (PlotterAgent__Key на сервере).");

        response.EnsureSuccessStatusCode();
    }
}
