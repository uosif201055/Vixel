using System.Numerics;
using System.Text.Json;

namespace Vixel.Engine.Graphics;

public static class SceneFile
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string GetDefaultPath(string sceneName)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VIXEL Projects");
        Directory.CreateDirectory(folder);
        string safeName = string.Concat(sceneName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        return Path.Combine(folder, safeName + ".vixel");
    }

    public static void Save(Scene scene, string path)
    {
        var data = new SceneData { Name = scene.Name, Objects = scene.Objects.Select(item => new ObjectData
        {
            Name = item.Name, Mesh = item.Mesh.Name,
            Position = [item.Transform.Position.X, item.Transform.Position.Y, item.Transform.Position.Z],
            Rotation = [item.Transform.Rotation.X, item.Transform.Rotation.Y, item.Transform.Rotation.Z],
            Scale = [item.Transform.Scale.X, item.Transform.Scale.Y, item.Transform.Scale.Z],
            Color = [item.Color.X, item.Color.Y, item.Color.Z, item.Color.W],
            Visible = item.Visible, Transparency = item.Transparency, CanCollide = item.CanCollide,
            IsPointLight = item.IsPointLight, IsSpawnPoint = item.IsSpawnPoint, LightIntensity = item.LightIntensity, LightRange = item.LightRange,
            LightColor = [item.LightColor.X, item.LightColor.Y, item.LightColor.Z, item.LightColor.W]
        }).ToList() };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(data, Options));
    }

    public static Scene Load(string path)
    {
        var data = JsonSerializer.Deserialize<SceneData>(File.ReadAllText(path), Options) ?? throw new InvalidDataException("Invalid VIXEL project file.");
        var scene = new Scene(string.IsNullOrWhiteSpace(data.Name) ? "Untitled" : data.Name);
        foreach (ObjectData item in data.Objects)
        {
            MeshData mesh = item.Mesh switch { "Pyramid" => MeshData.CreatePyramid(), "Sphere" => MeshData.CreateSphere(), "Plane" => MeshData.CreatePlane(), _ => MeshData.CreateCube() };
            var obj = new SceneObject(item.Name, mesh, V4(item.Color, Vector4.One))
            {
                Visible = item.Visible, Transparency = item.Transparency, CanCollide = item.CanCollide,
                IsPointLight = item.IsPointLight, IsSpawnPoint = item.IsSpawnPoint, LightIntensity = item.LightIntensity, LightRange = item.LightRange,
                LightColor = V4(item.LightColor, new Vector4(1f, .92f, .72f, 1f))
            };
            obj.Transform.Position = V3(item.Position); obj.Transform.Rotation = V3(item.Rotation);
            obj.Transform.Scale = V3(item.Scale, Vector3.One); scene.Add(obj);
        }
        return scene;
    }

    private static Vector3 V3(float[]? v, Vector3? fallback = null) => v is { Length: >= 3 } ? new Vector3(v[0], v[1], v[2]) : fallback ?? Vector3.Zero;
    private static Vector4 V4(float[]? v, Vector4 fallback) => v is { Length: >= 4 } ? new Vector4(v[0], v[1], v[2], v[3]) : fallback;
    private sealed class SceneData { public string Name { get; set; } = "Untitled"; public List<ObjectData> Objects { get; set; } = []; }
    private sealed class ObjectData
    {
        public string Name { get; set; } = "Object"; public string Mesh { get; set; } = "Cube";
        public float[] Position { get; set; } = [0, 0, 0]; public float[] Rotation { get; set; } = [0, 0, 0];
        public float[] Scale { get; set; } = [1, 1, 1]; public float[] Color { get; set; } = [1, 1, 1, 1];
        public bool Visible { get; set; } = true; public float Transparency { get; set; } public bool CanCollide { get; set; } = true;
        public bool IsPointLight { get; set; } public bool IsSpawnPoint { get; set; } public float LightIntensity { get; set; } = 2f; public float LightRange { get; set; } = 12f;
        public float[] LightColor { get; set; } = [1, .92f, .72f, 1];
    }
}