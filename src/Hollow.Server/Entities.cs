using Hollow.Shared;

namespace Hollow.Server;

public sealed class Effect
{
    public string Id = ""; public string Kind = ""; // absorb | reduce | hot
    public float Amount; public float Remaining; public float Pool; public float Total;
}

public abstract class Entity
{
    public int Id;
    public abstract EntityKind Kind { get; }
    public string Name = "";
    public int Level = 1;
    public float X, Z, Facing;
    public int Hp = 1, MaxHp = 1;
    public bool Dead;
    public int TargetId;
    public bool Moving, Attacking;
    public double StunUntil;
    public double LastCombat = -100;
    public float RegenAcc;
    public List<Effect> Effects = new();
    public bool Stunned(double now) => now < StunUntil;
    public float DistTo(Entity o) => MathF.Sqrt((X - o.X) * (X - o.X) + (Z - o.Z) * (Z - o.Z));
    public float DistTo(float x, float z) => MathF.Sqrt((X - x) * (X - x) + (Z - z) * (Z - z));
}

public sealed class DialogueState { public int NpcId; public string Node = ""; public bool Shop; }

public sealed class Player : Entity
{
    public override EntityKind Kind => EntityKind.Player;
    public long CharId; public long AccountId;
    public string Class = "warden", Race = "dusk";
    public int Xp, Gold;
    public float Resource;
    public Session? Session;
    public Dictionary<string, double> Cooldowns = new();
    public double GcdUntil, NextAuto, NextRegen, NextItem;
    public float MoveX, MoveZ; public uint LastSeq; public double LastInput;
    public Dictionary<string, int> Inventory = new();
    public Dictionary<string, string> Equipment = new();
    public Dictionary<string, List<int>> Quests = new();
    public HashSet<string> Completed = new();
    public HashSet<string> Flags = new();
    public DialogueState? Dialogue;
    public bool Dirty = true;
    public double DeadAt, NextChat;
    public int Armor, Power;
    public string Location = "";
    public double NextSave;
}

public sealed class Npc : Entity
{
    public override EntityKind Kind => EntityKind.Npc;
    public string DefId = ""; public NpcDef Def = new();
}

public enum MobState { Idle, Chase, Return }
public sealed class Mob : Entity
{
    public override EntityKind Kind => EntityKind.Mob;
    public string DefId = ""; public MobDef Def = new();
    public float HomeX, HomeZ, SpawnRadius;
    public MobState State = MobState.Idle;
    public Dictionary<int, float> Threat = new();
    public double NextAttack, NextWander, DiedAt, RespawnAt;
    public float WanderX, WanderZ;
    public bool IsAdd; public bool Phase2; public double NextSlam;
    public bool Hidden;
}
