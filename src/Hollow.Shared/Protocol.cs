using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hollow.Shared;

public static class Const
{
    public const int DefaultPort = 7777;
    public const int ProtocolVersion = 1;
    public const int TickRate = 20;
    public const float PlayerSpeed = 7.0f;
    public const float InterestRadius = 90f;
    public const int MaxLevel = 10;
    public const int MaxChat = 240;
    public static int XpForLevel(int level) => 40 * level + 10 * level * level; // xp needed to go from level -> level+1
}

public enum EntityKind : byte { Player = 0, Mob = 1, Npc = 2 }
public enum ChatChannel : byte { Say = 0, Zone = 1, Whisper = 2, System = 3 }
public enum CombatKind : byte { Damage = 0, Heal = 1, Absorb = 2, Miss = 3, Stun = 4 }
public enum NoticeKind : byte { Info = 0, Loot = 1, Xp = 2, Quest = 3, Warning = 4, LevelUp = 5 }

[JsonPolymorphic(TypeDiscriminatorPropertyName = "t")]
[JsonDerivedType(typeof(Hello), "hello")]
[JsonDerivedType(typeof(Register), "register")]
[JsonDerivedType(typeof(Login), "login")]
[JsonDerivedType(typeof(AuthResult), "auth")]
[JsonDerivedType(typeof(CreateCharacter), "create")]
[JsonDerivedType(typeof(EnterWorld), "enter")]
[JsonDerivedType(typeof(WorldInit), "winit")]
[JsonDerivedType(typeof(MoveInput), "move")]
[JsonDerivedType(typeof(SetTarget), "target")]
[JsonDerivedType(typeof(UseAbility), "ability")]
[JsonDerivedType(typeof(ChatSend), "chat")]
[JsonDerivedType(typeof(ChatRecv), "chatr")]
[JsonDerivedType(typeof(Interact), "interact")]
[JsonDerivedType(typeof(DialogueChoice), "dchoice")]
[JsonDerivedType(typeof(DialogueClose), "dclose")]
[JsonDerivedType(typeof(DialogueOpen), "dopen")]
[JsonDerivedType(typeof(ShopBuy), "buy")]
[JsonDerivedType(typeof(ShopSell), "sell")]
[JsonDerivedType(typeof(UseItem), "useitem")]
[JsonDerivedType(typeof(EquipItem), "equip")]
[JsonDerivedType(typeof(AbandonQuest), "abandon")]
[JsonDerivedType(typeof(RespawnRequest), "respawn")]
[JsonDerivedType(typeof(Snapshot), "snap")]
[JsonDerivedType(typeof(SelfState), "self")]
[JsonDerivedType(typeof(CombatEvent), "cevent")]
[JsonDerivedType(typeof(Notice), "notice")]
[JsonDerivedType(typeof(Ping), "ping")]
[JsonDerivedType(typeof(Pong), "pong")]
public abstract class Msg { }

public sealed class Hello : Msg { public int Version { get; set; } = Const.ProtocolVersion; public string Client { get; set; } = ""; }
public sealed class Register : Msg { public string User { get; set; } = ""; public string Pass { get; set; } = ""; }
public sealed class Login : Msg { public string User { get; set; } = ""; public string Pass { get; set; } = ""; }
public sealed class CharacterSummary { public string Name { get; set; } = ""; public string Class { get; set; } = ""; public string Race { get; set; } = ""; public int Level { get; set; } }
public sealed class AuthResult : Msg { public bool Ok { get; set; } public string Error { get; set; } = ""; public CharacterSummary? Character { get; set; } public string Motd { get; set; } = ""; }
public sealed class CreateCharacter : Msg { public string Name { get; set; } = ""; public string Class { get; set; } = "warden"; public string Race { get; set; } = "dusk"; }
public sealed class EnterWorld : Msg { }
public sealed class WorldInit : Msg { public int SelfId { get; set; } public string Zone { get; set; } = ""; public int Seed { get; set; } }
public sealed class MoveInput : Msg { public float Dx { get; set; } public float Dz { get; set; } public float Facing { get; set; } public uint Seq { get; set; } }
public sealed class SetTarget : Msg { public int Id { get; set; } }
public sealed class UseAbility : Msg { public string Ability { get; set; } = ""; }
public sealed class ChatSend : Msg { public ChatChannel Channel { get; set; } public string Text { get; set; } = ""; public string To { get; set; } = ""; }
public sealed class ChatRecv : Msg { public ChatChannel Channel { get; set; } public string From { get; set; } = ""; public string Text { get; set; } = ""; }
public sealed class Interact : Msg { public int NpcId { get; set; } }
public sealed class DialogueChoice : Msg { public int Index { get; set; } }
public sealed class DialogueClose : Msg { }
public sealed class DialogueOpen : Msg { public int NpcId { get; set; } public string NpcName { get; set; } = ""; public string NpcTitle { get; set; } = ""; public string Text { get; set; } = ""; public List<string> Options { get; set; } = new(); public List<ShopEntry>? Shop { get; set; } }
public sealed class ShopEntry { public string Item { get; set; } = ""; public int Price { get; set; } }
public sealed class ShopBuy : Msg { public string Item { get; set; } = ""; }
public sealed class ShopSell : Msg { public string Item { get; set; } = ""; }
public sealed class UseItem : Msg { public string Item { get; set; } = ""; }
public sealed class EquipItem : Msg { public string Item { get; set; } = ""; }
public sealed class AbandonQuest : Msg { public string Quest { get; set; } = ""; }
public sealed class RespawnRequest : Msg { }
public sealed class Ping : Msg { public long Stamp { get; set; } }
public sealed class Pong : Msg { public long Stamp { get; set; } }

