using System;
using System.Linq;
using Godot;
using Hollow.Shared;

namespace HollowClient;

/// <summary>Top-level controller: title/login -> character creation -> world.</summary>
public partial class Main : Node
{
    public NetClient Net = new();
    public ContentDb Content = null!;
    public static Main I = null!;
    bool _viewer; TitleScreen? _title; GameWorld? _world; Hud? _hud;
    public string Server = "127.0.0.1:7777"; public string? AutoUser, AutoPass; public bool NoCreate; public float CamYaw = float.NaN, CamPitch = float.NaN, CamDist = float.NaN;
    public static readonly StandardMaterial3D VColMat = MakeVColMat();
    double _pingT, _clock; readonly System.Collections.Generic.List<(double t, string path)> _shots = new(); readonly System.Collections.Generic.List<(double t, string cmd)> _cmds = new();

    static StandardMaterial3D MakeVColMat() => new() { VertexColorUseAsAlbedo = true, Roughness = 1f, Metallic = 0f };

    public override void _Ready()
    {
        I = this;
        Content = ContentDb.Load(f => FileAccess.GetFileAsString("res://content/" + f));
        LoadSettings();
        var args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--server") Server = args[i + 1];
        for (int i = 0; i < args.Length - 2; i++) if (args[i] == "--autologin") { AutoUser = args[i + 1]; AutoPass = args[i + 2]; }
        for (int i = 0; i < args.Length; i++) { if (args[i] == "--nocreate") NoCreate = true; if (i + 1 < args.Length) { if (args[i] == "--camyaw") CamYaw = float.Parse(args[i + 1]); if (args[i] == "--campitch") CamPitch = float.Parse(args[i + 1]); if (args[i] == "--camdist") CamDist = float.Parse(args[i + 1]); } }
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--dump")
        {
            var inst = ModelLibrary.Instance(args[i + 1]); AddChild(inst!); void D(Node n, int d) { GD.Print(new string(' ', d * 2) + n.Name + " [" + n.GetClass() + "]" + (n is Skeleton3D sk ? " bones=" + sk.GetBoneCount() : "")); foreach (var c in n.GetChildren()) D(c, d + 1); }
            D(inst!, 0); GetTree().Quit(); return;
        }
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--view")
        {
            var vw = new ModelViewer { Names = args[i + 1].Split(',') };
            for (int j = 0; j < args.Length - 1; j++)
            {
                if (args[j] == "--anim") vw.Anim = args[j + 1]; if (args[j] == "--vspeed") vw.Speed = float.Parse(args[j + 1]);
                if (args[j] == "--vspacing") vw.Spacing = float.Parse(args[j + 1]);
                if (args[j] == "--vcam") { var p = args[j + 1].Split(','); vw.CamPos = new Vector3(float.Parse(p[0]), float.Parse(p[1]), float.Parse(p[2])); }
                if (args[j] == "--vlook") { var p = args[j + 1].Split(','); vw.Look_ = new Vector3(float.Parse(p[0]), float.Parse(p[1]), float.Parse(p[2])); }
            }
            AddChild(vw); _viewer = true;
        }
        if (!_viewer) ShowTitle();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--cmd") foreach (var part in args[i + 1].Split(';')) { var kv = part.Split('@', 2); _cmds.Add((double.Parse(kv[0]), kv[1])); }
        // test hooks: --screenshot t:path[,t:path]  and  --autologin user pass
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--screenshot") foreach (var part in args[i + 1].Split(',')) { var kv = part.Split(':', 2); _shots.Add((double.Parse(kv[0]), kv[1])); }
    }

    void RunCmd(string c)
    {
        if (_world == null || _hud == null) return;
        var p = c.Split(':');
        switch (p[0])
        {
            case "walk": _world.ForcedDir = new Vector2(float.Parse(p[1]), float.Parse(p[2])); _world.ForcedUntil = _world.Time + double.Parse(p[3]); break;
            case "interact": _hud.TryInteract(); break;
            case "inv": _hud.ToggleInventory(); break;
            case "quests": _hud.ToggleQuests(); break;
            case "tab": _world.SetTarget(0); _hud.UseSlot(-1); break;
            case "choice": Net.Send(new DialogueChoice { Index = int.Parse(p[1]) }); break;
            case "slot": _hud.UseSlot(int.Parse(p[1])); break;
            case "target": { var me = _world.SelfView; var v = _world.Views.Values.Where(e => e.S.Kind == EntityKind.Mob && !e.S.Dead).OrderBy(e => e.Position.DistanceTo(me!.Position)).FirstOrDefault(); if (v != null) _world.SetTarget(v.Id); break; }
        }
    }

    void LoadSettings()
    {
        var cfg = new ConfigFile();
        if (cfg.Load("user://settings.cfg") == Error.Ok) Server = (string)cfg.GetValue("net", "server", Server);
    }
    public void SaveSettings()
    {
        var cfg = new ConfigFile(); cfg.SetValue("net", "server", Server); cfg.Save("user://settings.cfg");
    }

    public void ShowTitle(string? message = null)
    {
        GD.Print("ShowTitle: " + (message ?? "(none)") + "  netErr=" + Net.LastError);
        _world?.QueueFree(); _hud?.QueueFree(); _world = null; _hud = null; _title?.QueueFree();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _title = new TitleScreen { M = this }; AddChild(_title);
        if (message != null) _title.SetStatus(message, true);
    }

    public void EnterWorld(int selfId)
    {
        _title?.QueueFree(); _title = null;
        _world = new GameWorld { M = this, SelfId = selfId }; AddChild(_world);
        _hud = new Hud { M = this, World = _world }; AddChild(_hud);
        _world.Hud = _hud;
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        for (int i = _cmds.Count - 1; i >= 0; i--) if (_clock >= _cmds[i].t) { RunCmd(_cmds[i].cmd); _cmds.RemoveAt(i); }
        for (int i = _shots.Count - 1; i >= 0; i--) if (_clock >= _shots[i].t) { var img = GetViewport().GetTexture().GetImage(); img.SavePng(_shots[i].path); GD.Print("screenshot " + _shots[i].path); _shots.RemoveAt(i); if (_shots.Count == 0) GetTree().Quit(); }
        while (Net.Inbox.TryDequeue(out var m))
        {
            switch (m)
            {
                case WorldInit wi when _world == null: EnterWorld(wi.SelfId); break;
                case AuthResult ar when !ar.Ok && _world != null: ShowTitle(ar.Error); break;
                case Pong pg: Net.PingMs = (double)((long)Time.GetTicksMsec() - pg.Stamp); break;
                default:
                    if (_world != null) { _world.OnMsg(m); _hud?.OnMsg(m); }
                    else _title?.OnMsg(m);
                    break;
            }
        }
        if (_world != null && Net.Connected)
        {
            _pingT += delta; if (_pingT > 3) { _pingT = 0; Net.Send(new Ping { Stamp = (long)Time.GetTicksMsec() }); }
        }
        else if (_world != null && !Net.Connected) ShowTitle("Lost connection to the server.");
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) { Net.Disconnect(); }
    }
}
