using Dugtong.Helpers;

namespace Dugtong.Tests.Helpers;

public class ManilaTimeTests
{
    [Fact]
    public void ToUtc_ReturnsUtcKind_SoNpgsqlCanWriteTimestampTz()
    {
        var manila = new DateTime(2026, 12, 14, 9, 30, 0, DateTimeKind.Unspecified);

        var utc = ManilaTime.ToUtc(manila);

        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(new DateTime(2026, 12, 14, 1, 30, 0, DateTimeKind.Utc), utc);
    }

    [Fact]
    public void ToManila_RoundTripsToUtc()
    {
        var utc = new DateTime(2026, 12, 14, 1, 30, 0, DateTimeKind.Utc);

        Assert.Equal(utc, ManilaTime.ToUtc(ManilaTime.ToManila(utc)));
    }
}
