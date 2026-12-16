using System;
using System.Collections.Generic;
using Godot;

namespace HollowClient;

public sealed class RigInput
{
    public float Speed; public float Turn; public bool Combat, Stunned, Dead;
}

/// <summary>Procedural skeletal animation for the generated humanoid and wolf rigs: gait cycles with foot
/// compensation, combat stances, attack clips, hit reactions, stun, death and NPC idle gestures.
/// All joints are critically-damped springs so every transition is continuous.</summary>
public sealed class Rig
{
    sealed class Style
    {
        public float Stride = 1, ArmSwing = 1, Lean, Bob = 1, Cadence = 1, Speed = 1;
        public bool Robe, Undead, Heavy, Caster, Shield, Armed = true;
        public string Atk = "slash", Gesture = "";
    }

    readonly Skeleton3D _sk; readonly Dictionary<string, int> _b = new();
    readonly Dictionary<string, Vector3> _cur = new(), _vel = new(), _tgt = new(), _rest = new();
    readonly Style _st; readonly bool _quad; readonly float _off; readonly Random _rng;
    float _time, _phase, _combatW, _walkW, _atkT = -1, _atkDur = 1, _hit, _hitSide, _deadT, _stunW, _gestT;
    string _atk = ""; int _atkParity; Vector3 _hipsOff, _hipsVel;
    public bool Ok => _sk != null;
    public bool Quad => _quad;
    /// <summary>Outputs applied by the owner to the model root.</summary>
    public float BodyPitch, BodyRoll, BodyLift, Lunge;
    public bool Attacking => _atkT >= 0;

    static Style StyleFor(string model)
    {
        var s = new Style();
        if (model.StartsWith("player_warden")) { s.Shield = true; s.Atk = "slash"; }
        else if (model.StartsWith("player_cinderweaver")) { s.Caster = true; s.Robe = true; s.Atk = "cast"; s.Stride = 0.62f; }
        else switch (model)
        {
            case "npc_warden": s.Gesture = "guard"; break;
            case "npc_priest": s.Gesture = "pray"; s.Robe = true; s.Stride = 0.6f; break;
            case "npc_smith": s.Gesture = "hammer"; break;
            case "npc_innkeeper": s.Gesture = "wipe"; s.Robe = true; s.Stride = 0.6f; break;
            case "npc_recruit": s.Gesture = "recruit"; break;
            case "npc_hushed": s.Gesture = "ghost"; s.Robe = true; s.Stride = 0.5f; s.Undead = true; break;
            case "hollowed": s.Undead = true; s.Atk = "claw"; s.Lean = 0.16f; s.ArmSwing = 0.45f; s.Stride = 0.85f; s.Cadence = 0.85f; break;
            case "wretch": s.Undead = true; s.Atk = "claw"; s.Lean = 0.26f; s.ArmSwing = 0.4f; s.Stride = 0.8f; s.Cadence = 0.8f; break;
            case "guard": s.Shield = true; s.Atk = "slash"; s.Stride = 0.9f; s.ArmSwing = 0.5f; s.Cadence = 0.9f; break;
            case "orsolt": s.Heavy = true; s.Atk = "overhead"; s.Stride = 1.0f; s.ArmSwing = 0.55f; s.Cadence = 0.75f; s.Bob = 1.5f; break;
        }
        return s;
    }

    public Rig(Node3D model, string modelName, int seed)
    {
        _sk = (Skeleton3D)model.FindChild("Skeleton3D", true, false)!;
        _rng = new Random(seed * 7919 + 13); _off = (float)_rng.NextDouble() * 20f;
        _st = StyleFor(modelName);
        if (_sk == null) return;
        for (int i = 0; i < _sk.GetBoneCount(); i++)
        {
            var n = _sk.GetBoneName(i); _b[n] = i; _cur[n] = Vector3.Zero; _vel[n] = Vector3.Zero; _rest[n] = _sk.GetBoneRest(i).Origin;
        }
        _quad = _b.ContainsKey("Pelvis");
        _phase = (float)_rng.NextDouble();
    }

