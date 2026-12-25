
using System.Numerics;
using Silk.NET.OpenGL;

namespace Vixel.Engine.Graphics;

public sealed class SceneRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly List<RenderObject> _objects = new();
    private readonly uint _shader;
    private readonly int _colorLocation;

    private const string VertexShader = """
        #version 330 core

        layout (location = 0) in vec3 aPosition;

        void main()
        {
            gl_Position = vec4(aPosition, 1.0);
        }
        """;

    private const string FragmentShader = """
        #version 330 core

        uniform vec4 uColor;
        out vec4 FragColor;

        void main()
        {
            FragColor = uColor;
        }
        """;

    public SceneRenderer(GL gl)
    {
        _gl = gl;

        _shader = CreateShaderProgram();
        _colorLocation = _gl.GetUniformLocation(_shader, "uColor");

        AddObject(
            [
                -0.85f, -0.45f, 0.0f,
                -0.25f, -0.45f, 0.0f,
                -0.55f,  0.45f, 0.0f
            ],
            new Vector4(0.15f, 0.55f, 1.0f, 1.0f)
        );

        AddObject(
            [
                 0.20f, -0.40f, 0.0f,
                 0.80f, -0.40f, 0.0f,
                 0.80f,  0.40f, 0.0f,

                 0.20f, -0.40f, 0.0f,
                 0.80f,  0.40f, 0.0f,
                 0.20f,  0.40f, 0.0f
            ],
            new Vector4(1.0f, 0.42f, 0.12f, 1.0f)
        );

        Console.WriteLine("[VIXEL] Scene created");
        Console.WriteLine($"[VIXEL] Objects loaded: {_objects.Count}");
    }

    private unsafe void AddObject(float[] vertices, Vector4 color)
    {
        uint vao = _gl.GenVertexArray();
        uint vbo = _gl.GenBuffer();

        _gl.BindVertexArray(vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);

        fixed (float* pointer = vertices)
        {
            _gl.BufferData(
                BufferTargetARB.ArrayBuffer,
                (nuint)(vertices.Length * sizeof(float)),
                pointer,
                BufferUsageARB.StaticDraw
            );
        }

        _gl.VertexAttribPointer(
            0,
            3,
            VertexAttribPointerType.Float,
            false,
            3 * sizeof(float),
            null
        );

        _gl.EnableVertexAttribArray(0);

        _objects.Add(
            new RenderObject(
                vao,
                vbo,
                vertices.Length / 3,
                color
            )
        );

        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, 0);
        _gl.BindVertexArray(0);
    }

    public void Render()
    {
        _gl.UseProgram(_shader);

        foreach (var renderObject in _objects)
        {
            _gl.Uniform4(
                _colorLocation,
                renderObject.Color.X,
                renderObject.Color.Y,
                renderObject.Color.Z,
                renderObject.Color.W
            );

            _gl.BindVertexArray(renderObject.Vao);

            _gl.DrawArrays(
                PrimitiveType.Triangles,
                0,
                (uint)renderObject.VertexCount
            );
        }

        _gl.BindVertexArray(0);
        _gl.UseProgram(0);
    }

    private uint CreateShaderProgram()
    {
        uint vertex = CompileShader(
            ShaderType.VertexShader,
            VertexShader
        );

        uint fragment = CompileShader(
            ShaderType.FragmentShader,
            FragmentShader
        );

        uint program = _gl.CreateProgram();

        _gl.AttachShader(program, vertex);
        _gl.AttachShader(program, fragment);
        _gl.LinkProgram(program);

        _gl.GetProgram(
            program,
            ProgramPropertyARB.LinkStatus,
            out int status
        );

        if (status == 0)
        {
            string log = _gl.GetProgramInfoLog(program);

            _gl.DeleteProgram(program);
            _gl.DeleteShader(vertex);
            _gl.DeleteShader(fragment);

            throw new Exception($"Shader linking failed: {log}");
        }

        _gl.DetachShader(program, vertex);
        _gl.DetachShader(program, fragment);

        _gl.DeleteShader(vertex);
        _gl.DeleteShader(fragment);

        return program;
    }

    private uint CompileShader(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);

        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);

        _gl.GetShader(
            shader,
            ShaderParameterName.CompileStatus,
            out int status
        );

        if (status == 0)
        {
            string log = _gl.GetShaderInfoLog(shader);

            _gl.DeleteShader(shader);

            throw new Exception($"Shader compilation failed: {log}");
        }

        return shader;
    }

    public void Dispose()
    {
        foreach (var renderObject in _objects)
        {
            _gl.DeleteBuffer(renderObject.Vbo);
            _gl.DeleteVertexArray(renderObject.Vao);
        }

        _objects.Clear();

        _gl.DeleteProgram(_shader);
    }

    private sealed class RenderObject
    {
        public uint Vao { get; }
        public uint Vbo { get; }
        public int VertexCount { get; }
        public Vector4 Color { get; }

        public RenderObject(
            uint vao,
            uint vbo,
            int vertexCount,
            Vector4 color)
        {
            Vao = vao;
            Vbo = vbo;
            VertexCount = vertexCount;
            Color = color;
        }
    }
}
