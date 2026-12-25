# VIXEL

VIXEL is an independent game creation and gaming platform built around a custom engine. Its direction combines creator-made games and discovery with social, playful multiplayer spaces.

## Current engine features

- OpenGL 3.3 core renderer through Silk.NET
- Perspective camera with automatic aspect-ratio updates
- 3D meshes with vertex positions and normals
- Reusable mesh assets uploaded once and shared by scene objects
- Scene and scene-object architecture
- Object transforms for position, rotation, and scale
- Visibility control per scene object
- Cube and ground-plane primitive meshes
- Depth testing, back-face culling, and basic directional lighting
- Animated demo objects
- First-person mouse-look camera with captured cursor
- Pitch limits to prevent camera flipping
- Keyboard fly camera controls
- Frame-rate diagnostics and GitHub Actions build validation

Silk.NET provides platform and graphics API bindings. The renderer, scene, transforms, mesh data, and future physics and creator systems are VIXEL code.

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

- Left-click the window to capture the mouse
- Move the mouse to look around
- `Escape`: Release the mouse; press again to close
- `W`: Move camera forward
- `S`: Move camera backward
- `A`: Move camera left
- `D`: Move camera right
- `E`: Move camera up
- `Q`: Move camera down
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
      CameraController.cs
      MeshData.cs
      Scene.cs
      SceneObject.cs
      SceneRenderer.cs
      Transform.cs
    Program.cs
    Vixel.Engine.csproj
```

## Next systems

The engine now has the beginnings of a scene-based world. Future milestones can add object hierarchy, material assets, physics, player controllers, scripting, and VIXEL Studio.
