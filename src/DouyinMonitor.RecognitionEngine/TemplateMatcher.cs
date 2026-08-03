using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using OpenCvSharp;

namespace DouyinMonitor.RecognitionEngine;

/// <summary>
/// Template matching using OpenCvSharp with optimizations:
/// - Grayscale matching (3× faster than color)
/// - ROI-based search (only scan regions where popups appear)
/// - Frame change detection (skip matching on identical frames)
/// - Downscale before matching (~50% resolution for another 2× speedup)
/// - Pre-cached scaled templates (avoid Cv2.Resize per frame)
/// </summary>
public class TemplateMatcher : ITemplateMatcher, IDisposable
{
    /// <summary>Multi-scale templates per name. Each entry holds 5 pre-scaled Mats.</summary>
    private readonly Dictionary<string, ScaledTemplateSet> _templates = new();
    private readonly double _threshold;
    private readonly string _templateDirectory;
    private readonly ILogManager? _log;
    private readonly List<Rect> _roiRegions = new();
    private readonly double _downscale = 0.5;
    private byte[]? _lastFrameHash;
    private int _skipCount;
    private bool _forceNextFrame;
    private bool _disposed;

    /// <summary>
    /// Scales used at runtime. Templates are pre-resized at load time.
    /// Wide range (0.3×–3.5×) so a popup still matches when the user has
    /// resized the Live Companion window far from the template's reference
    /// size — e.g. captured at 720p but running on 4K (~3×), or captured at
    /// 4K but running in a small windowed view (~0.3×). 13 logarithmically-
    /// spaced scales: dense around 1.0× where most matches happen, sparse
    /// at the extremes. Per-template adaptive locking (see <see cref="_lockedScaleIndex"/>)
    /// keeps the steady-state cost low — only the first frame after a resize
    /// pays for the full sweep.
    /// </summary>
    private static readonly double[] Scales =
        { 0.3, 0.4, 0.5, 0.65, 0.8, 1.0, 1.2, 1.4, 1.7, 2.0, 2.5, 3.0, 3.5 };

    /// <summary>
    /// Per-template "best-known scale index" learned from the most recent
    /// successful match. While locked, only neighbouring scales (±1 index)
    /// are tested per frame, cutting compute by ~80%. Reset whenever the
    /// scene size changes, or every <see cref="RecheckEveryFrames"/> frames
    /// to make sure we don't get stuck on a sub-optimal scale.
    /// </summary>
    private readonly Dictionary<string, int> _lockedScaleIndex = new();
    private (int W, int H)? _lastSceneSize;
    private const int RecheckEveryFrames = 60;

    public int TemplateCount => _templates.Count;
    public string TemplateDirectory => _templateDirectory;

    public TemplateMatcher(double threshold = 0.85, string? templateDirectory = null,
        ILogManager? log = null, List<Rect>? roiRegions = null)
    {
        _threshold = threshold;
        _log = log;
        if (roiRegions != null && roiRegions.Count > 0)
            _roiRegions = roiRegions;

        // Resolve template directory: explicit path > auto-discovery
        if (!string.IsNullOrEmpty(templateDirectory) && Directory.Exists(templateDirectory))
            _templateDirectory = templateDirectory;
        else if (!string.IsNullOrEmpty(templateDirectory))
            _templateDirectory = templateDirectory; // Accept non-existent; will log later
        else
            _templateDirectory = FindTemplateDirectory() ?? "templates";
    }

    private static string? FindTemplateDirectory()
    {
        // Look in baseDir/templates and cwd/templates only — walking the
        // directory tree on shared drives can drift into unrelated projects.
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var cwd = Directory.GetCurrentDirectory();
        foreach (var dir in new[] { baseDir, cwd })
        {
            var candidate = Path.Combine(dir, "templates");
            if (Directory.Exists(candidate)) return candidate;
        }
        return null;
    }