    // ------------------------------------------------------------------ helpers
    const float Alpha = 1.309f;   // blade tilt baked into the sword geometry (75 degrees)
    static float S(float a, float b, float x) { float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3 - 2 * t); }
    static float Mix(float a, float b, float t) => a + (b - a) * t;
    static float Seg(float u, float a, float b) => S(a, b, u);
    Vector3 P(string n) => _tgt.TryGetValue(n, out var v) ? v : Vector3.Zero;
    void Add(string n, float x = 0, float y = 0, float z = 0) { if (!_b.ContainsKey(n)) return; _tgt[n] = P(n) + new Vector3(x, y, z); }
    void Set(string n, float x, float y, float z, float w = 1f) { if (!_b.ContainsKey(n)) return; _tgt[n] = P(n).Lerp(new Vector3(x, y, z), w); }

    static float Damp(float cur, float tgt, ref float vel, float smooth, float dt)
    {
        float om = 2f / Mathf.Max(0.0001f, smooth), x = om * dt, e = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
        float ch = cur - tgt, tmp = (vel + om * ch) * dt; vel = (vel - om * tmp) * e; return tgt + (ch + tmp) * e;
    }
    static Vector3 Damp3(Vector3 cur, Vector3 tgt, ref Vector3 vel, float smooth, float dt)
    {
        float vx = vel.X, vy = vel.Y, vz = vel.Z;
        var r = new Vector3(Damp(cur.X, tgt.X, ref vx, smooth, dt), Damp(cur.Y, tgt.Y, ref vy, smooth, dt), Damp(cur.Z, tgt.Z, ref vz, smooth, dt)); vel = new Vector3(vx, vy, vz); return r;
    }
    static float Smoothness(string bone)
    {
        if (bone.StartsWith("Cape")) return 0.2f;
        if (bone.StartsWith("Tail")) return 0.1f;
        if (bone == "Head" || bone == "Neck" || bone == "Jaw") return 0.07f;
        if (bone == "Hips" || bone == "Spine" || bone == "Chest" || bone == "Pelvis") return 0.07f;
        return 0.045f;
    }

    // ------------------------------------------------------------------ triggers
    public void Hit(float side = 0) { _hit = 1f; _hitSide = side != 0 ? side : (_rng.Next(2) == 0 ? -1 : 1); }

    public void Attack(string ability)
    {
        string clip = ability switch
        {
            "w_cleave" => "overhead", "w_bash" => "bash", "w_shieldwall" => "brace", "w_rally" => "rally",
            "c_bolt" => "cast", "c_veil" => "veil", "c_flare" => "flare", "c_snuff" => "snuff", _ => _st.Atk
        };
        if (clip == "slash" && _st.Heavy) clip = "overhead";
        if ((clip == "slash") && (_st.Shield && !_st.Caster) && (_atkParity % 3 == 2)) clip = "overhead";
        _atkParity++; _atk = clip; _atkT = 0;
        _atkDur = clip switch { "overhead" => _st.Heavy ? 1.1f : 0.78f, "slash" => 0.56f, "bash" => 0.5f, "cast" => 0.55f, "flare" => 0.95f, "veil" => 0.75f, "snuff" => 0.75f, "rally" => 0.95f, "brace" => 0.7f, "claw" => 0.6f, "bite" => 0.5f, _ => 0.6f };
    }

    // ------------------------------------------------------------------ update
    public void Update(float dt, RigInput inp)
    {
        if (_sk == null) return;
        dt = Mathf.Min(dt, 0.1f); _time += dt; _tgt.Clear();
        _hit = Mathf.Max(0, _hit - dt * 3.2f);
        if (inp.Dead) _deadT += dt; else _deadT = 0;
        _combatW = Mathf.Lerp(_combatW, inp.Combat && !inp.Dead ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
        _stunW = Mathf.Lerp(_stunW, inp.Stunned && !inp.Dead ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
        if (_atkT >= 0) { _atkT += dt; if (_atkT >= _atkDur) _atkT = -1; }
        if (inp.Dead) _atkT = -1;
        float spd = inp.Speed * _st.Speed;
        _walkW = Mathf.Lerp(_walkW, S(0.2f, 1.4f, spd) * (inp.Dead ? 0 : 1), 1f - Mathf.Exp(-14f * dt));
        BodyPitch = BodyRoll = BodyLift = Lunge = 0; _hipsOff = Vector3.Zero;
        if (_quad) Quadruped(dt, inp, spd); else Human(dt, inp, spd);
        // spring-smooth and apply
        foreach (var kv in _b)
        {
            var n = kv.Key; var t = P(n); float sm = Smoothness(n);
            if (_atkT >= 0 && (n.StartsWith("Arm") || n.StartsWith("Fore") || n.StartsWith("Hand") || n == "Chest" || n == "Spine" || n == "Hips")) sm *= 0.6f;
            if (inp.Dead) sm *= 1.2f;
            var vv = _vel[n]; _cur[n] = Damp3(_cur[n], t, ref vv, sm, dt); _vel[n] = vv;
            _sk.SetBonePoseRotation(kv.Value, Quaternion.FromEuler(_cur[n]));
        }
        var hid = _b[_quad ? "Pelvis" : "Hips"];
        _hipsPos = Damp3(_hipsPos, _hipsOff, ref _hipsVel, 0.06f, dt);
        _sk.SetBonePosePosition(hid, _rest[_quad ? "Pelvis" : "Hips"] + _hipsPos);
    }
    Vector3 _hipsPos;

    // ------------------------------------------------------------------ humanoid
    void Human(float dt, RigInput inp, float spd)
    {
        float t = _time + _off; var st = _st;
        float run = S(3.2f, 6.2f, spd), wk = _walkW, idle = 1f - wk, cw = _combatW;
        float hz = Mathf.Clamp(0.55f + 0.17f * spd, 0.8f, 1.85f) * st.Cadence;
        if (spd > 0.15f) _phase += dt * hz;
        float contact = Mix(0.62f, 0.36f, run);
        float A = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(spd * contact / (1.8f * hz), 0f, 0.95f)), 0.2f, 0.9f) * st.Stride;
        float Kmax = Mix(0.6f, 1.3f, run);
        float breath = Mathf.Sin(t * 1.7f);
        float hipsY = 0, hipYaw = 0;
        float fwdL = 0, fwdR = 0;
        // ---- locomotion legs
        foreach (var side in new[] { "L", "R" })
        {
            float ph = _phase * Mathf.Tau + (side == "R" ? Mathf.Pi : 0f);
            float fwd = Mathf.Sin(ph), c = Mathf.Cos(ph);
            if (side == "L") fwdL = fwd; else fwdR = fwd;
            float thigh = -A * fwd * wk;
            float flex = (0.12f + Kmax * Mathf.Pow(Mathf.Max(0, c), 1.35f)) * wk * st.Stride;
            if (st.Undead) { if (side == "R") { thigh *= 0.7f; flex *= 0.5f; } }
            Add("Leg" + side, thigh); Add("Shin" + side, flex);
            float toe = 0.55f * S(0.1f, 0.95f, -fwd) * wk * (1f - run * 0.3f);
            Add("Foot" + side, -(thigh + flex) * 0.85f + toe - 0.1f * S(0.2f, 1f, fwd) * wk);
            // caution: leg-level compensation of the hips is handled below
        }
        hipsY = -0.9f * (1f - Mathf.Cos(A * Mathf.Abs(Mathf.Sin(_phase * Mathf.Tau)))) * wk;
        hipsY += (run * 0.05f * st.Bob) * (Mathf.Cos(_phase * Mathf.Tau * 2f) * 0.5f + 0.5f) * wk;
        hipsY -= 0.012f * st.Bob * wk;
        hipYaw = 0.16f * fwdL * wk * (0.5f + run * 0.7f);
        Add("Hips", 0, hipYaw, 0.035f * Mathf.Sin(_phase * Mathf.Tau) * wk);
        Add("Spine", 0, -hipYaw * 0.8f); Add("Chest", 0, -hipYaw * 0.5f, -0.025f * Mathf.Sin(_phase * Mathf.Tau) * wk);
        float lean = (run * 0.16f + st.Lean) * 1f;
        Add("Spine", lean * 0.5f); Add("Chest", lean * 0.6f);
        Add("Chest", 0, 0, -inp.Turn * 0.035f);
        // ---- arms in locomotion
        float Aa = Mix(0.38f, 0.95f, run) * st.ArmSwing * wk;
        foreach (var side in new[] { "L", "R" })
        {
            float fw = side == "L" ? fwdL : fwdR; float armX = Aa * fw;                // + = hand back
            float f01 = Mathf.Max(0, -fw);
            Add("Arm" + side, armX, 0, side == "L" ? -0.07f * wk : 0.07f * wk);
            Add("Fore" + side, -(0.2f + run * (0.7f + 0.4f * f01) + 0.3f * f01 * wk) * wk);
        }
        // ---- idle layer
        float sway = Mathf.Sin(t * 0.37f), sway2 = Mathf.Sin(t * 0.23f + 1.3f);
        Add("Chest", 0.014f * breath * idle, 0, 0.01f * sway * idle);
        Add("Spine", 0.008f * breath * idle, 0.03f * sway2 * idle);
        Add("Hips", 0, 0, 0.022f * sway * idle);
        hipsY += (0.003f * breath) * idle;
        Add("LegL", 0.03f * Mathf.Max(0, sway) * idle); Add("LegR", 0.03f * Mathf.Max(0, -sway) * idle);
        float look = Mathf.Sin(t * 0.31f) * Mathf.Sin(t * 0.13f + 0.7f);
        Add("Head", 0.04f * Mathf.Sin(t * 0.23f) * idle, 0.38f * look * idle, 0.03f * Mathf.Sin(t * 0.5f) * idle);
        // resting arms
        float hang = idle * (1f - cw);
        bool weaponHand = st.Armed && (st.Shield || st.Gesture == "guard" || st.Gesture == "recruit" || st.Gesture == "hammer" || st.Caster || st.Atk == "slash" || st.Atk == "overhead");
        Add("ArmL", 0.02f * breath * hang, 0, -0.1f * hang); Add("ArmR", 0.02f * breath * hang, 0, 0.1f * hang);
        Add("ForeL", -0.28f * hang); Add("ForeR", -0.34f * hang);
        Add("HandL", -0.12f * hang); Add("HandR", (st.Caster ? 0f : weaponHand ? -0.8f : -0.1f) * hang);
        if (st.Shield) { Add("ArmL", -0.25f * hang); Add("ForeL", -0.5f * hang, 0, 0); }
        if (st.Undead) UndeadIdle(t, idle, wk);
        // ---- NPC gestures (only when not moving)
        if (st.Gesture != "") Gesture(st.Gesture, t, idle);
        // ---- combat stance
        if (cw > 0.01f)
        {
            float k = cw;
            hipsY -= 0.045f * k;
            Add("Hips", 0, 0.28f * k); Add("Chest", 0.08f * k, -0.2f * k); Add("Spine", 0.06f * k);
            Add("LegL", -0.34f * k * (1 - wk * 0.8f)); Add("ShinL", 0.5f * k * (1 - wk * 0.8f)); Add("FootL", -0.12f * k * (1 - wk * 0.8f));
            Add("LegR", 0.12f * k * (1 - wk * 0.8f)); Add("ShinR", 0.3f * k * (1 - wk * 0.8f)); Add("FootR", -0.2f * k * (1 - wk * 0.8f));
            Add("Chest", 0, 0, 0.012f * Mathf.Sin(t * 3.2f) * k);
            float f = 1f - hang * 0f;
            if (st.Caster)
            {
                Set("ArmR", -0.55f, 0.1f, 0.12f, k * 0.85f); Set("ForeR", -0.9f, 0, 0, k * 0.85f); Set("HandR", 0, 0, 0, k * 0.8f);
                Set("ArmL", -1.0f, -0.1f, -0.15f, k * 0.85f); Set("ForeL", -0.65f, 0, 0, k * 0.85f); Set("HandL", -0.2f, 0, 0, k * 0.85f);
            }
            else if (st.Undead)
            {
                Set("ArmR", -1.1f, 0.1f, 0.1f, k * 0.7f); Set("ForeR", -0.5f, 0, 0, k * 0.7f); Set("ArmL", -1.0f, -0.1f, -0.1f, k * 0.7f); Set("ForeL", -0.6f, 0, 0, k * 0.7f);
                Add("Head", 0.1f * k);
            }
            else
            {
                Set("ArmR", -0.65f, -0.1f, 0.1f, k * 0.85f); Set("ForeR", -1.0f, 0, 0, k * 0.85f); Set("HandR", 0.7f, 0, 0, k * 0.85f);
                if (st.Shield) { Set("ArmL", -0.55f, -0.15f, -0.25f, k * 0.85f); Set("ForeL", -1.35f, 0, 0, k * 0.85f); }
                else { Set("ArmL", -0.6f, 0, -0.2f, k * 0.8f); Set("ForeL", -1.0f, 0, 0, k * 0.8f); }
            }
        }
        // ---- weapon-hand stabilisation (keeps blade / staff at a sensible angle while the arm swings)
        if (st.Armed && (weaponHand || st.Caster) && st.Gesture != "hammer")
        {
            float af = P("ArmR").X + P("ForeR").X;
            if (st.Caster) Add("HandR", -(af + P("HandR").X) * 0.9f);
            else { float want = Mix(0.1f, 0.45f, _combatW) - Alpha - af; Set("HandR", want, 0, 0, 0.85f); }
        }
        // ---- attack clip
        if (_atkT >= 0) AttackClip(_atkT / _atkDur, ref hipsY);
        // ---- stun
        if (_stunW > 0.01f)
        {
            float w = _stunW;
            Add("Chest", 0.12f * w, 0, 0.14f * Mathf.Sin(t * 3f) * w); Add("Head", 0.25f * w, 0, 0.28f * Mathf.Sin(t * 4.3f + 1f) * w);
            Set("ArmL", 0.1f, 0, -0.25f, w * 0.8f); Set("ArmR", 0.1f, 0, 0.25f, w * 0.8f); Set("ForeL", -0.15f, 0, 0, w * 0.8f); Set("ForeR", -0.15f, 0, 0, w * 0.8f);
            Add("LegL", -0.15f * w); Add("ShinL", 0.3f * w); Add("LegR", -0.1f * w); Add("ShinR", 0.25f * w); hipsY -= 0.05f * w;
            Add("Hips", 0, 0, 0.08f * Mathf.Sin(t * 3f + 0.5f) * w);
        }
        // ---- hit flinch
        if (_hit > 0.01f)
        {
            float h = _hit * _hit;
            Add("Chest", -0.22f * h, 0.1f * _hitSide * h, 0.12f * _hitSide * h); Add("Spine", -0.1f * h); Add("Head", -0.28f * h, 0, -0.12f * _hitSide * h);
            Add("ArmL", 0.15f * h, 0, -0.2f * h); Add("ArmR", 0.15f * h, 0, 0.2f * h); hipsY -= 0.03f * h; _hipsOff += new Vector3(0, 0, -0.04f * h);
        }
        var tl2 = P("Chest").X + P("Spine").X; Add("Head", -tl2 * 0.6f, -(P("Chest").Y + P("Spine").Y) * 0.5f);
        // ---- cape / robe secondary motion
        float spdF = Mathf.Clamp(inp.Speed / 7f, 0, 1.4f);
        Add("Cape", 0.1f + 0.5f * spdF + 0.06f * Mathf.Sin(t * 8f + 1f) * spdF + 0.03f * Mathf.Sin(t * 1.1f) + P("Chest").X * 0.4f, 0.04f * Mathf.Sin(t * 5f) * spdF, -inp.Turn * 0.05f + 0.03f * Mathf.Sin(t * 6.3f) * spdF);
        // ---- death
        if (inp.Dead) DeathHuman(_deadT, ref hipsY);
        _hipsOff += new Vector3(0, hipsY, 0);
    }

    void UndeadIdle(float t, float idle, float wk)
    {
        float tw = Mathf.Sin(t * 7.3f) * Mathf.Sin(t * 1.9f); tw = tw > 0.7f ? tw : 0;
        Add("Head", 0.2f * idle + 0.15f, 0.2f * tw, 0.22f * Mathf.Sin(t * 0.6f) + 0.15f * tw);
        Add("Chest", 0.1f, 0.0f, 0.05f * Mathf.Sin(t * 0.8f)); Add("Spine", 0.1f);
        Add("ArmL", -0.35f * idle, 0, -0.05f); Add("ArmR", -0.3f * idle, 0, 0.05f); Add("ForeL", -0.35f * idle); Add("ForeR", -0.35f * idle);
        Add("HandL", 0.2f * Mathf.Sin(t * 2f) * idle); Add("HandR", 0.2f * Mathf.Sin(t * 2.3f + 1f) * idle);
        Add("Head", 0.12f * wk, 0, 0.12f * Mathf.Sin(t * 4f) * wk); Add("Chest", 0, 0, 0.07f * Mathf.Sin(_phase * Mathf.Tau) * wk);
    }

    // ------------------------------------------------------------------ NPC gestures
    void Gesture(string g, float t, float idle)
    {
        if (idle < 0.5f) return; float w = idle;
        switch (g)
        {
            case "hammer":
            {   // work at the anvil: slow raise, hard strike, pause
                float c = (t * 0.55f) % 1f; float up = Seg(c, 0f, 0.5f), dn = Seg(c, 0.5f, 0.62f), rc = Seg(c, 0.62f, 0.9f);
                float armX = Mix(-0.5f, -2.0f, up); armX = Mix(armX, -0.55f, dn); armX = Mix(armX, -0.5f, rc);
                float foreX = Mix(-1.1f, -0.7f, up); foreX = Mix(foreX, -0.35f, dn); foreX = Mix(foreX, -1.1f, rc);
                Set("ArmR", armX, 0, 0.15f, w); Set("ForeR", foreX, 0, 0, w); Set("HandR", Mix(0.2f, -0.5f, up) + 0.9f * dn * (1 - rc), 0, 0, w);
                Set("ArmL", -0.6f, 0.1f, -0.2f, w); Set("ForeL", -1.0f, 0, 0, w);
                Add("Chest", 0.18f + 0.12f * dn * (1 - rc) - 0.1f * up, 0.1f * (1 - up), 0); Add("Spine", 0.12f); Add("Head", 0.3f, 0, 0); Add("Hips", 0, -0.1f);
                break;
            }
            case "wipe":
            {
                float c = t * 3.4f; Set("ArmR", -0.75f + 0.1f * Mathf.Sin(c), 0, 0.28f + 0.1f * Mathf.Sin(c + 1.6f), w); Set("ForeR", -1.35f + 0.15f * Mathf.Sin(c * 0.5f), 0, 0, w);
                Set("ArmL", -0.5f, 0, -0.25f, w); Set("ForeL", -1.5f, 0, 0, w); Add("Chest", 0.06f, 0.05f * Mathf.Sin(c * 0.5f), 0); Add("Head", 0.1f);
                break;
            }
            case "pray":
            {
                Set("ArmL", -0.55f, 0.15f, -0.05f, w); Set("ForeL", -1.4f, 0, 0, w); Set("ArmR", -0.55f, -0.15f, 0.05f, w); Set("ForeR", -1.4f, 0, 0, w);
                Add("Head", 0.28f + 0.04f * Mathf.Sin(t * 0.8f), 0.1f * Mathf.Sin(t * 0.2f)); Add("Chest", 0.06f);
                break;
            }
            case "guard":
            {
                Add("Chest", -0.06f); Add("Head", -0.04f, 0.45f * Mathf.Sin(t * 0.21f));
                Set("ArmR", -0.15f, 0, 0.12f, w * 0.9f); Set("ForeR", -0.5f, 0, 0, w * 0.9f);
                break;
            }
            case "recruit":
            {
                float shift = Mathf.Sin(t * 0.6f); Add("Hips", 0, 0.12f * shift, 0.04f * shift); Add("Chest", 0, 0, -0.05f * shift);
                float scratch = S(0.88f, 0.93f, Mathf.Sin(t * 0.15f)) ;
                Set("ArmL", -1.2f, 0, -0.5f, w * scratch); Set("ForeL", -1.9f, 0, 0, w * scratch);
                Add("Head", 0, 0.5f * Mathf.Sin(t * 0.35f + 0.5f));
                break;
            }
            case "ghost":
            {
                _hipsOff += new Vector3(0, 0.05f + 0.045f * Mathf.Sin(t * 0.9f), 0);
                Set("ArmL", -0.2f, 0, -0.55f + 0.12f * Mathf.Sin(t * 0.7f), w); Set("ArmR", -0.2f, 0, 0.55f - 0.12f * Mathf.Sin(t * 0.7f + 1f), w);
                Set("ForeL", -0.4f, 0, 0, w); Set("ForeR", -0.4f, 0, 0, w); Add("Head", 0.1f, 0.2f * Mathf.Sin(t * 0.3f), 0.18f * Mathf.Sin(t * 0.45f));
                Add("Chest", -0.05f + 0.03f * Mathf.Sin(t * 0.9f), 0, 0.05f * Mathf.Sin(t * 0.6f));
                break;
            }
        }
    }

    // ------------------------------------------------------------------ attack clips (u = 0..1)
    void AttackClip(float u, ref float hipsY)
    {
        float env = Seg(u, 0f, 0.1f) * (1f - Seg(u, 0.78f, 1f));
        float k = 1f;
        switch (_atk)
        {
            case "overhead":
            {
                float wd = _st.Heavy ? 0.5f : 0.35f, sd = wd + (_st.Heavy ? 0.1f : 0.16f);
                float W = Seg(u, 0f, wd), Sx = Seg(u, wd, sd), R = Seg(u, sd + 0.08f, 1f);
                float ax = Mix(-0.65f, -2.7f, W); ax = Mix(ax, -0.7f, Sx); ax = Mix(ax, -0.65f, R);
                float fx = Mix(-1f, -0.5f, W); fx = Mix(fx, -0.12f, Sx); fx = Mix(fx, -1f, R);
                float bl = Mix(0.45f, -0.7f, W); bl = Mix(bl, 2.0f, Sx); bl = Mix(bl, 0.45f, R); float hx = bl - Alpha - (ax + fx);
                Over("ArmR", ax, Mix(-0.1f, -0.15f, W), 0.12f, env); Over("ForeR", fx, 0, 0, env); Over("HandR", hx, 0, 0, env);
                float cx = Mix(0.08f, -0.22f, W); cx = Mix(cx, 0.5f, Sx); cx = Mix(cx, 0.08f, R);
                float cy = Mix(-0.2f, 0.4f, W); cy = Mix(cy, -0.5f, Sx); cy = Mix(cy, -0.2f, R);
                Over("Chest", cx, cy, 0, env); Over("Spine", cx * 0.5f, cy * 0.4f, 0, env);
                Over("ArmL", Mix(-0.55f, -1.0f, W) , 0, -0.3f, env * 0.8f); Over("ForeL", -1.2f, 0, 0, env * 0.8f);
                Over("Head", Mix(0f, -0.2f, W) + 0.25f * Sx * (1 - R), 0, 0, env * 0.7f);
                float lunge = Sx * (1f - R);
                Over("LegL", -0.7f * lunge - 0.34f * (1 - lunge), 0, 0, env); Over("ShinL", 0.7f * lunge + 0.4f * (1 - lunge), 0, 0, env);
                Over("LegR", 0.35f * lunge, 0, 0, env * 0.6f);
                hipsY -= 0.1f * lunge; _hipsOff += new Vector3(0, 0, 0.22f * lunge * (_st.Heavy ? 1.3f : 1f));
                break;
            }
            case "slash":
            {
                float W = Seg(u, 0f, 0.28f), Sx = Seg(u, 0.28f, 0.5f), R = Seg(u, 0.55f, 1f);
                float ay = Mix(0.1f, 1.1f, W); ay = Mix(ay, -0.95f, Sx); ay = Mix(ay, -0.1f, R);
                float ax = Mix(-0.65f, -1.45f, W); ax = Mix(ax, -1.35f, Sx); ax = Mix(ax, -0.65f, R);
                float fx = Mix(-1f, -0.55f, W); fx = Mix(fx, -0.15f, Sx); fx = Mix(fx, -1f, R);
                float bl = Mix(0.45f, 0.9f, W); bl = Mix(bl, 1.4f, Sx); bl = Mix(bl, 0.45f, R);
                Over("ArmR", ax, ay, 0.15f, env); Over("ForeR", fx, 0, 0, env); Over("HandR", bl - Alpha - (ax + fx), 0, 0, env);
                float cy = Mix(-0.2f, 0.55f, W); cy = Mix(cy, -0.65f, Sx); cy = Mix(cy, -0.2f, R);
                Over("Chest", 0.12f, cy, 0.05f * (Sx - W), env); Over("Spine", 0.06f, cy * 0.45f, 0, env);
                Over("Hips", 0, Mix(0.28f, 0.1f, Sx) , 0, env * 0.5f);
                Over("ArmL", -0.5f - 0.3f * Sx, 0, -0.35f, env * 0.7f); Over("Head", 0.05f, -cy * 0.4f, 0, env);
                float lunge = Sx * (1f - R); Over("LegL", -0.55f * lunge - 0.34f * (1 - lunge), 0, 0, env); Over("ShinL", 0.6f * lunge + 0.5f * (1 - lunge), 0, 0, env);
                hipsY -= 0.05f * lunge; _hipsOff += new Vector3(0, 0, 0.14f * lunge);
                break;
            }
            case "bash":
            {
                float W = Seg(u, 0f, 0.3f), Sx = Seg(u, 0.3f, 0.45f), R = Seg(u, 0.6f, 1f);
                float ax = Mix(-0.55f, -0.25f, W); ax = Mix(ax, -1.55f, Sx); ax = Mix(ax, -0.55f, R);
                float fx = Mix(-1.35f, -2.1f, W); fx = Mix(fx, -0.25f, Sx); fx = Mix(fx, -1.35f, R);
                Over("ArmL", ax, 0, Mix(-0.25f, -0.05f, Sx), env); Over("ForeL", fx, 0, 0, env);
                float cy = Mix(-0.2f, -0.35f, W); cy = Mix(cy, 0.5f, Sx); cy = Mix(cy, -0.2f, R);
                Over("Chest", Mix(0.08f, -0.05f, W) + 0.4f * Sx * (1 - R), cy, 0, env); Over("Spine", 0.2f * Sx, cy * 0.4f, 0, env);
                float lunge = Sx * (1f - R); Over("LegL", -0.6f * lunge - 0.34f * (1 - lunge), 0, 0, env); Over("ShinL", 0.5f, 0, 0, env);
                hipsY -= 0.08f * lunge; _hipsOff += new Vector3(0, 0, 0.26f * lunge);
                break;
            }
            case "brace":
            {
                float W = Seg(u, 0f, 0.3f);
                Over("ArmL", -1.15f, 0, -0.2f, env); Over("ForeL", -1.55f, 0, 0, env); Over("ArmR", -0.9f, 0, 0.3f, env * W); Over("ForeR", -1.3f, 0, 0, env * W);
                Over("Chest", 0.28f, -0.2f, 0, env * W); hipsY -= 0.14f * W * env; Over("LegL", -0.7f, 0, 0, env * W); Over("ShinL", 1.0f, 0, 0, env * W); Over("LegR", -0.3f, 0, 0, env * W); Over("ShinR", 0.8f, 0, 0, env * W);
                break;
            }
            case "cast":
            {
                float W = Seg(u, 0f, 0.28f), Sx = Seg(u, 0.28f, 0.42f), R = Seg(u, 0.5f, 1f);
                float ax = Mix(-0.55f, -0.7f, W); ax = Mix(ax, -1.0f, Sx); ax = Mix(ax, -0.55f, R);
                float fx = Mix(-0.9f, -1.5f, W); fx = Mix(fx, -0.7f, Sx); fx = Mix(fx, -0.9f, R);
                Over("ArmR", ax, Mix(0.1f, 0.3f, W) - 0.4f * Sx * (1 - R), 0.1f, env); Over("ForeR", fx, 0, 0, env);
                Over("ArmL", Mix(-1f, -0.6f, W) + (-0.5f) * Sx * (1 - R), 0.1f, -0.2f, env); Over("ForeL", Mix(-0.65f, -1.3f, W) + 0.8f * Sx * (1 - R), 0, 0, env);
                Over("Chest", Mix(0.04f, -0.12f, W) + 0.25f * Sx * (1 - R), Mix(0f, 0.2f, W) - 0.3f * Sx * (1 - R), 0, env); Over("Head", 0.05f - 0.1f * W + 0.2f * Sx * (1 - R), 0, 0, env);
                _hipsOff += new Vector3(0, 0, 0.06f * Sx * (1 - R)); break;
            }
            case "flare":
            {
                float W = Seg(u, 0f, 0.5f), Sx = Seg(u, 0.5f, 0.62f), R = Seg(u, 0.72f, 1f);
                float ax = Mix(-0.9f, -2.8f, W); ax = Mix(ax, -1.1f, Sx); ax = Mix(ax, -0.7f, R);
                Over("ArmR", ax, 0, Mix(0.15f, 0.4f, W) * (1 - Sx), env); Over("ArmL", ax, 0, Mix(-0.15f, -0.4f, W) * (1 - Sx), env);
                Over("ForeR", Mix(-0.6f, -0.3f, W), 0, 0, env); Over("ForeL", Mix(-0.6f, -0.3f, W), 0, 0, env);
                Over("Chest", Mix(0f, -0.28f, W) + 0.55f * Sx * (1 - R), 0, 0, env); Over("Head", Mix(0f, -0.4f, W) + 0.5f * Sx * (1 - R), 0, 0, env);
                hipsY -= 0.07f * Sx * (1 - R); break;
            }
            case "veil":
            {
                float W = Seg(u, 0f, 0.3f), Sx = Seg(u, 0.3f, 0.55f), R = Seg(u, 0.7f, 1f);
                float z = Mix(0.7f, 1.25f, Sx); z = Mix(z, 0.1f, R) * (1f);
                Over("ArmR", Mix(-0.9f, -0.6f, Sx), 0, z * (1 - R * 0), env); Over("ArmL", Mix(-0.9f, -0.6f, Sx), 0, -z, env);
                Over("ForeR", Mix(-1.7f, -0.35f, Sx), 0, 0, env); Over("ForeL", Mix(-1.7f, -0.35f, Sx), 0, 0, env);
                Over("Chest", Mix(0.1f, -0.15f, Sx), 0, 0, env); Over("Head", Mix(0.1f, -0.2f, Sx), 0, 0, env); break;
            }
            case "snuff":
            {
                float W = Seg(u, 0f, 0.35f), Sx = Seg(u, 0.35f, 0.5f), R = Seg(u, 0.65f, 1f);
                Over("ArmL", Mix(-0.9f, -1.4f, W), 0.2f, -0.15f, env); Over("ForeL", Mix(-0.6f, -0.5f, W) - 1.6f * Sx, 0, 0, env); Over("HandL", 0.2f * W - 0.6f * Sx, 0, 0, env);
                Over("ArmR", -0.5f, 0, 0.15f, env * 0.6f); Over("Chest", 0.06f + 0.2f * Sx, 0.2f * W - 0.3f * Sx, 0, env); Over("Head", 0.1f * Sx, 0, 0, env); break;
            }
            case "rally":
            {
                float W = Seg(u, 0f, 0.42f), Sx = Seg(u, 0.42f, 0.55f), R = Seg(u, 0.7f, 1f);
                float ax = Mix(-0.65f, -2.4f, W); ax = Mix(ax, -0.7f, Sx * 0.5f);
                Over("ArmR", ax, 0, 0.5f * W, env); Over("ArmL", ax, 0, -0.5f * W, env); Over("ForeR", -0.3f, 0, 0, env); Over("ForeL", -0.3f, 0, 0, env);
                Over("Chest", Mix(0.04f, -0.32f, W) + 0.3f * Sx, 0, 0, env); Over("Head", Mix(0f, -0.45f, W) + 0.4f * Sx, 0, 0, env); hipsY -= 0.04f * Sx; break;
            }
            case "claw":
            {
                int par = _atkParity & 1; string a = par == 0 ? "ArmR" : "ArmL", f = par == 0 ? "ForeR" : "ForeL", hnd = par == 0 ? "HandR" : "HandL"; float sx = par == 0 ? 1 : -1;
                float W = Seg(u, 0f, 0.3f), Sx = Seg(u, 0.3f, 0.5f), R = Seg(u, 0.6f, 1f);
                float ax = Mix(-1.1f, -2.1f, W); ax = Mix(ax, -0.45f, Sx); ax = Mix(ax, -1.0f, R);
                Over(a, ax, 0, sx * Mix(0.3f, 0.5f, W) * (1 - Sx) , env); Over(f, Mix(-0.5f, -0.8f, W) + 0.5f * Sx, 0, 0, env); Over(hnd, 0.5f * Sx, 0, 0, env);
                Over("Chest", Mix(0.12f, -0.1f, W) + 0.45f * Sx * (1 - R), sx * (-0.4f * W + 0.5f * Sx) * (1 - R), 0, env); Over("Head", 0.25f * Sx * (1 - R), 0, 0, env);
                _hipsOff += new Vector3(0, 0, 0.1f * Sx * (1 - R)); break;
            }
        }
        _ = k;
    }
    void Over(string bone, float x, float y, float z, float w) => Set(bone, x, y, z, Mathf.Clamp(w, 0, 1));

    // ------------------------------------------------------------------ death (humanoid)
    void DeathHuman(float d, ref float hipsY)
    {
        float buckle = Seg(d, 0.05f, 0.6f), fall = Seg(d, 0.45f, 1.15f), settle = Seg(d, 1.1f, 1.6f);
        _tgt.Clear();
        float thigh = Mix(-1.15f, -0.12f, fall), shin = Mix(1.9f, 0.25f, fall);
        foreach (var s in new[] { "L", "R" })
        {
            float sg = s == "L" ? 1 : -1;
            Set("Leg" + s, thigh * buckle + 0.0f, 0, sg * 0.1f * fall); Set("Shin" + s, shin * buckle, 0, 0); Set("Foot" + s, 0.4f * buckle * (1 - fall), 0, 0);
            Set("Arm" + s, 0.2f * (1 - fall) + 0.1f, 0, (s == "L" ? -1 : 1) * Mix(0.15f, 0.7f, fall)); Set("Fore" + s, -0.2f * (1 - fall) - 0.3f, 0, 0); Set("Hand" + s, 0.2f, 0, 0);
        }
        Set("Chest", Mix(0.1f, 0.55f, buckle) * (1 - fall) - 0.05f * fall, 0, 0.05f * fall); Set("Spine", 0.3f * buckle * (1 - fall), 0, 0);
        Set("Head", Mix(0.1f, 0.5f, buckle) * (1 - fall) - 0.15f * fall, 0, 0.18f * fall); Set("Hips", 0, 0.1f * fall, 0);
        Set("Cape", 0.3f * fall, 0, 0);
        hipsY = -0.5f * buckle * (1 - fall) - 0.02f * fall;
        // topple backwards; slight bounce on impact
        float pitch = -88f * fall; float bounce = Mathf.Exp(-(d - 1.15f) * 9f) * Mathf.Sin((d - 1.15f) * 22f) * 3.5f * (d > 1.15f ? 1 : 0);
        BodyPitch = pitch + bounce; BodyLift = 0.17f * fall;
    }

    // ------------------------------------------------------------------ quadruped (wolf)
    void Quadruped(float dt, RigInput inp, float spd)
    {
        float t = _time + _off; float run = S(2.5f, 6.5f, spd), wk = _walkW, idle = 1f - wk, cw = _combatW;
        float hz = Mathf.Clamp(0.9f + 0.3f * spd, 1.0f, 3.2f);
        if (spd > 0.15f) _phase += dt * hz;
        float ph = _phase * Mathf.Tau; float swing = Mix(0.55f, 0.9f, run) * wk;
        float breath = Mathf.Sin(t * 2.1f);
        // diagonal trot: FL+BR in phase, FR+BL opposite
        (string tag, float p0, bool fr)[] legs = { ("FL", 0f, true), ("BR", 0f, false), ("FR", Mathf.Pi, true), ("BL", Mathf.Pi, false) };
        foreach (var (tag, p0, fr) in legs)
        {
            float p = ph + p0 + (run > 0.5f && !fr ? 0.5f * run : 0f); float fwd = Mathf.Sin(p), c = Mathf.Cos(p);
            float up = -swing * fwd; float lift = Mathf.Pow(Mathf.Max(0, c), 1.3f);
            if (fr) { Add("Up" + tag, up); Add("Lo" + tag, (0.12f + 1.05f * lift) * wk); Add("Paw" + tag, -(up + (0.12f + 1.05f * lift) * wk) * 0.8f + 0.35f * S(0.2f, 1f, -fwd) * wk); }
            else { Add("Up" + tag, up); Add("Lo" + tag, -(0.15f + 0.95f * lift) * wk + 0.0f); Add("Paw" + tag, (0.55f * lift + 0.2f * S(0.2f, 1f, -fwd)) * wk - up * 0.6f); }
        }
        float bob = Mathf.Sin(ph * 2f) * 0.012f * wk + 0.004f * breath * idle;
        _hipsOff += new Vector3(0, bob - 0.025f * run * wk, 0);
        Add("Spine", Mathf.Sin(ph * 2f + 0.5f) * 0.04f * wk, Mathf.Sin(ph) * 0.07f * wk); Add("Chest", Mathf.Sin(ph * 2f + 1.0f) * -0.05f * wk + run * 0.04f * wk, -Mathf.Sin(ph) * 0.06f * wk);
        Add("Pelvis", 0, Mathf.Sin(ph) * 0.05f * wk);
        Add("Neck", 0.1f * wk * (1 - run) + 0.2f * run * wk - Mathf.Sin(ph * 2f + 0.6f) * 0.05f * wk, Mathf.Sin(ph + 0.3f) * -0.08f * wk); Add("Head", -0.08f * run * wk + Mathf.Sin(ph * 2f + 0.9f) * 0.04f * wk);
        // tail: low wag at rest, streams when running
        Add("Tail1", 0.25f * run * wk - 0.2f * cw, Mathf.Sin(t * 4f) * (0.28f * idle + 0.1f * wk) + Mathf.Sin(ph) * 0.15f * wk); Add("Tail2", 0.1f * run * wk, Mathf.Sin(t * 4f - 0.8f) * 0.3f * (0.4f + wk)); Add("Tail3", 0, Mathf.Sin(t * 4f - 1.6f) * 0.35f * (0.4f + wk));
        // idle: breathing, sniffing, occasional howl
        Add("Chest", 0.018f * breath * idle); Add("Neck", 0.06f * Mathf.Sin(t * 0.7f) * idle, 0.25f * Mathf.Sin(t * 0.33f) * Mathf.Sin(t * 0.17f + 1f) * idle);
        Add("Head", 0.12f * Mathf.Sin(t * 2.2f) * Mathf.Max(0, Mathf.Sin(t * 0.25f)) * idle);
        float howl = S(0.93f, 0.97f, Mathf.Sin(t * 0.083f)) * idle * (1 - cw);
        Add("Neck", -0.55f * howl); Add("Head", -0.5f * howl); Add("Jaw", 0.5f * howl); Add("Chest", -0.1f * howl);
        // combat: lowered, head down, growl
        if (cw > 0.01f)
        {
            Add("Chest", 0.1f * cw); Add("Neck", 0.3f * cw); Add("Head", 0.2f * cw); Add("Jaw", (0.12f + 0.06f * Mathf.Sin(t * 14f)) * cw);
            Add("UpFL", -0.15f * cw); Add("UpFR", -0.15f * cw); Add("LoFL", 0.3f * cw); Add("LoFR", 0.3f * cw);
            _hipsOff += new Vector3(0, -0.03f * cw, 0);
        }
        if (_atkT >= 0)
        {
            float u = _atkT / _atkDur; float env = Seg(u, 0f, 0.1f) * (1 - Seg(u, 0.8f, 1f));
            float W = Seg(u, 0f, 0.25f), Sx = Seg(u, 0.25f, 0.4f), R = Seg(u, 0.5f, 1f);
            Over("Chest", Mix(0.1f, 0.3f, W) - 0.4f * Sx * (1 - R), 0, 0, env); Over("Pelvis", -0.2f * W * (1 - Sx), 0, 0, env);
            Over("Neck", Mix(0.3f, -0.2f, W) + 0.8f * Sx * (1 - R), 0, 0, env); Over("Head", Mix(0.2f, -0.3f, W) + 0.5f * Sx * (1 - R), 0, 0, env);
            Over("Jaw", Mix(0.12f, 0.9f, W) * (1 - Sx) + 0f, 0, 0, env);
            Over("UpFL", -1.0f * Sx * (1 - R) , 0, 0, env * 0.8f); Over("UpFR", -0.8f * Sx * (1 - R), 0, 0, env * 0.6f);
            Lunge = 0.55f * Sx * (1 - R); _hipsOff += new Vector3(0, 0, 0);
        }
        if (_stunW > 0.01f)
        {
            float w = _stunW; Add("Chest", 0, 0, 0.12f * Mathf.Sin(t * 3f) * w); Add("Head", 0.3f * w, 0, 0.3f * Mathf.Sin(t * 4.3f) * w); Add("Spine", 0, 0.12f * Mathf.Sin(t * 3f) * w);
            foreach (var s in new[] { "UpFL", "UpFR", "UpBL", "UpBR" }) Add(s, 0.1f * w); _hipsOff += new Vector3(0, -0.05f * w, 0);
        }
        if (_hit > 0.01f)
        {
            float h = _hit * _hit; Add("Chest", -0.2f * h, 0.15f * _hitSide * h, 0); Add("Neck", -0.4f * h); Add("Head", -0.4f * h); Add("Jaw", 0.5f * h); Add("Spine", 0, 0.1f * _hitSide * h); Add("Tail1", 0.5f * h);
        }
        if (inp.Dead)
        {
            float d = _deadT; float fall = Seg(d, 0f, 0.5f), tw = Seg(d, 0.0f, 0.35f);
            _tgt.Clear();
            foreach (var s in new[] { "FL", "FR", "BL", "BR" }) { Set("Up" + s, (s[0] == 'F' ? -0.3f : 0.2f) * fall, 0, (s.EndsWith("L") ? -1 : 1) * 0.5f * fall); Set("Lo" + s, (s[0] == 'F' ? 0.3f : -0.3f) * fall, 0, 0); }
            Set("Neck", 0.3f * fall, 0, 0.3f * fall); Set("Head", 0.2f * fall, 0, 0); Set("Jaw", 0.35f * fall, 0, 0); Set("Tail1", 0.4f * fall, 0, 0); Set("Spine", 0, 0, 0);
            float roll = 90f * fall; float bounce = Mathf.Exp(-(d - 0.5f) * 8f) * Mathf.Sin((d - 0.5f) * 20f) * 3f * (d > 0.5f ? 1 : 0);
            BodyRoll = roll + bounce; BodyLift = 0.3f * fall; _hipsOff = new Vector3(0, -0.02f * fall, 0);
        }
    }
}
