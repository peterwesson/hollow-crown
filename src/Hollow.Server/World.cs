using System.Collections.Concurrent;
using System.Diagnostics;
using Hollow.Shared;

namespace Hollow.Server;

public sealed partial class World
{
    public readonly ContentDb C;
    readonly Db _db;
    readonly Random _rng = new();
    readonly ConcurrentQueue<Action> _inbox = new();
    readonly Dictionary<int, Entity> _ents = new();
    readonly List<Player> _players = new();
    readonly List<Mob> _mobs = new();
    readonly List<Npc> _npcs = new();
    int _nextId = 1;
    public double Now;
    uint _tick;
    public int PlayerCount => _players.Count;
    public Action<string>? Log;

    public World(ContentDb content, Db db) { C = content; _db = db; BuildWorld(); }

    void BuildWorld()
    {
        foreach (var (id, def) in C.Npcs)
            Add(new Npc { DefId = id, Def = def, Name = def.Name, X = def.Pos[0], Z = def.Pos[1], Facing = def.Facing, Level = 99, Hp = 1, MaxHp = 1 }, _npcs);
        foreach (var sp in C.Zone.Spawns)
            for (int i = 0; i < sp.Count; i++) SpawnMob(sp.Mob, sp.Center[0], sp.Center[1], sp.Radius, false);
        Log?.Invoke($"World built: {_npcs.Count} npcs, {_mobs.Count} mobs.");
    }
    T Add<T>(T e, List<T> list) where T : Entity { e.Id = _nextId++; _ents[e.Id] = e; list.Add(e); return e; }

    Mob SpawnMob(string defId, float cx, float cz, float radius, bool isAdd)
    {
        var def = C.Mobs[defId];
        var m = new Mob { DefId = defId, Def = def, Name = def.Name, IsAdd = isAdd };
        m.HomeX = cx; m.HomeZ = cz; m.SpawnRadius = radius;
        Add(m, _mobs);
        ResetMob(m);
        return m;
    }
    void ResetMob(Mob m)
    {
        var d = m.Def;
        m.Level = _rng.Next(d.LevelMin, d.LevelMax + 1);
        m.MaxHp = (int)(d.Hp * (1 + 0.1f * (m.Level - d.LevelMin))); m.Hp = m.MaxHp;
        float ang = (float)(_rng.NextDouble() * Math.PI * 2), r = m.SpawnRadius * MathF.Sqrt((float)_rng.NextDouble());
        m.X = m.HomeX + MathF.Cos(ang) * r; m.Z = m.HomeZ + MathF.Sin(ang) * r; m.Facing = (float)(_rng.NextDouble() * 360);
        m.Dead = false; m.Hidden = false; m.State = MobState.Idle; m.Threat.Clear(); m.TargetId = 0; m.StunUntil = 0; m.Phase2 = false; m.Effects.Clear();
        m.WanderX = m.X; m.WanderZ = m.Z; m.NextWander = Now + _rng.NextDouble() * 4; m.NextAttack = 0; m.Attacking = false; m.Moving = false;
        m.NextSlam = Now + 10;
    }

    // ---------- main loop ----------
    public void Run(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew(); double next = 0; const double dt = 1.0 / Const.TickRate;
        while (!ct.IsCancellationRequested)
        {
            double t = sw.Elapsed.TotalSeconds;
            if (t < next) { Thread.Sleep(1); continue; }
            next += dt; if (t - next > 1) next = t; // don't spiral after a stall
            Now = t;
            try { Step((float)dt); } catch (Exception ex) { Log?.Invoke("TICK ERROR: " + ex); }
        }
        foreach (var p in _players.ToList()) _db.SaveCharacter(p);
    }
    public void Post(Action a) => _inbox.Enqueue(a);

    void Step(float dt)
    {
        while (_inbox.TryDequeue(out var a)) { try { a(); } catch (Exception ex) { Log?.Invoke("MSG ERROR: " + ex); } }
        _tick++;
        foreach (var p in _players.ToList()) UpdatePlayer(p, dt);
        foreach (var m in _mobs.ToList()) UpdateMob(m, dt);
        _mobs.RemoveAll(m => { if (m.IsAdd && m.Dead && Now - m.DiedAt > 8) { _ents.Remove(m.Id); return true; } return false; });
        if (_tick % 2 == 0) foreach (var p in _players) SendSnapshot(p);
    }

