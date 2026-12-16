using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Hollow.Shared;

namespace Hollow.Server;

public sealed class CharData
{
    public Dictionary<string, int> Inventory { get; set; } = new();
    public Dictionary<string, string> Equipment { get; set; } = new();
    public Dictionary<string, List<int>> Quests { get; set; } = new();
    public List<string> Completed { get; set; } = new();
    public List<string> Flags { get; set; } = new();
}
public sealed class CharRow { public long Id; public long AccountId; public string Name = ""; public string Class = ""; public string Race = ""; public int Level, Xp, Gold; public float X, Z; public CharData Data = new(); }

public sealed class Db : IDisposable
{
    readonly SqliteConnection _c; readonly object _lock = new();
    public Db(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path)); if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        _c = new SqliteConnection($"Data Source={path}"); _c.Open();
        Exec("PRAGMA journal_mode=WAL;");
        Exec(@"CREATE TABLE IF NOT EXISTS accounts(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT UNIQUE COLLATE NOCASE, salt BLOB, hash BLOB, created INTEGER);
               CREATE TABLE IF NOT EXISTS characters(id INTEGER PRIMARY KEY AUTOINCREMENT, account_id INTEGER UNIQUE, name TEXT UNIQUE COLLATE NOCASE, class TEXT, race TEXT, level INTEGER, xp INTEGER, gold INTEGER, x REAL, z REAL, data TEXT);");
    }
    void Exec(string sql) { using var cmd = _c.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery(); }

    static byte[] Hash(string pass, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(pass, salt, 100_000, HashAlgorithmName.SHA256, 32);

    public (bool ok, string err, long id) Register(string user, string pass)
    {
        lock (_lock)
        {
            using var chk = _c.CreateCommand(); chk.CommandText = "SELECT 1 FROM accounts WHERE name=$n"; chk.Parameters.AddWithValue("$n", user);
            if (chk.ExecuteScalar() != null) return (false, "That account name is taken.", 0);
            var salt = RandomNumberGenerator.GetBytes(16);
            using var cmd = _c.CreateCommand();
            cmd.CommandText = "INSERT INTO accounts(name,salt,hash,created) VALUES($n,$s,$h,$t); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$n", user); cmd.Parameters.AddWithValue("$s", salt); cmd.Parameters.AddWithValue("$h", Hash(pass, salt)); cmd.Parameters.AddWithValue("$t", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            return (true, "", (long)cmd.ExecuteScalar()!);
        }
    }
    public (bool ok, string err, long id) Login(string user, string pass)
    {
        lock (_lock)
        {
            using var cmd = _c.CreateCommand(); cmd.CommandText = "SELECT id,salt,hash FROM accounts WHERE name=$n"; cmd.Parameters.AddWithValue("$n", user);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return (false, "Unknown account or wrong password.", 0);
            var id = r.GetInt64(0); var salt = (byte[])r[1]; var hash = (byte[])r[2];
            return CryptographicOperations.FixedTimeEquals(hash, Hash(pass, salt)) ? (true, "", id) : (false, "Unknown account or wrong password.", 0);
        }
    }
    public CharRow? GetCharacter(long accountId)
    {
        lock (_lock)
        {
            using var cmd = _c.CreateCommand(); cmd.CommandText = "SELECT id,account_id,name,class,race,level,xp,gold,x,z,data FROM characters WHERE account_id=$a"; cmd.Parameters.AddWithValue("$a", accountId);
            using var r = cmd.ExecuteReader(); if (!r.Read()) return null;
            return new CharRow { Id = r.GetInt64(0), AccountId = r.GetInt64(1), Name = r.GetString(2), Class = r.GetString(3), Race = r.GetString(4), Level = r.GetInt32(5), Xp = r.GetInt32(6), Gold = r.GetInt32(7), X = (float)r.GetDouble(8), Z = (float)r.GetDouble(9),
                Data = JsonSerializer.Deserialize<CharData>(r.GetString(10)) ?? new CharData() };
        }
    }
    public (bool ok, string err) CreateCharacter(long accountId, string name, string cls, string race, float x, float z)
    {
        lock (_lock)
        {
            using var chk = _c.CreateCommand(); chk.CommandText = "SELECT 1 FROM characters WHERE name=$n OR account_id=$a"; chk.Parameters.AddWithValue("$n", name); chk.Parameters.AddWithValue("$a", accountId);
            if (chk.ExecuteScalar() != null) return (false, "That name is taken, or you already have a character.");
            using var cmd = _c.CreateCommand();
            cmd.CommandText = "INSERT INTO characters(account_id,name,class,race,level,xp,gold,x,z,data) VALUES($a,$n,$c,$r,1,0,0,$x,$z,$d)";
            cmd.Parameters.AddWithValue("$a", accountId); cmd.Parameters.AddWithValue("$n", name); cmd.Parameters.AddWithValue("$c", cls); cmd.Parameters.AddWithValue("$r", race);
            cmd.Parameters.AddWithValue("$x", x); cmd.Parameters.AddWithValue("$z", z);
            cmd.Parameters.AddWithValue("$d", JsonSerializer.Serialize(new CharData { Inventory = new() { ["hearth_bread"] = 2 } }));
            cmd.ExecuteNonQuery(); return (true, "");
        }
    }
    public void SaveCharacter(Player p)
    {
        var data = new CharData { Inventory = new(p.Inventory), Equipment = new(p.Equipment), Quests = p.Quests.ToDictionary(k => k.Key, v => new List<int>(v.Value)), Completed = p.Completed.ToList(), Flags = p.Flags.ToList() };
        lock (_lock)
        {
            using var cmd = _c.CreateCommand();
            cmd.CommandText = "UPDATE characters SET level=$l,xp=$xp,gold=$g,x=$x,z=$z,data=$d WHERE id=$id";
            cmd.Parameters.AddWithValue("$l", p.Level); cmd.Parameters.AddWithValue("$xp", p.Xp); cmd.Parameters.AddWithValue("$g", p.Gold);
            cmd.Parameters.AddWithValue("$x", p.X); cmd.Parameters.AddWithValue("$z", p.Z); cmd.Parameters.AddWithValue("$d", JsonSerializer.Serialize(data)); cmd.Parameters.AddWithValue("$id", p.CharId);
            cmd.ExecuteNonQuery();
        }
    }
    public void Dispose() { lock (_lock) _c.Dispose(); }
}
