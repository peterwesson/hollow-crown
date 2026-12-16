using System.Net;
using System.Net.Sockets;
using Hollow.Shared;
using Hollow.Server;

string Arg(string name, string def) { for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1]; return Environment.GetEnvironmentVariable("HOLLOW_" + name.TrimStart('-').ToUpper()) ?? def; }

int port = int.Parse(Arg("--port", Const.DefaultPort.ToString()));
string contentDir = Arg("--content", FindContent());
string dbPath = Arg("--db", "data/hollow.db");
string motd = Arg("--motd", "The Ashfen is quiet. Too quiet.");

static string FindContent()
{
    foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "content", "zone.json"))) return Path.Combine(d.FullName, "content");
    return "content";
}

var server = new GameServer(port, contentDir, dbPath, motd);
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => cts.Cancel();
await server.RunAsync(cts.Token);
