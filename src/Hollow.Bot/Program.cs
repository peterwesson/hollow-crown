using System.Net.Sockets;
using System.Collections.Concurrent;
using Hollow.Shared;

// Scripted test client: registers, creates a character and plays through the quest chain.
string Arg(string n, string d) { for (int i = 0; i < args.Length - 1; i++) if (args[i] == n) return args[i + 1]; return d; }
string host = Arg("--host", "127.0.0.1"); int port = int.Parse(Arg("--port", "7777"));
string cls = Arg("--class", "warden"); string name = Arg("--name", "Botty"); string user = Arg("--user", "bot_" + Guid.NewGuid().ToString("N")[..8]);
int minutes = int.Parse(Arg("--minutes", "10")); string until = Arg("--until", "q_unburied");
string contentDir = Arg("--content", "content");
var C = ContentDb.LoadDir(contentDir);

var tcp = new TcpClient(); await tcp.ConnectAsync(host, port); tcp.NoDelay = true; var ns = tcp.GetStream();
var inbox = new ConcurrentQueue<Msg>();
_ = Task.Run(async () => { try { while (true) { var m = await NetCodec.ReadAsync(ns, CancellationToken.None); if (m == null) break; inbox.Enqueue(m); } } catch { } Console.WriteLine($"[{name}] disconnected"); });
async Task Send(Msg m) { var b = NetCodec.Encode(m); await ns.WriteAsync(b); }
void Log(string s) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{name}] {s}");

SelfState? me = null; int selfId = 0; var ents = new Dictionary<int, EntityState>(); DialogueOpen? dlg = null; uint seq = 0; bool authDone = false; AuthResult? auth = null;
void Pump()
{
    while (inbox.TryDequeue(out var m))
        switch (m)
        {
            case AuthResult a: auth = a; authDone = true; if (!a.Ok) Log("AUTH: " + a.Error); break;
            case WorldInit w: selfId = w.SelfId; break;
            case Snapshot s: ents = s.Entities.ToDictionary(e => e.Id); break;
            case SelfState ss: me = ss; break;
            case DialogueOpen d: dlg = d; break;
            case DialogueClose: dlg = null; break;
            case Notice n: if (n.Kind != NoticeKind.Info || true) Log($"* {n.Kind}: {n.Text}"); break;
            case ChatRecv c: if (c.Channel != ChatChannel.System) Log($"chat {c.From}: {c.Text}"); break;
        }
}
async Task<bool> WaitAuth() { for (int i = 0; i < 100; i++) { Pump(); if (authDone) return true; await Task.Delay(50); } return false; }

await Send(new Hello { Client = "bot" });
await Send(new Register { User = user, Pass = "password123" }); authDone = false; if (!await WaitAuth() || !auth!.Ok) return 1;
if (auth.Character == null) { authDone = false; await Send(new CreateCharacter { Name = name, Class = cls, Race = "dusk" }); if (!await WaitAuth() || !auth!.Ok) return 1; }
await Send(new EnterWorld());
for (int i = 0; i < 100 && me == null; i++) { Pump(); await Task.Delay(50); }
if (me == null) { Log("never entered world"); return 1; }
Log($"entered world as {me.Name} ({me.Class})");

EntityState? Self() => ents.TryGetValue(selfId, out var e) ? e : null;
(float x, float z) NpcPos(string id) => (C.Npcs[id].Pos[0], C.Npcs[id].Pos[1]);
EntityState? NpcEnt(string id) => ents.Values.FirstOrDefault(e => e.Kind == EntityKind.Npc && e.Name == C.Npcs[id].Name);
async Task MoveTo(float tx, float tz, float stop, int timeoutMs = 60000)
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    while (sw.ElapsedMilliseconds < timeoutMs)
    {
        Pump(); var s = Self(); if (s == null) { await Task.Delay(50); continue; }
        if (s.Dead) { await Send(new RespawnRequest()); await Task.Delay(500); return; }
        float dx = tx - s.X, dz = tz - s.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        if (d <= stop) { await Send(new MoveInput { Seq = ++seq }); return; }
        await Send(new MoveInput { Dx = dx / d, Dz = dz / d, Facing = MathF.Atan2(dx, dz) * 180 / MathF.PI, Seq = ++seq });
        await Task.Delay(100);
    }
}
async Task Eat() { if (me != null && me.Hp < me.MaxHp * 0.45 && me.Inventory.Any(i => i.Item == "hearth_bread")) await Send(new UseItem { Item = "hearth_bread" }); }

