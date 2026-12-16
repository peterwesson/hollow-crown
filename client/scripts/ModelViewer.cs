using System.Linq;
using Godot;

namespace HollowClient;

/// <summary>Test harness: --view a,b,c [--vspacing 3] [--vcam x,y,z] [--vlook x,y,z] places models in a row under the game lighting.</summary>
public partial class ModelViewer : Node3D
{
    public string[] Names = System.Array.Empty<string>(); public float Spacing = 3f; public Vector3 CamPos = new(0, 1.6f, 5), Look_ = new(0, 1f, 0); public bool Ground = true;
    public override void _Ready()
    {
        Look.BuildEnvironment(this); Look.AddVignette(this);
        if (Ground)
            AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(400, 400) }, MaterialOverride = new StandardMaterial3D { AlbedoTexture = Look.Tex("g_ash"), NormalEnabled = true, NormalTexture = Look.Tex("g_ash_n"), Uv1Scale = new Vector3(120, 120, 1), AlbedoColor = new Color(0.55f, 0.5f, 0.55f), TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic } });
        float x = 0;
        foreach (var n in Names)
        {
            var m = ModelLibrary.Instance(n); if (m == null) continue; m.Position = new Vector3(x, 0, 0); AddChild(m); x += Spacing;
            foreach (var l in m.FindChildren("Glow*", "Node3D", true, false)) if (l is Node3D n3 && (n3.Name.ToString().StartsWith("GlowFire") || n3.Name.ToString().StartsWith("GlowBrazier"))) { Look.AddFlame(n3, 1.2f); var o = new OmniLight3D { LightColor = new Color("ff8a3a"), LightEnergy = 3, OmniRange = 12 }; n3.AddChild(o); }
        }
        var cam = new Camera3D { Fov = 55, Far = 400, Current = true, Position = CamPos }; AddChild(cam); cam.LookAt(Look_);
    }
}
