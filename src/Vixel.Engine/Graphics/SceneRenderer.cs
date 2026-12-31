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
    private readonly int _pointLightCountLocation;
    private readonly int[] _pointPositionLocations = new int[8];
    private readonly int[] _pointColorLocations = new int[8];
    private int _activeInspectorSlider = -1;
    private int _activeColorPickerArea = -1;
    private float _pickerHue = 0f;
    private float _pickerSaturation = 1f;
    private float _pickerValue = 1f;
    private bool _addMenuOpen;
    private bool _threeDSubmenuOpen;
    private readonly Camera _camera = new();
    private readonly CameraController _cameraController = new();
    private Scene _scene = Scene.CreateDemoScene();
    private bool _isPlayMode;
    private string? _projectPath;
    private SceneSnapshot? _playSnapshot;
    private Vector3 _editorCameraPosition;
    private Vector3 _editorCameraTarget;
    private SceneObject? _playerBody;
    private SceneObject? _playerHead;
    private SceneObject? _playerLeftArm;
    private SceneObject? _playerRightArm;
    private SceneObject? _playerLeftLeg;
    private SceneObject? _playerRightLeg;
    private Vector3 _playerPosition;
    private float _playerCameraDistance = 8f;
    private const float MinimumPlayerCameraDistance = 0.15f;
    private const float MaximumPlayerCameraDistance = 16f;
    private Vector3 _playerVelocity;
    private float _playerYaw;
    private float _playerWalkTime;
    private bool _playerMoving;
    private bool _jumpWasPressed;
    private string _clipboard = string.Empty;
    private readonly EditorHierarchyPanel _hierarchyPanel;
    private readonly Dictionary<(int X, int Z), SceneObject> _gridChunks = new();
    private const int GridChunkSize = 20;
    private const int GridChunkRadius = 2;
    private readonly Dictionary<MeshData, GpuMesh> _gpuMeshes = new();
    private SceneObject? _selected;
    private int _objectNumber = 1;
    private bool _disposed;
    private bool _isRenaming;
    private string _renameBuffer = string.Empty;
    private IMouse? _editorMouse;
    private uint _viewportWidth = 1440;
    private uint _viewportHeight = 900;
    private bool _leftMousePending;
    private Vector2 _leftMouseStart;
    private bool _isGrabbing;
    private char _transformMode = 'G';
    private char? _grabAxis;
    private Vector3 _grabStartRotation;
    private Vector3 _grabStartScale;
    private Vector2 _transformMouseStart;
    private readonly Stack<SceneSnapshot> _undo = new();
    private readonly Stack<SceneSnapshot> _redo = new();
    private bool _controlDown;
    private int _inspectorField = -1;
    private string _inspectorBuffer = string.Empty;
    private Vector3 _grabStartPosition;
    private Vector3 _grabStartHit;
    private Vector3 _grabPlaneNormal;

    private const string VertexShader = """
        #version 330 core
        layout (location = 0) in vec3 aPosition;
        layout (location = 1) in vec3 aNormal;
        uniform mat4 uModel;
        uniform mat4 uView;
        uniform mat4 uProjection;
        out vec3 vNormal;
        out vec3 vWorldPosition;
        void main()
        {
            vec4 worldPosition = uModel * vec4(aPosition, 1.0);
            vWorldPosition = worldPosition.xyz;
            vNormal = mat3(transpose(inverse(uModel))) * aNormal;
            gl_Position = uProjection * uView * worldPosition;
        }
        """;

    private const string FragmentShader = """
        #version 330 core
        in vec3 vNormal;
        in vec3 vWorldPosition;
        uniform vec4 uColor;
        uniform int uPointLightCount;
        uniform vec4 uPointPositions[8];
        uniform vec4 uPointColors[8];
        out vec4 FragColor;
        void main()
        {
            vec3 normal = normalize(vNormal);
            vec3 illumination = vec3(0.28);
            for (int i = 0; i < uPointLightCount; i++)
            {
                vec3 offset = uPointPositions[i].xyz - vWorldPosition;
                float distanceToLight = length(offset);
                float range = max(uPointPositions[i].w, 0.001);
                float normalizedDistance = distanceToLight / range;
                float attenuation = 1.0 / (1.0 + 0.12 * distanceToLight + 0.035 * distanceToLight * distanceToLight);
                attenuation *= pow(max(0.0, 1.0 - normalizedDistance * normalizedDistance), 2.0);
                float diffuse = max(dot(normal, normalize(offset)), 0.0);
                illumination += uPointColors[i].rgb * uPointColors[i].a * diffuse * attenuation;
            }
            illumination = min(illumination, vec3(2.4));
            FragColor = vec4(uColor.rgb * illumination, uColor.a);
        }
        """;

    public SceneRenderer(GL gl)
    {
        _gl = gl ?? throw new ArgumentNullException(nameof(gl));
        _hierarchyPanel = new EditorHierarchyPanel(_gl);
        _shader = CreateShaderProgram();
        _modelLocation = _gl.GetUniformLocation(_shader, "uModel");
        _viewLocation = _gl.GetUniformLocation(_shader, "uView");
        _projectionLocation = _gl.GetUniformLocation(_shader, "uProjection");
        _colorLocation = _gl.GetUniformLocation(_shader, "uColor");
        _pointLightCountLocation = _gl.GetUniformLocation(_shader, "uPointLightCount");
        for (int i = 0; i < 8; i++)
        {
            _pointPositionLocations[i] = _gl.GetUniformLocation(_shader, $"uPointPositions[{i}]");
            _pointColorLocations[i] = _gl.GetUniformLocation(_shader, $"uPointColors[{i}]");
        }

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
    public bool IsGrabbing => _isGrabbing;
    public bool IsRenaming => _isRenaming;

    public void AttachMouse(IMouse? mouse)
    {
        if (_editorMouse is not null)
        {
            _editorMouse.MouseDown -= OnEditorMouseDown;
            _editorMouse.MouseUp -= OnEditorMouseUp;
            _editorMouse.MouseMove -= OnEditorMouseMove;
            _editorMouse.Scroll -= OnMouseScroll;
        }

        _editorMouse = mouse;
        _cameraController.AttachMouse(mouse);
        _cameraController.CanCaptureAt = position => position.X > 300 && position.X < _viewportWidth - 300 && position.Y >= 0 && position.Y < _viewportHeight;

        if (_editorMouse is not null)
        {
            _editorMouse.MouseDown += OnEditorMouseDown;
            _editorMouse.MouseUp += OnEditorMouseUp;
            _editorMouse.MouseMove += OnEditorMouseMove;
            _editorMouse.Scroll += OnMouseScroll;
        }
    }

    private void OnMouseScroll(IMouse mouse, ScrollWheel wheel)
    {
        if (!_isPlayMode) return;
        _playerCameraDistance = Math.Clamp(_playerCameraDistance - wheel.Y * 1.25f,
            MinimumPlayerCameraDistance, MaximumPlayerCameraDistance);
    }

    public void ReleaseMouse() => _cameraController.ReleaseMouse();

    public void Resize(uint width, uint height)
    {
        if (width == 0 || height == 0) return;
        _viewportWidth = width;
        _viewportHeight = height;
        _camera.Resize(width, height);
    }

    private void OnEditorMouseDown(IMouse mouse, MouseButton button)
    {
        if (_cameraController.IsFlying) return;
        if (_isPlayMode)
        {
            if (button == MouseButton.Left && mouse.Position.X >= _viewportWidth * 0.5f - 75 && mouse.Position.X <= _viewportWidth * 0.5f + 75 && mouse.Position.Y >= 8 && mouse.Position.Y <= 56) TogglePlayMode();
            return;
        }
        if (button == MouseButton.Right)
        {
            if (_hierarchyPanel.TryOpenContextMenu(mouse.Position, _scene.Objects, out int contextIndex) && contextIndex >= 0)
            {
                _selected = _scene.Objects[contextIndex];
                PrintSelection();
            }
            return;
        }
        if (button != MouseButton.Left) return;
        if (mouse.Position.X >= _viewportWidth * 0.5f - 70 && mouse.Position.X <= _viewportWidth * 0.5f + 70 && mouse.Position.Y >= 8 && mouse.Position.Y <= 52)
        {
            TogglePlayMode();
            return;
        }
        _activeInspectorSlider = -1;
        if (mouse.Position.X <= 300 && mouse.Position.X >= 254 && mouse.Position.Y >= 14 && mouse.Position.Y <= 46)
        {
            _addMenuOpen = !_addMenuOpen;
            _threeDSubmenuOpen = false;
            _hierarchyPanel.CloseContextMenu();
            return;
        }
        if (_addMenuOpen)
        {
            if (_hierarchyPanel.TryGetAddMenuAction(mouse.Position, _threeDSubmenuOpen, out string addAction, out bool submenuState))
            {
                _threeDSubmenuOpen = submenuState;
                if (!string.IsNullOrEmpty(addAction))
                {
                    AddObject(addAction);
                    _addMenuOpen = false;
                    _threeDSubmenuOpen = false;
                }
                return;
            }
            _addMenuOpen = false;
            _threeDSubmenuOpen = false;
            if (mouse.Position.X <= 300) return;
        }
        if (_selected is not null && _hierarchyPanel.TryGetColorPickerPoint(mouse.Position, _viewportWidth, out int pickerArea, out Vector2 pickerValue))
        {
            _inspectorField = -1;
            PushUndo();
            SyncPickerFromSelectedColor();
            _activeColorPickerArea = pickerArea;
            ApplyColorPicker(pickerArea, pickerValue);
            return;
        }
        if (_selected is not null && _hierarchyPanel.TryGetRgbField(mouse.Position, _viewportWidth, out int rgbField))
        {
            PushUndo(); _inspectorField = rgbField; _inspectorBuffer = string.Empty; return;
        }
        if (_selected is not null && _hierarchyPanel.IsHexField(mouse.Position, _viewportWidth))
        {
            PushUndo();
            _inspectorField = 20;
            _inspectorBuffer = string.Empty;
            return;
        }
        if (_selected is { IsPointLight: true } && _hierarchyPanel.TryGetLightSlider(mouse.Position, _viewportWidth, out int lightSlider, out float lightValue))
        {
            _inspectorField = -1;
            _activeInspectorSlider = lightSlider;
            PushUndo();
            ApplyInspectorSlider(lightSlider, lightValue);
            return;
        }
        if (_selected is { IsPointLight: false } && _hierarchyPanel.TryGetInspectorSlider(mouse.Position, _viewportWidth, out int objectSlider, out float objectSliderValue))
        {
            _inspectorField = -1;
            if (objectSlider == 0 && _selected is not null) PushUndo();
            _activeInspectorSlider = objectSlider;
            ApplyInspectorSlider(objectSlider, objectSliderValue);
            return;
        }

        if (_hierarchyPanel.IsCollisionToggle(mouse.Position, _viewportWidth) && _selected is { IsPointLight: false })
        {
            _inspectorField = -1;
            PushUndo();
            _selected.CanCollide = !_selected.CanCollide;
            return;
        }

        if (_hierarchyPanel.TryGetInspectorField(mouse.Position, _viewportWidth, out int inspectorField))
        {
            if (_selected is not null)
            {
                PushUndo();
                _inspectorField = inspectorField;
                _inspectorBuffer = string.Empty;
            }
            return;
        }
        _inspectorField = -1;
        if (_hierarchyPanel.TryHandleContextMenuClick(mouse.Position, out string? contextAction))
        {
            if (contextAction == "Rename") StartRename();
            else if (contextAction == "Delete") DeleteSelected();
            return;
        }

        if (_hierarchyPanel.TryGetClickedIndex(mouse.Position, _scene.Objects, out int hierarchyIndex))
        {
            if (hierarchyIndex >= 0)
            {
                _selected = _scene.Objects[hierarchyIndex];
                PrintSelection();
            }
            return;
        }

        if (TryCreateRay(mouse.Position, out Vector3 origin, out Vector3 direction))
        {
            if (_isGrabbing) { ConfirmGrab(); return; }
            SelectAt(origin, direction);
            _leftMousePending = _selected is not null;
            _leftMouseStart = mouse.Position;
        }
    }

    private void OnEditorMouseUp(IMouse mouse, MouseButton button)
    {
        if (button == MouseButton.Left) { _leftMousePending = false; _activeInspectorSlider = -1; _activeColorPickerArea = -1; if (_isGrabbing) ConfirmGrab(); }
    }

    private void OnEditorMouseMove(IMouse mouse, Vector2 position)
    {
        if (_activeInspectorSlider == 0 && mouse.IsButtonPressed(MouseButton.Left) &&
            _hierarchyPanel.TryGetInspectorSlider(position, _viewportWidth, out _, out float transparencyValue))
            ApplyInspectorSlider(0, transparencyValue);
        else if (_activeInspectorSlider is 3 or 4 && mouse.IsButtonPressed(MouseButton.Left) &&
            _hierarchyPanel.TryGetLightSlider(position, _viewportWidth, out _, out float lightValue))
            ApplyInspectorSlider(_activeInspectorSlider, lightValue);
        if (_activeColorPickerArea >= 0 && mouse.IsButtonPressed(MouseButton.Left) &&
            _hierarchyPanel.TryGetColorPickerPoint(position, _viewportWidth, out int pickerArea, out Vector2 pickerValue))
            ApplyColorPicker(pickerArea, pickerValue);
        if (_leftMousePending && !_isGrabbing && _editorMouse is not null && _editorMouse.IsButtonPressed(MouseButton.Left) && Vector2.Distance(position, _leftMouseStart) > 3f)
        {
            BeginTransform(null, 'G');
            if (_transformMode == 'G' && TryCreateRay(_leftMouseStart, out Vector3 startOrigin, out Vector3 startDirection))
                IntersectPlane(startOrigin, startDirection, _grabStartPosition, _grabPlaneNormal, out _grabStartHit);
        }
        if (!_isGrabbing || _selected is null || _cameraController.IsFlying) return;
        Vector2 delta = position - _transformMouseStart;
        if (_transformMode == 'R')
        {
            float amount = (delta.X - delta.Y) * 0.01f;
            if (_grabAxis == 'X') _selected.Transform.Rotation = _grabStartRotation + new Vector3(amount, 0, 0);
            else if (_grabAxis == 'Y') _selected.Transform.Rotation = _grabStartRotation + new Vector3(0, amount, 0);
            else if (_grabAxis == 'Z') _selected.Transform.Rotation = _grabStartRotation + new Vector3(0, 0, amount);
            else _selected.Transform.Rotation = _grabStartRotation + new Vector3(delta.Y * 0.01f, delta.X * 0.01f, 0);
        }
        else if (_transformMode == 'S')
        {
            float factor = MathF.Max(0.01f, 1f + (delta.X - delta.Y) * 0.01f);
            if (_grabAxis == 'X') _selected.Transform.Scale = _grabStartScale with { X = MathF.Max(0.01f, _grabStartScale.X * factor) };
            else if (_grabAxis == 'Y') _selected.Transform.Scale = _grabStartScale with { Y = MathF.Max(0.01f, _grabStartScale.Y * factor) };
            else if (_grabAxis == 'Z') _selected.Transform.Scale = _grabStartScale with { Z = MathF.Max(0.01f, _grabStartScale.Z * factor) };
            else _selected.Transform.Scale = Vector3.Max(new Vector3(0.01f), _grabStartScale * factor);
        }
        else
        {
            if (!TryCreateRay(position, out Vector3 origin, out Vector3 direction)) return;
            if (_grabAxis is char axis)
            {
                Vector3 axisDirection = axis == 'X' ? Vector3.UnitX : axis == 'Y' ? Vector3.UnitY : Vector3.UnitZ;
                if (ClosestPointOnAxis(origin, direction, _grabStartPosition, axisDirection, out float amount))
                    TrySetGrabPosition(_grabStartPosition + axisDirection * amount);
            }
            else if (IntersectPlane(origin, direction, _grabStartPosition, _grabPlaneNormal, out Vector3 hit))
                TrySetGrabPosition(_grabStartPosition + hit - _grabStartHit);
        }
    }

    private void ApplyInspectorSlider(int slider, float value)
    {
        if (slider == 0 && _selected is not null)
            _selected.Transparency = 1f - Math.Clamp(value, 0f, 1f);
        else if (slider == 3 && _selected is { IsPointLight: true })
            _selected.LightIntensity = Math.Clamp(value * 8f, 0f, 8f);
        else if (slider == 4 && _selected is { IsPointLight: true })
            _selected.LightRange = Math.Clamp(value * 40f, 0.5f, 40f);
    }

    private void SyncPickerFromSelectedColor()
    {
        if (_selected is null) return;
        Vector4 color = _selected.IsPointLight ? _selected.LightColor : _selected.Color;
        float max = MathF.Max(color.X, MathF.Max(color.Y, color.Z));
        float min = MathF.Min(color.X, MathF.Min(color.Y, color.Z));
        float delta = max - min;
        _pickerValue = max;
        _pickerSaturation = max <= 0f ? 0f : delta / max;
        if (delta <= 0.00001f) return;
        if (max == color.X) _pickerHue = 60f * (((color.Y - color.Z) / delta) % 6f);
        else if (max == color.Y) _pickerHue = 60f * (((color.Z - color.X) / delta) + 2f);
        else _pickerHue = 60f * (((color.X - color.Y) / delta) + 4f);
        if (_pickerHue < 0f) _pickerHue += 360f;
    }

    private void ApplyColorPicker(int area, Vector2 value)
    {
        if (_selected is null) return;
        if (area == 1) _pickerHue = value.Y * 360f;
        else { _pickerSaturation = value.X; _pickerValue = value.Y; }
        Vector3 rgb = EditorHierarchyPanel.HsvToRgb(_pickerHue, _pickerSaturation, _pickerValue);
        SetSelectedColor(new Vector4(rgb, 1f));
    }

    private void SetSelectedColor(Vector4 color)
    {
        if (_selected is null) return;
        _selected.Color = color;
        if (_selected.IsPointLight) _selected.LightColor = color;
    }

    private void BeginTransform(char? axis, char mode)
    {
        if (_selected is null) return;
        PushUndo();
        _transformMode = mode;
        _grabStartPosition = _selected.Transform.Position;
        _grabStartRotation = _selected.Transform.Rotation;
        _grabStartScale = _selected.Transform.Scale;
        _transformMouseStart = _editorMouse?.Position ?? Vector2.Zero;
        _grabPlaneNormal = Vector3.Normalize(_camera.Target - _camera.Position);
        _grabAxis = axis;
        _isGrabbing = true;
        if (mode == 'G' && _editorMouse is not null && TryCreateRay(_editorMouse.Position, out Vector3 origin, out Vector3 direction))
        {
            if (axis is null) IntersectPlane(origin, direction, _grabStartPosition, _grabPlaneNormal, out _grabStartHit);
            else _grabStartHit = _grabStartPosition;
        }
        Console.WriteLine(mode switch { 'R' => "[VIXEL] Rotate started", 'S' => "[VIXEL] Scale started", _ => "[VIXEL] Grab started" });
    }

    private void ConfirmGrab()
    {
        _isGrabbing = false;
        _leftMousePending = false;
        _grabAxis = null;
        _transformMode = 'G';
        PrintSelection();
    }

    public void CancelGrab()
    {
        if (_isGrabbing && _selected is not null)
        {
            _selected.Transform.Position = _grabStartPosition;
            _selected.Transform.Rotation = _grabStartRotation;
            _selected.Transform.Scale = _grabStartScale;
            if (_undo.Count > 0) _undo.Pop();
        }
        _isGrabbing = false;
        _leftMousePending = false;
        _grabAxis = null;
    }


    private void TrySetGrabPosition(Vector3 candidate)
    {
        if (_selected is null || !_selected.CanCollide)
        {
            if (_selected is not null) _selected.Transform.Position = candidate;
            return;
        }

        Vector3 half = Vector3.Abs(_selected.Transform.Scale) * 0.5f;
        foreach (SceneObject other in _scene.Objects)
        {
            if (ReferenceEquals(other, _selected) || !other.Visible || !other.CanCollide) continue;
            // The starter floor is a surface, not a solid box volume.
            if (MathF.Abs(other.Transform.Scale.X) > 10f || MathF.Abs(other.Transform.Scale.Z) > 10f) continue;
            Vector3 otherHalf = Vector3.Abs(other.Transform.Scale) * 0.5f;
            Vector3 delta = Vector3.Abs(candidate - other.Transform.Position);
            if (delta.X < half.X + otherHalf.X && delta.Y < half.Y + otherHalf.Y && delta.Z < half.Z + otherHalf.Z)
                return;
        }
        _selected.Transform.Position = candidate;
    }

    private static bool IntersectPlane(Vector3 origin, Vector3 direction, Vector3 point, Vector3 normal, out Vector3 hit)
    {
        hit = Vector3.Zero;
        float denominator = Vector3.Dot(direction, normal);
        if (MathF.Abs(denominator) < 0.0001f) return false;
        float distance = Vector3.Dot(point - origin, normal) / denominator;
        if (distance < 0f) return false;
        hit = origin + direction * distance;
        return true;
    }

    private static bool ClosestPointOnAxis(Vector3 rayOrigin, Vector3 rayDirection, Vector3 axisOrigin, Vector3 axisDirection, out float amount)
    {
        Vector3 offset = rayOrigin - axisOrigin;
        float dot = Vector3.Dot(rayDirection, axisDirection);
        float denominator = 1f - dot * dot;
        if (MathF.Abs(denominator) < 0.0001f) { amount = 0f; return false; }
        amount = (Vector3.Dot(axisDirection, offset) - dot * Vector3.Dot(rayDirection, offset)) / denominator;
        return true;
    }

    private void SelectAt(Vector3 origin, Vector3 direction)
    {
        SceneObject? closest = null;
        float closestDistance = float.MaxValue;

        foreach (SceneObject item in _scene.Objects)
        {
            if (!item.Visible)
                continue;

            if (RayIntersectsObject(origin, direction, item, out float distance) && distance < closestDistance)
            {
                closest = item;
                closestDistance = distance;
            }
        }

        _selected = closest;
        if (_selected is null)
            Console.WriteLine("[VIXEL] Selection cleared");
        else
            PrintSelection();
        PrintHierarchy();
    }

    private bool TryCreateRay(Vector2 mousePosition, out Vector3 origin, out Vector3 direction)
    {
        origin = _camera.Position;
        direction = Vector3.Zero;

        float x = (2f * mousePosition.X / _viewportWidth) - 1f;
        float y = 1f - (2f * mousePosition.Y / _viewportHeight);

        Matrix4x4 viewProjection = _camera.View * _camera.Projection;
        if (!Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse))
            return false;

        Vector4 farClip = Vector4.Transform(new Vector4(x, y, 1f, 1f), inverse);
        if (MathF.Abs(farClip.W) < 0.00001f)
            return false;

        Vector3 farPoint = new(farClip.X / farClip.W, farClip.Y / farClip.W, farClip.Z / farClip.W);
        direction = Vector3.Normalize(farPoint - origin);
        return float.IsFinite(direction.X) && float.IsFinite(direction.Y) && float.IsFinite(direction.Z);
    }

    private static bool RayIntersectsObject(Vector3 origin, Vector3 direction, SceneObject item, out float distance)
    {
        distance = 0f;
        if (!Matrix4x4.Invert(item.Transform.Matrix, out Matrix4x4 inverse))
            return false;

        Vector3 localOrigin = Vector3.Transform(origin, inverse);
        Vector3 localDirection = Vector3.TransformNormal(direction, inverse);
        float min = 0f;
        float max = float.MaxValue;

        for (int axis = 0; axis < 3; axis++)
        {
            float o = axis == 0 ? localOrigin.X : axis == 1 ? localOrigin.Y : localOrigin.Z;
            float d = axis == 0 ? localDirection.X : axis == 1 ? localDirection.Y : localDirection.Z;

            if (MathF.Abs(d) < 0.00001f)
            {
                if (o < -0.5f || o > 0.5f) return false;
                continue;
            }

            float first = (-0.5f - o) / d;
            float second = (0.5f - o) / d;
            if (first > second) (first, second) = (second, first);
            min = MathF.Max(min, first);
            max = MathF.Min(max, second);
            if (max < min) return false;
        }

        if (max < 0f) return false;
        distance = min >= 0f ? min : max;
        return true;
    }

    public void Update(float deltaTime, IKeyboard? keyboard = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isPlayMode) UpdatePlayer(deltaTime, keyboard);
        else _cameraController.Update(_camera, keyboard, deltaTime);
    }

    public void HandleKey(Key key, bool control = false)
    {
        if (key == Key.F5) { TogglePlayMode(); return; }
        if (_isPlayMode)
        {
            if (key == Key.Escape) TogglePlayMode();
            return;
        }
        if (_isRenaming)
        {
            if (key == Key.Enter) CommitRename();
            else if (key == Key.Escape) CancelRename();
            else if (key == Key.Backspace && _renameBuffer.Length > 0) _renameBuffer = _renameBuffer[..^1];
            return;
        }
        if (control && key == Key.S) { SaveProject(); return; }
        if (control && key == Key.O) { LoadProject(); return; }
        if (control && key == Key.C && _inspectorField >= 0) { _clipboard = _inspectorBuffer; return; }
        if (control && key == Key.V && _inspectorField >= 0) { _inspectorBuffer = _clipboard; ApplyInspectorBufferLive(); return; }
        if (control && key == Key.D) { DuplicateSelected(); return; }
        if (control && key == Key.Z) { Undo(); return; }
        if (control && key == Key.Y) { Redo(); return; }
        if (_inspectorField >= 0)
        {
            if (key == Key.Enter) CommitInspectorValue();
            else if (key == Key.Escape) _inspectorField = -1;
            else if (key == Key.Backspace && _inspectorBuffer.Length > 0) { _inspectorBuffer = _inspectorBuffer[..^1]; ApplyInspectorBufferLive(); }
            return;
        }
        if (_cameraController.IsFlying && key != Key.F2) return;
        bool overViewport = _editorMouse is null || _editorMouse.Position.X > 300;
        if (_isGrabbing)
        {
            if (key == Key.Escape) CancelGrab();
            else if (overViewport && key == Key.X) _grabAxis = 'X';
            else if (overViewport && key == Key.Y) _grabAxis = 'Y';
            else if (overViewport && key == Key.Z) _grabAxis = 'Z';
            return;
        }
        if (key == Key.F2) StartRename();
        else if (overViewport && key == Key.G) BeginTransform(null, 'G');
        else if (overViewport && key == Key.R) BeginTransform(null, 'R');
        else if (overViewport && key == Key.S) BeginTransform(null, 'S');
        else if (key == Key.Delete) DeleteSelected();
    }

    private void DuplicateSelected()
    {
        if (_selected is null) return;
        PushUndo();
        var copy = new SceneObject($"{_selected.Name} Copy", _selected.Mesh, _selected.Color)
        {
            Visible = _selected.Visible,
            Transparency = _selected.Transparency,
            CanCollide = _selected.CanCollide,
            IsPointLight = _selected.IsPointLight,
            LightIntensity = _selected.LightIntensity,
            LightRange = _selected.LightRange,
            LightColor = _selected.LightColor
        };
        copy.Transform.Position = _selected.Transform.Position + new Vector3(1.25f, 0, 0);
        copy.Transform.Rotation = _selected.Transform.Rotation;
        copy.Transform.Scale = _selected.Transform.Scale;
        _scene.Add(copy);
        _selected = copy;
        EnsureMeshUploaded(copy.Mesh);
        PrintHierarchy();
        PrintSelection();
    }

    private void PushUndo()
    {
        _undo.Push(CaptureScene());
        _redo.Clear();
    }

    private SceneSnapshot CaptureScene() => new(
        _scene.Objects.Select(item => new ObjectSnapshot(item, item.Name, item.Transform.Position, item.Transform.Rotation, item.Transform.Scale,
            item.Visible, item.Transparency, item.CanCollide, item.Color, item.IsPointLight, item.IsSpawnPoint, item.LightIntensity, item.LightRange, item.LightColor)).ToArray(),
        _selected);

    private void RestoreScene(SceneSnapshot snapshot)
    {
        foreach (SceneObject item in _scene.Objects.ToArray()) _scene.Remove(item);
        foreach (ObjectSnapshot state in snapshot.Objects)
        {
            state.Item.Name = state.Name;
            state.Item.Transform.Position = state.Position;
            state.Item.Transform.Rotation = state.Rotation;
            state.Item.Transform.Scale = state.Scale;
            state.Item.Visible = state.Visible;
            state.Item.Transparency = state.Transparency;
            state.Item.CanCollide = state.CanCollide;
            state.Item.Color = state.Color;
            state.Item.IsPointLight = state.IsPointLight;
            state.Item.IsSpawnPoint = state.IsSpawnPoint;
            state.Item.LightIntensity = state.LightIntensity;
            state.Item.LightRange = state.LightRange;
            state.Item.LightColor = state.LightColor;
            _scene.Add(state.Item);
        }
        _selected = snapshot.Selected is not null && _scene.Objects.Contains(snapshot.Selected) ? snapshot.Selected : null;
        PrintHierarchy();
        PrintSelection();
    }

    private void Undo()
    {
        if (_undo.Count == 0) return;
        _redo.Push(CaptureScene());
        RestoreScene(_undo.Pop());
    }

    private void Redo()
    {
        if (_redo.Count == 0) return;
        _undo.Push(CaptureScene());
        RestoreScene(_redo.Pop());
    }

    public void HandleTextInput(char character)
    {
        if (_inspectorField == 20)
        {
            if (_inspectorBuffer.Length < 6 && Uri.IsHexDigit(character)) { _inspectorBuffer += char.ToUpperInvariant(character); ApplyInspectorBufferLive(); }
            return;
        }
        if (_inspectorField >= 0)
        {
            if ((char.IsDigit(character) || character == '-' || character == '.') && (_inspectorField < 21 || _inspectorBuffer.Length < 3)) { _inspectorBuffer += character; ApplyInspectorBufferLive(); }
            return;
        }
        if (!_isRenaming || _renameBuffer.Length >= 32) return;
        if (char.IsLetterOrDigit(character) || character == ' ' || character == '_' || character == '-')
            _renameBuffer += character;
    }


    private static float GetInspectorValue(SceneObject item, int field) => field switch
    {
        0 => item.Transform.Position.X, 1 => item.Transform.Position.Y, 2 => item.Transform.Position.Z,
        3 => item.Transform.Rotation.X * (180f / MathF.PI), 4 => item.Transform.Rotation.Y * (180f / MathF.PI), 5 => item.Transform.Rotation.Z * (180f / MathF.PI),
        6 => item.Transform.Scale.X, 7 => item.Transform.Scale.Y, _ => item.Transform.Scale.Z
    };

    private void ApplyInspectorBufferLive()
    {
        if (_selected is null || _inspectorField < 0) return;
        if (_inspectorField == 20)
        {
            if (_inspectorBuffer.Length == 6 && uint.TryParse(_inspectorBuffer, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out uint hex))
                SetSelectedColor(new Vector4(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f));
            return;
        }
        if (!float.TryParse(_inspectorBuffer, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float value) || !float.IsFinite(value)) return;
        if (_inspectorField >= 21 && _inspectorField <= 23)
        {
            Vector4 c = _selected.IsPointLight ? _selected.LightColor : _selected.Color;
            float channel = Math.Clamp(value / 255f, 0f, 1f);
            if (_inspectorField == 21) c.X = channel; else if (_inspectorField == 22) c.Y = channel; else c.Z = channel;
            SetSelectedColor(c);
            return;
        }
        int field = _inspectorField;
        if (field < 3)
        {
            Vector3 v = _selected.Transform.Position;
            if (field == 0) v.X = value; else if (field == 1) v.Y = value; else v.Z = value;
            _selected.Transform.Position = v;
        }
        else if (field < 6)
        {
            Vector3 v = _selected.Transform.Rotation; value *= MathF.PI / 180f;
            if (field == 3) v.X = value; else if (field == 4) v.Y = value; else v.Z = value;
            _selected.Transform.Rotation = v;
        }
        else if (field < 9)
        {
            Vector3 v = _selected.Transform.Scale; value = MathF.Max(.01f, value);
            if (field == 6) v.X = value; else if (field == 7) v.Y = value; else v.Z = value;
            _selected.Transform.Scale = v;
        }
    }

    private void SaveProject()
    {
        try
        {
            _projectPath ??= SceneFile.GetDefaultPath(_scene.Name);
            SceneFile.Save(_scene, _projectPath);
            Console.WriteLine($"[VIXEL] Saved project: {_projectPath}");
        }
        catch (Exception ex) { Console.Error.WriteLine($"[VIXEL] Save failed: {ex.Message}"); }
    }

    private void LoadProject()
    {
        string path = _projectPath ?? SceneFile.GetDefaultPath(_scene.Name);
        if (!File.Exists(path)) { Console.WriteLine($"[VIXEL] No saved project yet. Press Ctrl+S first. Expected: {path}"); return; }
        try
        {
            _scene = SceneFile.Load(path);
            _projectPath = path;
            _selected = _scene.Objects.FirstOrDefault();
            _undo.Clear(); _redo.Clear(); _gridChunks.Clear();
            foreach (SceneObject item in _scene.Objects) EnsureMeshUploaded(item.Mesh);
            PrintHierarchy();
            Console.WriteLine($"[VIXEL] Loaded project: {path}");
        }
        catch (Exception ex) { Console.Error.WriteLine($"[VIXEL] Open failed: {ex.Message}"); }
    }

    private void TogglePlayMode()
    {
        if (!_isPlayMode)
        {
            _playSnapshot = CaptureScene();
            _editorCameraPosition = _camera.Position;
            _editorCameraTarget = _camera.Target;
            _isPlayMode = true;
            _isGrabbing = false;
            _inspectorField = -1;
            _cameraController.ReleaseMouse();

            SceneObject? spawn = _scene.Objects.FirstOrDefault(item => item.IsSpawnPoint && item.Visible);
            _playerPosition = spawn is null
                ? new Vector3(0f, 0.12f, 0f)
                : spawn.Transform.Position + Vector3.UnitY * (MathF.Abs(spawn.Transform.Scale.Y) * 0.5f + 0.02f);
            _playerVelocity = Vector3.Zero;
            _playerYaw = 0f;
            _playerCameraDistance = 8f;

            MeshData torsoMesh = MeshData.CreateCube();
            MeshData limbMesh = MeshData.CreateCube();
            MeshData headMesh = MeshData.CreateSphere(16, 24);
            _playerBody = new SceneObject("Player Torso", torsoMesh, new Vector4(0.12f, 0.38f, 0.82f, 1f)) { CanCollide = false };
            _playerBody.Transform.Scale = new Vector3(0.72f, 0.86f, 0.42f);
            _playerHead = new SceneObject("Player Head", headMesh, new Vector4(0.82f, 0.65f, 0.49f, 1f)) { CanCollide = false };
            _playerHead.Transform.Scale = new Vector3(0.54f, 0.58f, 0.54f);
            _playerLeftArm = new SceneObject("Player Left Arm", limbMesh, new Vector4(0.12f, 0.38f, 0.82f, 1f)) { CanCollide = false };
            _playerRightArm = new SceneObject("Player Right Arm", limbMesh, new Vector4(0.12f, 0.38f, 0.82f, 1f)) { CanCollide = false };
            _playerLeftLeg = new SceneObject("Player Left Leg", limbMesh, new Vector4(0.12f, 0.16f, 0.25f, 1f)) { CanCollide = false };
            _playerRightLeg = new SceneObject("Player Right Leg", limbMesh, new Vector4(0.12f, 0.16f, 0.25f, 1f)) { CanCollide = false };
            _playerLeftArm.Transform.Scale = _playerRightArm.Transform.Scale = new Vector3(0.25f, 0.78f, 0.3f);
            _playerLeftLeg.Transform.Scale = _playerRightLeg.Transform.Scale = new Vector3(0.3f, 0.78f, 0.34f);

            foreach (SceneObject part in PlayerParts())
            {
                _scene.Add(part);
                EnsureMeshUploaded(part.Mesh);
            }

            UpdatePlayerVisuals();
            _camera.Position = _playerPosition + new Vector3(0f, 3.1f, 6.2f);
            _camera.Target = _playerPosition + new Vector3(0f, 1.35f, 0f);
            _cameraController.SetLookDirection(Vector3.Normalize(_camera.Target - _camera.Position));
            _playerWalkTime = 0f;
            _playerMoving = false;
            _jumpWasPressed = false;
            Console.WriteLine("[VIXEL] PLAY MODE. WASD to move, SPACE to jump, hold RIGHT MOUSE to look, scroll to zoom, F5 or ESC to stop.");
        }
        else
        {
            _isPlayMode = false;
            _cameraController.ReleaseMouse();
            if (_playSnapshot is not null) RestoreScene(_playSnapshot);
            _playSnapshot = null;
            _playerBody = null;
            _playerHead = null;
            _playerLeftArm = null;
            _playerRightArm = null;
            _playerLeftLeg = null;
            _playerRightLeg = null;
            _camera.Position = _editorCameraPosition;
            _camera.Target = _editorCameraTarget;
            _cameraController.SetLookDirection(Vector3.Normalize(_editorCameraTarget - _editorCameraPosition));
            _playerVelocity = Vector3.Zero;
            _playerMoving = false;
            Console.WriteLine("[VIXEL] Play mode stopped. Editor scene and camera restored.");
        }
    }

    private void UpdatePlayer(float deltaTime, IKeyboard? keyboard)
    {
        if (_playerBody is null || _playerHead is null || deltaTime <= 0f) return;
        float dt = Math.Clamp(deltaTime, 0f, 0.05f);
        _cameraController.UpdateLook(_camera);
        Vector3 look = _cameraController.LookDirection;
        Vector3 forward = new(look.X, 0f, look.Z);
        if (forward.LengthSquared() < 0.0001f) forward = new Vector3(0f, 0f, -1f);
        forward = Vector3.Normalize(forward);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        Vector3 movement = Vector3.Zero;
        if (keyboard?.IsKeyPressed(Key.W) == true) movement += forward;
        if (keyboard?.IsKeyPressed(Key.S) == true) movement -= forward;
        if (keyboard?.IsKeyPressed(Key.A) == true) movement -= right;
        if (keyboard?.IsKeyPressed(Key.D) == true) movement += right;
        _playerMoving = movement.LengthSquared() > 0.001f;
        if (_playerMoving)
        {
            movement = Vector3.Normalize(movement);
            const float walkSpeed = 6f;
            _playerPosition += movement * walkSpeed * dt;
            _playerYaw = MathF.Atan2(-movement.X, -movement.Z);
            _playerWalkTime += dt * 9f;
        }
        else
        {
            _playerWalkTime = 0f;
        }

        bool jumpPressed = keyboard?.IsKeyPressed(Key.Space) == true;
        if (jumpPressed && !_jumpWasPressed && _playerPosition.Y <= GetGroundHeight(_playerPosition) + 0.025f)
            _playerVelocity.Y = 8.2f;
        _jumpWasPressed = jumpPressed;

        _playerVelocity.Y -= 22f * dt;
        _playerPosition += Vector3.UnitY * _playerVelocity.Y * dt;
        float ground = GetGroundHeight(_playerPosition);
        if (_playerPosition.Y < ground)
        {
            _playerPosition.Y = ground;
            _playerVelocity.Y = 0f;
        }

        UpdatePlayerVisuals();
        Vector3 focus = _playerPosition + new Vector3(0f, 1.35f, 0f);
        look = _cameraController.LookDirection;
        bool firstPerson = _playerCameraDistance <= 0.55f;
        if (firstPerson)
        {
            _camera.Position = focus + new Vector3(0f, 0.12f, 0f);
            _camera.Target = _camera.Position + look;
        }
        else
        {
            Vector3 backward = -look;
            Vector3 desiredPosition = focus + backward * _playerCameraDistance;
            float safeDistance = _playerCameraDistance;
            Vector3 rayDirection = Vector3.Normalize(desiredPosition - focus);
            foreach (SceneObject item in _scene.Objects)
            {
                if (!item.Visible || !item.CanCollide || item.IsPointLight || IsPlayerPart(item)) continue;
                if (RayIntersectsObject(focus, rayDirection, item, out float hitDistance))
                    safeDistance = MathF.Min(safeDistance, MathF.Max(0.2f, hitDistance - 0.25f));
            }
            desiredPosition = focus + rayDirection * safeDistance;
            _camera.Position = Vector3.Lerp(_camera.Position, desiredPosition, Math.Clamp(dt * 14f, 0f, 1f));
            _camera.Target = Vector3.Lerp(_camera.Target, focus + look * 4f, Math.Clamp(dt * 14f, 0f, 1f));
        }
    }

    private float GetGroundHeight(Vector3 position)
    {
        float ground = -0.02f;
        foreach (SceneObject item in _scene.Objects)
        {
            if (!item.Visible || !item.CanCollide || item.IsPointLight || IsPlayerPart(item)) continue;
            Vector3 scale = Vector3.Abs(item.Transform.Scale);
            if (scale.X < 2f || scale.Z < 2f) continue;
            if (MathF.Abs(position.X - item.Transform.Position.X) <= scale.X * 0.5f &&
                MathF.Abs(position.Z - item.Transform.Position.Z) <= scale.Z * 0.5f)
                ground = MathF.Max(ground, item.Transform.Position.Y + scale.Y * 0.5f);
        }
        return ground;
    }

    private void UpdatePlayerVisuals()
    {
        if (_playerBody is null || _playerHead is null) return;
        float armSwing = _playerMoving ? MathF.Sin(_playerWalkTime) * 0.48f : 0f;
        float legSwing = _playerMoving ? MathF.Sin(_playerWalkTime) * 0.42f : 0f;
        _playerBody.Transform.Position = PlayerOffset(new Vector3(0f, 1.05f, 0f));
        _playerBody.Transform.Rotation = new Vector3(0f, _playerYaw, 0f);
        _playerHead.Transform.Position = PlayerOffset(new Vector3(0f, 1.78f, 0f));
        _playerLeftArm!.Transform.Position = PlayerOffset(new Vector3(-0.5f, 1.05f, 0f));
        _playerRightArm!.Transform.Position = PlayerOffset(new Vector3(0.5f, 1.05f, 0f));
        _playerLeftLeg!.Transform.Position = PlayerOffset(new Vector3(-0.2f, 0.39f, 0f));
        _playerRightLeg!.Transform.Position = PlayerOffset(new Vector3(0.2f, 0.39f, 0f));
        _playerHead.Transform.Rotation = new Vector3(0f, _playerYaw, 0f);
        _playerLeftArm.Transform.Rotation = new Vector3(armSwing, _playerYaw, 0f);
        _playerRightArm.Transform.Rotation = new Vector3(-armSwing, _playerYaw, 0f);
        _playerLeftLeg.Transform.Rotation = new Vector3(-legSwing, _playerYaw, 0f);
        _playerRightLeg.Transform.Rotation = new Vector3(legSwing, _playerYaw, 0f);
    }

    private Vector3 PlayerOffset(Vector3 localOffset) =>
        _playerPosition + Vector3.Transform(localOffset, Matrix4x4.CreateRotationY(_playerYaw));
    }

    private IEnumerable<SceneObject> PlayerParts()
    {
        if (_playerBody is not null) yield return _playerBody;
        if (_playerHead is not null) yield return _playerHead;
        if (_playerLeftArm is not null) yield return _playerLeftArm;
        if (_playerRightArm is not null) yield return _playerRightArm;
        if (_playerLeftLeg is not null) yield return _playerLeftLeg;
        if (_playerRightLeg is not null) yield return _playerRightLeg;
    }

    private bool IsPlayerPart(SceneObject item) =>
        ReferenceEquals(item, _playerBody) || ReferenceEquals(item, _playerHead) ||
        ReferenceEquals(item, _playerLeftArm) || ReferenceEquals(item, _playerRightArm) ||
        ReferenceEquals(item, _playerLeftLeg) || ReferenceEquals(item, _playerRightLeg);

    private bool IsPlayerPartHiddenInFirstPerson(SceneObject item) =>
        ReferenceEquals(item, _playerBody) || ReferenceEquals(item, _playerHead) ||
        ReferenceEquals(item, _playerLeftLeg) || ReferenceEquals(item, _playerRightLeg);

    private void CommitInspectorValue()
    {
        if (_selected is null || _inspectorField < 0) { _inspectorField = -1; return; }
        if (_inspectorField == 20)
        {
            if (_inspectorBuffer.Length == 6 && uint.TryParse(_inspectorBuffer, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out uint hex))
            {
                PushUndo();
                SetSelectedColor(new Vector4(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f));
            }
            _inspectorField = -1;
            _inspectorBuffer = string.Empty;
            return;
        }
        if (float.TryParse(_inspectorBuffer, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float value) && float.IsFinite(value))
        {
            PushUndo();
            int field = _inspectorField;
            if (field < 3)
            {
                Vector3 v = _selected.Transform.Position;
                if (field == 0) v.X = value; else if (field == 1) v.Y = value; else v.Z = value;
                _selected.Transform.Position = v;
            }
            else if (field < 6)
            {
                Vector3 v = _selected.Transform.Rotation;
                value *= MathF.PI / 180f;
                if (field == 3) v.X = value; else if (field == 4) v.Y = value; else v.Z = value;
                _selected.Transform.Rotation = v;
            }
            else if (field < 9)
            {
                Vector3 v = _selected.Transform.Scale;
                value = MathF.Max(0.01f, value);
                if (field == 6) v.X = value; else if (field == 7) v.Y = value; else v.Z = value;
                _selected.Transform.Scale = v;
            }
            else if (field == 9) _selected.Transparency = Math.Clamp(value / 100f, 0f, 1f);
            else if (field >= 21 && field <= 23)
            {
                Vector4 color = _selected.IsPointLight ? _selected.LightColor : _selected.Color;
                float channel = Math.Clamp(value / 255f, 0f, 1f);
                if (field == 21) color.X = channel; else if (field == 22) color.Y = channel; else color.Z = channel;
                SetSelectedColor(color);
            }
            PrintSelection();
        }
        _inspectorField = -1;
        _inspectorBuffer = string.Empty;
    }

    private void StartRename()
    {
        if (_selected is null || _isGrabbing) return;
        _renameBuffer = string.Empty;
        _isRenaming = true;
        Console.WriteLine($"[VIXEL] Renaming: {_selected.Name} (type a name, Enter to confirm, Escape to cancel)");
    }

    private void CommitRename()
    {
        if (_selected is not null && !string.IsNullOrWhiteSpace(_renameBuffer))
        {
            PushUndo();
            string oldName = _selected.Name;
            _selected.Name = _renameBuffer.Trim();
            Console.WriteLine($"[VIXEL] Renamed: {oldName} -> {_selected.Name}");
            PrintHierarchy();
        }
        _isRenaming = false;
        _renameBuffer = string.Empty;
    }

    private void CancelRename()
    {
        _isRenaming = false;
        _renameBuffer = string.Empty;
    }

    private void DeleteSelected()
    {
        if (_selected is null)
            return;

        PushUndo();
        string removedName = _selected.Name;
        _scene.Remove(_selected);
        _selected = null;
        Console.WriteLine($"[VIXEL] Deleted: {removedName}");
        PrintHierarchy();
    }

    private void AddObject(string kind)
    {
        PushUndo();
        MeshData mesh;
        string name;
        Vector4 color = new(0.2f, 0.72f, 0.48f, 1f);
        bool isLight = false;
        switch (kind)
        {
            case "Pyramid": mesh = MeshData.CreatePyramid(); name = $"Pyramid {_objectNumber++}"; color = new(0.92f, 0.55f, 0.2f, 1f); break;
            case "Sphere": mesh = MeshData.CreateSphere(); name = $"Sphere {_objectNumber++}"; color = new(0.25f, 0.62f, 0.88f, 1f); break;
            case "Plane": mesh = MeshData.CreatePlane(); name = $"Plane {_objectNumber++}"; color = new(0.35f, 0.48f, 0.62f, 1f); break;
            case "Point Light":
                mesh = MeshData.CreateSphere(); name = $"Point Light {_objectNumber++}"; color = new(1f, 0.9f, 0.68f, 1f); isLight = true; break;
            case "Spawn Point":
                mesh = MeshData.CreateCube(); name = $"Spawn Point {_objectNumber++}"; color = new(0.18f, 0.82f, 0.48f, 1f); break;
            default: mesh = MeshData.CreateCube(); name = $"Cube {_objectNumber++}"; break;
        }
        var created = new SceneObject(name, mesh, color)
        {
            IsPointLight = isLight,
            IsSpawnPoint = kind == "Spawn Point",
            CanCollide = !isLight,
            LightIntensity = 3.5f,
            LightRange = 18f,
            LightColor = color
        };
        created.Transform.Position = _selected?.Transform.Position + new Vector3(1.25f, 0f, 0f) ?? new Vector3(0f, 0.5f, 0f);
        if (isLight) created.Transform.Scale = new Vector3(0.28f);
        if (created.IsSpawnPoint) { created.Transform.Position = new Vector3(created.Transform.Position.X, 0.08f, created.Transform.Position.Z); created.Transform.Scale = new Vector3(2.2f, 0.16f, 2.2f); }
        _scene.Add(created);
        EnsureMeshUploaded(mesh);
        _selected = created;
        Console.WriteLine($"[VIXEL] Created: {created.Name}");
        PrintHierarchy();
        PrintSelection();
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
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.UseProgram(_shader);
        SetMatrix(_viewLocation, _camera.View);
        SetMatrix(_projectionLocation, _camera.Projection);
        int lightCount = 0;
        foreach (SceneObject light in _scene.Objects.Where(item => item.IsPointLight && item.Visible).Take(8))
        {
            _gl.Uniform4(_pointPositionLocations[lightCount], light.Transform.Position.X, light.Transform.Position.Y, light.Transform.Position.Z, light.LightRange);
            _gl.Uniform4(_pointColorLocations[lightCount], light.LightColor.X, light.LightColor.Y, light.LightColor.Z, light.LightIntensity);
            lightCount++;
        }
        _gl.Uniform1(_pointLightCountLocation, lightCount);

        UpdateGridChunks();
        if (!_isPlayMode)
            foreach (SceneObject chunk in _gridChunks.Values)
                RenderSceneObject(chunk);

        foreach (SceneObject sceneObject in _scene.Objects)
        {
            if (!sceneObject.Visible || sceneObject.IsPointLight && _isPlayMode ||
                _isPlayMode && _playerCameraDistance <= 0.55f && IsPlayerPartHiddenInFirstPerson(sceneObject) ||
                sceneObject.Transparency > 0.001f) continue;
            RenderSceneObject(sceneObject);
        }

        // Transparent geometry is drawn back-to-front with depth writes disabled.
        _gl.DepthMask(false);
        foreach (SceneObject sceneObject in _scene.Objects
            .Where(item => item.Visible && !(item.IsPointLight && _isPlayMode) &&
                !(_isPlayMode && _playerCameraDistance <= 0.55f && IsPlayerPartHiddenInFirstPerson(item)) && item.Transparency > 0.001f)
            .OrderByDescending(item => Vector3.DistanceSquared(_camera.Position, item.Transform.Position)))
            RenderSceneObject(sceneObject);
        _gl.DepthMask(true);

        if (!_isPlayMode && _selected is not null && _selected.Visible)
        {
            GpuMesh selectedMesh = _gpuMeshes[_selected.Mesh];
            var outline = new Transform
            {
                Position = _selected.Transform.Position,
                Rotation = _selected.Transform.Rotation,
                Scale = _selected.Transform.Scale * 1.035f
            };
            _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
            _gl.LineWidth(2f);
            SetMatrix(_modelLocation, outline.Matrix);
            _gl.Uniform4(_colorLocation, 1f, 0.9f, 0.25f, 1f);
            _gl.BindVertexArray(selectedMesh.Vao);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)selectedMesh.VertexCount);
            _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
            RenderTransformGizmo(selectedMesh, _selected.Transform.Position);
        }

        _gl.BindVertexArray(0);
        _gl.UseProgram(0);
        _gl.Disable(EnableCap.Blend);
        if (!_isPlayMode)
            _hierarchyPanel.Render(_viewportWidth, _viewportHeight, _scene.Name, _scene.Objects, _selected, _isRenaming ? _selected : null,
                _renameBuffer, _inspectorField, _inspectorBuffer, _addMenuOpen, _threeDSubmenuOpen, _pickerHue);
        else
            _hierarchyPanel.RenderPlayOverlay(_viewportWidth, _viewportHeight);
    }


    private void RenderTransformGizmo(GpuMesh mesh, Vector3 position)
    {
        RenderGizmoAxis(mesh, position, Vector3.UnitX, new Vector4(0.95f, 0.2f, 0.18f, 1f));
        RenderGizmoAxis(mesh, position, Vector3.UnitY, new Vector4(0.25f, 0.9f, 0.35f, 1f));
        RenderGizmoAxis(mesh, position, Vector3.UnitZ, new Vector4(0.2f, 0.48f, 1f, 1f));
    }

    private void RenderGizmoAxis(GpuMesh mesh, Vector3 position, Vector3 axis, Vector4 color)
    {
        var transform = new Transform
        {
            Position = position + axis * 0.72f,
            Scale = axis.X != 0 ? new Vector3(1.45f, 0.035f, 0.035f) :
                    axis.Y != 0 ? new Vector3(0.035f, 1.45f, 0.035f) :
                                  new Vector3(0.035f, 0.035f, 1.45f)
        };
        SetMatrix(_modelLocation, transform.Matrix);
        _gl.Uniform4(_colorLocation, color.X, color.Y, color.Z, color.W);
        _gl.BindVertexArray(mesh.Vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)mesh.VertexCount);
    }

    private void UpdateGridChunks()
    {
        int centerX = (int)MathF.Floor(_camera.Position.X / GridChunkSize);
        int centerZ = (int)MathF.Floor(_camera.Position.Z / GridChunkSize);

        for (int x = centerX - GridChunkRadius; x <= centerX + GridChunkRadius; x++)
        {
            for (int z = centerZ - GridChunkRadius; z <= centerZ + GridChunkRadius; z++)
            {
                var key = (x, z);
                if (_gridChunks.ContainsKey(key)) continue;

                MeshData mesh = MeshData.CreateGridChunk(GridChunkSize);
                var chunk = new SceneObject("Editor Grid Chunk", mesh, new Vector4(0.12f, 0.15f, 0.2f, 1f));
                chunk.Transform.Position = new Vector3(x * GridChunkSize, 0f, z * GridChunkSize);
                _gridChunks.Add(key, chunk);
                EnsureMeshUploaded(mesh);
            }
        }

        foreach (var key in _gridChunks.Keys.ToArray())
        {
            if (Math.Abs(key.X - centerX) <= GridChunkRadius && Math.Abs(key.Z - centerZ) <= GridChunkRadius)
                continue;

            SceneObject chunk = _gridChunks[key];
            if (_gpuMeshes.Remove(chunk.Mesh, out GpuMesh? gpuMesh))
            {
                _gl.DeleteBuffer(gpuMesh.Vbo);
                _gl.DeleteVertexArray(gpuMesh.Vao);
            }
            _gridChunks.Remove(key);
        }
    }

    private void RenderSceneObject(SceneObject sceneObject)
    {
        EnsureMeshUploaded(sceneObject.Mesh);
        GpuMesh mesh = _gpuMeshes[sceneObject.Mesh];
        SetMatrix(_modelLocation, sceneObject.Transform.Matrix);
        Vector4 color = sceneObject.Color;
        if (ReferenceEquals(sceneObject, _selected))
            color = Vector4.Lerp(color, new Vector4(1f, 0.85f, 0.2f, 1f), 0.48f);
        _gl.Uniform4(_colorLocation, color.X, color.Y, color.Z, color.W * (1f - sceneObject.Transparency));
        _gl.BindVertexArray(mesh.Vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)mesh.VertexCount);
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
        _hierarchyPanel.Dispose();
        _gl.DeleteProgram(_shader);
        _disposed = true;
    }

    private sealed record ObjectSnapshot(SceneObject Item, string Name, Vector3 Position, Vector3 Rotation, Vector3 Scale,
        bool Visible, float Transparency, bool CanCollide, Vector4 Color, bool IsPointLight, bool IsSpawnPoint, float LightIntensity, float LightRange, Vector4 LightColor);
    private sealed record SceneSnapshot(ObjectSnapshot[] Objects, SceneObject? Selected);
    private sealed record GpuMesh(uint Vao, uint Vbo, int VertexCount);
}