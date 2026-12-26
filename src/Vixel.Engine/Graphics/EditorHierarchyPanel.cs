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
    private bool _contextMenuOpen;
    private Vector2 _contextMenuPosition;
    private SceneObject? _contextTarget;

    public static readonly Vector4[] ColorPalette =
    [
        new(0.95f,0.95f,0.95f,1), new(0.12f,0.12f,0.14f,1), new(0.85f,0.18f,0.16f,1),
        new(1f,0.48f,0.12f,1), new(0.98f,0.78f,0.18f,1), new(0.28f,0.72f,0.32f,1),
        new(0.12f,0.62f,0.62f,1), new(0.16f,0.42f,0.9f,1), new(0.38f,0.24f,0.78f,1),
        new(0.72f,0.24f,0.72f,1), new(0.95f,0.48f,0.62f,1), new(0.58f,0.36f,0.2f,1),
        new(0.62f,0.68f,0.74f,1), new(0.35f,0.42f,0.52f,1), new(0.45f,0.78f,0.92f,1),
        new(0.7f,0.86f,0.42f,1), new(0.98f,0.64f,0.34f,1), new(0.42f,0.28f,0.18f,1),
        new(0.22f,0.3f,0.42f,1), new(0.34f,0.52f,0.72f,1), new(0.52f,0.62f,0.82f,1),
        new(0.72f,0.72f,0.78f,1), new(0.9f,0.82f,0.68f,1), new(0.42f,0.72f,0.58f,1)
    ];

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
        ['+']="000010111010000", ['%']="101001010100101", [' '] = "000000000000000"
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
        if (position.X > 300 || position.Y < 0 || position.Y >= 100 + objects.Count * 38) return false;
        int row = (int)((position.Y - 100) / 38);
        if (row >= 0 && row < objects.Count) index = row;
        return true;
    }

    public bool TryOpenContextMenu(Vector2 position, IReadOnlyList<SceneObject> objects, out int index)
    {
        index = -1;
        if (position.X > 300 || position.X < 0 || position.Y < 100)
        {
            _contextMenuOpen = false;
            return false;
        }
        int row = (int)((position.Y - 100) / 38);
        if (row < 0 || row >= objects.Count)
        {
            _contextMenuOpen = false;
            return false;
        }
        index = row;
        _contextTarget = objects[row];
        _contextMenuPosition = new Vector2(Math.Clamp(position.X, 0, 150), position.Y);
        _contextMenuOpen = true;
        return true;
    }

    public bool TryHandleContextMenuClick(Vector2 position, out string? action)
    {
        action = null;
        if (!_contextMenuOpen) return false;
        float x = _contextMenuPosition.X, y = _contextMenuPosition.Y;
        bool inside = position.X >= x && position.X <= x + 150 && position.Y >= y && position.Y <= y + 64;
        if (inside)
        {
            action = position.Y < y + 32 ? "Rename" : "Delete";
            _contextMenuOpen = false;
            return true;
        }
        _contextMenuOpen = false;
        return false;
    }

    public SceneObject? ContextTarget => _contextTarget;

    public bool TryGetInspectorField(Vector2 position, uint width, out int field)
    {
        field = -1;
        float left = Math.Max(300, width - 300);
        if (position.X < left + 12 || position.X > left + 288) return false;
        int section = position.Y switch
        {
            >= 140 and < 176 => 0,
            >= 226 and < 262 => 1,
            >= 312 and < 348 => 2,
            _ => -1
        };
        if (section < 0) return false;
        int column = Math.Clamp((int)((position.X - (left + 12)) / 92), 0, 2);
        field = section * 3 + column;
        return true;
    }

    public bool TryGetInspectorSlider(Vector2 position, uint width, out int slider, out float value)
    {
        float left = Math.Max(300, width - 300);
        slider = -1;
        value = 0;
        if (position.X < left + 18 || position.X > left + 282) return false;
        int y = (int)position.Y;
        if (y < 458 || y > 478) return false;
        slider = 0;
        value = Math.Clamp((position.X - (left + 24)) / 252f, 0f, 1f);
        return true;
    }

    public bool TryGetLightingSlider(Vector2 position, uint width, out int slider, out float value)
    {
        float left = Math.Max(300, width - 300);
        slider = -1;
        value = 0;
        if (position.X < left + 18 || position.X > left + 282) return false;
        int y = (int)position.Y;
        if (y >= 746 && y <= 766) slider = 1;
        else if (y >= 790 && y <= 810) slider = 2;
        if (slider < 0) return false;
        value = Math.Clamp((position.X - (left + 24)) / 252f, 0f, 1f);
        return true;
    }

    public bool IsCollisionToggle(Vector2 position, uint width)
    {
        float left = Math.Max(300, width - 300);
        return position.X >= left + 18 && position.X <= left + 282 && position.Y >= 490 && position.Y <= 526;
    }

    public bool TryGetColorIndex(Vector2 position, uint width, out int index)
    {
        float left = Math.Max(300, width - 300);
        index = -1;
        for (int i = 0; i < ColorPalette.Length; i++)
        {
            float x = left + 18 + (i % 6) * 44;
            float y = 566 + (i / 6) * 29;
            if (position.X >= x && position.X <= x + 38 && position.Y >= y && position.Y <= y + 22)
            {
                index = i;
                return true;
            }
        }
        return false;
    }

    public bool TryGetLightingPreset(Vector2 position, uint width, out int preset)
    {
        float left = Math.Max(300, width - 300);
        preset = -1;
        if (position.Y < 834 || position.Y > 870) return false;
        int column = (int)((position.X - (left + 18)) / 88);
        if (column is < 0 or > 2) return false;
        preset = column;
        return position.X >= left + 18 && position.X <= left + 282;
    }

    public void Render(uint width, uint height, string sceneName, IReadOnlyList<SceneObject> objects,
        SceneObject? selected, SceneObject? renaming, string renameBuffer, int inspectorField,
        string inspectorBuffer, SceneLighting lighting)
    {
        if (_disposed || width == 0 || height == 0) return;
        _vertices.Clear();

        // Classic studio panels: restrained blue-grey surfaces, thin dividers and compact pixel text.
        Rect(0, 0, 300, height, 0.055f, 0.065f, 0.085f, 1f);
        Rect(0, 0, 300, 64, 0.075f, 0.09f, 0.12f, 1f);
        Text("HIERARCHY", 18, 18, 3, 0.88f, 0.91f, 0.98f);
        Rect(254, 14, 32, 32, 0.15f, 0.28f, 0.43f, 1f);
        Text("+", 266, 20, 3, 1f, 1f, 1f);
        Text(sceneName, 18, 76, 2, 0.45f, 0.56f, 0.72f);
        Rect(10, 94, 280, 1, 0.18f, 0.2f, 0.25f, 1f);

        for (int i = 0; i < objects.Count; i++)
        {
            SceneObject item = objects[i];
            float y = 100 + i * 38;
            bool isSelected = ReferenceEquals(item, selected);
            if (isSelected) Rect(8, y, 284, 34, 0.15f, 0.28f, 0.43f, 1f);
            Rect(19, y + 12, 10, 10, item.Visible ? 0.25f : 0.12f, item.Visible ? 0.72f : 0.18f, item.Visible ? 0.48f : 0.2f, 1f);
            if (ReferenceEquals(item, renaming))
            {
                string editText = string.IsNullOrEmpty(renameBuffer) ? "TYPE NAME" : renameBuffer;
                Text(editText, 40, y + 10, 2, 1f, 0.88f, 0.42f);
                Text("_", 40 + editText.Length * 8 + 2, y + 10, 2, 1f, 0.88f, 0.42f);
            }
            else Text(item.Name, 40, y + 10, 2, isSelected ? 0.98f : 0.72f, isSelected ? 0.98f : 0.76f, isSelected ? 1f : 0.84f);
            if (!item.Visible) Text("HIDDEN", 220, y + 13, 1, 0.45f, 0.48f, 0.55f);
        }

        float inspectorX = Math.Max(300, width - 300);
        Rect(inspectorX, 0, 300, height, 0.055f, 0.065f, 0.085f, 1f);
        Rect(inspectorX, 0, 300, 64, 0.075f, 0.09f, 0.12f, 1f);
        Text("INSPECTOR", inspectorX + 18, 18, 3, 0.88f, 0.91f, 0.98f);
        Rect(inspectorX + 12, 64, 276, 1, 0.18f, 0.2f, 0.25f, 1f);

        if (selected is not null)
        {
            Text(selected.Name, inspectorX + 18, 78, 2, 0.95f, 0.88f, 0.56f);
            string[] sectionNames = ["POSITION", "ROTATION", "SCALE"];
            Vector3[] vectors = [selected.Transform.Position, selected.Transform.Rotation * (180f / MathF.PI), selected.Transform.Scale];
            for (int section = 0; section < 3; section++)
            {
                float sectionY = 108 + section * 86;
                Text(sectionNames[section], inspectorX + 18, sectionY, 2, 0.62f, 0.7f, 0.82f);
                float[] values = [vectors[section].X, vectors[section].Y, vectors[section].Z];
                string[] axes = ["X", "Y", "Z"];
                for (int axis = 0; axis < 3; axis++)
                {
                    int field = section * 3 + axis;
                    float fieldX = inspectorX + 12 + axis * 92;
                    float fieldY = sectionY + 26;
                    bool editing = inspectorField == field;
                    Rect(fieldX, fieldY, 86, 34, editing ? 0.17f : 0.085f, editing ? 0.23f : 0.095f, editing ? 0.32f : 0.12f, 1f);
                    Text(axes[axis], fieldX + 6, fieldY + 4, 1, 0.58f, 0.68f, 0.8f);
                    string value = editing ? inspectorBuffer : values[axis].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                    Text(value, fieldX + 6, fieldY + 17, 2, editing ? 1f : 0.9f, editing ? 0.86f : 0.92f, editing ? 0.42f : 0.98f);
                }
            }

            Text("OBJECT DATA", inspectorX + 18, 372, 2, 0.88f, 0.91f, 0.98f);
            Rect(inspectorX + 12, 394, 276, 1, 0.18f, 0.2f, 0.25f, 1f);
            Text("TRANSPARENCY", inspectorX + 18, 408, 1, 0.62f, 0.7f, 0.82f);
            Text((selected.Transparency * 100f).ToString("0") + "%", inspectorX + 238, 408, 1, 0.92f, 0.94f, 0.98f);
            Rect(inspectorX + 24, 464, 252, 5, 0.16f, 0.18f, 0.23f, 1f);
            Rect(inspectorX + 24, 464, 252 * (1f - selected.Transparency), 5, 0.28f, 0.62f, 0.9f, 1f);
            float transparencyKnob = inspectorX + 24 + 252 * (1f - selected.Transparency);
            Rect(transparencyKnob - 5, 458, 10, 17, 0.85f, 0.9f, 0.96f, 1f);

            Text("CAN COLLIDE", inspectorX + 18, 492, 1, 0.62f, 0.7f, 0.82f);
            Rect(inspectorX + 214, 488, 62, 28, selected.CanCollide ? 0.12f : 0.28f, selected.CanCollide ? 0.48f : 0.16f, selected.CanCollide ? 0.24f : 0.16f, 1f);
            Text(selected.CanCollide ? "ON" : "OFF", inspectorX + (selected.CanCollide ? 233 : 231), 496, 2, 1f, 1f, 1f);

            Text("COLOR", inspectorX + 18, 532, 1, 0.62f, 0.7f, 0.82f);
            Rect(inspectorX + 244, 526, 32, 20, selected.Color.X, selected.Color.Y, selected.Color.Z, 1f);
            for (int i = 0; i < ColorPalette.Length; i++)
            {
                float x = inspectorX + 18 + (i % 6) * 44;
                float y = 566 + (i / 6) * 29;
                Vector4 c = ColorPalette[i];
                Rect(x, y, 38, 22, c.X, c.Y, c.Z, 1f);
                if (Vector3.Distance(new Vector3(selected.Color.X, selected.Color.Y, selected.Color.Z), new Vector3(c.X, c.Y, c.Z)) < 0.025f)
                    Rect(x - 2, y - 2, 42, 2, 1f, 0.86f, 0.36f, 1f);
            }

            Text("LIGHTING", inspectorX + 18, 704, 2, 0.88f, 0.91f, 0.98f);
            Text("SUN INTENSITY", inspectorX + 18, 730, 1, 0.62f, 0.7f, 0.82f);
            Text(lighting.Intensity.ToString("0.0"), inspectorX + 246, 730, 1, 0.92f, 0.94f, 0.98f);
            Rect(inspectorX + 24, 752, 252, 5, 0.16f, 0.18f, 0.23f, 1f);
            Rect(inspectorX + 24, 752, 252 * (lighting.Intensity / 2f), 5, 0.95f, 0.72f, 0.32f, 1f);
            Rect(inspectorX + 24 + 252 * (lighting.Intensity / 2f) - 5, 746, 10, 17, 0.95f, 0.9f, 0.78f, 1f);
            Text("AMBIENT", inspectorX + 18, 774, 1, 0.62f, 0.7f, 0.82f);
            Text(lighting.Ambient.ToString("0.00"), inspectorX + 246, 774, 1, 0.92f, 0.94f, 0.98f);
            Rect(inspectorX + 24, 796, 252, 5, 0.16f, 0.18f, 0.23f, 1f);
            Rect(inspectorX + 24, 796, 252 * (lighting.Ambient / 0.8f), 5, 0.42f, 0.62f, 0.82f, 1f);
            Rect(inspectorX + 24 + 252 * (lighting.Ambient / 0.8f) - 5, 790, 10, 17, 0.85f, 0.9f, 0.96f, 1f);
            string[] presets = ["DAY", "SUNSET", "NIGHT"];
            for (int i = 0; i < 3; i++)
            {
                float x = inspectorX + 18 + i * 88;
                Rect(x, 834, 80, 32, 0.12f, 0.15f, 0.2f, 1f);
                Text(presets[i], x + 10, 844, 1, 0.86f, 0.9f, 0.96f);
            }
        }
        else
            Text("SELECT AN OBJECT", inspectorX + 18, 88, 2, 0.48f, 0.56f, 0.68f);

        float footerY = Math.Max(104 + objects.Count * 38, height - 48);
        Rect(0, footerY, 300, 1, 0.18f, 0.2f, 0.25f, 1f);
        Text($"{objects.Count} OBJECTS", 18, footerY + 14, 2, 0.48f, 0.54f, 0.63f);
        if (_contextMenuOpen)
        {
            float menuX = _contextMenuPosition.X, menuY = _contextMenuPosition.Y;
            Rect(menuX, menuY, 150, 64, 0.09f, 0.105f, 0.14f, 1f);
            Rect(menuX + 2, menuY + 2, 146, 29, 0.15f, 0.18f, 0.23f, 1f);
            Text("RENAME", menuX + 12, menuY + 11, 2, 0.92f, 0.94f, 0.98f);
            Text("DELETE", menuX + 12, menuY + 43, 2, 1f, 0.42f, 0.38f);
        }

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
        foreach (char c in value.ToUpperInvariant())
        {
            if (Font.TryGetValue(c, out string? bits))
                for (int i = 0; i < bits.Length; i++)
                    if (bits[i] == '1') Rect(cursor + (i % 3) * scale, y + (i / 3) * scale, scale, scale, r, g, b, 1f);
            cursor += 4 * scale;
        }
    }

    private void Vertex(float x, float y, float r, float g, float b, float a) => _vertices.AddRange([x, y, r, g, b, a]);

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
