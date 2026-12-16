using System.Linq;
using Godot;

namespace HollowClient;

/// <summary>Test harness: --view a,b,c [--vspacing 3] [--vcam x,y,z] [--vlook x,y,z] places models in a row under the game lighting.</summary>
public partial class ModelViewer : Node3D
{
    public string Anim = "idle"; public float Speed = 0; public string[] Names = System.Array.Empty<string>(); public float Spacing = 3f; public Vector3 CamPos = new(0, 1.6f, 5), Look_ = new(0, 1f, 0); public bool Ground = true;
        readonly System.Collections.Generic.List<Node3D> _models = new(); readonly System.Collections.Generic.List<Rig> _rigs = new(); float _t, _next = 0.4f;
    public override void _Process(double delta)
    {
        float dt = (float)delta; _t += dt; string kind = Anim.Split(':')[0]; string arg = Anim.Contains(':') ? Anim.Split(':')[1] : "";
        bool fire = false; if (_t >= _next) { fire = true; _next = _t + (kind == "attack" ? 1.7f : 1.4f); }
        for (int i = 0; i < _rigs.Count; i++)
        {
            var r = _rigs[i]; var inp = new RigInput { Speed = kind == "walk" ? 2.5f : kind == "run" ? 7f : Speed, Combat = kind == "combat" || kind == "attack" || kind == "stun" };
            inp.Stunned = kind == "stun"; inp.Dead = kind == "death" && _t > 0.4f;
            if (fire && kind == "attack") r.Attack(arg); if (fire && kind == "hit") r.Hit();
            r.Update(dt, inp);
            _models[i].RotationDegrees = new Vector3(r.BodyPitch, 0, r.BodyRoll); _models[i].Position = new Vector3(_models[i].Position.X, r.BodyLift, 0);
        }
    }

    public override void _Ready()
    {
        Look.BuildEnvironment(this); Look.AddVignette(this);
        if (Ground)
            AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(400, 400) }, MaterialOverride = new StandardMaterial3D { AlbedoTexture = Look.Tex("g_ash"), NormalEnabled = true, NormalTexture = Look.Tex("g_ash_n"), Uv1Scale = new Vector3(120, 120, 1), AlbedoColor = new Color(0.55f, 0.5f, 0.55f), TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic } });
        float x = 0; int seed = 1;
        foreach (var n in Names)
        {
            var m = ModelLibrary.Instance(n); if (m == null) continue; m.Position = new Vector3(x, 0, 0); AddChild(m); x += Spacing; _models.Add(m); _rigs.Add(new Rig(m, n, seed++));
            foreach (var l in m.FindChildren("Glow*", "Node3D", true, false)) if (l is Node3D n3 && (n3.Name.ToString().StartsWith("GlowFire") || n3.Name.ToString().StartsWith("GlowBrazier"))) { Look.AddFlame(n3, 1.2f); var o = new OmniLight3D { LightColor = new Color("ff8a3a"), LightEnergy = 3, OmniRange = 12 }; n3.AddChild(o); }
        }
        var cam = new Camera3D { Fov = 55, Far = 400, Current = true, Position = CamPos }; AddChild(cam); cam.LookAt(Look_);
    }
}
