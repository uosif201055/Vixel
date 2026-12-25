
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Vixel.Engine.Graphics;

var options = WindowOptions.Default with
{
    Size = new Vector2D<int>(1280, 720),
    Title = "VIXEL ENGINE",
    API = new GraphicsAPI(
        ContextAPI.OpenGL,
        new APIVersion(3, 3)
    )
};

using IWindow window = Window.Create(options);

GL? gl = null;
IInputContext? input = null;
SceneRenderer? renderer = null;

window.Load += () =>
{
    Console.WriteLine("[VIXEL] Initializing graphics...");

    gl = window.CreateOpenGL();
    input = window.CreateInput();

    gl.Viewport(window.FramebufferSize);
    gl.ClearColor(0.025f, 0.025f, 0.04f, 1.0f);

    renderer = new SceneRenderer(gl);

    foreach (var keyboard in input.Keyboards)
    {
        keyboard.KeyDown += (keyboard, key, keyCode) =>
        {
            if (key == Key.Escape)
                window.Close();

            if (key == Key.F11)
            {
                window.WindowState =
                    window.WindowState == WindowState.Fullscreen
                        ? WindowState.Normal
                        : WindowState.Fullscreen;
            }
        };
    }

    Console.WriteLine("[VIXEL] Graphics initialized");
    Console.WriteLine("[VIXEL] Scene renderer ready");
};

window.FramebufferResize += size =>
{
    gl?.Viewport(size);
};

window.Render += deltaTime =>
{
    if (gl is null)
        return;

    gl.Clear(
        ClearBufferMask.ColorBufferBit |
        ClearBufferMask.DepthBufferBit
    );

    renderer?.Render();
};

window.Closing += () =>
{
    Console.WriteLine("[VIXEL] Closing engine...");

    renderer?.Dispose();
    input?.Dispose();
    gl?.Dispose();
};

Console.WriteLine("[VIXEL] Creating window...");

window.Run();

Console.WriteLine("[VIXEL] Engine shut down");
