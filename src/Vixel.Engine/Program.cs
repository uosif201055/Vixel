using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Vixel.Engine.Diagnostics;
using Vixel.Engine.Graphics;

var options = WindowOptions.Default with
{
    Size = new Vector2D<int>(1280, 720),
    Title = "VIXEL",
    API = new GraphicsAPI(
        ContextAPI.OpenGL,
        new APIVersion(3, 3)
    )
};

using IWindow window = Window.Create(options);

GL? gl = null;
IInputContext? input = null;
SceneRenderer? renderer = null;
bool resourcesDisposed = false;

var frameDiagnostics = new FrameDiagnostics();

window.Load += () =>
{
    Console.WriteLine("[VIXEL] Starting engine...");
    Console.WriteLine("[VIXEL] Creating OpenGL 3.3 context...");

    gl = window.CreateOpenGL();
    input = window.CreateInput();

    gl.Viewport(window.FramebufferSize);
    gl.ClearColor(0.025f, 0.025f, 0.04f, 1.0f);

    renderer = new SceneRenderer(gl);
    renderer.Resize((uint)Math.Max(window.FramebufferSize.X, 1), (uint)Math.Max(window.FramebufferSize.Y, 1));

    RegisterInput(window, input, renderer);

    Console.WriteLine("[VIXEL] Graphics initialized");
    Console.WriteLine("[VIXEL] Scene renderer initialized");
    Console.WriteLine("[VIXEL] Studio fly camera ready");
    Console.WriteLine("[VIXEL] Hold RIGHT MOUSE and move to look around");
    Console.WriteLine("[VIXEL] While holding right mouse: WASD move, Q/E down/up, SHIFT fast");
    Console.WriteLine("[VIXEL] Release RIGHT MOUSE to return to normal cursor");
    Console.WriteLine("[VIXEL] Press Escape to release camera control, Escape again to exit");
    Console.WriteLine("[VIXEL] Press F11 for fullscreen");
};

window.FramebufferResize += size =>
{
    gl?.Viewport(size);
    renderer?.Resize((uint)Math.Max(size.X, 1), (uint)Math.Max(size.Y, 1));
};

window.Update += deltaTime =>
{
    renderer?.Update((float)deltaTime, input?.Keyboards.FirstOrDefault());
};

window.Render += _ =>
{
    if (gl is null || renderer is null)
        return;

    gl.Clear(
        ClearBufferMask.ColorBufferBit |
        ClearBufferMask.DepthBufferBit
    );

    renderer.Render();
    frameDiagnostics.RecordFrame();
};

window.Closing += Cleanup;

try
{
    Console.WriteLine("[VIXEL] Creating window...");
    window.Run();
}
catch (Exception exception)
{
    Console.Error.WriteLine("[VIXEL] Engine stopped because of an error");
    Console.Error.WriteLine(exception);
    Environment.ExitCode = 1;
}
finally
{
    Cleanup();
}

void Cleanup()
{
    if (resourcesDisposed)
        return;

    resourcesDisposed = true;
    Console.WriteLine("[VIXEL] Shutting down...");

    renderer?.Dispose();
    renderer = null;

    input?.Dispose();
    input = null;

    gl?.Dispose();
    gl = null;

    Console.WriteLine("[VIXEL] Shutdown complete");
}

static void RegisterInput(IWindow window, IInputContext input, SceneRenderer renderer)
{
    renderer.AttachMouse(input.Mice.FirstOrDefault());

    foreach (var keyboard in input.Keyboards)
    {
        keyboard.KeyDown += (_, key, _) =>
        {
            switch (key)
            {
                case Key.Escape:
                    if (renderer.IsMouseCaptured)
                        renderer.ReleaseMouse();
                    else
                        window.Close();
                    break;

                case Key.F11:
                    window.WindowState =
                        window.WindowState == WindowState.Fullscreen
                            ? WindowState.Normal
                            : WindowState.Fullscreen;
                    break;
            }
        };
    }
}
