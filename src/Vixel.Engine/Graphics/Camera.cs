using System.Numerics;

namespace Vixel.Engine.Graphics;

public sealed class Camera
{
    public Vector3 Position { get; set; } = new(4f, 3f, 6f);
    public Vector3 Target { get; set; } = Vector3.Zero;
    public float FieldOfView { get; set; } = MathF.PI / 3f;
    public float NearPlane { get; set; } = 0.1f;
    public float FarPlane { get; set; } = 100f;
    public float AspectRatio { get; private set; } = 16f / 9f;

    public Matrix4x4 View => Matrix4x4.CreateLookAt(Position, Target, Vector3.UnitY);

    public Matrix4x4 Projection =>
        Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, AspectRatio, NearPlane, FarPlane);

    public void Resize(uint width, uint height)
    {
        if (width == 0 || height == 0)
            return;

        AspectRatio = width / (float)height;
    }
}
