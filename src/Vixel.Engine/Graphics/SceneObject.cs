using System.Numerics;

namespace Vixel.Engine.Graphics;

public sealed class SceneObject
{
    public string Name { get; set; }
    public Transform Transform { get; } = new();
    public MeshData Mesh { get; }
    public Vector4 Color { get; set; } = Vector4.One;
    public bool Visible { get; set; } = true;
    public float Transparency { get; set; }
    public bool CanCollide { get; set; } = true;

    public SceneObject(string name, MeshData mesh, Vector4 color)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Scene object name cannot be empty.", nameof(name));

        Name = name;
        Mesh = mesh ?? throw new ArgumentNullException(nameof(mesh));
        Color = color;
    }
}
