using System.Numerics;

namespace Vixel.Engine.Graphics;

public sealed class SceneLighting
{
    public Vector3 Direction { get; private set; } = Vector3.Normalize(new Vector3(-0.45f, 0.85f, 0.55f));
    public Vector3 Color { get; private set; } = new(1f, 0.96f, 0.88f);
    public float Intensity { get; private set; } = 1.15f;
    public float Ambient { get; private set; } = 0.22f;

    public void SetIntensity(float value) => Intensity = Math.Clamp(value, 0f, 2f);
    public void SetAmbient(float value) => Ambient = Math.Clamp(value, 0f, 0.8f);

    public void SetPreset(int preset)
    {
        switch (preset)
        {
            case 0:
                Direction = Vector3.Normalize(new Vector3(-0.45f, 0.85f, 0.55f));
                Color = new Vector3(1f, 0.96f, 0.88f);
                Intensity = 1.15f;
                Ambient = 0.28f;
                break;
            case 1:
                Direction = Vector3.Normalize(new Vector3(-0.8f, 0.28f, 0.35f));
                Color = new Vector3(1f, 0.58f, 0.32f);
                Intensity = 1.35f;
                Ambient = 0.18f;
                break;
            case 2:
                Direction = Vector3.Normalize(new Vector3(0.25f, 0.9f, -0.4f));
                Color = new Vector3(0.48f, 0.62f, 1f);
                Intensity = 0.42f;
                Ambient = 0.12f;
                break;
        }
    }
}