async Task Fight(EntityState mob)
{
    var sw = System.Diagnostics.Stopwatch.StartNew(); bool ranged = cls == "cinderweaver";
    await Send(new SetTarget { Id = mob.Id });
    while (sw.ElapsedMilliseconds < 90000)
    {
        Pump(); var s = Self(); if (s == null) { await Task.Delay(50); continue; }
        if (s.Dead) { Log("died; respawning"); await Send(new RespawnRequest()); await Task.Delay(2500); await Send(new RespawnRequest()); return; }
        if (!ents.TryGetValue(mob.Id, out var m) || m.Dead) return;
        float dx = m.X - s.X, dz = m.Z - s.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        float want = ranged ? 7 : 2.2f;
        if (d > want + 1) await Send(new MoveInput { Dx = dx / d, Dz = dz / d, Facing = MathF.Atan2(dx, dz) * 180 / MathF.PI, Seq = ++seq });
        else if (ranged && d < 4) await Send(new MoveInput { Dx = -dx / d, Dz = -dz / d, Facing = MathF.Atan2(dx, dz) * 180 / MathF.PI, Seq = ++seq });
        else await Send(new MoveInput { Facing = MathF.Atan2(dx, dz) * 180 / MathF.PI, Seq = ++seq });
        await Send(new SetTarget { Id = mob.Id });
        await Eat();
        if (me != null)
        {
            bool hurt = me.Hp < me.MaxHp * 0.6;
            if (cls == "warden") { foreach (var a in new[] { hurt ? "w_shieldwall" : "", hurt ? "w_rally" : "", "w_bash", "w_cleave" }) if (a != "") await Send(new UseAbility { Ability = a }); }
            else { foreach (var a in new[] { hurt ? "c_veil" : "", "c_snuff", "c_flare", "c_bolt" }) if (a != "") await Send(new UseAbility { Ability = a }); }
        }
        await Task.Delay(150);
    }
}

async Task Grind(string mobId, Func<bool> done)
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    while (!done() && sw.Elapsed.TotalMinutes < minutes)
    {
        Pump(); var s = Self(); if (s == null || s.Dead) { await Send(new RespawnRequest()); await Task.Delay(500); continue; }
        var wantName = C.Mobs[mobId].Name;
        var cand = ents.Values.Where(e => e.Kind == EntityKind.Mob && !e.Dead && e.Name == wantName).OrderBy(e => (e.X - s.X) * (e.X - s.X) + (e.Z - s.Z) * (e.Z - s.Z)).FirstOrDefault();
        if (cand == null) { var sp = C.Zone.Spawns.FirstOrDefault(x => x.Mob == mobId); if (sp != null) await MoveTo(sp.Center[0], sp.Center[1], 6); else await Send(new Ping { Stamp = 1 }); await Task.Delay(300); continue; }
        // rest if hurt
        if (me != null && me.Hp < me.MaxHp * 0.5 && !me.Inventory.Any(i => i.Item == "hearth_bread")) { await Send(new MoveInput { Seq = ++seq }); while (me!.Hp < me.MaxHp * 0.9 && !me.Dead) { await Task.Delay(500); Pump(); await Send(new Ping { Stamp = 1 }); } continue; }
        await MoveTo(cand.X, cand.Z, cls == "cinderweaver" ? 7 : 5);
        await Fight(cand);
    }
}
bool HasQ(string q) => me!.Quests.Any(x => x.Quest == q);
bool Done(string q) => me!.CompletedQuests.Contains(q);
bool Ready(string q) => me!.Quests.Any(x => x.Quest == q && x.Ready);