    // ---------- players ----------
    public void Join(Session s, CharRow row, Action<Player?> done)
    {
        Post(() =>
        {
            foreach (var old in _players.Where(x => x.AccountId == row.AccountId).ToList()) { old.Session?.Kick("Logged in from another location."); RemovePlayer(old); }
            var p = new Player { CharId = row.Id, AccountId = row.AccountId, Name = row.Name, Class = row.Class, Race = row.Race, Level = row.Level, Xp = row.Xp, Gold = row.Gold, X = row.X, Z = row.Z, Session = s };
            if (row.Data.Inventory != null) p.Inventory = new(row.Data.Inventory);
            p.Equipment = new(row.Data.Equipment ?? new());
            p.Quests = (row.Data.Quests ?? new()).ToDictionary(k => k.Key, v => new List<int>(v.Value));
            foreach (var q in p.Quests.Keys.ToList()) if (!C.Quests.ContainsKey(q)) p.Quests.Remove(q);
            p.Completed = new(row.Data.Completed ?? new()); p.Flags = new(row.Data.Flags ?? new());
            if (Math.Abs(p.X) > C.Zone.Bounds || Math.Abs(p.Z) > C.Zone.Bounds || (p.X == 0 && p.Z == 0)) { p.X = C.Zone.SpawnPoint[0]; p.Z = C.Zone.SpawnPoint[1]; }
            Add(p, _players);
            Recalc(p); p.Hp = p.MaxHp; p.NextSave = Now + 30;
            s.Send(new WorldInit { SelfId = p.Id, Zone = C.Zone.Id, Seed = 1 });
            s.Send(new ChatRecv { Channel = ChatChannel.System, Text = $"Welcome to {C.Zone.Name}, {p.Name}. The dead are restless tonight." });
            Broadcast(new ChatRecv { Channel = ChatChannel.System, Text = $"{p.Name} has entered the Ashfen." }, p);
            Log?.Invoke($"{p.Name} joined ({_players.Count} online)");
            SendSnapshot(p); SendSelf(p);
            done(p);
        });
    }
    public void Leave(Player p) => Post(() => RemovePlayer(p));
    void RemovePlayer(Player p)
    {
        if (!_players.Remove(p)) return;
        _ents.Remove(p.Id); _db.SaveCharacter(p);
        foreach (var m in _mobs) { m.Threat.Remove(p.Id); if (m.TargetId == p.Id) m.TargetId = 0; }
        Broadcast(new ChatRecv { Channel = ChatChannel.System, Text = $"{p.Name} has left the Ashfen." }, p);
        Log?.Invoke($"{p.Name} left ({_players.Count} online)");
    }

    public void Recalc(Player p)
    {
        var cd = C.Classes[p.Class]; int hp = cd.BaseHp + cd.HpPerLevel * (p.Level - 1), armor = 0, power = 0;
        foreach (var it in p.Equipment.Values) if (C.Items.TryGetValue(it, out var d)) { hp += d.Hp; armor += d.Armor; power += d.Power; }
        float frac = p.MaxHp > 0 ? (float)p.Hp / p.MaxHp : 1f;
        p.MaxHp = hp; p.Armor = armor; p.Power = power;
        p.Hp = Math.Clamp((int)MathF.Round(frac * p.MaxHp), 1, p.MaxHp);
        p.Dirty = true;
    }

