using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.RecognitionEngine;

/// <summary>
/// Interface for template matching recognition.
/// </summary>
public interface ITemplateMatcher
{
    /// <summary>Load a template image from file.</summary>
    bool LoadTemplate(string name, string filePath);

    /// <summary>Match all loaded templates against a frame.</summary>
    List<RecognitionResult> Match(CaptureFrame frame);

    /// <summary>Get the number of loaded templates.</summary>
    int TemplateCount { get; }
}
