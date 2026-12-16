using Hollow.Shared;

namespace Hollow.Server;

public sealed partial class World
{
    // ---------- player abilities ----------
    void UseAbilityMsg(Player p, string id)
    {
        if (p.Dead || p.Stunned(Now)) return;
        var cd = C.Classes[p.Class];
        if (!cd.Abilities.Contains(id) || !C.Abilities.TryGetValue(id, out var ab)) return;
        if (p.Level < ab.Level) { Notify(p, NoticeKind.Warning, $"{ab.Name} requires level {ab.Level}."); return; }
        if (Now < p.GcdUntil) return;
        if (p.Cooldowns.TryGetValue(id, out var ready) && Now < ready) return;

        Mob? target = null;
        bool needsTarget = ab.Kind is "damage" or "aoe" or "stun";
        if (needsTarget)
        {
            if (p.TargetId == 0 || !_ents.TryGetValue(p.TargetId, out var te) || te is not Mob tm || tm.Dead) { Notify(p, NoticeKind.Warning, "You need a target."); return; }
            if (InSafeZone(p)) { Notify(p, NoticeKind.Warning, "You can't fight in the safety of the hearth."); return; }
            target = tm;
            if (p.DistTo(tm) > ab.Range + 0.8f) { Notify(p, NoticeKind.Warning, "Out of range."); return; }
        }
        // resource
        if (ab.Cost > 0 && p.Resource < ab.Cost) { Notify(p, NoticeKind.Warning, $"Not enough {cd.Resource}."); return; }

        if (ab.Cost > 0) p.Resource -= ab.Cost;
        else if (ab.Cost < 0)
        {
            p.Resource += -ab.Cost;
            if (p.Resource > cd.ResourceMax)
            {
                int burn = (int)(p.MaxHp * 0.12f); p.Resource = 50; p.Hp = Math.Max(1, p.Hp - burn);
                SendCombat(p, p, burn, CombatKind.Damage, "overheat"); Notify(p, NoticeKind.Warning, "You overheat and the Ember burns you!");
            }
        }
        if (ab.Vent > 0) p.Resource = MathF.Max(0, p.Resource - ab.Vent);
        p.GcdUntil = Now + 0.8; p.Cooldowns[id] = Now + ab.Cooldown; p.Dirty = true;
        float scale = 1 + 0.12f * (p.Level - 1);

        switch (ab.Kind)
        {
            case "damage":
                p.Facing = FaceAngle(p, target!);
                DealDamage(p, target!, (ab.Damage + p.Power) * scale, id);
                if (p.Class == "warden") p.Resource = MathF.Min(cd.ResourceMax, p.Resource + 0);
                break;
            case "stun":
                p.Facing = FaceAngle(p, target!);
                if (ab.Damage > 0) DealDamage(p, target!, (ab.Damage + p.Power) * scale, id);
                if (!target!.Dead)
                {
                    target.StunUntil = Now + (target is Mob { Def.Boss: true } ? ab.Duration * 0.4 : ab.Duration);
                    SendCombat(p, target, 0, CombatKind.Stun, id);
                    AddThreat(target, p, 30);
                }
                break;
            case "aoe":
                p.Facing = FaceAngle(p, target!);
                foreach (var m in _mobs.Where(m => !m.Dead && !m.Hidden && m.DistTo(target!) <= ab.Radius).ToList())
                    DealDamage(p, m, (ab.Damage + p.Power) * scale, id);
                break;
            case "reduce": AddEffect(p, id, "reduce", ab.Amount, ab.Duration, 0); Notify(p, NoticeKind.Info, $"{ab.Name} active."); break;
            case "hot": AddEffect(p, id, "hot", ab.Amount, ab.Duration, 0); break;
            case "absorb": AddEffect(p, id, "absorb", ab.Amount, ab.Duration, ab.Amount + 5 * p.Level); break;
        }
    }

    void AddEffect(Entity e, string id, string kind, float amount, float dur, float pool)
    {
        e.Effects.RemoveAll(x => x.Id == id);
        e.Effects.Add(new Effect { Id = id, Kind = kind, Amount = amount, Remaining = dur, Total = dur, Pool = pool });
        if (e is Player p) p.Dirty = true;
    }

    // ---------- damage ----------
    void AddThreat(Mob m, Entity src, float amount)
    {
        m.Threat[src.Id] = m.Threat.GetValueOrDefault(src.Id) + amount;
        if (m.State != MobState.Chase && m.State != MobState.Return) { m.State = MobState.Chase; }
    }