public sealed class EntityState
{
    public int Id { get; set; }
    public EntityKind Kind { get; set; }
    public string Type { get; set; } = "";    // mob/npc id, or class for players
    public string Name { get; set; } = "";
    public string Race { get; set; } = "";
    public int Level { get; set; }
    public float X { get; set; }
    public float Z { get; set; }
    public float Facing { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public bool Dead { get; set; }
    public bool Stunned { get; set; }
    public bool Moving { get; set; }
    public bool Attacking { get; set; }
    public int Target { get; set; }
    public bool Hostile { get; set; }
    public bool QuestMark { get; set; }       // NPC has something for the recipient
    public bool QuestTurnIn { get; set; }
}
public sealed class Snapshot : Msg { public uint Tick { get; set; } public uint AckSeq { get; set; } public List<EntityState> Entities { get; set; } = new(); }

public sealed class InvSlot { public string Item { get; set; } = ""; public int Count { get; set; } }
public sealed class QuestProgress { public string Quest { get; set; } = ""; public List<int> Progress { get; set; } = new(); public bool Ready { get; set; } }
public sealed class EffectInfo { public string Id { get; set; } = ""; public string Kind { get; set; } = ""; public float Remaining { get; set; } }
public sealed class SelfState : Msg
{
    public string Name { get; set; } = ""; public string Class { get; set; } = ""; public string Race { get; set; } = "";
    public int Level { get; set; } public int Xp { get; set; } public int XpNext { get; set; } public int Gold { get; set; }
    public int Hp { get; set; } public int MaxHp { get; set; } public float Resource { get; set; } public int ResourceMax { get; set; }
    public int Armor { get; set; } public int Power { get; set; }
    public Dictionary<string, float> Cooldowns { get; set; } = new();
    public List<EffectInfo> Effects { get; set; } = new();
    public List<InvSlot> Inventory { get; set; } = new();
    public Dictionary<string, string> Equipment { get; set; } = new();
    public List<QuestProgress> Quests { get; set; } = new();
    public List<string> CompletedQuests { get; set; } = new();
    public string Location { get; set; } = "";
    public bool Dead { get; set; }
}
public sealed class CombatEvent : Msg { public int Source { get; set; } public int Target { get; set; } public int Amount { get; set; } public CombatKind Kind { get; set; } public string Ability { get; set; } = ""; }
public sealed class Notice : Msg { public NoticeKind Kind { get; set; } public string Text { get; set; } = ""; }

public static class NetCodec
{
    static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, IncludeFields = false };
    public const int MaxFrame = 1 << 20;

    public static byte[] Encode(Msg m)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(m, Opts);
        var buf = new byte[4 + body.Length];
        BitConverter.TryWriteBytes(buf.AsSpan(0, 4), body.Length);
        body.CopyTo(buf, 4);
        return buf;
    }
    public static Msg? Decode(ReadOnlySpan<byte> body) => JsonSerializer.Deserialize<Msg>(body, Opts);

    /// <summary>Reads one frame; returns null on clean EOF.</summary>
    public static async Task<Msg?> ReadAsync(Stream s, CancellationToken ct)
    {
        var hdr = new byte[4];
        if (!await ReadExact(s, hdr, ct)) return null;
        int len = BitConverter.ToInt32(hdr, 0);
        if (len <= 0 || len > MaxFrame) throw new IOException("bad frame length " + len);
        var body = new byte[len];
        if (!await ReadExact(s, body, ct)) return null;
        return Decode(body);
    }
    static async Task<bool> ReadExact(Stream s, byte[] buf, CancellationToken ct)
    {
        int off = 0;
        while (off < buf.Length)
        {
            int n = await s.ReadAsync(buf.AsMemory(off), ct);
            if (n == 0) return false;
            off += n;
        }
        return true;
    }
}
