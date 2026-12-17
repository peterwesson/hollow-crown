using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hollow.Shared;

namespace HollowClient;

public partial class GameWorld : Node3D
{
    public Main M = null!; public Hud Hud = null!; public int SelfId;
    public ContentDb C => M.Content;
    public readonly Dictionary<int, EntityView> Views = new();
    public EntityView? SelfView => Views.TryGetValue(SelfId, out var v) ? v : null;
    public SelfState Self = new(); public bool HasSelf;
    public int TargetId;
    public Camera3D Cam = null!;
    float _yaw = 0.0f, _pitch = 0.42f, _dist = 9.5f;
    Vector3 _serverSelf; bool _haveServerSelf; Vector3 _predPos;
    double _moveSend; Vector2 _lastDir; uint _seq;
    MeshInstance3D _ring = null!; CpuParticles3D _ash = null!, _embers = null!;
    readonly List<(OmniLight3D l, float e, float ph)> _flicker = new();
    readonly List<(Vector2 a, Vector2 b)> _roads = new();
    bool _rmb; Vector2 _rmbStart; bool _rmbDragged;
    public static GameWorld? Inst;
    public double Time; public Vector2 ForcedDir; public double ForcedUntil;

    public static float GroundY(float x, float z)
    {
        float h = Terrain.Height(x, z);
        float edge = MathF.Max(MathF.Abs(x), MathF.Abs(z)) - 135f; if (edge > 0) h += edge * 0.22f + 0.8f * MathF.Sin(x * 0.2f) * edge * 0.05f;
        return h;
    }

