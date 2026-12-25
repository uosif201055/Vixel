using System.Numerics;
using Silk.NET.Input;

namespace Vixel.Engine.Graphics;

public sealed class CameraController
{
    public float MoveSpeed { get; set; } = 5f;

    public void Update(Camera camera, IKeyboard? keyboard, float deltaTime)
    {
        if (keyboard is null || deltaTime <= 0f)
            return;

        Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        Vector3 movement = Vector3.Zero;

        if (keyboard.IsKeyPressed(Key.W)) movement += forward;
        if (keyboard.IsKeyPressed(Key.S)) movement -= forward;
        if (keyboard.IsKeyPressed(Key.D)) movement += right;
        if (keyboard.IsKeyPressed(Key.A)) movement -= right;
        if (keyboard.IsKeyPressed(Key.E)) movement += Vector3.UnitY;
        if (keyboard.IsKeyPressed(Key.Q)) movement -= Vector3.UnitY;

        if (movement.LengthSquared() < 0.0001f)
            return;

        movement = Vector3.Normalize(movement) * MoveSpeed * Math.Clamp(deltaTime, 0f, 0.1f);
        camera.Position += movement;
        camera.Target += movement;
    }
}