    /// <summary>Apply damage from src to dst. Returns actual damage dealt.</summary>
    int DealDamage(Entity src, Entity dst, float raw, string ability)
    {
        if (dst.Dead) return 0;
        float amt = raw * (0.9f + (float)_rng.NextDouble() * 0.2f);
        if (dst is Player pl)
        {
            amt *= 100f / (100f + pl.Armor * 3f);
            foreach (var fx in pl.Effects.Where(f => f.Kind == "reduce")) amt *= (1 - fx.Amount);
            foreach (var fx in pl.Effects.Where(f => f.Kind == "absorb" && f.Pool > 0))
            {
                float soak = MathF.Min(fx.Pool, amt); fx.Pool -= soak; amt -= soak;
                if (soak > 0) SendCombat(src, dst, (int)soak, CombatKind.Absorb, ability);
            }
        }
        int dmg = Math.Max(amt <= 0.01f ? 0 : 1, (int)MathF.Round(amt));
        if (dmg > 0) { dst.Hp = Math.Max(0, dst.Hp - dmg); SendCombat(src, dst, dmg, CombatKind.Damage, ability); }
        dst.LastCombat = Now; src.LastCombat = Now;
        if (dst is Player dp) { dp.Dirty = true; if (dp.Class == "warden") dp.Resource = MathF.Min(100, dp.Resource + 5); dp.Dialogue = null; }
        if (src is Player sp) { sp.Dirty = true; if (dst is Mob dm) AddThreat(dm, sp, dmg + 1); }
        if (dst.Hp <= 0) Kill(src, dst);
        return dmg;
    }

    void Kill(Entity killer, Entity dead)
    {
        dead.Dead = true; dead.Hp = 0; dead.Moving = false; dead.Attacking = false; dead.Effects.Clear();
        if (dead is Player p)
        {
            p.DeadAt = Now; p.Dirty = true; p.MoveX = p.MoveZ = 0;
            foreach (var m in _mobs) { m.Threat.Remove(p.Id); }
            Notify(p, NoticeKind.Warning, $"You were slain by {killer.Name}. You will wake at the hearthstone.");
        }
        else if (dead is Mob m)
        {
            m.DiedAt = Now; m.RespawnAt = Now + m.Def.Respawn; m.State = MobState.Idle; m.TargetId = 0;
            if (m.Def.Boss) { RemoveAdds(); Broadcast(new ChatRecv { Channel = ChatChannel.Zone, From = m.Name, Text = "...Is it over? ...I am so tired." }); }
            var credit = _players.Where(pl => m.Threat.ContainsKey(pl.Id) && pl.DistTo(m) < 100).ToList();
            foreach (var pl in credit) RewardKill(pl, m);
            m.Threat.Clear();
            foreach (var pl in _players) if (pl.TargetId == m.Id && false) pl.TargetId = 0;
        }
    }

    void RemoveAdds() { foreach (var a in _mobs.Where(x => x.IsAdd && !x.Dead)) { a.Dead = true; a.DiedAt = Now - 100; a.Hidden = true; } }

