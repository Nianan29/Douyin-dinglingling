using DouyinMonitor.RecognitionEngine;

namespace DouyinMonitor.UnitTests;

public class FalsePositiveFilterTests
{
    [Fact]
    public void NewAlert_NotInCooldown()
    {
        var filter = new FalsePositiveFilter(cooldownSeconds: 300);
        Assert.False(filter.IsInCooldown("test_alert"));
    }

    [Fact]
    public void AfterRecording_IsInCooldown()
    {
        var filter = new FalsePositiveFilter(cooldownSeconds: 300);
        filter.RecordAlert("test_alert");
        Assert.True(filter.IsInCooldown("test_alert"));
    }

    [Fact]
    public void DifferentAlertTypes_IndependentCooldowns()
    {
        var filter = new FalsePositiveFilter(cooldownSeconds: 300);
        filter.RecordAlert("alert_a");
        Assert.True(filter.IsInCooldown("alert_a"));
        Assert.False(filter.IsInCooldown("alert_b"));
    }

    [Fact]
    public void UnknownAlert_RemainingCooldownIsZero()
    {
        var filter = new FalsePositiveFilter();
        Assert.Equal(0, filter.GetRemainingCooldown("nonexistent"));
    }

    [Fact]
    public void GetRemainingCooldown_ReturnsPositiveValue()
    {
        var filter = new FalsePositiveFilter(cooldownSeconds: 300);
        filter.RecordAlert("test_alert");

        var remaining = filter.GetRemainingCooldown("test_alert");
        Assert.True(remaining > 0);
        Assert.True(remaining <= 300);
    }

    [Fact]
    public void ResetAll_ClearsCooldowns()
    {
        var filter = new FalsePositiveFilter(cooldownSeconds: 300);
        filter.RecordAlert("test_alert");
        Assert.True(filter.IsInCooldown("test_alert"));

        filter.ResetAll();
        Assert.False(filter.IsInCooldown("test_alert"));
    }

    [Fact]
    public void ZeroCooldown_AllowsImmediateTrigger()
    {
        var filter = new FalsePositiveFilter(cooldownSeconds: 0);
        filter.RecordAlert("test_alert");
        Assert.False(filter.IsInCooldown("test_alert"));
    }

    [Fact]
    public void ThreadSafety_ConcurrentRecording()
    {
        var filter = new FalsePositiveFilter(cooldownSeconds: 300);
        var exceptions = new List<Exception>();

        var threads = Enumerable.Range(0, 4).Select(i => new Thread(() =>
        {
            try
            {
                for (int j = 0; j < 50; j++)
                {
                    filter.RecordAlert($"alert_{i}");
                    filter.IsInCooldown($"alert_{i}");
                }
            }
            catch (Exception ex)
            {
                lock (exceptions)
                    exceptions.Add(ex);
            }
        })).ToList();

        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.Empty(exceptions);
        // All recorded alerts should be in cooldown
        for (int i = 0; i < 4; i++)
            Assert.True(filter.IsInCooldown($"alert_{i}"));
    }
}