    public override void _Ready()
    {
        Inst = this; if (!float.IsNaN(M.CamYaw)) _yaw = M.CamYaw; if (!float.IsNaN(M.CamPitch)) _pitch = M.CamPitch; if (!float.IsNaN(M.CamDist)) _dist = M.CamDist;
        var swT = System.Diagnostics.Stopwatch.StartNew(); BuildRoads(); BuildEnvironment(); GD.Print("t env ", swT.ElapsedMilliseconds); BuildTerrain(); GD.Print("t terrain ", swT.ElapsedMilliseconds); BuildWater(); PlaceProps(); GD.Print("t props ", swT.ElapsedMilliseconds); Scatter(); GD.Print("t scatter ", swT.ElapsedMilliseconds);
        Cam = new Camera3D { Far = 420, Near = 0.15f, Fov = 62, Current = true }; AddChild(Cam);
        _ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.85f, OuterRadius = 1.0f, Rings = 24, RingSegments = 6 }, Visible = false, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1, 0.8f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _ring.Scale = new Vector3(1, 0.15f, 1); AddChild(_ring);
        BuildParticles(); _mist = Look.MakeMist(); AddChild(_mist);
    }

    // ---------- environment ----------
    DirectionalLight3D _sun = null!; CpuParticles3D _mist = null!;
    void BuildEnvironment() { _sun = Look.BuildEnvironment(this); Look.AddVignette(this); }

    void BuildParticles()
    {
        var quad = new QuadMesh { Size = new Vector2(0.07f, 0.07f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles } };
        CpuParticles3D Make(int n, Color col, float size, float vel)
        {
            var q = (QuadMesh)quad.Duplicate(true); q.Size = new Vector2(size, size);
            var p = new CpuParticles3D { Amount = n, Lifetime = 9, Mesh = q, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(28, 9, 28), Direction = new Vector3(0.3f, -1, 0.1f), Spread = 25, InitialVelocityMin = vel * 0.5f, InitialVelocityMax = vel, Gravity = new Vector3(0.35f, -0.12f, 0.1f), Color = col, Preprocess = 9, LocalCoords = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            p.ScaleAmountMin = 0.6f; p.ScaleAmountMax = 1.4f; return p;
        }
        _ash = Make(320, new Color(0.62f, 0.6f, 0.6f, 1), 0.07f, 0.5f); _embers = Make(70, new Color(1f, 0.55f, 0.15f, 1), 0.06f, 0.9f);
        AddChild(_ash); AddChild(_embers);
    }

    // ---------- terrain ----------
    void BuildRoads()
    {
        foreach (var l in C.Zone.Locations) { if (l.Id == "harrows_end") continue; var a = new Vector2(0, 0); var b = new Vector2(l.Pos[0], l.Pos[1]); var mid = (a + b) / 2 + new Vector2(-(b - a).Y, (b - a).X).Normalized() * 8; _roads.Add((a, mid)); _roads.Add((mid, b)); }
    }
    float RoadDist(float x, float z)
    {
        float best = 1e9f; var p = new Vector2(x, z);
        foreach (var (a, b) in _roads) { var ab = b - a; float t = Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0, 1); best = MathF.Min(best, (p - (a + ab * t)).Length()); }
        return best;
    }
    static float Sm(float a, float b, float x) { float t = Mathf.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>Splat weights for the terrain shader: (ground, dirt, rock, mud) plus (moss, scorch).</summary>
    (Color w, Vector2 extra) GroundWeights(float x, float z, float h)
    {
        float n = MathF.Sin(x * 0.31f) * MathF.Cos(z * 0.27f) * 0.5f + 0.5f, n2 = MathF.Sin(x * 0.083f + z * 0.11f) * 0.5f + 0.5f, n4 = MathF.Sin(x * 0.047f - z * 0.061f + 2f) * MathF.Cos(z * 0.052f) * 0.5f + 0.5f;
        float moss = Sm(0.1f, -0.5f, h) * (0.35f + 0.65f * n) * 0.9f;
        float mud = Sm(-0.35f, -0.9f, h);
        float rock = Sm(2.5f, 5.0f, h) * 0.9f;
        float road = 1f - Sm(1.6f, 3.2f, RoadDist(x, z));
        float vil = 1f - Sm(20f, 30f, MathF.Sqrt(x * x + z * z));
        float dirt = MathF.Min(1f, road * 0.95f + vil * 0.75f);
        float ground = MathF.Max(0.05f, 1f - dirt) * (1f - mud) * (1f - rock);
        float burn = Sm(0.55f, 0.85f, n4) * 0.8f * (1f - dirt);
        return (new Color(ground, dirt, rock, mud), new Vector2(moss * (1f - dirt), burn));
    }

    void BuildTerrain()
    {
        const float half = 176f, step = 2f; int n = (int)(half * 2 / step) + 1;
        var verts = new Vector3[n * n]; var norms = new Vector3[n * n]; var cols = new Color[n * n]; var uvs = new Vector2[n * n]; var idx = new List<int>(n * n * 6);
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                float x = -half + i * step, z = -half + j * step, h = GroundY(x, z);
                verts[j * n + i] = new Vector3(x, h, z);
                float e = 0.5f; var nn = new Vector3(GroundY(x - e, z) - GroundY(x + e, z), 2 * e, GroundY(x, z - e) - GroundY(x, z + e)).Normalized();
                norms[j * n + i] = nn; var (w, ex) = GroundWeights(x, z, h); cols[j * n + i] = w; uvs[j * n + i] = ex;
            }
        for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c);
            }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = verts; arr[(int)Mesh.ArrayType.Normal] = norms; arr[(int)Mesh.ArrayType.Color] = cols; arr[(int)Mesh.ArrayType.TexUV] = uvs; arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = Look.TerrainMaterial(), Name = "Terrain" });
    }

    void BuildWater()
    {
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(360, 360), SubdivideWidth = 8, SubdivideDepth = 8 }, Position = new Vector3(0, -0.6f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Look.WaterMaterial() });
    }

    // ---------- props ----------
    readonly List<Vector2> _occupied = new();
    void AddLights(Node3D inst)
    {
        foreach (var n in inst.FindChildren("*", "Node3D", true, false))
        {
            var nm = n.Name.ToString(); if (n is not Node3D n3) continue;
            if (nm.StartsWith("Smoke")) { Look.AddSmoke(n3); continue; }
            if (!nm.StartsWith("Glow")) continue;
            if (nm.StartsWith("GlowFire")) { AddLight(n3, new Color("ff8a3a"), 3.4f, 24, null, true); Look.AddFlame(n3, 1.5f); if (n3 is MeshInstance3D mf) mf.Mesh = null; }
            else if (nm.StartsWith("GlowForge")) { AddLight(n3, new Color("ff6a1a"), 1.8f, 10); Look.AddFlame(n3, 0.5f); }
            else if (nm.StartsWith("GlowBrazier")) { AddLight(n3, new Color("ff8a3a"), 1.8f, 11); Look.AddFlame(n3, 0.8f); if (n3 is MeshInstance3D mb) mb.Mesh = null; }
            else if (nm.StartsWith("GlowWindow")) AddLight(n3, new Color("ffb04a"), 1.2f, 9, new Vector3(0, 0, 1.5f));
            else if (nm.StartsWith("GlowLamp")) AddLight(n3, new Color("ffb04a"), 1.5f, 10);
            else if (nm.StartsWith("GlowCandle")) AddLight(n3, new Color("ffcc66"), 0.9f, 7);
            else if (nm.StartsWith("GlowCenser") || nm.StartsWith("GlowOrb") || nm.StartsWith("GlowHeart")) AddLight(n3, nm.StartsWith("GlowHeart") ? new Color("9aa8ff") : new Color("ff9a3c"), 0.7f, 5);
        }
    }
    void AddLight(Node3D parent, Color col, float energy, float range, Vector3? off = null, bool shadow = false)
    {
        var l = new OmniLight3D { LightColor = col, LightEnergy = energy, OmniRange = range, OmniAttenuation = 1.3f, ShadowEnabled = shadow, Position = off ?? Vector3.Zero };
        parent.AddChild(l); _flicker.Add((l, energy, GD.Randf() * 6.28f));
    }

    void PlaceProps()
    {
        foreach (var p in C.Zone.Props)
        {
            var inst = ModelLibrary.Instance(p.Model); if (inst == null) continue;
            inst.Position = new Vector3(p.Pos[0], GroundY(p.Pos[0], p.Pos[1]) - 0.05f, p.Pos[1]); inst.RotationDegrees = new Vector3(0, p.Rot, 0);
            AddChild(inst); AddLights(inst); _occupied.Add(new Vector2(p.Pos[0], p.Pos[1]));
        }
        foreach (var l in C.Zone.Locations) _occupied.Add(new Vector2(l.Pos[0], l.Pos[1]));
        foreach (var n in C.Npcs.Values) _occupied.Add(new Vector2(n.Pos[0], n.Pos[1]));
        // palisade ring around the village with gaps where roads leave
        float R = 30f; int segs = 34;
        for (int i = 0; i < segs; i++)
        {
            float a = i * MathF.Tau / segs; float x = MathF.Cos(a) * R, z = MathF.Sin(a) * R;
            if (RoadDist(x, z) < 5.5f) continue;
            var f = ModelLibrary.Instance("palisade"); if (f == null) continue;
            f.Position = new Vector3(x, GroundY(x, z) - 0.1f, z); f.RotationDegrees = new Vector3(0, -Mathf.RadToDeg(a) + 90, 0); AddChild(f);
        }
        // village dressing: real-scale scanned props around the buildings
        {
            var r = new RandomNumberGenerator { Seed = 77 }; string[] kit = { "ph_barrel2", "ph_crate", "ph_crate2", "ph_bucket", "ph_barrels", "ph_ladder" };
            foreach (var p in C.Zone.Props)
            {
                if (p.Model != "house" && p.Model != "tavern" && p.Model != "smithy" && p.Model != "chapel") continue;
                int n = p.Model == "house" ? 2 : 4;
                for (int i = 0; i < n; i++)
                {
                    float a = r.Randf() * MathF.Tau, d = 5.5f + r.Randf() * 2.5f; float x = p.Pos[0] + MathF.Cos(a) * d, z = p.Pos[1] + MathF.Sin(a) * d;
                    if (RoadDist(x, z) < 1.5f) continue; bool clash = false; foreach (var o in _occupied) if ((o.X - x) * (o.X - x) + (o.Y - z) * (o.Y - z) < 9f) { clash = true; break; } if (clash) continue;
                    var it = ModelLibrary.Instance(kit[r.RandiRange(0, kit.Length - 1)]); if (it == null) continue;
                    it.Position = new Vector3(x, GroundY(x, z), z); it.RotationDegrees = new Vector3(0, r.Randf() * 360, 0); AddChild(it);
                }
            }
        }
        foreach (var (x, z) in new[] { (8f, -10f), (-8f, 12f), (22f, -4f), (-20f, -8f), (4f, 20f) })
        { var lp = ModelLibrary.Instance("lamppost"); if (lp == null) continue; lp.Position = new Vector3(x, GroundY(x, z), z); AddChild(lp); AddLights(lp); }
    }

    void Scatter()
    {
        var rng = new RandomNumberGenerator { Seed = 1337 };
        bool Free(float x, float z, float minRoad, float minProp)
        {
            if (MathF.Sqrt(x * x + z * z) < 33) return false;
            if (RoadDist(x, z) < minRoad) return false;
            foreach (var o in _occupied) if ((o.X - x) * (o.X - x) + (o.Y - z) * (o.Y - z) < minProp * minProp) return false;
            return true;
        }
        void Multi(string model, List<Transform3D> xf)
        {
            var scene = ModelLibrary.Instance(model); if (scene == null || xf.Count == 0) return; var mesh = ModelLibrary.FirstMesh(scene); scene.QueueFree(); if (mesh == null) return;
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = xf.Count };
            for (int i = 0; i < xf.Count; i++) mm.SetInstanceTransform(i, xf[i]);
            AddChild(new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.On });
        }
        Transform3D T(float x, float z, float s, float yOff = 0, float tilt = 0) { var b = Basis.FromEuler(new Vector3(tilt * (rng.Randf() - 0.5f), rng.Randf() * MathF.Tau, tilt * (rng.Randf() - 0.5f))).Scaled(new Vector3(s, s * (0.85f + rng.Randf() * 0.4f), s)); return new Transform3D(b, new Vector3(x, GroundY(x, z) + yOff, z)); }

        var trees = new List<Transform3D>[] { new(), new(), new() };
        for (int i = 0; i < 520; i++)
        {
            float x = rng.RandfRange(-165, 165), z = rng.RandfRange(-165, 165);
            float density = 0.35f + 0.65f * Sm(40, 120, MathF.Sqrt(x * x + z * z));
            if (rng.Randf() > density || !Free(x, z, 4.5f, 12f) || GroundY(x, z) < -0.5f) continue;
            trees[rng.RandiRange(0, 2)].Add(T(x, z, 0.8f + rng.Randf() * 0.7f, -0.1f, 0.12f));
        }
        for (int v = 0; v < 3; v++) Multi($"dead_tree{v}", trees[v]);
        var rocks = new List<Transform3D>[] { new(), new(), new() };
        for (int i = 0; i < 150; i++) { float x = rng.RandfRange(-165, 165), z = rng.RandfRange(-165, 165); if (!Free(x, z, 3f, 8f)) continue; int k = rng.Randf() < 0.55f ? 2 : rng.RandiRange(0, 1); float sc = k == 2 ? 3.5f + rng.Randf() * 4f : 0.5f + rng.Randf() * 0.8f; rocks[k].Add(T(x, z, sc, -0.12f, 0.2f)); }
        Multi("ph_boulder", rocks[0]); Multi("ph_boulder2", rocks[1]); Multi("ph_rock_s", rocks[2]);
        var logs = new List<Transform3D>[] { new(), new(), new(), new() };
        for (int i = 0; i < 90; i++) { float x = rng.RandfRange(-160, 160), z = rng.RandfRange(-160, 160); if (!Free(x, z, 3.5f, 6f) || GroundY(x, z) < -0.3f) continue; int k = rng.RandiRange(0, 3); float s = 0.7f + rng.Randf() * 0.5f; var b = Basis.FromEuler(new Vector3(0, rng.Randf() * MathF.Tau, 0)).Scaled(new Vector3(s, s, s)); logs[k].Add(new Transform3D(b, new Vector3(x, GroundY(x, z) + (k == 3 ? 0.35f : 0.1f), z))); }
        Multi("ph_log", logs[0]); Multi("ph_log2", logs[1]); Multi("ph_stump", logs[2]); Multi("ph_roots", logs[3]);
        var reeds = new List<Transform3D>();
        for (int i = 0; i < 1400 && reeds.Count < 380; i++) { float x = rng.RandfRange(-150, 150), z = rng.RandfRange(-150, 150); float h = GroundY(x, z); if (h > -0.2f || h < -1.4f || !Free(x, z, 2f, 3f)) continue; reeds.Add(T(x, z, 0.9f + rng.Randf() * 0.7f, 0, 0.1f)); }
        Multi("reeds", reeds);
        var graves = new List<Transform3D>();
        void Ring(Vector2 c, float r0, float r1, int n) { for (int i = 0; i < n; i++) { float a = rng.Randf() * MathF.Tau, r = rng.RandfRange(r0, r1); float x = c.X + MathF.Cos(a) * r, z = c.Y + MathF.Sin(a) * r; if (MathF.Sqrt(x * x + z * z) < 33) continue; graves.Add(T(x, z, 0.9f + rng.Randf() * 0.3f, -0.1f, 0.25f)); } }
        Ring(new Vector2(-68, -28), 10, 22, 16); Ring(new Vector2(88, 88), 10, 18, 16); Ring(new Vector2(-14, -24), 3, 8, 6);
        Multi("gravestone", graves);
        var bones = new List<Transform3D>();
        foreach (var sp in C.Zone.Spawns) for (int i = 0; i < 4; i++) { float a = rng.Randf() * MathF.Tau, r = rng.Randf() * (sp.Radius + 3); bones.Add(T(sp.Center[0] + MathF.Cos(a) * r, sp.Center[1] + MathF.Sin(a) * r, 1f, 0.02f)); }
        Multi("bones", bones);
        // dead grass and bramble cards
        {
            var quad = new ArrayMesh(); var va = new List<Vector3>(); var ua = new List<Vector2>(); var ia = new List<int>(); float w = 0.55f, hh = 0.85f;
            for (int q = 0; q < 3; q++) { float a = q * MathF.PI / 3; var dx = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * w; int b0 = va.Count; va.Add(-dx); va.Add(dx); va.Add(dx + Vector3.Up * hh); va.Add(-dx + Vector3.Up * hh); ua.Add(new Vector2(0, 1)); ua.Add(new Vector2(1, 1)); ua.Add(new Vector2(1, 0)); ua.Add(new Vector2(0, 0)); ia.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 }); }
            var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = va.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = ua.ToArray(); arr[(int)Mesh.ArrayType.Index] = ia.ToArray(); quad.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            var tufts = new List<(Transform3D t, Color c)>();
            for (int i = 0; i < 9000 && tufts.Count < 6500; i++)
            {
                float x = rng.RandfRange(-150, 150), z = rng.RandfRange(-150, 150); float h = GroundY(x, z); if (h > 3.2f || h < -0.45f) continue;
                if (MathF.Sqrt(x * x + z * z) < 24 && rng.Randf() < 0.85f) continue; if (RoadDist(x, z) < 2.2f) continue;
                var (wgt, ex) = GroundWeights(x, z, h); if (wgt.R + ex.X < 0.35f) continue;
                float sc = 0.7f + rng.Randf() * 0.9f; var b = Basis.FromEuler(new Vector3(0, rng.Randf() * MathF.Tau, 0)).Scaled(new Vector3(sc, sc * (0.7f + rng.Randf() * 0.7f), sc));
                var col = new Color(0.42f, 0.36f, 0.24f).Lerp(new Color(0.34f, 0.42f, 0.2f), Mathf.Clamp(ex.X * 1.2f, 0, 1)).Darkened(rng.Randf() * 0.35f);
                tufts.Add((new Transform3D(b, new Vector3(x, h - 0.03f, z)), col.SrgbToLinear()));
            }
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = quad, InstanceCount = tufts.Count };
            for (int i = 0; i < tufts.Count; i++) { mm.SetInstanceTransform(i, tufts[i].t); mm.SetInstanceColor(i, tufts[i].c); }
            quad.SurfaceSetMaterial(0, Look.GrassMaterial());
            AddChild(new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Name = "Grass" });
        }
    }

    // ---------- network messages ----------
    public void OnMsg(Msg m)
    {
        switch (m)
        {
            case Snapshot s:
                var seen = new HashSet<int>();
                foreach (var e in s.Entities)
                {
                    seen.Add(e.Id);
                    if (!Views.TryGetValue(e.Id, out var v)) { v = new EntityView { IsSelf = e.Id == SelfId }; AddChild(v); v.Init(e); Views[e.Id] = v; if (v.IsSelf) { _predPos = v.Position; } }
                    else v.Apply(e);
                    if (e.Id == SelfId) { _serverSelf = new Vector3(e.X, 0, e.Z); _haveServerSelf = true; }
                }
                foreach (var id in Views.Keys.ToList()) if (!seen.Contains(id)) { Views[id].QueueFree(); Views.Remove(id); if (TargetId == id) SetTarget(0, false); }
                break;
            case SelfState ss: Self = ss; HasSelf = true; break;
            case CombatEvent ce:
                if (Views.TryGetValue(ce.Target, out var tv) && ce.Kind == CombatKind.Damage) tv.Flash();
                if (Views.TryGetValue(ce.Source, out var sv) && (ce.Kind == CombatKind.Damage || ce.Kind == CombatKind.Miss || ce.Kind == CombatKind.Stun || (ce.Ability != "" && ce.Kind != CombatKind.Heal && ce.Kind != CombatKind.Absorb) || (ce.Source == ce.Target && ce.Ability != "" && Godot.Time.GetTicksMsec() - sv.LastCast > 3000)) && Godot.Time.GetTicksMsec() - sv.LastStrike > 350) { sv.LastStrike = Godot.Time.GetTicksMsec(); if (ce.Kind != CombatKind.Heal) sv.LastCast = Godot.Time.GetTicksMsec(); sv.Strike(ce.Ability); }
                break;
        }
    }

    // ---------- targeting & input ----------
    public void SetTarget(int id, bool send = true) { TargetId = id; if (send) M.Net.Send(new SetTarget { Id = id }); }
    public EntityView? TargetView => Views.TryGetValue(TargetId, out var v) ? v : null;

    EntityView? PickAt(Vector2 mouse)
    {
        EntityView? best = null; float bd = 48;
        foreach (var v in Views.Values)
        {
            if (v.IsSelf) continue;
            var wp = v.GlobalPosition + Vector3.Up * (v.Height * 0.5f);
            if (Cam.IsPositionBehind(wp)) continue;
            float d = Cam.UnprojectPosition(wp).DistanceTo(mouse); float scale = Mathf.Clamp(14f / MathF.Max(1f, v.GlobalPosition.DistanceTo(Cam.GlobalPosition)), 0.2f, 1f);
            if (d < bd * (0.6f + 0.4f * scale) + v.Height * 6 * scale && d < bd + v.Height * 8) { if (best == null || d < bd) { best = v; bd = d; } }
        }
        return best;
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) _dist = Mathf.Clamp(_dist - 1.0f, 3.5f, 22f);
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) _dist = Mathf.Clamp(_dist + 1.0f, 3.5f, 22f);
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed) { _rmb = true; _rmbStart = mb.Position; _rmbDragged = false; Input.MouseMode = Input.MouseModeEnum.Captured; }
                else
                {
                    _rmb = false; Input.MouseMode = Input.MouseModeEnum.Visible; Input.WarpMouse(_rmbStart);
                    if (!_rmbDragged) { var v = PickAt(_rmbStart); if (v != null) { SetTarget(v.Id); if (v.S.Kind == EntityKind.Npc) Hud.TryInteract(); } }
                }
            }
            else if (mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
            {
                var v = PickAt(mb.Position); SetTarget(v?.Id ?? 0);
                if (v != null && mb.DoubleClick && v.S.Kind == EntityKind.Npc) Hud.TryInteract();
            }
        }
        else if (ev is InputEventMouseMotion mm && _rmb)
        {
            _yaw -= mm.Relative.X * 0.005f; _pitch = Mathf.Clamp(_pitch + mm.Relative.Y * 0.004f, -0.1f, 1.25f); _rmbDragged = true;
        }
    }

    public override void _UnhandledKeyInput(InputEvent ev)
    {
        if (ev is not InputEventKey k || !k.Pressed || k.Echo) return;
        switch (k.Keycode)
        {
            case Key.Key1: Hud.UseSlot(0); break; case Key.Key2: Hud.UseSlot(1); break; case Key.Key3: Hud.UseSlot(2); break; case Key.Key4: Hud.UseSlot(3); break; case Key.Key5: Hud.UseSlot(4); break;
            case Key.Tab: CycleTarget(); GetViewport().SetInputAsHandled(); break;
            case Key.F: Hud.TryInteract(); break;
            case Key.I: Hud.ToggleInventory(); break; case Key.L: Hud.ToggleQuests(); break;
            case Key.Enter: case Key.KpEnter: Hud.FocusChat(); GetViewport().SetInputAsHandled(); break;
            case Key.Slash: Hud.FocusChat("/"); GetViewport().SetInputAsHandled(); break;
            case Key.Escape: Hud.Escape(); break;
        }
    }

    void CycleTarget()
    {
        var me = SelfView; if (me == null) return;
        var list = Views.Values.Where(v => v.S.Kind == EntityKind.Mob && !v.S.Dead && v.GlobalPosition.DistanceTo(me.GlobalPosition) < 40).OrderBy(v => v.GlobalPosition.DistanceTo(me.GlobalPosition)).ToList();
        if (list.Count == 0) return; int i = list.FindIndex(v => v.Id == TargetId); SetTarget(list[(i + 1) % list.Count].Id);
    }

    // ---------- per-frame ----------
    public override void _Process(double delta)
    {
        float dt = (float)delta; Time += delta;
        var me = SelfView;
        // movement
        Vector2 dir = Vector2.Zero;
        if (me != null && !Hud.ChatFocused && !(HasSelf && Self.Dead))
        {
            float f = (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up) ? 1 : 0) - (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down) ? 1 : 0);
            float r = (Input.IsKeyPressed(Key.D) ? 1 : 0) - (Input.IsKeyPressed(Key.A) ? 1 : 0);
            if (Input.IsKeyPressed(Key.Q)) _yaw += 1.8f * dt; if (Input.IsKeyPressed(Key.E)) _yaw -= 1.8f * dt;
            if (Input.IsKeyPressed(Key.Left)) _yaw += 1.8f * dt; if (Input.IsKeyPressed(Key.Right)) _yaw -= 1.8f * dt;
            var fwd = new Vector2(-MathF.Sin(_yaw), -MathF.Cos(_yaw)); var right = new Vector2(MathF.Cos(_yaw), -MathF.Sin(_yaw));
            dir = fwd * f + right * r; if (dir.Length() > 1) dir = dir.Normalized();
            if (_rmb && Input.IsMouseButtonPressed(MouseButton.Left)) dir = fwd.Normalized();
            if (Time < ForcedUntil) dir = ForcedDir.Normalized();
        }
        if (me != null)
        {
            var p = me.Position;
            if (dir != Vector2.Zero)
            {
                p.X += dir.X * Const.PlayerSpeed * dt; p.Z += dir.Y * Const.PlayerSpeed * dt; float b = C.Zone.Bounds - 2; p.X = Mathf.Clamp(p.X, -b, b); p.Z = Mathf.Clamp(p.Z, -b, b);
                float face = Mathf.RadToDeg(MathF.Atan2(dir.X, dir.Y));
                me.TargetFacing = face; me.Rotation = new Vector3(0, Mathf.LerpAngle(me.Rotation.Y, Mathf.DegToRad(face), 1f - Mathf.Exp(-16f * dt)), 0);
                me.S.Moving = true;
            }
            else me.S.Moving = false;
            // face target if fighting
            if (me.S.Attacking && TargetView != null) { var d = TargetView.Position - me.Position; me.Rotation = new Vector3(0, MathF.Atan2(d.X, d.Z), 0); }
            // reconcile with server
            if (_haveServerSelf)
            {
                var err = new Vector2(_serverSelf.X - p.X, _serverSelf.Z - p.Z);
                if (err.Length() > 4f || (dir == Vector2.Zero && err.Length() > 0.05f)) { float k = err.Length() > 4f ? 1f : 1f - Mathf.Exp(-6f * dt); p.X += err.X * k; p.Z += err.Y * k; }
            }
            p.Y = GroundY(p.X, p.Z); me.Position = p;
            // send input
            _moveSend += delta;
            if (dir != _lastDir || (dir != Vector2.Zero && _moveSend > 0.1))
            {
                _moveSend = 0; _lastDir = dir;
                M.Net.Send(new MoveInput { Dx = dir.X, Dz = dir.Y, Facing = me.TargetFacing, Seq = ++_seq });
            }
            // camera
            var tgt = me.Position + Vector3.Up * 1.7f;
            var off = new Vector3(MathF.Sin(_yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch)) * _dist;
            var cp = tgt + off; float gy = GroundY(cp.X, cp.Z) + 0.7f; if (cp.Y < gy) cp.Y = gy;
            Cam.GlobalPosition = Cam.GlobalPosition.Lerp(cp, 1f - Mathf.Exp(-20f * dt)); Cam.LookAt(tgt);
            _ash.GlobalPosition = Cam.GlobalPosition + new Vector3(0, 6, 0); _embers.GlobalPosition = _ash.GlobalPosition; _mist.GlobalPosition = new Vector3(Cam.GlobalPosition.X, 0.9f, Cam.GlobalPosition.Z);
        }
        // target ring
        var tv = TargetView;
        if (tv != null && !tv.S.Dead) { _ring.Visible = true; _ring.GlobalPosition = tv.GlobalPosition + Vector3.Up * 0.08f; float s = tv.S.Type == "orsolt" ? 1.8f : tv.S.Type == "wolf" ? 0.8f : 1.0f; _ring.Scale = new Vector3(s, 0.15f, s);
            var col = tv.S.Kind == EntityKind.Mob ? new Color(1f, 0.25f, 0.2f) : tv.S.Kind == EntityKind.Npc ? new Color(1f, 0.85f, 0.3f) : new Color(0.4f, 0.7f, 1f); ((StandardMaterial3D)_ring.MaterialOverride).AlbedoColor = col; }
        else _ring.Visible = false;
        // flicker
        foreach (var (l, e, ph) in _flicker) l.LightEnergy = e * (0.82f + 0.18f * MathF.Sin((float)Time * 9f + ph) * MathF.Sin((float)Time * 3.1f + ph * 2f) + 0.06f * MathF.Sin((float)Time * 23f + ph));
    }
}
