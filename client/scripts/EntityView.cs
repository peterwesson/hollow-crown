using System;
using Godot;
using Hollow.Shared;

namespace HollowClient;

/// <summary>Visual for one server entity: model, procedural animation, smoothing.</summary>
public partial class EntityView : Node3D
{
    public int Id; public EntityState S = new(); public bool IsSelf;
    public Vector3 TargetPos; public float TargetFacing;
    public Node3D? Model; public float Height = 2.0f;
    Node3D? _armL, _armR, _legL, _legR, _body, _head, _tail, _legFL, _legFR, _legBL, _legBR;
    float _phase, _flash, _deadT, _time; bool _wolf; float _rotX;
    static readonly StandardMaterial3D FlashMat = new() { AlbedoColor = new Color(1, 0.85f, 0.7f, 0.55f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
    System.Collections.Generic.List<MeshInstance3D> _meshes = new();

    public static string ModelFor(EntityState s) => s.Kind == EntityKind.Player ? $"player_{s.Type}_{s.Race}" : s.Type;

    public void Init(EntityState s)
    {
        S = s; Id = s.Id; Name = $"E{s.Id}";
        Model = ModelLibrary.Instance(ModelFor(s));
        if (Model != null)
        {
            AddChild(Model);
            _armL = Find("ArmL"); _armR = Find("ArmR"); _legL = Find("LegL"); _legR = Find("LegR"); _body = Find("Body"); _head = Find("Head"); _tail = Find("Tail");
            _legFL = Find("LegFL"); _legFR = Find("LegFR"); _legBL = Find("LegBL"); _legBR = Find("LegBR"); _wolf = _legFL != null;
            CollectMeshes(Model);
        }
        Height = s.Type switch { "orsolt" => 3.5f, "wolf" => 1.5f, "guard" => 2.3f, "hollowed" => 2.0f, "wretch" => 1.9f, "npc_recruit" => 1.9f, "npc_smith" => 1.9f, _ => 2.15f };
        TargetPos = new Vector3(s.X, 0, s.Z); TargetFacing = s.Facing;
        Position = new Vector3(s.X, GameWorld.GroundY(s.X, s.Z), s.Z); Rotation = new Vector3(0, Mathf.DegToRad(s.Facing), 0);
        if (s.Dead) { _deadT = 10; }
    }
    Node3D? Find(string n) => Model!.FindChild(n, true, false) as Node3D;
    void CollectMeshes(Node n) { if (n is MeshInstance3D mi && !mi.Name.ToString().StartsWith("Glow")) _meshes.Add(mi); foreach (var c in n.GetChildren()) CollectMeshes(c); }

    public void Apply(EntityState s)
    {
        bool wasDead = S.Dead; S = s; TargetFacing = s.Facing;
        TargetPos = new Vector3(s.X, 0, s.Z);
        if (wasDead && !s.Dead) { _deadT = 0; _rotX = 0; }
    }
    public void Flash() { _flash = 0.12f; foreach (var m in _meshes) m.MaterialOverlay = FlashMat; }

    public override void _Process(double delta)
    {
        float dt = (float)delta; _time += dt;
        // movement smoothing (self handled by GameWorld prediction)
        if (!IsSelf)
        {
            float k = 1f - Mathf.Exp(-14f * dt);
            var p = Position; p.X = Mathf.Lerp(p.X, TargetPos.X, k); p.Z = Mathf.Lerp(p.Z, TargetPos.Z, k);
            if (new Vector2(p.X - TargetPos.X, p.Z - TargetPos.Z).Length() > 12) { p.X = TargetPos.X; p.Z = TargetPos.Z; }
            p.Y = GameWorld.GroundY(p.X, p.Z); Position = p;
            float cur = Rotation.Y, tgt = Mathf.DegToRad(TargetFacing);
            Rotation = new Vector3(0, Mathf.LerpAngle(cur, tgt, 1f - Mathf.Exp(-12f * dt)), 0);
        }
        if (_flash > 0) { _flash -= dt; if (_flash <= 0) foreach (var m in _meshes) m.MaterialOverlay = null; }
        if (Model == null) return;
        bool moving = S.Moving && !S.Dead;
        _phase += dt * (_wolf ? 13f : 9f) * (moving ? 1 : 0);
        float sw = moving ? Mathf.Sin(_phase) : 0;
        if (_wolf)
        {
            float a = sw * 0.8f; if (_legFL != null) { _legFL.Rotation = new Vector3(a, 0, 0); _legBR!.Rotation = new Vector3(a, 0, 0); _legFR!.Rotation = new Vector3(-a, 0, 0); _legBL!.Rotation = new Vector3(-a, 0, 0); }
            if (_tail != null) _tail.Rotation = new Vector3(0, Mathf.Sin(_time * 5) * 0.3f, 0);
        }
        else
        {
            float a = sw * 0.75f;
            if (_legL != null) { _legL.Rotation = new Vector3(a, 0, 0); _legR!.Rotation = new Vector3(-a, 0, 0); }
            if (_armL != null) _armL.Rotation = new Vector3(-a * 0.8f, 0, S.Stunned ? Mathf.Sin(_time * 14) * 0.2f : 0);
            if (_armR != null)
            {
                if (S.Attacking && !S.Dead) _armR.Rotation = new Vector3(-1.1f + Mathf.Sin(_time * 8f) * 0.9f, 0, 0);
                else _armR.Rotation = new Vector3(a * 0.8f, 0, 0);
            }
            if (_body != null && !moving) _body.Position = new Vector3(_body.Position.X, Mathf.Sin(_time * 2.2f) * 0.012f, _body.Position.Z);
            if (_head != null && S.Stunned) _head.Rotation = new Vector3(0, 0, Mathf.Sin(_time * 12) * 0.15f); else if (_head != null) _head.Rotation = Vector3.Zero;
        }
        if (_wolf && S.Attacking && !S.Dead) { Model.Position = new Vector3(0, 0, Mathf.Sin(_time * 14) * 0.12f); } else if (Model != null && S.Kind != EntityKind.Player) Model.Position = Vector3.Zero;
        // death
        float want = S.Dead ? (_wolf ? 90f : -88f) : 0f;
        _rotX = Mathf.Lerp(_rotX, want, 1f - Mathf.Exp(-6f * dt));
        Model.RotationDegrees = new Vector3(_rotX, 0, _wolf && S.Dead ? 0 : 0);
        if (_wolf && S.Dead) Model.RotationDegrees = new Vector3(0, 0, _rotX);
        if (S.Dead) { _deadT += dt; if (_deadT > 3 && S.Kind == EntityKind.Mob) Model.Position = new Vector3(0, -(_deadT - 3) * 0.25f, 0); }
    }
}
