using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.Shared.Interfaces;

/// <summary>
/// Automation action that executes in response to an alert confirmation.
/// Runs in parallel with push notifications, not as a replacement.
/// </summary>
public interface IAutomationAction
{
    /// <summary>Human-readable name for diagnostics.</summary>
    string Name { get; }

    /// <summary>Whether this action is enabled via configuration.</summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Execute the automation action. Returns true on success.
    /// Implementations must handle all exceptions internally — never throw.
    /// </summary>
    Task<bool> ExecuteAsync(AlertEvent alertEvent, CancellationToken ct);
}
