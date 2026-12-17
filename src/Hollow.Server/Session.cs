using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Hollow.Shared;

namespace Hollow.Server;

public sealed class Session
{
    readonly TcpClient _tcp; readonly GameServer _srv; readonly NetworkStream _ns;
    readonly Channel<Msg> _out = Channel.CreateBounded<Msg>(new BoundedChannelOptions(2000) { FullMode = BoundedChannelFullMode.DropOldest });
    readonly CancellationTokenSource _cts = new();
    long _account; Player? _player; bool _kicked; string _user = "";
    public string Remote;
    public Session(TcpClient c, GameServer s) { _tcp = c; _srv = s; _ns = c.GetStream(); Remote = c.Client.RemoteEndPoint?.ToString() ?? "?"; c.NoDelay = true; }

    public void Send(Msg m) => _out.Writer.TryWrite(m);
    public void Kick(string why) { _kicked = true; Send(new AuthResult { Ok = false, Error = why }); _ = Task.Run(async () => { await Task.Delay(300); Close(); }); }
    void Close() { try { _cts.Cancel(); _tcp.Close(); } catch { } }

    public async Task RunAsync()
    {
        var writer = Task.Run(WriteLoop);
        try
        {
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            while (!_cts.IsCancellationRequested)
            {
                idle.CancelAfter(TimeSpan.FromSeconds(int.TryParse(Environment.GetEnvironmentVariable("HOLLOW_IDLE_SECS"), out var isec) ? isec : 45));
                Msg? m;
                try { m = await NetCodec.ReadAsync(_ns, idle.Token); } catch (OperationCanceledException) { break; }
                if (m == null) break;
                idle.CancelAfter(Timeout.InfiniteTimeSpan);
                await HandleAsync(m);
            }
        }
        catch (Exception ex) { _srv.Log($"{Remote} session error: {ex.GetType().Name}: {ex.Message}"); }
        finally
        {
            if (_player != null) _srv.World.Leave(_player);
            Close(); _out.Writer.TryComplete(); try { await writer; } catch { }
            _srv.Log($"{Remote} disconnected{(_user != "" ? " (" + _user + ")" : "")}");
        }
    }

    async Task WriteLoop()
    {
        try { await foreach (var m in _out.Reader.ReadAllAsync(_cts.Token)) { var b = NetCodec.Encode(m); await _ns.WriteAsync(b, _cts.Token); } }
        catch { }
    }

    static readonly Regex UserRx = new("^[A-Za-z0-9_]{3,20}$", RegexOptions.Compiled);
    static readonly Regex NameRx = new("^[A-Za-z]{3,14}$", RegexOptions.Compiled);

    async Task HandleAsync(Msg m)
    {
        if (_player != null) { var pl = _player; _srv.World.Post(() => _srv.World.Handle(pl, m)); return; }
        switch (m)
        {
            case Hello h:
                if (h.Version != Const.ProtocolVersion) Kick($"Client version mismatch (server {Const.ProtocolVersion}, client {h.Version}). Please update."); break;
            case Register r:
                if (!UserRx.IsMatch(r.User ?? "")) { Send(new AuthResult { Error = "Account names are 3-20 letters, digits or underscores." }); break; }
                if ((r.Pass ?? "").Length < 6 || r.Pass!.Length > 100) { Send(new AuthResult { Error = "Passwords must be at least 6 characters." }); break; }
                var (ok, err, id) = await Task.Run(() => _srv.Db.Register(r.User, r.Pass));
                if (!ok) { Send(new AuthResult { Error = err }); break; }
                await FinishAuth(id, r.User); break;
            case Login l:
                var (ok2, err2, id2) = await Task.Run(() => _srv.Db.Login(l.User ?? "", l.Pass ?? ""));
                if (!ok2) { await Task.Delay(600); Send(new AuthResult { Error = err2 }); break; }
                await FinishAuth(id2, l.User!); break;
            case CreateCharacter cc:
                if (_account == 0) break;
                if (!NameRx.IsMatch(cc.Name ?? "")) { Send(new AuthResult { Error = "Character names are 3-14 letters." }); break; }
                if (!_srv.Content.Classes.ContainsKey(cc.Class) || (cc.Race != "dusk" && cc.Race != "karrow")) { Send(new AuthResult { Error = "Invalid class or race." }); break; }
                string nm = char.ToUpper(cc.Name[0]) + cc.Name[1..].ToLower();
                var (ok3, err3) = await Task.Run(() => _srv.Db.CreateCharacter(_account, nm, cc.Class, cc.Race, _srv.Content.Zone.SpawnPoint[0], _srv.Content.Zone.SpawnPoint[1]));
                if (!ok3) { Send(new AuthResult { Error = err3 }); break; }
                await FinishAuth(_account, _user); break;
            case EnterWorld:
                if (_account == 0) break;
                var row = await Task.Run(() => _srv.Db.GetCharacter(_account)); if (row == null) break;
                var tcs = new TaskCompletionSource<Player?>();
                _srv.World.Join(this, row, p => tcs.TrySetResult(p));
                _player = await tcs.Task; break;
            case Ping pg: Send(new Pong { Stamp = pg.Stamp }); break;
        }
    }

    async Task FinishAuth(long account, string user)
    {
        _account = account; _user = user;
        var row = await Task.Run(() => _srv.Db.GetCharacter(account));
        Send(new AuthResult { Ok = true, Motd = _srv.Motd, Character = row == null ? null : new CharacterSummary { Name = row.Name, Class = row.Class, Race = row.Race, Level = row.Level } });
        _srv.Log($"{Remote} authenticated as {user}");
    }
}
