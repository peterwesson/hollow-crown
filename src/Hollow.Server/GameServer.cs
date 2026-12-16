using System.Net;
using System.Net.Sockets;
using Hollow.Shared;

namespace Hollow.Server;

public sealed class GameServer
{
    public readonly ContentDb Content; public readonly Db Db; public readonly World World; public readonly string Motd; readonly int _port;
    readonly object _logLock = new();
    public GameServer(int port, string contentDir, string dbPath, string motd)
    {
        _port = port; Motd = motd; Content = ContentDb.LoadDir(contentDir); Db = new Db(dbPath);
        Log($"Content loaded from {Path.GetFullPath(contentDir)}");
        World = new World(Content, Db) { Log = Log };
    }
    public void Log(string s) { lock (_logLock) Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {s}"); }

    public async Task RunAsync(CancellationToken ct)
    {
        var listener = new TcpListener(IPAddress.Any, _port); listener.Start();
        Log($"Ashes of the Hollow Crown server listening on port {_port}");
        var worldThread = new Thread(() => World.Run(ct)) { Name = "world", IsBackground = false }; worldThread.Start();
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(ct);
                var s = new Session(client, this); Log($"{s.Remote} connected");
                _ = Task.Run(s.RunAsync);
            }
        }
        catch (OperationCanceledException) { }
        listener.Stop(); worldThread.Join(); Db.Dispose(); Log("Server stopped.");
    }
}