async Task Talk(string npcId, Func<DialogueOption, bool> pick, int maxSteps = 10)
{
    var (nx, nz) = NpcPos(npcId); await MoveTo(nx, nz, 4);
    var ent = NpcEnt(npcId); if (ent == null) { Log("npc not visible: " + npcId); return; }
    dlg = null; await Send(new Interact { NpcId = ent.Id }); await Task.Delay(400); Pump();
    for (int step = 0; step < maxSteps && dlg != null; step++)
    {
        // identify node by text
        var def = C.Npcs[npcId]; var nodeKv = def.Nodes.FirstOrDefault(n => n.Value.Text == dlg.Text);
        if (nodeKv.Value == null) { await Send(new DialogueClose()); return; }
        int idx = nodeKv.Value.Options.FindIndex(o => pick(o)); if (idx < 0) { await Send(new DialogueClose()); dlg = null; return; }
        dlg = null; await Send(new DialogueChoice { Index = idx }); await Task.Delay(400); Pump();
    }
}

async Task DoQuest(string q)
{
    var qd = C.Quests[q];
    if (Done(q)) return;
    int need = qd.MinLevel;
    while (me!.Level < need)
    {
        string grindMob = me.Level < 3 ? "ash_wolf" : me.Level < 5 ? "hollowed_farmer" : "bog_wretch";
        Log($"grinding {grindMob} to reach level {need} (now {me.Level})");
        int lvl = me.Level; await Grind(grindMob, () => me!.Level > lvl);
    }
    if (!HasQ(q)) { Log($"accepting {qd.Name}"); await Talk(qd.Giver, o => o.Accept == q); Pump(); }
    if (!HasQ(q)) { Log($"FAILED to accept {q}"); return; }
    foreach (var o in qd.Objectives)
    {
        switch (o.Type)
        {
            case "kill": { string mobId = o.Target; Log($"hunting {mobId}"); await Grind(mobId, () => Ready(q) || Done(q)); break; }
            case "collect": { string mobId = C.Mobs.First(m => m.Value.Loot.Any(l => l.Item == o.Target)).Key; Log($"collecting {o.Target} from {mobId}"); await Grind(mobId, () => Ready(q)); break; }
            case "talk": { Log($"going to talk to {o.Target}"); await Talk(o.Target, op => op.Talk == o.Target); break; }
        }
    }
    await Task.Delay(600); Pump(); if (!Ready(q)) { Log($"quest {q} not ready after objectives"); return; }
    string ti = qd.TurnIn == "maren_or_edric" ? "edric" : qd.TurnIn;
    Log($"turning in {qd.Name} to {ti}");
    await Talk(ti, o => o.Complete == q);
    await Task.Delay(600); Pump(); Log(Done(q) ? $"QUEST COMPLETE: {qd.Name} (level {me!.Level}, gold {me.Gold})" : $"turn-in FAILED for {q}");
}

string[] order = { "q_ashes", "q_dead", "q_iron", "q_pell", "q_whisper", "q_unburied" };
var total = System.Diagnostics.Stopwatch.StartNew();
foreach (var q in order)
{
    if (total.Elapsed.TotalMinutes > minutes) break;
    await DoQuest(q);
    if (q == until) break;
}
Pump();
Log($"FINISHED: level {me!.Level}, xp {me.Xp}, gold {me.Gold}, completed [{string.Join(",", me.CompletedQuests)}], inv [{string.Join(",", me.Inventory.Select(i => i.Item + "x" + i.Count))}], equip [{string.Join(",", me.Equipment.Select(e => e.Key + "=" + e.Value))}]");
return 0;
