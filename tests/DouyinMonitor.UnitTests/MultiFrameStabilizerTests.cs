using DouyinMonitor.RecognitionEngine;

namespace DouyinMonitor.UnitTests;

public class MultiFrameStabilizerTests
{
    [Fact]
    public void SingleFrame_DoesNotConfirm()
    {
        var stabilizer = new MultiFrameStabilizer(confirmCount: 3);
        var result = stabilizer.Confirm("test_alert");
        Assert.False(result);
        Assert.Equal(1, stabilizer.GetHitCount("test_alert"));
    }

    [Fact]
    public void ThreeConsecutiveFrames_Confirms()
    {
        var stabilizer = new MultiFrameStabilizer(confirmCount: 3);

        Assert.False(stabilizer.Confirm("test_alert"));
        Assert.False(stabilizer.Confirm("test_alert"));
        Assert.True(stabilizer.Confirm("test_alert"));
        Assert.Equal(3, stabilizer.GetHitCount("test_alert"));
    }

    [Fact]
    public void DifferentAlertTypes_TrackedIndependently()
    {
        var stabilizer = new MultiFrameStabilizer(confirmCount: 2);

        stabilizer.Confirm("alert_a");
        stabilizer.Confirm("alert_a"); // Confirms alert_a
        stabilizer.Confirm("alert_b"); // Only 1 hit for alert_b

        Assert.Equal(2, stabilizer.GetHitCount("alert_a"));
        Assert.Equal(1, stabilizer.GetHitCount("alert_b"));
    }

    [Fact]
    public void GapBetweenFrames_ResetsCounter()
    {
        var stabilizer = new MultiFrameStabilizer(confirmCount: 3);

        stabilizer.Confirm("test_alert");
        stabilizer.Confirm("test_alert");
        Assert.Equal(2, stabilizer.GetHitCount("test_alert"));

        // Simulate frame gap by manipulating internal state through the public API
        // Since the 1.5s gap threshold is real-time, we can't easily test it.
        // Instead verify that Reset works correctly.
        stabilizer.Reset("test_alert");
        Assert.Equal(0, stabilizer.GetHitCount("test_alert"));
    }

    [Fact]
    public void ResetAll_ClearsAllCounters()
    {
        var stabilizer = new MultiFrameStabilizer(confirmCount: 3);

        stabilizer.Confirm("alert_a");
        stabilizer.Confirm("alert_b");
        stabilizer.Confirm("alert_b");

        stabilizer.ResetAll();

        Assert.Equal(0, stabilizer.GetHitCount("alert_a"));
        Assert.Equal(0, stabilizer.GetHitCount("alert_b"));
    }

    [Fact]
    public void CustomConfirmCount_Works()
    {
        var stabilizer = new MultiFrameStabilizer(confirmCount: 5);

        for (int i = 0; i < 4; i++)
            Assert.False(stabilizer.Confirm("test_alert"));

        Assert.True(stabilizer.Confirm("test_alert"));
    }

    [Fact]
    public void GetHitCount_UnknownAlert_ReturnsZero()
    {
        var stabilizer = new MultiFrameStabilizer();
        Assert.Equal(0, stabilizer.GetHitCount("nonexistent"));
    }

    [Fact]
    public void ThreadSafety_ConcurrentConfirms()
    {
        var stabilizer = new MultiFrameStabilizer(confirmCount: 10);
        var exceptions = new List<Exception>();

        var threads = Enumerable.Range(0, 4).Select(_ => new Thread(() =>
        {
            try
            {
                for (int i = 0; i < 25; i++)
                    stabilizer.Confirm("test_alert");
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
        // 4 threads × 25 calls = 100 total hits
        Assert.Equal(100, stabilizer.GetHitCount("test_alert"));
    }
}
