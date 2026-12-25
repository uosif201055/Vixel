using System.Numerics;
using Silk.NET.OpenGL;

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
    private readonly List<RenderObject> _objects = new();
    private bool _disposed;
    private float _elapsed;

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
            _objects.Add(CreateCube(
                new Transform { Position = new Vector3(-1.15f, 0f, 0f), Scale = new Vector3(0.85f) },
                new Vector4(0.12f, 0.55f, 1f, 1f)));
            _objects.Add(CreateCube(
                new Transform { Position = new Vector3(1.15f, 0f, 0f), Scale = new Vector3(0.85f) },
                new Vector4(1f, 0.38f, 0.12f, 1f)));

            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(DepthFunction.Less);
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(TriangleFace.Back);

            Console.WriteLine("[VIXEL] 3D scene created");
            Console.WriteLine($"[VIXEL] Meshes loaded: {_objects.Count}");
            Console.WriteLine("[VIXEL] Perspective camera initialized");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Resize(uint width, uint height) => _camera.Resize(width, height);

    public void Update(float deltaTime)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _elapsed += Math.Clamp(deltaTime, 0f, 0.1f);

        if (_objects.Count > 0)
            _objects[0].Transform.Rotation = new Vector3(0.25f, _elapsed * 0.65f, 0f);
        if (_objects.Count > 1)
            _objects[1].Transform.Rotation = new Vector3(_elapsed * 0.35f, -_elapsed * 0.45f, 0.15f);
    }

    public void Render()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _gl.UseProgram(_shader);
        SetMatrix(_viewLocation, _camera.View);
        SetMatrix(_projectionLocation, _camera.Projection);

        foreach (var renderObject in _objects)
        {
            SetMatrix(_modelLocation, renderObject.Transform.Matrix);
            _gl.Uniform4(_colorLocation, renderObject.Color.X, renderObject.Color.Y, renderObject.Color.Z, renderObject.Color.W);
            _gl.BindVertexArray(renderObject.Vao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)renderObject.VertexCount);
        }

        _gl.BindVertexArray(0);
        _gl.UseProgram(0);
    }

    private unsafe void SetMatrix(int location, Matrix4x4 matrix)
    {
        _gl.UniformMatrix4(location, 1, false, (float*)&matrix);
    }

    private unsafe RenderObject CreateCube(Transform transform, Vector4 color)
    {
        float[] vertices = CreateCubeVertices();
        uint vao = _gl.GenVertexArray();
        uint vbo = _gl.GenBuffer();

        try
        {
            _gl.BindVertexArray(vao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
            fixed (float* pointer = vertices)
            {
                _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(float)), pointer, BufferUsageARB.StaticDraw);
            }

            uint stride = 6 * sizeof(float);
            _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            _gl.EnableVertexAttribArray(0);
            _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));
            _gl.EnableVertexAttribArray(1);
            return new RenderObject(vao, vbo, vertices.Length / 6, transform, color);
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

    private static float[] CreateCubeVertices()
    {
        var data = new List<float>(216);
        AddFace(data, new(0, 0, 1), new(-.5f, -.5f, .5f), new(.5f, -.5f, .5f), new(.5f, .5f, .5f), new(-.5f, .5f, .5f));
        AddFace(data, new(0, 0, -1), new(.5f, -.5f, -.5f), new(-.5f, -.5f, -.5f), new(-.5f, .5f, -.5f), new(.5f, .5f, -.5f));
        AddFace(data, new(1, 0, 0), new(.5f, -.5f, .5f), new(.5f, -.5f, -.5f), new(.5f, .5f, -.5f), new(.5f, .5f, .5f));
        AddFace(data, new(-1, 0, 0), new(-.5f, -.5f, -.5f), new(-.5f, -.5f, .5f), new(-.5f, .5f, .5f), new(-.5f, .5f, -.5f));
        AddFace(data, new(0, 1, 0), new(-.5f, .5f, .5f), new(.5f, .5f, .5f), new(.5f, .5f, -.5f), new(-.5f, .5f, -.5f));
        AddFace(data, new(0, -1, 0), new(-.5f, -.5f, -.5f), new(.5f, -.5f, -.5f), new(.5f, -.5f, .5f), new(-.5f, -.5f, .5f));
        return data.ToArray();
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
        foreach (var renderObject in _objects)
        {
            _gl.DeleteBuffer(renderObject.Vbo);
            _gl.DeleteVertexArray(renderObject.Vao);
        }
        _objects.Clear();
        _gl.DeleteProgram(_shader);
        _disposed = true;
    }

    private sealed record RenderObject(uint Vao, uint Vbo, int VertexCount, Transform Transform, Vector4 Color);
}
