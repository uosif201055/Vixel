# VIXEL

VIXEL is an independent game creation and gaming platform. The project is being built around a custom engine, with a focus on creator-made games and social multiplayer experiences.

## Current engine foundation

- .NET 10
- Silk.NET for windowing, input, and OpenGL bindings
- OpenGL 3.3 core context
- Shader-based scene rendering
- Multiple render objects
- Keyboard controls and fullscreen switching
- Frame-rate diagnostics
- GitHub Actions build validation

Silk.NET provides access to the platform and graphics APIs. The renderer, physics, scene systems, and creator tools are VIXEL systems that will be developed in this project.

## Run the engine

Requirements:
- .NET 10 SDK
- A graphics driver that supports OpenGL 3.3

From the repository root:

```powershell
dotnet restore Vixel.slnx
dotnet run --project src/Vixel.Engine/Vixel.Engine.csproj
```

## Controls

- `F11`: Toggle fullscreen
- `Escape`: Close the engine

## Build

```powershell
dotnet build Vixel.slnx --configuration Release
```

## Project layout

```text
src/
  Vixel.Engine/
    Diagnostics/
    Graphics/
    Program.cs
    Vixel.Engine.csproj
```

## Development direction

The current renderer is an early foundation, not a finished game engine. Upcoming engine work will build toward 3D rendering, scene transforms, a camera, physics, player control, scripting, and VIXEL Studio.
