using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hollow.Shared;

public sealed class ClassDef { public string Name { get; set; } = ""; public string Resource { get; set; } = ""; public int BaseHp { get; set; } public int HpPerLevel { get; set; } public float BaseAuto { get; set; } public float AutoInterval { get; set; } public float AutoRange { get; set; } public int ResourceMax { get; set; } = 100; public string Blurb { get; set; } = ""; public List<string> Abilities { get; set; } = new(); }
public sealed class AbilityDef { public string Name { get; set; } = ""; public int Level { get; set; } = 1; public float Cooldown { get; set; } public float Range { get; set; } public float Cost { get; set; } public float Damage { get; set; } public float Radius { get; set; } public string Kind { get; set; } = "damage"; public float Amount { get; set; } public float Duration { get; set; } public float Vent { get; set; } public string Icon { get; set; } = ""; public string Desc { get; set; } = ""; }
public sealed class AbilitiesFile { public Dictionary<string, ClassDef> Classes { get; set; } = new(); public Dictionary<string, AbilityDef> Abilities { get; set; } = new(); }

public sealed class ItemDef { public string Name { get; set; } = ""; public string Type { get; set; } = "junk"; public string Slot { get; set; } = ""; public string Class { get; set; } = ""; public int Power { get; set; } public int Armor { get; set; } public int Hp { get; set; } public int Heal { get; set; } public int Value { get; set; } public string Icon { get; set; } = ""; public string Desc { get; set; } = ""; }
public sealed class ItemsFile { public Dictionary<string, ItemDef> Items { get; set; } = new(); public Dictionary<string, List<string>> Vendors { get; set; } = new(); }

public sealed class LootEntry { public string Item { get; set; } = ""; public double Chance { get; set; } }
public sealed class MobDef { public string Name { get; set; } = ""; public string Model { get; set; } = ""; public int LevelMin { get; set; } public int LevelMax { get; set; } public int Hp { get; set; } public int Damage { get; set; } public float Speed { get; set; } public float Aggro { get; set; } public float AttackInterval { get; set; } public int Xp { get; set; } public float Respawn { get; set; } public bool Boss { get; set; } public List<LootEntry> Loot { get; set; } = new(); public int[] Gold { get; set; } = new[] { 0, 0 }; }
public sealed class MobsFile { public Dictionary<string, MobDef> Mobs { get; set; } = new(); }

public sealed class DialogueOption { public string Text { get; set; } = ""; public string? Next { get; set; } public string? Accept { get; set; } public string? Complete { get; set; } public string? Choice { get; set; } public bool Shop { get; set; } public string? Talk { get; set; } }
public sealed class DialogueNode { public string Text { get; set; } = ""; public List<DialogueOption> Options { get; set; } = new(); }
public sealed class DialogueEntry { public string When { get; set; } = "default"; public string Node { get; set; } = ""; }
public sealed class NpcDef { public string Name { get; set; } = ""; public string Title { get; set; } = ""; public string Model { get; set; } = ""; public float[] Pos { get; set; } = new float[2]; public float Facing { get; set; } public List<DialogueEntry> Dialogue { get; set; } = new(); public Dictionary<string, DialogueNode> Nodes { get; set; } = new(); }
public sealed class NpcsFile { public Dictionary<string, NpcDef> Npcs { get; set; } = new(); }

public sealed class QuestObjective { public string Type { get; set; } = "kill"; public string Target { get; set; } = ""; public int Count { get; set; } = 1; public string Text { get; set; } = ""; }
public sealed class RewardItem { public string Item { get; set; } = ""; public int Count { get; set; } = 1; }
public sealed class QuestReward { public int Xp { get; set; } public int Gold { get; set; } public Dictionary<string, List<RewardItem>> Items { get; set; } = new(); }
public sealed class QuestChoice { public int Gold { get; set; } public int Xp { get; set; } public string Text { get; set; } = ""; }
public sealed class QuestDef { public string Name { get; set; } = ""; public string Giver { get; set; } = ""; public string TurnIn { get; set; } = ""; public int MinLevel { get; set; } = 1; public List<string> Requires { get; set; } = new(); public string Summary { get; set; } = ""; public List<QuestObjective> Objectives { get; set; } = new(); public QuestReward Reward { get; set; } = new(); public Dictionary<string, QuestChoice>? Choices { get; set; } }
public sealed class QuestsFile { public Dictionary<string, QuestDef> Quests { get; set; } = new(); }

public sealed class LocationDef { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public float[] Pos { get; set; } = new float[2]; public float Radius { get; set; } }
public sealed class SpawnDef { public string Mob { get; set; } = ""; public float[] Center { get; set; } = new float[2]; public float Radius { get; set; } public int Count { get; set; } }
public sealed class PropDef { public string Model { get; set; } = ""; public float[] Pos { get; set; } = new float[2]; public float Rot { get; set; } }
public sealed class ZoneDef { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public float Bounds { get; set; } = 130; public float[] SpawnPoint { get; set; } = new float[2]; public float SafeRadius { get; set; } public List<LocationDef> Locations { get; set; } = new(); public List<SpawnDef> Spawns { get; set; } = new(); public List<PropDef> Props { get; set; } = new(); }

/// <summary>All game content, loaded from the content/*.json files. Shared by server and client.</summary>
public sealed class ContentDb
{
    static readonly JsonSerializerOptions Opts = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
    public Dictionary<string, ClassDef> Classes = new();
    public Dictionary<string, AbilityDef> Abilities = new();
    public Dictionary<string, ItemDef> Items = new();
    public Dictionary<string, List<string>> Vendors = new();
    public Dictionary<string, MobDef> Mobs = new();
    public Dictionary<string, NpcDef> Npcs = new();
    public Dictionary<string, QuestDef> Quests = new();
    public ZoneDef Zone = new();

    /// <summary>Load using a function that returns the JSON text of a named content file (e.g. "items.json").</summary>
    public static ContentDb Load(Func<string, string> readText)
    {
        T Get<T>(string f) => JsonSerializer.Deserialize<T>(readText(f), Opts)!;
        var db = new ContentDb();
        var ab = Get<AbilitiesFile>("abilities.json"); db.Classes = ab.Classes; db.Abilities = ab.Abilities;
        var it = Get<ItemsFile>("items.json"); db.Items = it.Items; db.Vendors = it.Vendors;
        db.Mobs = Get<MobsFile>("mobs.json").Mobs;
        db.Npcs = Get<NpcsFile>("npcs.json").Npcs;
        db.Quests = Get<QuestsFile>("quests.json").Quests;
        db.Zone = Get<ZoneDef>("zone.json");
        return db;
    }
    public static ContentDb LoadDir(string dir) => Load(f => File.ReadAllText(Path.Combine(dir, f)));

    public int ItemSellPrice(string item) => Items.TryGetValue(item, out var d) ? Math.Max(1, d.Value / 2) : 0;
    public int ItemBuyPrice(string item) => Items.TryGetValue(item, out var d) ? Math.Max(1, d.Value) : 0;
}
