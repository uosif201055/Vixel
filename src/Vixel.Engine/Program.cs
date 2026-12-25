using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Vixel.Engine.Diagnostics;
using Vixel.Engine.Graphics;

var options = WindowOptions.Default with
{
    Size = new Vector2D<int>(1440, 900),
    Title = "VIXEL Studio",
    API = new GraphicsAPI(ContextAPI.OpenGL, new APIVersion(3, 3))
};

using IWindow window = Window.Create(options);

GL? gl = null;
IInputContext? input = null;
SceneRenderer? renderer = null;
bool resourcesDisposed = false;
bool isFullscreen = false;
var frameDiagnostics = new FrameDiagnostics();

window.Load += () =>
{
    Console.WriteLine("[VIXEL] Starting VIXEL Studio...");
    gl = window.CreateOpenGL();
    input = window.CreateInput();
    gl.Viewport(window.FramebufferSize);
    gl.ClearColor(0.025f, 0.025f, 0.04f, 1.0f);

    renderer = new SceneRenderer(gl);
    renderer.Resize((uint)Math.Max(window.FramebufferSize.X, 1), (uint)Math.Max(window.FramebufferSize.Y, 1));
    RegisterInput(window, input, renderer);

    Console.WriteLine("[VIXEL] Studio viewport initialized");
    Console.WriteLine("[VIXEL] LEFT CLICK: select object | LEFT CLICK + DRAG: grab and move");
    Console.WriteLine("[VIXEL] RIGHT MOUSE + move: look | WASD: fly | Q/E: down/up | SHIFT: fast");
    Console.WriteLine("[VIXEL] G: move | R: rotate | S: scale | X/Y/Z: constrain active transform");
    Console.WriteLine("[VIXEL] CTRL+D: duplicate | CTRL+Z: undo | CTRL+Y: redo");
    Console.WriteLine("[VIXEL] LEFT CLICK: confirm grab | ESC: cancel grab or release camera");
    Console.WriteLine("[VIXEL] F2: rename selected object | right-click hierarchy object: Rename/Delete");
    Console.WriteLine("[VIXEL] ESC never closes Studio | use the window close button to exit | F11: fullscreen");
};

window.FramebufferResize += size =>
{
    gl?.Viewport(size);
    renderer?.Resize((uint)Math.Max(size.X, 1), (uint)Math.Max(size.Y, 1));
};

window.Update += deltaTime => renderer?.Update((float)deltaTime, input?.Keyboards.FirstOrDefault());

window.Render += _ =>
{
    if (gl is null || renderer is null) return;
    gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    renderer.Render();
    frameDiagnostics.RecordFrame();
};

window.Closing += Cleanup;

try
{
    Console.WriteLine("[VIXEL] Opening Studio window...");
    window.Run();
}
catch (Exception exception)
{
    Console.Error.WriteLine("[VIXEL] Studio stopped because of an error");
    Console.Error.WriteLine(exception);
    Environment.ExitCode = 1;
}
finally
{
    Cleanup();
}

void Cleanup()
{
    if (resourcesDisposed) return;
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

void RegisterInput(IWindow window, IInputContext input, SceneRenderer renderer)
{
    renderer.AttachMouse(input.Mice.FirstOrDefault());

    foreach (var keyboard in input.Keyboards)
    {
        keyboard.KeyChar += (_, character) => renderer.HandleTextInput(character);
        keyboard.KeyDown += (_, key, _) =>
        {
            if (key == Key.Escape)
            {
                if (renderer.IsRenaming) renderer.HandleKey(key);
                else if (renderer.IsGrabbing) renderer.CancelGrab();
                else if (renderer.IsMouseCaptured) renderer.ReleaseMouse();
                return;
            }

            if (key == Key.F11)
            {
                isFullscreen = !isFullscreen;
                window.WindowState = isFullscreen ? WindowState.Fullscreen : WindowState.Normal;
                return;
            }

            renderer.HandleKey(key, keyboard.IsKeyPressed(Key.ControlLeft) || keyboard.IsKeyPressed(Key.ControlRight));
        };
    }
}