    /// <summary>
    /// Load template as GRAYSCALE, downscaled to scene scale, with all five
    /// match scales pre-computed once. Avoids Cv2.Resize on every frame.
    /// </summary>
    public bool LoadTemplate(string name, string filePath)
    {
        try
        {
            var absolutePath = Path.IsPathRooted(filePath)
                ? filePath : Path.Combine(_templateDirectory, filePath);

            if (!File.Exists(absolutePath)) return false;

            using var raw = Cv2.ImRead(absolutePath, ImreadModes.Grayscale);
            if (raw.Empty()) return false;

            // Apply scene downscale once
            using var baseTemplate = new Mat();
            if (_downscale < 1.0)
            {
                Cv2.Resize(raw, baseTemplate,
                    new Size(raw.Width * _downscale, raw.Height * _downscale));
            }
            else
            {
                raw.CopyTo(baseTemplate);
            }

            // Pre-compute the five match-scale variants
            var set = new ScaledTemplateSet();
            foreach (var s in Scales)
            {
                int w = (int)(baseTemplate.Width * s);
                int h = (int)(baseTemplate.Height * s);
                if (w < 5 || h < 5) continue;

                var scaled = new Mat();
                Cv2.Resize(baseTemplate, scaled, new Size(w, h));
                set.Variants.Add((s, scaled));
            }

            // Replace any existing template with the same name (release first)
            if (_templates.TryGetValue(name, out var existing))
                existing.Dispose();
            _templates[name] = set;
            return true;
        }
        catch { return false; }
    }