    void RewardKill(Player p, Mob m)
    {
        int diff = m.Level - p.Level;
        float f = diff <= -5 ? 0f : Math.Clamp(1 + 0.1f * diff, 0.2f, 1.6f);
        int xp = (int)(m.Def.Xp * f * (1 + 0.1f * (m.Level - m.Def.LevelMin)));
        if (xp > 0) { GrantXp(p, xp); Notify(p, NoticeKind.Xp, $"{m.Name} dies. +{xp} XP"); }
        int gold = _rng.Next(m.Def.Gold[0], m.Def.Gold[1] + 1);
        if (gold > 0) { p.Gold += gold; Notify(p, NoticeKind.Loot, $"+{gold} gold"); }
        foreach (var l in m.Def.Loot)
            if (_rng.NextDouble() < l.Chance) AddItem(p, l.Item, 1, true);
        // kill objectives
        foreach (var (qid, prog) in p.Quests)
        {
            var q = C.Quests[qid];
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var o = q.Objectives[i];
                if (o.Type == "kill" && o.Target == m.DefId && prog[i] < o.Count)
                {
                    prog[i]++; Notify(p, NoticeKind.Quest, $"{o.Text}: {prog[i]}/{o.Count}");
                    if (QuestComplete(p, qid)) Notify(p, NoticeKind.Quest, $"Objective complete: {q.Name}");
                }
            }
        }
        p.Dirty = true;
    }

    public void GrantXp(Player p, int xp)
    {
        if (p.Level >= Const.MaxLevel) return;
        p.Xp += xp;
        while (p.Level < Const.MaxLevel && p.Xp >= Const.XpForLevel(p.Level))
        {
            p.Xp -= Const.XpForLevel(p.Level); p.Level++;
            Recalc(p); p.Hp = p.MaxHp;
            Notify(p, NoticeKind.LevelUp, $"You have reached level {p.Level}!");
            foreach (var a in C.Classes[p.Class].Abilities) if (C.Abilities[a].Level == p.Level) Notify(p, NoticeKind.LevelUp, $"New ability: {C.Abilities[a].Name}");
        }
        if (p.Level >= Const.MaxLevel) p.Xp = 0;
        p.Dirty = true;
    }

    // ---------- mob AI ----------
    void UpdateMob(Mob m, float dt)
    {
        if (m.Dead)
        {
            if (!m.IsAdd && Now >= m.RespawnAt) ResetMob(m);
            else if (Now - m.DiedAt > 6) m.Hidden = true;
            return;
        }
        TickEffects(m, dt);
        m.Moving = false; m.Attacking = false;
        if (m.Stunned(Now)) return;
        float speed = m.Def.Speed;

        if (m.State == MobState.Idle)
        {
            // aggro check
            Player? near = null; float best = m.Def.Aggro;
            foreach (var p in _players) { if (p.Dead || InSafeZone(p)) continue; float d = p.DistTo(m); if (d < best) { best = d; near = p; } }
            if (near != null) { m.Threat[near.Id] = 1; m.State = MobState.Chase; if (m.Def.Boss) Broadcast(new ChatRecv { Channel = ChatChannel.Zone, From = m.Name, Text = "You are not the first to come for the crown. Hold the line!" }); return; }
            // wander
            if (Now >= m.NextWander)
            {
                m.NextWander = Now + 3 + _rng.NextDouble() * 6;
                if (m.SpawnRadius > 0.1f) { float ang = (float)(_rng.NextDouble() * Math.PI * 2), r = m.SpawnRadius * (float)_rng.NextDouble(); m.WanderX = m.HomeX + MathF.Cos(ang) * r; m.WanderZ = m.HomeZ + MathF.Sin(ang) * r; }
            }
            MoveToward(m, m.WanderX, m.WanderZ, speed * 0.3f, dt, 0.5f);
        }
        else if (m.State == MobState.Chase)
        {
            // choose target: highest threat among valid players
            Player? tgt = null; float bt = -1;
            foreach (var (id, th) in m.Threat.ToList())
            {
                if (_ents.TryGetValue(id, out var e) && e is Player pl && !pl.Dead && pl.DistTo(m) < 70 && !InSafeZone(pl)) { if (th > bt) { bt = th; tgt = pl; } }
                else m.Threat.Remove(id);
            }
            if (tgt == null || m.DistTo(m.HomeX, m.HomeZ) > 80) { m.State = MobState.Return; m.TargetId = 0; return; }
            m.TargetId = tgt.Id;
            float d = m.DistTo(tgt);
            m.Facing = FaceAngle(m, tgt);
            if (m.Def.Boss) BossLogic(m, tgt);
            if (d > 2.6f) MoveToward(m, tgt.X, tgt.Z, speed, dt, 2.4f);
            else if (Now >= m.NextAttack)
            {
                m.NextAttack = Now + m.Def.AttackInterval; m.Attacking = true;
                float dmg = m.Def.Damage * (1 + 0.06f * (m.Level - 1));
                DealDamage(m, tgt, dmg, "melee");
            }
            else m.Attacking = Now < m.NextAttack - m.Def.AttackInterval + 0.5;
        }
        else // Return
        {
            m.Threat.Clear(); m.TargetId = 0;
            m.Hp = Math.Min(m.MaxHp, m.Hp + (int)(m.MaxHp * 0.25f * dt) + 1);
            if (MoveToward(m, m.HomeX, m.HomeZ, speed * 1.6f, dt, 1.2f)) { m.State = MobState.Idle; m.Hp = m.MaxHp; m.Phase2 = false; if (m.Def.Boss) RemoveAdds(); }
        }
    }

    void BossLogic(Mob m, Player tgt)
    {
        if (!m.Phase2 && m.Hp <= m.MaxHp / 2)
        {
            m.Phase2 = true;
            Broadcast(new ChatRecv { Channel = ChatChannel.Zone, From = m.Name, Text = "Rise. Rise, my wardens. One more watch." });
            for (int i = 0; i < 3; i++)
            {
                float ang = i * 2.1f; var a = SpawnMob("barrow_guard", m.X + MathF.Cos(ang) * 5, m.Z + MathF.Sin(ang) * 5, 0, true);
                a.Level = 7; a.State = MobState.Chase; a.Threat[tgt.Id] = 5;
            }
        }
        if (Now >= m.NextSlam && m.DistTo(tgt) < 6)
        {
            m.NextSlam = Now + 14;
            Broadcast(new ChatRecv { Channel = ChatChannel.Zone, From = m.Name, Text = "HOLD THE LINE!" });
            foreach (var p in _players.Where(p => !p.Dead && p.DistTo(m) < 7).ToList()) DealDamage(m, p, m.Def.Damage * 1.6f, "slam");
        }
    }

    bool MoveToward(Mob m, float tx, float tz, float speed, float dt, float stopDist)
    {
        float dx = tx - m.X, dz = tz - m.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        if (d <= stopDist) return true;
        float step = MathF.Min(speed * dt, d - stopDist * 0.5f);
        m.X += dx / d * step; m.Z += dz / d * step; m.Facing = MathF.Atan2(dx, dz) * 180f / MathF.PI; m.Moving = true;
        return false;
    }
}