    void UpdatePlayer(Player p, float dt)
    {
        if (p.Dead)
        {
            if (Now - p.DeadAt > 120) RespawnPlayer(p);
            return;
        }
        // movement
        bool moving = false;
        if (Now - p.LastInput > 0.6) { p.MoveX = p.MoveZ = 0; }
        if (!p.Stunned(Now) && (p.MoveX != 0 || p.MoveZ != 0))
        {
            float len = MathF.Sqrt(p.MoveX * p.MoveX + p.MoveZ * p.MoveZ);
            float nx = p.MoveX / len, nz = p.MoveZ / len, step = Const.PlayerSpeed * dt;
            float b = C.Zone.Bounds - 2;
            p.X = Math.Clamp(p.X + nx * step, -b, b); p.Z = Math.Clamp(p.Z + nz * step, -b, b);
            moving = true;
        }
        p.Moving = moving;
        if (p.Dialogue != null && _ents.TryGetValue(p.Dialogue.NpcId, out var dn) && p.DistTo(dn) > 12) { p.Dialogue = null; p.Session?.Send(new DialogueClose()); }

        // effects
        TickEffects(p, dt);
        // resource decay
        var cd = C.Classes[p.Class];
        if (p.Class == "warden") { if (Now - p.LastCombat > 4) p.Resource = MathF.Max(0, p.Resource - 4 * dt); }
        else p.Resource = MathF.Max(0, p.Resource - 5 * dt);
        // regen out of combat
        if (Now - p.LastCombat > 6 && p.Hp < p.MaxHp)
        {
            p.RegenAcc += p.MaxHp * 0.02f * dt; int whole = (int)p.RegenAcc;
            if (whole > 0) { p.Hp = Math.Min(p.MaxHp, p.Hp + whole); p.RegenAcc -= whole; }
        }
        // target validity
        if (p.TargetId != 0 && (!_ents.TryGetValue(p.TargetId, out var t) || (t is Mob tm && tm.Hidden))) p.TargetId = 0;
        // auto attack
        p.Attacking = false;
        if (cd.AutoInterval > 0 && p.TargetId != 0 && _ents.TryGetValue(p.TargetId, out var te) && te is Mob mob && !mob.Dead && !p.Stunned(Now))
        {
            float d = p.DistTo(mob);
            if (d <= cd.AutoRange + 0.8f && !InSafeZone(p) )
            {
                p.Attacking = true;
                if (Now >= p.NextAuto)
                {
                    p.NextAuto = Now + cd.AutoInterval;
                    p.Facing = FaceAngle(p, mob);
                    float raw = (cd.BaseAuto + p.Power) * (1 + 0.12f * (p.Level - 1));
                    DealDamage(p, mob, raw, "auto");
                    p.Resource = MathF.Min(cd.ResourceMax, p.Resource + 8);
                }
            }
        }
        // location label + periodic save
        string loc = ""; float best = float.MaxValue;
        foreach (var l in C.Zone.Locations) { float d = p.DistTo(l.Pos[0], l.Pos[1]); if (d < l.Radius && d < best) { best = d; loc = l.Name; } }
        if (loc == "") loc = C.Zone.Name;
        if (loc != p.Location) { p.Location = loc; p.Dirty = true; }
        if (Now > p.NextSave) { p.NextSave = Now + 30; _db.SaveCharacter(p); }
    }
    public bool InSafeZone(Entity e) => e.DistTo(0, 0) < C.Zone.SafeRadius;
    static float FaceAngle(Entity a, Entity b) => MathF.Atan2(b.X - a.X, b.Z - a.Z) * 180f / MathF.PI;

    void TickEffects(Entity e, float dt)
    {
        for (int i = e.Effects.Count - 1; i >= 0; i--)
        {
            var fx = e.Effects[i]; fx.Remaining -= dt;
            if (fx.Kind == "hot" && !e.Dead)
            {
                e.RegenAcc += fx.Amount * e.MaxHp * dt / fx.Total; int whole = (int)e.RegenAcc;
                if (whole > 0) { int before = e.Hp; e.Hp = Math.Min(e.MaxHp, e.Hp + whole); e.RegenAcc -= whole; if (e is Player hp) hp.Dirty = true; if (e.Hp > before) SendCombat(e, e, e.Hp - before, CombatKind.Heal, fx.Id); }
            }
            if (fx.Remaining <= 0 || (fx.Kind == "absorb" && fx.Pool <= 0)) { e.Effects.RemoveAt(i); if (e is Player p) p.Dirty = true; }
        }
    }

    void RespawnPlayer(Player p)
    {
        p.Dead = false; p.Hp = p.MaxHp; p.Resource = 0; p.Effects.Clear(); p.TargetId = 0; p.StunUntil = 0;
        p.X = C.Zone.SpawnPoint[0] + (float)(_rng.NextDouble() - 0.5) * 3; p.Z = C.Zone.SpawnPoint[1] + (float)(_rng.NextDouble() - 0.5) * 3;
        p.MoveX = p.MoveZ = 0; p.Dirty = true; p.LastCombat = -100;
        p.Session?.Send(new Notice { Kind = NoticeKind.Info, Text = "You wake at the hearthstone. The cold stays with you a little longer each time." });
    }

    // ---------- messaging helpers ----------
    public void Broadcast(Msg m, Player? except = null) { foreach (var p in _players) if (p != except) p.Session?.Send(m); }
    void Notify(Player p, NoticeKind k, string text) => p.Session?.Send(new Notice { Kind = k, Text = text });

    void SendCombat(Entity src, Entity dst, int amt, CombatKind k, string ability)
    {
        var ev = new CombatEvent { Source = src.Id, Target = dst.Id, Amount = amt, Kind = k, Ability = ability };
        foreach (var p in _players) if (p.DistTo(dst) < Const.InterestRadius) p.Session?.Send(ev);
    }

