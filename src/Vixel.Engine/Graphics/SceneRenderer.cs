using System.Numerics;
using Silk.NET.OpenGL;
using Silk.NET.Input;

namespace Vixel.Engine.Graphics;

public sealed class SceneRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly uint _shader;
    private readonly int _modelLocation;
    private readonly int _viewLocation;
    private readonly int _projectionLocation;
    private readonly int _colorLocation;
    private readonly Camera _camera = new();
    private readonly CameraController _cameraController = new();
    private readonly Scene _scene = Scene.CreateDemoScene();
    private readonly Dictionary<MeshData, GpuMesh> _gpuMeshes = new();
    private SceneObject? _selected;
    private int _objectNumber = 1;
    private bool _disposed;

    private const string VertexShader = """
        #version 330 core
        layout (location = 0) in vec3 aPosition;
        layout (location = 1) in vec3 aNormal;
        uniform mat4 uModel;
        uniform mat4 uView;
        uniform mat4 uProjection;
        out vec3 vNormal;
        void main()
        {
            vec4 worldPosition = uModel * vec4(aPosition, 1.0);
            vNormal = mat3(transpose(inverse(uModel))) * aNormal;
            gl_Position = uProjection * uView * worldPosition;
        }
        """;

    private const string FragmentShader = """
        #version 330 core
        in vec3 vNormal;
        uniform vec4 uColor;
        out vec4 FragColor;
        void main()
        {
            vec3 normal = normalize(vNormal);
            vec3 lightDirection = normalize(vec3(-0.45, 0.85, 0.55));
            float diffuse = max(dot(normal, lightDirection), 0.0);
            float lighting = 0.22 + diffuse * 0.78;
            FragColor = vec4(uColor.rgb * lighting, uColor.a);
        }
        """;

    public SceneRenderer(GL gl)
    {
        _gl = gl ?? throw new ArgumentNullException(nameof(gl));
        _shader = CreateShaderProgram();
        _modelLocation = _gl.GetUniformLocation(_shader, "uModel");
        _viewLocation = _gl.GetUniformLocation(_shader, "uView");
        _projectionLocation = _gl.GetUniformLocation(_shader, "uProjection");
        _colorLocation = _gl.GetUniformLocation(_shader, "uColor");

        try
        {
            foreach (SceneObject sceneObject in _scene.Objects)
                EnsureMeshUploaded(sceneObject.Mesh);

            _selected = _scene.Objects.FirstOrDefault(x => x.Name == "Blue Cube");
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Less);
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(TriangleFace.Back);

            Console.WriteLine($"[VIXEL] Scene loaded: {_scene.Name}");
            PrintHierarchy();
            Console.WriteLine("[VIXEL] Studio editor controls are ready");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool IsMouseCaptured => _cameraController.IsMouseCaptured;
    public void AttachMouse(IMouse? mouse) => _cameraController.AttachMouse(mouse);
    public void ReleaseMouse() => _cameraController.ReleaseMouse();
    public void Resize(uint width, uint height) => _camera.Resize(width, height);

    public void Update(float deltaTime, IKeyboard? keyboard = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _cameraController.Update(_camera, keyboard, deltaTime);
    }

    public void HandleKey(Key key)
    {
        if (_cameraController.IsFlying)
            return;

        switch (key)
        {
            case Key.Tab:
                SelectNext();
                break;
            case Key.Delete:
                DeleteSelected();
                break;
            case Key.N:
                AddCube();
                break;
            case Key.F:
                FocusSelected();
                break;
            case Key.H:
                if (_selected is not null)
                {
                    _selected.Visible = !_selected.Visible;
                    PrintSelection();
                }
                break;
            case Key.Up:
                MoveSelected(new Vector3(0f, 0f, -0.25f));
                break;
            case Key.Down:
                MoveSelected(new Vector3(0f, 0f, 0.25f));
                break;
            case Key.Left:
                MoveSelected(new Vector3(-0.25f, 0f, 0f));
                break;
            case Key.Right:
                MoveSelected(new Vector3(0.25f, 0f, 0f));
                break;
            case Key.PageUp:
                MoveSelected(new Vector3(0f, 0.25f, 0f));
                break;
            case Key.PageDown:
                MoveSelected(new Vector3(0f, -0.25f, 0f));
                break;
        }
    }

    private void SelectNext()
    {
        if (_scene.Objects.Count == 0)
        {
            _selected = null;
            return;
        }

        int index = _selected is null ? -1 : _scene.Objects.ToList().IndexOf(_selected);
        for (int offset = 1; offset <= _scene.Objects.Count; offset++)
        {
            SceneObject candidate = _scene.Objects[(index + offset) % _scene.Objects.Count];
            if (candidate.Name != "Editor Grid" && candidate.Name != "Ground")
            {
                _selected = candidate;
                PrintSelection();
                return;
            }
        }
    }

    private void DeleteSelected()
    {
        if (_selected is null || _selected.Name == "Editor Grid" || _selected.Name == "Ground")
            return;

        string removedName = _selected.Name;
        _scene.Remove(_selected);
        _selected = null;
        Console.WriteLine($"[VIXEL] Deleted: {removedName}");
        SelectNext();
        PrintHierarchy();
    }

    private void AddCube()
    {
        MeshData cube = MeshData.CreateCube();
        var created = new SceneObject($"Cube {_objectNumber++}", cube, new Vector4(0.2f, 0.72f, 0.48f, 1f));
        created.Transform.Position = _selected?.Transform.Position + new Vector3(1.25f, 0f, 0f) ?? new Vector3(0f, 0.5f, 0f);
        _scene.Add(created);
        EnsureMeshUploaded(cube);
        _selected = created;
        Console.WriteLine($"[VIXEL] Created: {created.Name}");
        PrintHierarchy();
        PrintSelection();
    }

    private void MoveSelected(Vector3 offset)
    {
        if (_selected is null || _selected.Name == "Editor Grid" || _selected.Name == "Ground")
            return;
        _selected.Transform.Position += offset;
        PrintSelection();
    }

    private void FocusSelected()
    {
        if (_selected is null)
            return;

        Vector3 direction = Vector3.Normalize(_camera.Target - _camera.Position);
        if (!float.IsFinite(direction.X) || direction.LengthSquared() < 0.001f)
            direction = Vector3.Normalize(new Vector3(-1f, -0.5f, -1f));

        _camera.Target = _selected.Transform.Position;
        _camera.Position = _camera.Target - direction * 6f;
    }

    private void PrintHierarchy()
    {
        Console.WriteLine("[VIXEL] Scene hierarchy:");
        foreach (SceneObject item in _scene.Objects)
            Console.WriteLine($"  {(ReferenceEquals(item, _selected) ? "> " : "  ")}{item.Name}{(item.Visible ? "" : " [hidden]")}");
    }

    private void PrintSelection()
    {
        if (_selected is null)
            return;

        Vector3 p = _selected.Transform.Position;
        Console.WriteLine($"[VIXEL] Selected: {_selected.Name} | Position X:{p.X:0.00} Y:{p.Y:0.00} Z:{p.Z:0.00} | Visible:{_selected.Visible}");
    }

    private void EnsureMeshUploaded(MeshData mesh)
    {
        if (!_gpuMeshes.ContainsKey(mesh))
            _gpuMeshes.Add(mesh, CreateGpuMesh(mesh));
    }

    public void Render()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _gl.UseProgram(_shader);
        SetMatrix(_viewLocation, _camera.View);
        SetMatrix(_projectionLocation, _camera.Projection);

        foreach (SceneObject sceneObject in _scene.Objects)
        {
            if (!sceneObject.Visible)
                continue;

            EnsureMeshUploaded(sceneObject.Mesh);
            GpuMesh mesh = _gpuMeshes[sceneObject.Mesh];
            SetMatrix(_modelLocation, sceneObject.Transform.Matrix);

            Vector4 color = sceneObject.Color;
            if (ReferenceEquals(sceneObject, _selected))
                color = Vector4.Lerp(color, new Vector4(1f, 0.85f, 0.2f, 1f), 0.48f);

            _gl.Uniform4(_colorLocation, color.X, color.Y, color.Z, color.W);
            _gl.BindVertexArray(mesh.Vao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)mesh.VertexCount);
        }

        _gl.BindVertexArray(0);
        _gl.UseProgram(0);
    }

    private unsafe void SetMatrix(int location, Matrix4x4 matrix)
    {
        _gl.UniformMatrix4(location, 1, false, (float*)&matrix);
    }

    private unsafe GpuMesh CreateGpuMesh(MeshData mesh)
    {
        uint vao = _gl.GenVertexArray();
        uint vbo = _gl.GenBuffer();

        try
        {
            _gl.BindVertexArray(vao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
            fixed (float* pointer = mesh.Vertices)
            {
                _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(mesh.Vertices.Length * sizeof(float)), pointer, BufferUsageARB.StaticDraw);
            }

            uint stride = 6 * sizeof(float);
            _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            _gl.EnableVertexAttribArray(0);
            _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));
            _gl.EnableVertexAttribArray(1);
            return new GpuMesh(vao, vbo, mesh.VertexCount);
        }
        catch
        {
            _gl.DeleteBuffer(vbo);
            _gl.DeleteVertexArray(vao);
            throw;
        }
        finally
        {
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
            _gl.BindVertexArray(0);
        }
    }

    private uint CreateShaderProgram()
    {
        uint vertex = 0, fragment = 0, program = 0;
        try
        {
            vertex = CompileShader(ShaderType.VertexShader, VertexShader);
            fragment = CompileShader(ShaderType.FragmentShader, FragmentShader);
            program = _gl.CreateProgram();
            _gl.AttachShader(program, vertex);
            _gl.AttachShader(program, fragment);
            _gl.LinkProgram(program);
            _gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out int status);
            if (status == 0)
                throw new InvalidOperationException($"Shader linking failed: {_gl.GetProgramInfoLog(program)}");
            return program;
        }
        catch
        {
            if (program != 0) _gl.DeleteProgram(program);
            throw;
        }
        finally
        {
            if (vertex != 0) _gl.DeleteShader(vertex);
            if (fragment != 0) _gl.DeleteShader(fragment);
        }
    }

    private uint CompileShader(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
        if (status == 0)
        {
            string log = _gl.GetShaderInfoLog(shader);
            _gl.DeleteShader(shader);
            throw new InvalidOperationException($"Shader compilation failed ({type}): {log}");
        }
        return shader;
    }

    public void Dispose()
    {
        if (_disposed) return;
        foreach (GpuMesh mesh in _gpuMeshes.Values)
        {
            _gl.DeleteBuffer(mesh.Vbo);
            _gl.DeleteVertexArray(mesh.Vao);
        }
        _gpuMeshes.Clear();
        _gl.DeleteProgram(_shader);
        _disposed = true;
    }

    private sealed record GpuMesh(uint Vao, uint Vbo, int VertexCount);
}