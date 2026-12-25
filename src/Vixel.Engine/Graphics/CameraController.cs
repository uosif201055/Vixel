using System.Numerics;
using Silk.NET.Input;

namespace Vixel.Engine.Graphics;

public sealed class CameraController
{
    private IMouse? _mouse;
    private float _yaw;
    private float _pitch;
    private bool _hasOrientation;
    private bool _mouseCaptured;

    public float MoveSpeed { get; set; } = 5f;
    public float MouseSensitivity { get; set; } = 0.0025f;
    public float MinimumPitch { get; set; } = -1.5533f;
    public float MaximumPitch { get; set; } = 1.5533f;
    public bool IsMouseCaptured => _mouseCaptured;

    public void AttachMouse(IMouse? mouse)
    {
        if (_mouse is not null)
        {
            _mouse.MouseDown -= OnMouseDown;
        }

        _mouse = mouse;
        if (_mouse is not null)
            _mouse.MouseDown += OnMouseDown;
    }

    public void Update(Camera camera, IKeyboard? keyboard, float deltaTime)
    {
        if (deltaTime <= 0f)
            return;

        EnsureOrientation(camera);

        if (keyboard is not null)
        {
            Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            Vector3 movement = Vector3.Zero;

            if (keyboard.IsKeyPressed(Key.W)) movement += forward;
            if (keyboard.IsKeyPressed(Key.S)) movement -= forward;
            if (keyboard.IsKeyPressed(Key.D)) movement += right;
            if (keyboard.IsKeyPressed(Key.A)) movement -= right;
            if (keyboard.IsKeyPressed(Key.E)) movement += Vector3.UnitY;
            if (keyboard.IsKeyPressed(Key.Q)) movement -= Vector3.UnitY;

            if (movement.LengthSquared() > 0.0001f)
            {
                movement = Vector3.Normalize(movement) * MoveSpeed * Math.Clamp(deltaTime, 0f, 0.1f);
                camera.Position += movement;
                camera.Target += movement;
            }
        }
    }

    public void ReleaseMouse()
    {
        if (_mouse?.Cursor is not null)
            _mouse.Cursor.CursorMode = CursorMode.Normal;

        _mouseCaptured = false;
    }

    private void OnMouseDown(IMouse mouse, MouseButton button)
    {
        if (button != MouseButton.Left || _mouseCaptured)
            return;

        EnsureOrientationFromMouseCamera();
        mouse.Cursor.CursorMode = CursorMode.Disabled;
        _mouseCaptured = true;
        mouse.MouseMove += OnMouseMove;
    }

    private void OnMouseMove(IMouse mouse, System.Numerics.Vector2 position)
    {
        if (!_mouseCaptured)
            return;

        _yaw += position.X * MouseSensitivity;
        _pitch = Math.Clamp(
            _pitch - position.Y * MouseSensitivity,
            MinimumPitch,
            MaximumPitch);
    }

    private void EnsureOrientation(Camera camera)
    {
        if (_hasOrientation)
        {
            ApplyOrientation(camera);
            return;
        }

        Vector3 direction = Vector3.Normalize(camera.Target - camera.Position);
        _yaw = MathF.Atan2(direction.Z, direction.X);
        _pitch = MathF.Asin(Math.Clamp(direction.Y, -1f, 1f));
        _hasOrientation = true;
    }

    private void EnsureOrientationFromMouseCamera()
    {
        // The first update initializes the camera orientation before mouse movement is applied.
    }

    private void ApplyOrientation(Camera camera)
    {
        Vector3 direction = new(
            MathF.Cos(_pitch) * MathF.Cos(_yaw),
            MathF.Sin(_pitch),
            MathF.Cos(_pitch) * MathF.Sin(_yaw));

        camera.Target = camera.Position + direction;
    }
}
