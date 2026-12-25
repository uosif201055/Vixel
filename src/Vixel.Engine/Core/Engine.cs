
using System.Diagnostics;

namespace Vixel.Engine.Core;

public sealed class Engine
{
    private bool _isRunning;

    public bool IsInitialized { get; private set; }

    public void Initialize()
    {
        if (IsInitialized)
            return;

        Console.WriteLine("[VIXEL] Initializing engine...");

        IsInitialized = true;

        Console.WriteLine("[VIXEL] Engine initialized successfully");
    }

    public void Run()
    {
        if (!IsInitialized)
            throw new InvalidOperationException("Engine must be initialized before running.");

        _isRunning = true;

        Console.WriteLine("[VIXEL] Starting engine loop...");

        var clock = Stopwatch.StartNew();
        double previousTime = clock.Elapsed.TotalSeconds;

        while (_isRunning)
        {
            double currentTime = clock.Elapsed.TotalSeconds;
            double deltaTime = currentTime - previousTime;
            previousTime = currentTime;

            Update(deltaTime);

            Thread.Sleep(1);
        }
    }

    public void Stop()
    {
        _isRunning = false;
    }

    private void Update(double deltaTime)
    {
        // Engine systems will update here.
    }

    public void Shutdown()
    {
        Stop();

        Console.WriteLine("[VIXEL] Shutting down...");

        IsInitialized = false;

        Console.WriteLine("[VIXEL] Engine stopped");
    }
}