    EntityState State(Entity e, Player viewer)
    {
        var s = new EntityState { Id = e.Id, Kind = e.Kind, Name = e.Name, Level = e.Level, X = MathF.Round(e.X, 2), Z = MathF.Round(e.Z, 2), Facing = MathF.Round(e.Facing, 1), Hp = e.Hp, MaxHp = e.MaxHp, Dead = e.Dead, Stunned = e.Stunned(Now), Moving = e.Moving, Attacking = e.Attacking, Target = e.TargetId };
        switch (e)
        {
            case Player pl: s.Type = pl.Class; s.Race = pl.Race; break;
            case Mob m: s.Type = m.Def.Model; s.Hostile = true; break;
            case Npc n:
                s.Type = n.Def.Model; s.Level = 0;
                foreach (var (qid, q) in C.Quests)
                {
                    var st = QuestStateFor(viewer, qid, n.DefId);
                    if (st == QState.Available) s.QuestMark = true; else if (st == QState.Ready) s.QuestTurnIn = true;
                }
                break;
        }
        return s;
    }

    void SendSnapshot(Player p)
    {
        var snap = new Snapshot { Tick = _tick, AckSeq = p.LastSeq };
        foreach (var e in _ents.Values)
        {
            if (e is Mob m && (m.Hidden || (m.Dead && Now - m.DiedAt > 6))) continue;
            if (e is not Npc && e != p && p.DistTo(e) > Const.InterestRadius) continue;
            snap.Entities.Add(State(e, p));
        }
        p.Session?.Send(snap);
        if (p.Dirty || _tick % 10 == 0) SendSelf(p);
    }

    public void SendSelf(Player p)
    {
        p.Dirty = false;
        var cd = C.Classes[p.Class];
        var s = new SelfState { Name = p.Name, Class = p.Class, Race = p.Race, Level = p.Level, Xp = p.Xp, XpNext = p.Level >= Const.MaxLevel ? 0 : Const.XpForLevel(p.Level), Gold = p.Gold, Hp = p.Hp, MaxHp = p.MaxHp, Resource = p.Resource, ResourceMax = cd.ResourceMax, Armor = p.Armor, Power = p.Power, Dead = p.Dead, Location = p.Location };
        foreach (var (k, v) in p.Cooldowns) { float rem = (float)(v - Now); if (rem > 0) s.Cooldowns[k] = MathF.Round(rem, 2); }
        s.Cooldowns["_gcd"] = MathF.Max(0, (float)(p.GcdUntil - Now));
        foreach (var fx in p.Effects) s.Effects.Add(new EffectInfo { Id = fx.Id, Kind = fx.Kind, Remaining = fx.Remaining });
        foreach (var (k, v) in p.Inventory) if (v > 0) s.Inventory.Add(new InvSlot { Item = k, Count = v });
        s.Equipment = new(p.Equipment);
        foreach (var (qid, prog) in p.Quests) s.Quests.Add(new QuestProgress { Quest = qid, Progress = QuestProgressList(p, qid), Ready = QuestComplete(p, qid) });
        s.CompletedQuests = p.Completed.ToList();
        p.Session?.Send(s);
    }

    // ---------- message dispatch ----------
    public void Handle(Player p, Msg m)
    {
        switch (m)
        {
            case MoveInput mi:
                if (p.Dead) break;
                float dx = float.IsFinite(mi.Dx) ? Math.Clamp(mi.Dx, -1, 1) : 0, dz = float.IsFinite(mi.Dz) ? Math.Clamp(mi.Dz, -1, 1) : 0;
                p.MoveX = dx; p.MoveZ = dz; p.LastInput = Now; p.LastSeq = mi.Seq;
                if (float.IsFinite(mi.Facing) && !p.Attacking) p.Facing = mi.Facing;
                break;
            case SetTarget st:
                p.TargetId = (st.Id != 0 && _ents.TryGetValue(st.Id, out var te) && (te is Mob || te is Npc || te is Player) && p.DistTo(te) < Const.InterestRadius) ? st.Id : 0;
                break;
            case UseAbility ua: UseAbilityMsg(p, ua.Ability); break;
            case ChatSend cs: HandleChat(p, cs); break;
            case Interact it: HandleInteract(p, it.NpcId); break;
            case DialogueChoice dc: HandleDialogueChoice(p, dc.Index); break;
            case DialogueClose: p.Dialogue = null; break;
            case ShopBuy sb: HandleBuy(p, sb.Item); break;
            case ShopSell ss: HandleSell(p, ss.Item); break;
            case UseItem ui: HandleUseItem(p, ui.Item); break;
            case EquipItem ei: HandleEquip(p, ei.Item); break;
            case AbandonQuest aq: if (p.Quests.Remove(aq.Quest)) { p.Dirty = true; Notify(p, NoticeKind.Quest, $"Abandoned: {C.Quests[aq.Quest].Name}"); } break;
            case RespawnRequest: if (p.Dead && Now - p.DeadAt > 2) RespawnPlayer(p); break;
            case Ping pg: p.Session?.Send(new Pong { Stamp = pg.Stamp }); break;
        }
    }
}
