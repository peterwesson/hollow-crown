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
    public ulong LastStrike, LastCast; public Rig? Rig; Vector3 _lastPos; float _speed, _turn, _lastYaw, _combatHold; bool _wasAtk;
    float _phase, _flash, _deadT, _time; bool _wolf; float _rotX;
    public void Strike(string ability) { Rig?.Attack(ability); _combatHold = 3f; }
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
            CollectMeshes(Model); Rig = new Rig(Model, ModelFor(s), s.Id); if (!Rig.Ok) Rig = null;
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
    public void Flash() { Rig?.Hit(); _flash = 0.12f; foreach (var m in _meshes) m.MaterialOverlay = FlashMat; }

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
        // measured ground speed (works for both interpolated remotes and the predicted self)
        var gp = GlobalPosition; float inst = dt > 0 ? new Vector2(gp.X - _lastPos.X, gp.Z - _lastPos.Z).Length() / dt : 0; _lastPos = gp;
        _speed = Mathf.Lerp(_speed, S.Dead ? 0 : Mathf.Min(inst, 12f), 1f - Mathf.Exp(-10f * dt));
        float yaw = Rotation.Y; float turn = Mathf.Clamp(Mathf.AngleDifference(_lastYaw, yaw) / Mathf.Max(dt, 0.001f), -6f, 6f); _lastYaw = yaw; _turn = Mathf.Lerp(_turn, turn, 1f - Mathf.Exp(-8f * dt));
        if (Rig != null)
        {
            if (S.Attacking && !_wasAtk && !S.Dead) Rig.Attack("");
            _wasAtk = S.Attacking;
            Rig.Update(dt, new RigInput { Speed = _speed, Turn = _turn, Combat = S.Attacking || _combatHold > 0, Stunned = S.Stunned, Dead = S.Dead });
            if (_combatHold > 0) _combatHold -= dt;
            Model.RotationDegrees = new Vector3(Rig.BodyPitch, 0, Rig.BodyRoll);
            Model.Position = new Vector3(0, Rig.BodyLift, Rig.Lunge);
        }
        if (S.Dead) { _deadT += dt; if (_deadT > 3 && S.Kind == EntityKind.Mob) Model.Position = new Vector3(0, Rig != null ? Rig.BodyLift - (_deadT - 3) * 0.25f : -(_deadT - 3) * 0.25f, 0); }
    }
}
