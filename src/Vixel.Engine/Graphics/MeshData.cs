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
            -0.5f, 0f,  0.5f, 0f, 1f, 0f,
             0.5f, 0f,  0.5f, 0f, 1f, 0f,
            -0.5f, 0f, -0.5f, 0f, 1f, 0f,
             0.5f, 0f,  0.5f, 0f, 1f, 0f,
             0.5f, 0f, -0.5f, 0f, 1f, 0f
        ];
        return new MeshData("Plane", vertices);
    }

    public static MeshData CreateGridChunk(int chunkSize = 20)
    {
        var data = new List<float>();
        const float thickness = 0.012f;
        for (int i = 0; i <= chunkSize; i++)
        {
            float coordinate = i;
            AddQuad(data, new Vector3(coordinate - thickness, 0.008f, 0), new Vector3(coordinate + thickness, 0.008f, 0),
                new Vector3(coordinate + thickness, 0.008f, chunkSize), new Vector3(coordinate - thickness, 0.008f, chunkSize));
            AddQuad(data, new Vector3(0, 0.008f, coordinate - thickness), new Vector3(chunkSize, 0.008f, coordinate - thickness),
                new Vector3(chunkSize, 0.008f, coordinate + thickness), new Vector3(0, 0.008f, coordinate + thickness));
        }
        return new MeshData("Editor Grid Chunk", data.ToArray());
    }

    public static MeshData CreateGrid(int halfExtent = 20)
    {
        var data = new List<float>();
        for (int i = -halfExtent; i <= halfExtent; i++)
        {
            AddQuad(data, new Vector3(i - 0.006f, 0.008f, -halfExtent), new Vector3(i + 0.006f, 0.008f, -halfExtent),
                new Vector3(i + 0.006f, 0.008f, halfExtent), new Vector3(i - 0.006f, 0.008f, halfExtent));
            AddQuad(data, new Vector3(-halfExtent, 0.008f, i - 0.006f), new Vector3(halfExtent, 0.008f, i - 0.006f),
                new Vector3(halfExtent, 0.008f, i + 0.006f), new Vector3(-halfExtent, 0.008f, i + 0.006f));
        }
        return new MeshData("Editor Grid", data.ToArray());
    }

    private static void AddQuad(List<float> data, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 normal = Vector3.UnitY;
        AddVertex(data, a, normal); AddVertex(data, c, normal); AddVertex(data, b, normal);
        AddVertex(data, a, normal); AddVertex(data, d, normal); AddVertex(data, c, normal);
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