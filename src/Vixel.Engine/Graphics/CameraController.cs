using System.Numerics;
using Silk.NET.Input;

namespace Vixel.Engine.Graphics;

public sealed class CameraController
{
    private IMouse? _mouse;
    private float _yaw;
    private float _pitch;
    private bool _hasOrientation;
    private bool _isFlying;
    private bool _ignoreNextMouseMove;
    private Vector2 _lastMousePosition;

    public float MoveSpeed { get; set; } = 8f;
    public float FastMoveMultiplier { get; set; } = 4f;
    public float MouseSensitivity { get; set; } = 0.0025f;
    public float MinimumPitch { get; set; } = -1.5533f;
    public float MaximumPitch { get; set; } = 1.5533f;
    public bool IsFlying => _isFlying;
    public bool IsMouseCaptured => _isFlying;
    public Vector3 LookDirection => GetForward();
    public Func<Vector2, bool>? CanCaptureAt { get; set; }

    public void SetLookDirection(Vector3 direction)
    {
        if (direction.LengthSquared() < 0.0001f) return;
        direction = Vector3.Normalize(direction);
        _yaw = MathF.Atan2(direction.Z, direction.X);
        _pitch = Math.Clamp(MathF.Asin(Math.Clamp(direction.Y, -1f, 1f)), MinimumPitch, MaximumPitch);
        _hasOrientation = true;
    }

    public void UpdateLook(Camera camera)
    {
        if (_isFlying) ApplyOrientation(camera);
    }

    public void AttachMouse(IMouse? mouse)
    {
        if (_mouse is not null)
        {
            _mouse.MouseDown -= OnMouseDown;
            _mouse.MouseUp -= OnMouseUp;
            _mouse.MouseMove -= OnMouseMove;
        }

        _mouse = mouse;

        if (_mouse is not null)
        {
            _mouse.MouseDown += OnMouseDown;
            _mouse.MouseUp += OnMouseUp;
        }

        StopFlying();
    }

    public void Update(Camera camera, IKeyboard? keyboard, float deltaTime)
    {
        if (deltaTime <= 0f)
            return;

        EnsureOrientation(camera);

        if (!_isFlying || keyboard is null)
            return;

        float frameTime = Math.Clamp(deltaTime, 0f, 0.1f);
        float speed = MoveSpeed;

        if (keyboard.IsKeyPressed(Key.ShiftLeft) || keyboard.IsKeyPressed(Key.ShiftRight))
            speed *= FastMoveMultiplier;

        Vector3 forward = GetForward();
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
            movement = Vector3.Normalize(movement) * speed * frameTime;
            camera.Position += movement;
        }

        ApplyOrientation(camera);
    }

    public void StopFlying()
    {
        if (_mouse is not null)
        {
            _mouse.MouseMove -= OnMouseMove;

            if (_mouse.Cursor is not null)
                _mouse.Cursor.CursorMode = CursorMode.Normal;
        }

        _isFlying = false;
        _ignoreNextMouseMove = false;
    }

    public void ReleaseMouse() => StopFlying();

    private void OnMouseDown(IMouse mouse, MouseButton button)
    {
        if (button != MouseButton.Right || _isFlying || (CanCaptureAt is not null && !CanCaptureAt(mouse.Position)))
            return;

        _isFlying = true;
        _ignoreNextMouseMove = true;
        _lastMousePosition = mouse.Position;
        mouse.Cursor.CursorMode = CursorMode.Disabled;
        mouse.MouseMove += OnMouseMove;
    }

    private void OnMouseUp(IMouse mouse, MouseButton button)
    {
        if (button == MouseButton.Right)
            StopFlying();
    }

    private void OnMouseMove(IMouse mouse, Vector2 position)
    {
        if (!_isFlying)
            return;

        if (_ignoreNextMouseMove)
        {
            _lastMousePosition = position;
            _ignoreNextMouseMove = false;
            return;
        }

        Vector2 delta = position - _lastMousePosition;
        _lastMousePosition = position;

        _yaw += delta.X * MouseSensitivity;
        _pitch = Math.Clamp(
            _pitch - delta.Y * MouseSensitivity,
            MinimumPitch,
            MaximumPitch);
    }

    private void EnsureOrientation(Camera camera)
    {
        if (_hasOrientation)
            return;

        Vector3 direction = Vector3.Normalize(camera.Target - camera.Position);
        _yaw = MathF.Atan2(direction.Z, direction.X);
        _pitch = MathF.Asin(Math.Clamp(direction.Y, -1f, 1f));
        _hasOrientation = true;
    }

    private Vector3 GetForward()
    {
        return Vector3.Normalize(new Vector3(
            MathF.Cos(_pitch) * MathF.Cos(_yaw),
            MathF.Sin(_pitch),
            MathF.Cos(_pitch) * MathF.Sin(_yaw)));
    }

    private void ApplyOrientation(Camera camera)
    {
        camera.Target = camera.Position + GetForward();
    }
}
