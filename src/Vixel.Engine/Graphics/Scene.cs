using System.Numerics;

namespace Vixel.Engine.Graphics;

public sealed class Scene
{
    private readonly List<SceneObject> _objects = [];

    public string Name { get; set; }
    public IReadOnlyList<SceneObject> Objects => _objects;

    public Scene(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Scene name cannot be empty.", nameof(name));
        Name = name;
    }

    public void Add(SceneObject sceneObject)
    {
        ArgumentNullException.ThrowIfNull(sceneObject);
        if (_objects.Contains(sceneObject))
            throw new InvalidOperationException("This object already belongs to the scene.");
        _objects.Add(sceneObject);
    }

    public bool Remove(SceneObject sceneObject) => _objects.Remove(sceneObject);

    public static Scene CreateDemoScene()
    {
        var scene = new Scene("New VIXEL Project");
        var baseplate = new SceneObject("Baseplate", MeshData.CreateCube(), new Vector4(0.32f, 0.36f, 0.42f, 1f));
        baseplate.Transform.Position = new Vector3(0f, -0.5f, 0f);
        baseplate.Transform.Scale = new Vector3(50f, 1f, 50f);
        scene.Add(baseplate);

        var light = new SceneObject("Point Light", MeshData.CreateSphere(), new Vector4(1f, 0.94f, 0.82f, 1f))
        {
            IsPointLight = true, LightIntensity = 4.5f, LightRange = 32f,
            LightColor = new Vector4(1f, 0.94f, 0.82f, 1f), CanCollide = false
        };
        light.Transform.Position = new Vector3(0f, 8f, 3f);
        light.Transform.Scale = new Vector3(0.28f);
        scene.Add(light);

        var spawn = new SceneObject("Spawn Point", MeshData.CreateCube(), new Vector4(0.18f, 0.82f, 0.48f, 1f))
        {
            IsSpawnPoint = true,
            CanCollide = false
        };
        spawn.Transform.Position = new Vector3(0f, 0.08f, 0f);
        spawn.Transform.Scale = new Vector3(2.2f, 0.16f, 2.2f);
        scene.Add(spawn);
        return scene;
    }

    public void ReplaceObjects(IEnumerable<SceneObject> objects)
    {
        _objects.Clear();
        _objects.AddRange(objects);
    }
}
