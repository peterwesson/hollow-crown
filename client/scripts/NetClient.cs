using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Hollow.Shared;

namespace HollowClient;

/// <summary>TCP connection to the game server. Reads on a background thread; main thread drains <see cref="Inbox"/>.</summary>
public sealed class NetClient
{
    TcpClient? _tcp; NetworkStream? _ns; readonly object _wlock = new();
    public readonly ConcurrentQueue<Msg> Inbox = new();
    public volatile bool Connected;
    public string LastError = "";
    public double PingMs;

    public async Task<bool> ConnectAsync(string host, int port)
    {
        Disconnect();
        try
        {
            _tcp = new TcpClient { NoDelay = true };
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            await _tcp.ConnectAsync(host, port, cts.Token);
            _ns = _tcp.GetStream(); Connected = true;
            var t = new Thread(ReadLoop) { IsBackground = true, Name = "net-read" }; t.Start();
            Send(new Hello { Client = "godot" });
            return true;
        }
        catch (Exception ex) { LastError = ex is OperationCanceledException ? "Connection timed out." : ex.Message; Connected = false; return false; }
    }

    void ReadLoop()
    {
        try
        {
            while (Connected && _ns != null)
            {
                var m = NetCodec.ReadAsync(_ns, CancellationToken.None).GetAwaiter().GetResult();
                if (m == null) break;
                Inbox.Enqueue(m);
            }
        }
        catch (Exception ex) { LastError = ex.Message; }
        if (Connected) { Connected = false; Inbox.Enqueue(new AuthResult { Ok = false, Error = "Disconnected from server." }); }
    }

    public void Send(Msg m)
    {
        if (!Connected || _ns == null) return;
        try { var b = NetCodec.Encode(m); lock (_wlock) _ns.Write(b, 0, b.Length); }
        catch (Exception ex) { LastError = ex.Message; Connected = false; }
    }

    public void Disconnect()
    {
        Connected = false;
        try { _tcp?.Close(); } catch { }
        _tcp = null; _ns = null;
        while (Inbox.TryDequeue(out _)) { }
    }
}