    public void LoadAllTemplates()
    {
        if (!Directory.Exists(_templateDirectory)) return;

        int loaded = 0;
        int skipped = 0;
        foreach (var file in Directory.GetFiles(_templateDirectory, "*.*")
                     .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                                 f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                                 f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)))
        {
            var name = Path.GetFileNameWithoutExtension(file);

            // Reserved-prefix convention: filenames starting with "wechat_" or
            // "_" are NOT popup templates. They are used by other subsystems
            // (e.g. WeChatVoiceCallAction loads "wechat_phone.png" to locate
            // the call button INSIDE the WeChat window). Loading them here
            // would cause false alerts when a visually similar element
            // appears in the Live Companion frame.
            if (name.StartsWith("wechat_", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("_", StringComparison.Ordinal))
            {
                skipped++;
                _log?.Info("TemplateMatcher",
                    $"Skipped reserved template '{name}' (used by other subsystems, not popup detection)");
                continue;
            }

            if (LoadTemplate(name, file)) loaded++;
        }

        _log?.Info("TemplateMatcher",
            $"Loaded {loaded} popup template(s) from '{_templateDirectory}'" +
            (skipped > 0 ? $", skipped {skipped} reserved" : ""));
    }

    /// <summary>
    /// Force the next Match() call to skip change detection.
    /// Call this when a template hit is found but needs more frames for multi-frame confirmation.
    /// </summary>
    public void ForceNextFrame()
    {
        _forceNextFrame = true;
    }

    public List<RecognitionResult> Match(CaptureFrame frame)
    {
        var results = new List<RecognitionResult>();

        if (_disposed || _templates.Count == 0 || frame.PixelData.Length == 0)
            return results;

        try
        {
            // === Frame change detection ===
            // Skip matching if frame is nearly identical to last (saves ~90% of work).
            // After a hit, force next frame to ensure multi-frame confirmation completes.
            var frameHash = QuickHash(frame.PixelData);
            if (!_forceNextFrame && _lastFrameHash != null && frameHash.SequenceEqual(_lastFrameHash))
            {
                _skipCount++;
                return results; // unchanged frame
            }
            _forceNextFrame = false;
            _lastFrameHash = frameHash;

            // === Build scene (grayscale + downscale) ===
            using var sceneBgra = Mat.FromPixelData(
                frame.Height, frame.Width, MatType.CV_8UC4, frame.PixelData);
            using var sceneGray = new Mat();
            Cv2.CvtColor(sceneBgra, sceneGray, ColorConversionCodes.BGRA2GRAY);

            // Downscale scene for faster matching
            Mat scene;
            if (_downscale < 1.0)
            {
                scene = new Mat();
                Cv2.Resize(sceneGray, scene,
                    new Size(sceneGray.Width * _downscale, sceneGray.Height * _downscale));
            }
            else
            {
                scene = sceneGray; // no copy needed, just hold reference
            }

            // If the source window has been resized since the last match, our
            // per-template scale locks no longer reflect reality — clear them
            // so the next call re-sweeps the full Scales[] range.
            if (_lastSceneSize is var prev &&
                (prev is null ||
                 prev.Value.W != scene.Width ||
                 prev.Value.H != scene.Height))
            {
                if (prev is not null)
                {
                    _log?.Info("TemplateMatcher",
                        $"Scene size changed {prev.Value.W}x{prev.Value.H} → {scene.Width}x{scene.Height} — clearing scale locks");
                }
                _lockedScaleIndex.Clear();
                _lastSceneSize = (scene.Width, scene.Height);
            }

            try
            {
                // === ROI-based matching ===
                if (_roiRegions.Count > 0)
                {
                    foreach (var roi in _roiRegions)
                    {
                        // Clamp ROI to scene bounds
                        var r = new Rect(
                            (int)(roi.X * _downscale),
                            (int)(roi.Y * _downscale),
                            (int)(roi.Width * _downscale),
                            (int)(roi.Height * _downscale));
                        r = Rect.Intersect(r, new Rect(0, 0, scene.Width, scene.Height));
                        if (r.Width <= 0 || r.Height <= 0) continue;

                        using var roiScene = new Mat(scene, r);
                        MatchInRegion(roiScene, r.X, r.Y, frame.FrameNumber, results);
                    }
                }
                else
                {
                    MatchInRegion(scene, 0, 0, frame.FrameNumber, results);
                }
            }
            finally
            {
                if (_downscale < 1.0) scene.Dispose();
            }
        }
        catch (Exception ex)
        {
            _log?.Warn("TemplateMatcher", $"Template matching error: {ex.Message}");
        }

        if (_skipCount > 0)
        {
            _log?.Info("TemplateMatcher",
                $"Skipped {_skipCount} unchanged frames (change detection)");
            _skipCount = 0;
        }

        return results;
    }

    /// <summary>
    /// Run template matching within a region (or full frame).
    /// OffsetX/Y translate coordinates back to full-frame space.
    /// </summary>
    private void MatchInRegion(Mat scene, int offsetX, int offsetY,
        long frameNumber, List<RecognitionResult> results)
    {
        double bestAllConfidence = 0;
        string bestAllName = "";

        foreach (var (name, set) in _templates)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var bestMatch = MultiScaleMatch(scene, set, name, frameNumber);
            sw.Stop();

            if (bestMatch != null && bestMatch.Confidence >= _threshold)
            {
                bestMatch.ProcessingTimeMs = sw.Elapsed.TotalMilliseconds;
                bestMatch.RecognitionLayer = "TemplateMatch";
                // Translate coordinates back to full-frame space
                bestMatch.BoundingX = (int)((bestMatch.BoundingX + offsetX) / _downscale);
                bestMatch.BoundingY = (int)((bestMatch.BoundingY + offsetY) / _downscale);
                results.Add(bestMatch);
            }

            if (bestMatch != null && bestMatch.Confidence > bestAllConfidence)
            {
                bestAllConfidence = bestMatch.Confidence;
                bestAllName = name;
            }
        }

        // Diagnostic: log best match every 10 frames regardless of threshold
        if (frameNumber % 10 == 0 || results.Count > 0)
        {
            _log?.Info("TemplateMatcher",
                $"Frame #{frameNumber}: best '{bestAllName}' conf={bestAllConfidence:F3} (threshold={_threshold:F3}), hits={results.Count}");
        }

        // Near-miss warning: a confident-but-just-below-threshold match usually
        // means the popup is on screen but at a scale or rendering we don't
        // quite cover. Surface it so the user can lower the threshold or
        // recapture the template at the current resolution.
        if (results.Count == 0 &&
            bestAllConfidence >= 0.55 &&
            bestAllConfidence < _threshold &&
            frameNumber % 10 == 0)
        {
            _log?.Warn("TemplateMatcher",
                $"Near-miss: '{bestAllName}' conf={bestAllConfidence:F3} just below " +
                $"threshold={_threshold:F3}. If a popup is visible, the window may be " +
                $"resized/scaled vs the template — try lowering recognition.templateMatchThreshold " +
                $"or re-capture the template at the current window size.");
        }
    }

    private RecognitionResult? MultiScaleMatch(Mat scene, ScaledTemplateSet set,
        string templateName, long frameNumber)
    {
        RecognitionResult? bestResult = null;
        double bestConfidence = 0;
        int bestIdx = -1;

        // === Adaptive scale locking ===
        // If we have a recent winning scale for this template, only test it
        // and its immediate neighbours (±1 idx) — cuts ~80% of compute in
        // steady state. Every RecheckEveryFrames frames we do a full sweep
        // anyway, in case the popup actually moved to a different scale.
        bool hasLock = _lockedScaleIndex.TryGetValue(templateName, out var lockedIdx);
        bool periodicRecheck = frameNumber % RecheckEveryFrames == 0;
        bool fullSweep = !hasLock || periodicRecheck;

        for (int i = 0; i < set.Variants.Count; i++)
        {
            // While locked, only test scales within ±1 of the locked index.
            if (!fullSweep && Math.Abs(i - lockedIdx) > 1) continue;

            var (_, scaledTemplate) = set.Variants[i];
            if (scaledTemplate.Width > scene.Width || scaledTemplate.Height > scene.Height)
                continue;

            using var result = new Mat();
            Cv2.MatchTemplate(scene, scaledTemplate, result, TemplateMatchModes.CCoeffNormed);
            Cv2.MinMaxLoc(result, out _, out var maxVal, out _, out var maxLoc);

            if (maxVal > bestConfidence && maxVal >= _threshold)
            {
                bestConfidence = maxVal;
                bestIdx = i;
                bestResult = new RecognitionResult
                {
                    Detected = true,
                    AlertType = templateName,
                    AlertTitle = $"检测到弹窗: {templateName}",
                    Confidence = Math.Round(maxVal, 4),
                    MatchedTemplate = templateName,
                    BoundingX = maxLoc.X,
                    BoundingY = maxLoc.Y,
                    BoundingWidth = scaledTemplate.Width,
                    BoundingHeight = scaledTemplate.Height,
                    FrameNumber = frameNumber
                };
            }
        }

        // Remember the winning scale for next frame's narrow sweep.
        if (bestIdx >= 0)
        {
            var (winScale, _) = set.Variants[bestIdx];
            if (!_lockedScaleIndex.TryGetValue(templateName, out var prevIdx) || prevIdx != bestIdx)
            {
                _log?.Info("TemplateMatcher",
                    $"Locked '{templateName}' at scale {winScale:F2}× (idx {bestIdx}/{set.Variants.Count - 1}, conf {bestConfidence:F3})");
            }
            _lockedScaleIndex[templateName] = bestIdx;
        }

        return bestResult;
    }

    /// <summary>
    /// Hash of pixel data for frame change detection.
    /// Samples 256 bytes from 64 evenly-spaced regions — strong enough to
    /// detect UI changes while remaining O(n) cheap.
    /// </summary>
    private static byte[] QuickHash(byte[] data)
    {
        const int sampleRegions = 64;
        const int bytesPerRegion = 4;
        var hash = new byte[sampleRegions * bytesPerRegion];
        var step = Math.Max(1, data.Length / sampleRegions);

        for (int i = 0; i < sampleRegions; i++)
        {
            var idx = i * step;
            for (int b = 0; b < bytesPerRegion; b++)
            {
                var src = idx + b;
                hash[i * bytesPerRegion + b] = src < data.Length ? data[src] : (byte)0;
            }
        }
        return hash;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var set in _templates.Values)
            set.Dispose();
        _templates.Clear();
    }

    /// <summary>Holds a base template's pre-computed multi-scale variants.</summary>
    private sealed class ScaledTemplateSet : IDisposable
    {
        public List<(double Scale, Mat Mat)> Variants { get; } = new();

        public void Dispose()
        {
            foreach (var (_, mat) in Variants) mat.Dispose();
            Variants.Clear();
        }
    }
}
