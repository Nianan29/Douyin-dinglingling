using DouyinMonitor.AlertEngine;
using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Enums;
using Moq;
using Serilog.Events;

namespace DouyinMonitor.UnitTests;

public class AlertStateMachineTests
{
    private static AppConfig CreateConfig(int cooldownSeconds = 300)
        => new()
        {
            Alert = new AlertConfig
            {
                CoolDownSeconds = cooldownSeconds,
                MaxRetries = 3,
                RetryIntervalsMs = new List<int> { 10_000, 30_000, 60_000 },
                QueueCapacity = 100
            }
        };

    private static AlertStateMachine CreateMachine(AppConfig? config = null)
    {
        var mockLog = new Mock<ILogManager>();
        return new AlertStateMachine(config ?? CreateConfig(), mockLog.Object);
    }

    private static AlertEvent CreateAlert(string type = "test_alert")
        => new()
        {
            AlertType = type,
            AlertTitle = "Test Alert",
            AlertDetail = "Test detail",
            Confidence = 0.95
        };

    [Fact]
    public void InitialStatus_IsIdle()
    {
        var machine = CreateMachine();
        Assert.Equal(AlertStatus.Idle, machine.CurrentStatus);
    }

    [Fact]
    public void ProcessAlert_FromIdle_FiresEventImmediately()
    {
        var machine = CreateMachine();
        AlertEvent? firedAlert = null;
        AlertStatus? statusInsideHandler = null;
        machine.AlertConfirmed += (sender, alert) =>
        {
            firedAlert = alert;
            // Inside the handler the state is Alerting; it auto-resets to
            // Idle after the handler returns (so the next FPF-cleared alert
            // can fire). Capture the in-handler status to verify both
            // the firing and the reset behavior.
            statusInsideHandler = ((AlertStateMachine)sender!).CurrentStatus;
        };

        // RecognitionEngine already confirmed — fires immediately.
        machine.ProcessAlert(CreateAlert("type_a"));

        Assert.NotNull(firedAlert);
        Assert.Equal("type_a", firedAlert!.AlertType);
        Assert.Equal(AlertStatus.Alerting, statusInsideHandler);
        // After the handler returns, the machine resets to Idle so it can
        // fire the next genuine (post-cooldown) alert.
        Assert.Equal(AlertStatus.Idle, machine.CurrentStatus);
    }

    [Fact]
    public void ProcessAlert_WhileAlerting_SuppressesDuplicate()
    {
        var machine = CreateMachine();

        // First alert fires and goes to Alerting
        machine.ProcessAlert(CreateAlert("type_a"));
        Assert.Equal(AlertStatus.Alerting, machine.CurrentStatus);

        // Second alert while still Alerting — suppressed
        machine.ProcessAlert(CreateAlert("type_b"));
        Assert.Equal(AlertStatus.Alerting, machine.CurrentStatus); // Still Alerting
    }

    [Fact]
    public void ProcessAlert_WhilePushing_SuppressesDuplicate()
    {
        var machine = CreateMachine();

        // First alert → Alerting
        machine.ProcessAlert(CreateAlert("type_a"));
        // Mark as Pushing
        machine.UpdateStatus(AlertStatus.Pushing);
        Assert.Equal(AlertStatus.Pushing, machine.CurrentStatus);

        // Try to process another alert while pushing — should be suppressed
        machine.ProcessAlert(CreateAlert("type_b"));
        Assert.Equal(AlertStatus.Pushing, machine.CurrentStatus);
    }

    [Fact]
    public void CooldownExpired_AllowsNewAlert()
    {
        // Use 0-second cooldown so it expires immediately
        var machine = CreateMachine(CreateConfig(cooldownSeconds: 0));

        // Setup: Idle → Alerting (fires immediately)
        machine.ProcessAlert(CreateAlert("type_a"));
        machine.UpdateStatus(AlertStatus.Pushed);

        // With 0 cooldown, the next alert should be allowed immediately
        machine.ProcessAlert(CreateAlert("type_b"));
        // Should transition through Resolved → Idle → Confirmed → Alerting
        Assert.Equal(AlertStatus.Alerting, machine.CurrentStatus);
    }

    [Fact]
    public void Reset_ReturnsToIdle()
    {
        var machine = CreateMachine();
        machine.ProcessAlert(CreateAlert());
        Assert.NotEqual(AlertStatus.Idle, machine.CurrentStatus);

        machine.Reset();
        Assert.Equal(AlertStatus.Idle, machine.CurrentStatus);
    }

    [Fact]
    public void UpdateStatus_ChangesStateCorrectly()
    {
        var machine = CreateMachine();
        machine.UpdateStatus(AlertStatus.Pushing);
        Assert.Equal(AlertStatus.Pushing, machine.CurrentStatus);

        machine.UpdateStatus(AlertStatus.Pushed);
        Assert.Equal(AlertStatus.Pushed, machine.CurrentStatus);
    }

    [Fact]
    public void EventNotFiredInsideLock_PreventsDeadlock()
    {
        // Verify that if a subscriber calls UpdateStatus from within
        // the AlertConfirmed handler, it does not deadlock.
        var machine = CreateMachine();
        var handlerCalled = false;

        machine.AlertConfirmed += (_, _) =>
        {
            // This would deadlock if the event were fired inside the lock
            machine.UpdateStatus(AlertStatus.Pushing);
            handlerCalled = true;
        };

        // Now fires on first call (Idle → Alerting directly)
        machine.ProcessAlert(CreateAlert("type_a"));

        Assert.True(handlerCalled);
        Assert.Equal(AlertStatus.Pushing, machine.CurrentStatus);
    }
}
