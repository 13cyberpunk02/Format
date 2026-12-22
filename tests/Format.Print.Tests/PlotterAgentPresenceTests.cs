using Format.Print.Api.Printing;
using Microsoft.Extensions.Options;

namespace Format.Print.Tests;

public class PlotterAgentPresenceTests
{
    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static (PlotterAgentPresence Presence, ManualTime Time) Create(string key = "secret-key")
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new PlotterAgentOptions { Key = key, OfflineAfter = TimeSpan.FromMinutes(1) });
        return (new PlotterAgentPresence(time, options), time);
    }

    [Fact]
    public void Only_the_configured_key_is_accepted()
    {
        var (presence, _) = Create();

        Assert.True(presence.IsValidKey("secret-key"));
        Assert.False(presence.IsValidKey("secret-kez"));
        Assert.False(presence.IsValidKey(""));
        Assert.False(presence.IsValidKey(null));
    }

    [Fact]
    public void Empty_key_in_settings_lets_nobody_in()
    {
        var (presence, _) = Create(key: "");

        Assert.False(presence.IsValidKey(""));
        Assert.False(presence.IsValidKey("anything"));
    }

    [Fact]
    public void Agent_is_offline_until_it_calls_and_again_after_a_minute_of_silence()
    {
        var (presence, time) = Create();
        Assert.False(presence.IsOnline);

        presence.Touch();
        Assert.True(presence.IsOnline);

        time.Now += TimeSpan.FromSeconds(59);
        Assert.True(presence.IsOnline);

        time.Now += TimeSpan.FromSeconds(2);
        Assert.False(presence.IsOnline);
    }
}
