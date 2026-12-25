using System.Numerics;

namespace Vixel.Engine.Graphics;

public sealed class MeshData
{
    public string Name { get; }
    public float[] Vertices { get; }
    public int VertexCount => Vertices.Length / 6;

    public MeshData(string name, float[] vertices)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Mesh name cannot be empty.", nameof(name));
        if (vertices is null || vertices.Length == 0 || vertices.Length % 6 != 0)
            throw new ArgumentException("Mesh vertices must contain position and normal data.", nameof(vertices));

        Name = name;
        Vertices = vertices;
    }

    public static MeshData CreateCube()
    {
        var data = new List<float>(216);
        AddFace(data, new(0, 0, 1), new(-.5f, -.5f, .5f), new(.5f, -.5f, .5f), new(.5f, .5f, .5f), new(-.5f, .5f, .5f));
        AddFace(data, new(0, 0, -1), new(.5f, -.5f, -.5f), new(-.5f, -.5f, -.5f), new(-.5f, .5f, -.5f), new(.5f, .5f, -.5f));
        AddFace(data, new(1, 0, 0), new(.5f, -.5f, .5f), new(.5f, -.5f, -.5f), new(.5f, .5f, -.5f), new(.5f, .5f, .5f));
        AddFace(data, new(-1, 0, 0), new(-.5f, -.5f, -.5f), new(-.5f, -.5f, .5f), new(-.5f, .5f, .5f), new(-.5f, .5f, -.5f));
        AddFace(data, new(0, 1, 0), new(-.5f, .5f, .5f), new(.5f, .5f, .5f), new(.5f, .5f, -.5f), new(-.5f, .5f, -.5f));
        AddFace(data, new(0, -1, 0), new(-.5f, -.5f, -.5f), new(.5f, -.5f, -.5f), new(.5f, -.5f, .5f), new(-.5f, -.5f, .5f));
        return new MeshData("Cube", data.ToArray());
    }

    public static MeshData CreatePlane()
    {
        float[] vertices =
        [
            -0.5f, 0f, -0.5f, 0f, 1f, 0f,
             0.5f, 0f, -0.5f, 0f, 1f, 0f,
             0.5f, 0f,  0.5f, 0f, 1f, 0f,
            -0.5f, 0f, -0.5f, 0f, 1f, 0f,
             0.5f, 0f,  0.5f, 0f, 1f, 0f,
            -0.5f, 0f,  0.5f, 0f, 1f, 0f
        ];
        return new MeshData("Plane", vertices);
    }

    private static void AddFace(List<float> data, Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        AddVertex(data, a, normal); AddVertex(data, b, normal); AddVertex(data, c, normal);
        AddVertex(data, a, normal); AddVertex(data, c, normal); AddVertex(data, d, normal);
    }

    private static void AddVertex(List<float> data, Vector3 position, Vector3 normal)
    {
        data.Add(position.X); data.Add(position.Y); data.Add(position.Z);
        data.Add(normal.X); data.Add(normal.Y); data.Add(normal.Z);
    }
}
