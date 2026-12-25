using System.Numerics;
using Silk.NET.OpenGL;

namespace Vixel.Engine.Graphics;

public sealed class EditorHierarchyPanel : IDisposable
{
    private readonly GL _gl;
    private readonly uint _program;
    private readonly uint _vao;
    private readonly uint _vbo;
    private readonly int _viewportLocation;
    private readonly List<float> _vertices = [];
    private bool _disposed;

    private const string VertexShader = """
        #version 330 core
        layout(location=0) in vec2 aPosition;
        layout(location=1) in vec4 aColor;
        uniform vec2 uViewport;
        out vec4 vColor;
        void main()
        {
            vec2 clip = (aPosition / uViewport) * 2.0 - 1.0;
            gl_Position = vec4(clip.x, -clip.y, 0.0, 1.0);
            vColor = aColor;
        }
        """;

    private const string FragmentShader = """
        #version 330 core
        in vec4 vColor;
        out vec4 FragColor;
        void main() { FragColor = vColor; }
        """;

    private static readonly Dictionary<char, string> Font = new()
    {
        ['A']="010101111101101", ['B']="110101110101110", ['C']="011100100100011",
        ['D']="110101101101110", ['E']="111100110100111", ['F']="111100110100100",
        ['G']="011100101101011", ['H']="101101111101101", ['I']="111010010010111",
        ['J']="001001001101010", ['K']="101101110101101", ['L']="100100100100111",
        ['M']="101111111101101", ['N']="101111111111101", ['O']="010101101101010",
        ['P']="110101110100100", ['Q']="010101101111011", ['R']="110101110101101",
        ['S']="011100010001110", ['T']="111010010010010", ['U']="101101101101111",
        ['V']="101101101101010", ['W']="101101111111101", ['X']="101101010101101",
        ['Y']="101101010010010", ['Z']="111001010100111",
        ['0']="111101101101111", ['1']="010110010010111", ['2']="110001010100111",
        ['3']="110001010001110", ['4']="101101111001001", ['5']="111100110001110",
        ['6']="011100110101010", ['7']="111001010010010", ['8']="010101010101010",
        ['9']="010101011001110", ['-']="000000111000000", ['_']="000000000000111",
        ['.']="000000000000010", [':']="000010000010000", ['/']="001001010100100",
        [' ']="000000000000000"
    };

    public unsafe EditorHierarchyPanel(GL gl)
    {
        _gl = gl;
        _program = CreateProgram();
        _viewportLocation = _gl.GetUniformLocation(_program, "uViewport");
        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        _gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 6 * sizeof(float), (void*)0);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, 6 * sizeof(float), (void*)(2 * sizeof(float)));
        _gl.EnableVertexAttribArray(1);
        _gl.BindVertexArray(0);
    }

    public bool TryGetClickedIndex(Vector2 position, IReadOnlyList<SceneObject> objects, out int index)
    {
        index = -1;
        if (position.X > 260 || position.Y < 0 || position.Y >= 82 + objects.Count * 30)
            return false;
        int row = (int)((position.Y - 82) / 30);
        if (row >= 0 && row < objects.Count) index = row;
        return true;
    }

    public void Render(uint width, uint height, string sceneName, IReadOnlyList<SceneObject> objects, SceneObject? selected)
    {
        if (_disposed || width == 0 || height == 0) return;
        _vertices.Clear();

        Rect(0, 0, 260, height, 0.055f, 0.065f, 0.085f, 0.97f);
        Rect(0, 0, 260, 54, 0.075f, 0.09f, 0.12f, 1f);
        Text("HIERARCHY", 16, 17, 2, 0.88f, 0.91f, 0.98f);
        Text(sceneName, 16, 64, 1, 0.45f, 0.56f, 0.72f);

        for (int i = 0; i < objects.Count; i++)
        {
            SceneObject item = objects[i];
            float y = 82 + i * 30;
            bool isSelected = ReferenceEquals(item, selected);
            if (isSelected) Rect(7, y, 246, 27, 0.15f, 0.28f, 0.43f, 1f);
            Rect(17, y + 9, 8, 8, item.Visible ? 0.25f : 0.12f, item.Visible ? 0.72f : 0.18f, item.Visible ? 0.48f : 0.2f, 1f);
            Text(item.Name, 34, y + 8, 1, isSelected ? 0.98f : 0.72f, isSelected ? 0.98f : 0.76f, isSelected ? 1f : 0.84f);
            if (!item.Visible) Text("HIDDEN", 185, y + 9, 1, 0.45f, 0.48f, 0.55f);
        }

        float footerY = Math.Max(86 + objects.Count * 30, height - 42);
        Rect(0, footerY, 260, 1, 0.18f, 0.2f, 0.25f, 1f);
        Text($"{objects.Count} OBJECTS", 16, footerY + 13, 1, 0.48f, 0.54f, 0.63f);

        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.CullFace);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.UseProgram(_program);
        _gl.Uniform2(_viewportLocation, (float)width, (float)height);
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(_vertices.Count * sizeof(float)), _vertices.ToArray(), BufferUsageARB.DynamicDraw);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)(_vertices.Count / 6));
        _gl.BindVertexArray(0);
        _gl.UseProgram(0);
        _gl.Disable(EnableCap.Blend);
        _gl.Enable(EnableCap.CullFace);
        _gl.Enable(EnableCap.DepthTest);
    }

    private void Rect(float x, float y, float w, float h, float r, float g, float b, float a)
    {
        Vertex(x,y,r,g,b,a); Vertex(x+w,y,r,g,b,a); Vertex(x+w,y+h,r,g,b,a);
        Vertex(x,y,r,g,b,a); Vertex(x+w,y+h,r,g,b,a); Vertex(x,y+h,r,g,b,a);
    }

    private void Text(string value, float x, float y, float scale, float r, float g, float b)
    {
        float cursor = x;
        foreach (char raw in value.ToUpperInvariant())
        {
            char c = raw;
            if (Font.TryGetValue(c, out string? bits))
                for (int i = 0; i < bits.Length; i++)
                    if (bits[i] == '1')
                        Rect(cursor + (i % 3) * scale, y + (i / 3) * scale, scale, scale, r, g, b, 1f);
            cursor += 4 * scale;
        }
    }

    private void Vertex(float x, float y, float r, float g, float b, float a)
    {
        _vertices.AddRange([x, y, r, g, b, a]);
    }

    private uint CreateProgram()
    {
        uint vertex = Compile(ShaderType.VertexShader, VertexShader);
        uint fragment = Compile(ShaderType.FragmentShader, FragmentShader);
        uint program = _gl.CreateProgram();
        _gl.AttachShader(program, vertex);
        _gl.AttachShader(program, fragment);
        _gl.LinkProgram(program);
        _gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out int status);
        _gl.DeleteShader(vertex);
        _gl.DeleteShader(fragment);
        if (status == 0) throw new InvalidOperationException($"Hierarchy UI shader link failed: {_gl.GetProgramInfoLog(program)}");
        return program;
    }

    private uint Compile(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
        if (status == 0)
        {
            string log = _gl.GetShaderInfoLog(shader);
            _gl.DeleteShader(shader);
            throw new InvalidOperationException($"Hierarchy UI shader failed: {log}");
        }
        return shader;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteProgram(_program);
        _disposed = true;
    }
}
