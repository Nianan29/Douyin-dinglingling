using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using OpenCvSharp;

namespace DouyinMonitor.RecognitionEngine;

/// <summary>
/// Orchestrates the recognition pipeline:
/// Layer 1: Template matching → Layer 2: Multi-frame confirmation → Layer 3: False positive filter
/// (Layer 3: OCR confirmation - deferred to Phase 2)
/// </summary>
public class RecognitionEngine : IDisposable
{
    private readonly TemplateMatcher _templateMatcher;
    private readonly MultiFrameStabilizer _stabilizer;
    private readonly FalsePositiveFilter _fpFilter;
    private readonly ILogManager _log;
    private readonly AppConfig _config;
    private bool _disposed;

    public TemplateMatcher TemplateMatcher => _templateMatcher;
    public int PendingHitCount => _stabilizer.GetHitCount("__any__");

    public RecognitionEngine(AppConfig config, ILogManager log)
    {
        _config = config;
        _log = log;

        // Build ROI regions from config (if configured)
        var roiList = config.Recognition.RoiRegions
            .Where(r => r.Width > 0 && r.Height > 0)
            .Select(r => new OpenCvSharp.Rect(r.X, r.Y, r.Width, r.Height))
            .ToList();

        var templateDir = config.Recognition.TemplateDirectory;
        _templateMatcher = new TemplateMatcher(
            config.Recognition.TemplateMatchThreshold,
            templateDirectory: !string.IsNullOrWhiteSpace(templateDir) ? templateDir : null,
            log: _log,
            roiRegions: roiList.Count > 0 ? roiList : null);

        _stabilizer = new MultiFrameStabilizer(
            config.Recognition.MultiFrameConfirmCount);

        _fpFilter = new FalsePositiveFilter(
            config.Alert.CoolDownSeconds);

        // Auto-load templates
        _templateMatcher.LoadAllTemplates();

        _log.Info("RecognitionEngine",
            $"Initialized. Template dir: {_templateMatcher.TemplateDirectory}, " +
            $"Templates loaded: {_templateMatcher.TemplateCount}, " +
            $"Threshold: {config.Recognition.TemplateMatchThreshold}, " +
            $"Confirm frames: {config.Recognition.MultiFrameConfirmCount}");

        if (_templateMatcher.TemplateCount == 0)
            _log.Warn("RecognitionEngine",
                $"No templates found in '{_templateMatcher.TemplateDirectory}'. " +
                "Place PNG/JPG screenshots of alert dialogs in the templates folder.",
                errorCode: "E_REC_001");
    }

    /// <summary>
    /// Process a captured frame through the recognition pipeline.
    /// Returns a confirmed alert event if all layers pass, null otherwise.
    /// </summary>
    public AlertEvent? Process(CaptureFrame frame)
    {
        if (_disposed || frame.PixelData.Length == 0)
            return null;

        var sw = System.Diagnostics.Stopwatch.StartNew();

        // Layer 1: Template matching
        var matches = _templateMatcher.Match(frame);
        if (matches.Count == 0)
            return null;

        sw.Stop();
        _log.Info("RecognitionEngine",
            $"Layer1: {matches.Count} match(es) in {sw.Elapsed.TotalMilliseconds:F1}ms");

        foreach (var match in matches.OrderByDescending(m => m.Confidence))
        {
            // Layer 2: Multi-frame confirmation
            if (!_stabilizer.Confirm(match.AlertType))
            {
                _log.Info("RecognitionEngine",
                    $"Layer2: {match.AlertType} needs more frames " +
                    $"({_stabilizer.GetHitCount(match.AlertType)}/{_config.Recognition.MultiFrameConfirmCount})");
                // Force next frame to bypass change detection so multi-frame
                // confirmation can complete before the 1500ms timeout resets the counter.
                _templateMatcher.ForceNextFrame();
                continue;
            }

            // Layer 3: False positive / cooldown filter
            if (_fpFilter.IsInCooldown(match.AlertType))
            {
                _log.Info("RecognitionEngine",
                    $"Layer3: {match.AlertType} in cooldown " +
                    $"({_fpFilter.GetRemainingCooldown(match.AlertType):F0}s remaining)");
                continue;
            }

            // All layers passed - create alert event
            _fpFilter.RecordAlert(match.AlertType);
            _stabilizer.Reset(match.AlertType);

            // Save screenshot to disk for debugging
            var screenshotPath = SaveScreenshot(frame, match.AlertType,
                _config.Alert.ScreenshotHistoryCount);

            var alertEvent = new AlertEvent
            {
                WindowId = frame.WindowId,
                AlertType = match.AlertType,
                AlertTitle = match.AlertTitle,
                AlertDetail = $"模板匹配命中: {match.MatchedTemplate}, 置信度: {match.Confidence:P1}",
                Confidence = match.Confidence,
                Timestamp = DateTime.UtcNow,
                ScreenshotBase64 = screenshotPath
            };

            _log.Info("RecognitionEngine",
                $"ALERT CONFIRMED: {match.AlertType} (conf={match.Confidence:F3})",
                traceId: alertEvent.TraceId);

            return alertEvent;
        }

        return null;
    }

    /// <summary>
    /// Reset all internal state when returning to idle.
    /// </summary>
    public void Reset()
    {
        _stabilizer.ResetAll();
    }

    /// <summary>
    /// Save captured frame as PNG for debugging template matching.
    /// Keeps at most <paramref name="historyCount"/> screenshots per alert
    /// type so the directory does not grow unbounded.
    /// </summary>
    private static string? SaveScreenshot(CaptureFrame frame, string alertType, int historyCount)
    {
        try
        {
            var dir = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "screenshots");
            Directory.CreateDirectory(dir);

            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            var fileName = $"{alertType}_{timestamp}.png";
            var filePath = Path.Combine(dir, fileName);

            // Convert BGRA32 byte array to PNG using OpenCV
            using var mat = Mat.FromPixelData(
                frame.Height, frame.Width, MatType.CV_8UC4, frame.PixelData);
            Cv2.ImWrite(filePath, mat);

            // Trim history: keep newest `historyCount` screenshots for this alert type
            if (historyCount > 0)
            {
                try
                {
                    var pattern = $"{alertType}_*.png";
                    var older = Directory.GetFiles(dir, pattern)
                        .OrderByDescending(f => f)
                        .Skip(historyCount);
                    foreach (var stale in older)
                    {
                        try { File.Delete(stale); } catch { /* best-effort */ }
                    }
                }
                catch { /* cleanup is best-effort */ }
            }

            return filePath;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _templateMatcher.Dispose();
    }
}
