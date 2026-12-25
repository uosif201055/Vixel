# VIXEL

VIXEL is an independent game creation and gaming platform built around a custom engine. Its direction combines creator-made games and discovery with social, playful multiplayer spaces.

## Engine milestone

The engine now has an initial real-time 3D rendering path:

- OpenGL 3.3 core rendering through Silk.NET
- Perspective camera with automatic aspect-ratio updates
- 3D mesh data with position and normal attributes
- Object transforms for position, rotation, and scale
- Model, view, and projection matrix pipeline
- Depth testing and back-face culling
- Basic directional lighting
- Multiple independently transformed 3D objects
- Per-frame scene updates and animated demo cubes
- Keyboard controls and fullscreen switching
- Frame-rate diagnostics and GitHub Actions build validation

Silk.NET provides platform and graphics API bindings. The renderer, scene, transform, and future physics and creator systems are VIXEL code.

## Run the engine

Requirements:
- .NET 10 SDK
- A graphics driver supporting OpenGL 3.3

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
      Camera.cs
      SceneRenderer.cs
      Transform.cs
    Program.cs
    Vixel.Engine.csproj
```

## Next engine work

The current milestone establishes the 3D rendering pipeline. The next systems can build on it: reusable mesh assets, scene entities, editor controls, materials, physics, player controllers, scripting, and VIXEL Studio.
