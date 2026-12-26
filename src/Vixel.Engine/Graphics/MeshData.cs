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


    public static MeshData CreatePyramid()
    {
        var data = new List<float>(72);
        Vector3 tip = new(0f, 0.5f, 0f);
        Vector3 a = new(-0.5f, -0.5f, -0.5f);
        Vector3 b = new(0.5f, -0.5f, -0.5f);
        Vector3 c = new(0.5f, -0.5f, 0.5f);
        Vector3 d = new(-0.5f, -0.5f, 0.5f);
        AddTriangle(data, a, b, tip); AddTriangle(data, b, c, tip);
        AddTriangle(data, c, d, tip); AddTriangle(data, d, a, tip);
        AddFace(data, new Vector3(0, -1, 0), a, b, c, d);
        return new MeshData("Pyramid", data.ToArray());
    }

    public static MeshData CreateSphere(int rings = 10, int segments = 16)
    {
        var data = new List<float>();
        for (int ring = 0; ring < rings; ring++)
        {
            float v0 = ring / (float)rings * MathF.PI;
            float v1 = (ring + 1) / (float)rings * MathF.PI;
            for (int segment = 0; segment < segments; segment++)
            {
                float u0 = segment / (float)segments * MathF.Tau;
                float u1 = (segment + 1) / (float)segments * MathF.Tau;
                Vector3 a = SpherePoint(v0, u0), b = SpherePoint(v1, u0);
                Vector3 c = SpherePoint(v1, u1), d = SpherePoint(v0, u1);
                AddSmoothTriangle(data, a, c, b); AddSmoothTriangle(data, a, d, c);
            }
        }
        return new MeshData("Sphere", data.ToArray());
    }

    private static Vector3 SpherePoint(float v, float u) =>
        new(MathF.Sin(v) * MathF.Cos(u) * 0.5f, MathF.Cos(v) * 0.5f, MathF.Sin(v) * MathF.Sin(u) * 0.5f);

    private static void AddSmoothTriangle(List<float> data, Vector3 a, Vector3 b, Vector3 c)
    {
        AddVertex(data, a, Vector3.Normalize(a)); AddVertex(data, b, Vector3.Normalize(b)); AddVertex(data, c, Vector3.Normalize(c));
    }

    private static void AddTriangle(List<float> data, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 center = (a + b + c) / 3f;
        Vector3 normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
        Vector3 outward = center - new Vector3(0f, -0.25f, 0f);
        if (Vector3.Dot(normal, outward) < 0f)
        {
            (b, c) = (c, b);
            normal = -normal;
        }
        AddVertex(data, a, normal); AddVertex(data, b, normal); AddVertex(data, c, normal);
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