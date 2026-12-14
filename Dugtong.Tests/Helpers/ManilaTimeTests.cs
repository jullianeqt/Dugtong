using Dugtong.Helpers;

namespace Dugtong.Tests.Helpers;

public class ManilaTimeTests
{
    [Test]
    public void ToUtc_ReturnsUtcKind()
    {
        var manila = new DateTime(2026, 12, 14, 9, 30, 0, DateTimeKind.Unspecified);

        var utc = ManilaTime.ToUtc(manila);

        Assert.That(utc.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(utc, Is.EqualTo(new DateTime(2026, 12, 14, 1, 30, 0, DateTimeKind.Utc)));
    }

    [Test]
    public void ToManila_RoundTripsToUtc()
    {
        var utc = new DateTime(2026, 12, 14, 1, 30, 0, DateTimeKind.Utc);

        Assert.That(ManilaTime.ToUtc(ManilaTime.ToManila(utc)), Is.EqualTo(utc));
    }
}
