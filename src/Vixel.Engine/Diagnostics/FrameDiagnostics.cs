using System.Diagnostics;

namespace Vixel.Engine.Diagnostics;

public sealed class FrameDiagnostics
{
    private const double ReportIntervalSeconds = 5.0;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _frameCount;
    private double _lastReportTime;

    public void RecordFrame()
    {
        _frameCount++;

        double currentTime = _clock.Elapsed.TotalSeconds;
        double elapsed = currentTime - _lastReportTime;

        if (elapsed < ReportIntervalSeconds)
            return;

        double framesPerSecond = _frameCount / elapsed;
        double averageFrameTime = 1000.0 / framesPerSecond;

        Console.WriteLine(
            $"[VIXEL] Performance: {framesPerSecond:F1} FPS | " +
            $"{averageFrameTime:F2} ms average frame time"
        );

        _frameCount = 0;
        _lastReportTime = currentTime;
    }
}
