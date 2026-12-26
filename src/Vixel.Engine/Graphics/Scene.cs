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
        MeshData cube = MeshData.CreateCube();
        var scene = new Scene("VIXEL Starter Scene");

        var blueCube = new SceneObject("Blue Cube", cube, new Vector4(0.12f, 0.55f, 1f, 1f));
        blueCube.Transform.Position = new Vector3(-1.15f, 0.65f, 0f);
        blueCube.Transform.Scale = new Vector3(0.85f);
        scene.Add(blueCube);

        var orangeCube = new SceneObject("Orange Cube", cube, new Vector4(1f, 0.38f, 0.12f, 1f));
        orangeCube.Transform.Position = new Vector3(1.15f, 0.65f, 0f);
        orangeCube.Transform.Scale = new Vector3(0.85f);
        scene.Add(orangeCube);

        var floor = new SceneObject("Ground", MeshData.CreatePlane(), new Vector4(0.19f, 0.21f, 0.26f, 1f));
        floor.Transform.Position = new Vector3(0f, -0.03f, 0f);
        floor.Transform.Scale = new Vector3(40f, 1f, 40f);
        scene.Add(floor);

        var keyLight = new SceneObject("Point Light", MeshData.CreateSphere(), new Vector4(1f, 0.9f, 0.68f, 1f))
        {
            IsPointLight = true,
            LightIntensity = 3.5f,
            LightRange = 22f,
            LightColor = new Vector4(1f, 0.9f, 0.68f, 1f),
            CanCollide = false
        };
        keyLight.Transform.Position = new Vector3(0f, 5f, 2f);
        keyLight.Transform.Scale = new Vector3(0.28f);
        scene.Add(keyLight);

        return scene;
    }
}