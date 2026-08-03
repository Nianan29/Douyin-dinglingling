using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Interfaces;

namespace DouyinMonitor.WeChatAutomation;

/// <summary>
/// Manages a collection of IAutomationAction instances.
/// Runs actions fire-and-forget — never blocks the alert pipeline.
/// </summary>
public class AutomationOrchestrator
{
    private readonly List<IAutomationAction> _actions = new();
    private readonly ILogManager _log;

    public IReadOnlyList<IAutomationAction> Actions => _actions;

    public AutomationOrchestrator(WeChatAutomationConfig config, ILogManager log)
    {
        _log = log;

        // Always register the WeChat action up front. Whether it actually runs
        // for a given alert is decided per-execution by the action's IsEnabled
        // property, which reads the live config object. This means flipping
        // `wechatAutomation.enabled` or filling in `contactName` from the
        // Settings UI takes effect without restarting the app.
        _actions.Add(new WeChatVoiceCallAction(config, log));

        _log.Info("AutomationOrchestrator",
            $"Initialized with {_actions.Count} action(s): " +
            string.Join(", ", _actions.Select(a => a.Name)) +
            $" (current Enabled={config.Enabled}, ContactName='{config.ContactName}')");
    }

    /// <summary>
    /// Execute all enabled actions fire-and-forget on the thread pool.
    /// Does NOT block the caller — actions run independently.
    /// </summary>
    public void Execute(AlertEvent alert, CancellationToken ct = default)
    {
        foreach (var action in _actions.Where(a => a.IsEnabled))
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    var success = await action.ExecuteAsync(alert, ct);
                    _log.Info("AutomationOrchestrator",
                        $"Action '{action.Name}': {(success ? "SUCCESS" : "FAILED")}",
                        traceId: alert.TraceId);
                }
                catch (Exception ex)
                {
                    _log.Error("AutomationOrchestrator",
                        $"Action '{action.Name}' threw: {ex.Message}",
                        traceId: alert.TraceId, exception: ex);
                }
            }, ct);
        }

        if (_actions.Count > 0)
            _log.Info("AutomationOrchestrator", $"Dispatched {_actions.Count} action(s)");
    }
}
