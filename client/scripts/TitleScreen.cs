using System;
using Godot;
using Hollow.Shared;

namespace HollowClient;

public partial class TitleScreen : Control
{
    public Main M = null!;
    Label _status = null!;
    LineEdit _server = null!, _user = null!, _pass = null!, _name = null!;
    Control _loginBox = null!, _createBox = null!, _charBox = null!;
    OptionButton _class = null!, _race = null!;
    Label _blurb = null!, _charInfo = null!;
    Button _login = null!, _register = null!;
    string _selClass = "warden", _selRace = "dusk";
    Node3D? _previewModel; SubViewport _pv = null!; Node3D _pvRoot = null!;
    bool _busy; string? _pendingAuto; string? _autoUser, _autoPass;

    static StyleBoxFlat Panel(Color bg, Color border) { var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border }; sb.SetBorderWidthAll(2); sb.SetCornerRadiusAll(4); sb.SetContentMarginAll(18); return sb; }

    public override void _Ready()
    {
        Theme = UiTheme.Make(); SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var bg = new TextureRect { Texture = GD.Load<Texture2D>("res://assets/ui/title_bg.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(bg);

        var title = new Label { Text = "ASHES OF THE HOLLOW CROWN", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 46); title.AddThemeColorOverride("font_color", new Color("f2c27a")); title.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0)); title.AddThemeConstantOverride("outline_size", 10);
        title.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); title.OffsetTop = 28; title.OffsetBottom = 90; AddChild(title);
        var sub = new Label { Text = "The Ember burns. The dead remember.", HorizontalAlignment = HorizontalAlignment.Center };
        sub.AddThemeFontSizeOverride("font_size", 18); sub.AddThemeColorOverride("font_color", new Color("b9a8a0")); sub.AddThemeColorOverride("font_outline_color", Colors.Black); sub.AddThemeConstantOverride("outline_size", 6);
        sub.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); sub.OffsetTop = 92; sub.OffsetBottom = 120; AddChild(sub);

        var center = new CenterContainer(); center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); center.OffsetTop = 150; AddChild(center);
        var panel = new PanelContainer(); panel.AddThemeStyleboxOverride("panel", Panel(new Color(0.07f, 0.06f, 0.08f, 0.86f), new Color("5a4636"))); panel.CustomMinimumSize = new Vector2(480, 0); center.AddChild(panel);
        var vb = new VBoxContainer(); vb.AddThemeConstantOverride("separation", 10); panel.AddChild(vb);

        // login
        var lb = new VBoxContainer(); lb.AddThemeConstantOverride("separation", 8); _loginBox = lb; vb.AddChild(lb);
        lb.AddChild(new Label { Text = "Server" }); _server = new LineEdit { Text = M.Server }; lb.AddChild(_server);
        lb.AddChild(new Label { Text = "Account" }); _user = new LineEdit { PlaceholderText = "account name" }; lb.AddChild(_user);
        lb.AddChild(new Label { Text = "Password" }); _pass = new LineEdit { Secret = true, PlaceholderText = "password" }; lb.AddChild(_pass);
        var hb = new HBoxContainer(); hb.AddThemeConstantOverride("separation", 10); lb.AddChild(hb);
        _login = new Button { Text = "Log In", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38) }; _register = new Button { Text = "Create Account", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38) };
        hb.AddChild(_login); hb.AddChild(_register);
        _login.Pressed += () => Connect(false); _register.Pressed += () => Connect(true);
        _pass.TextSubmitted += _ => Connect(false);

        // character create
        var cb = new VBoxContainer(); cb.AddThemeConstantOverride("separation", 8); _createBox = cb; cb.Visible = false; vb.AddChild(cb);
        cb.AddChild(new Label { Text = "Create your Ashbound", HorizontalAlignment = HorizontalAlignment.Center });
        var pvc = new SubViewportContainer { Stretch = true, CustomMinimumSize = new Vector2(0, 220) }; cb.AddChild(pvc);
        _pv = new SubViewport { Size = new Vector2I(440, 220), TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa2X }; pvc.AddChild(_pv);
        _pvRoot = new Node3D(); _pv.AddChild(_pvRoot);
        var cam = new Camera3D { Position = new Vector3(0, 1.15f, 3.4f), Fov = 40 }; _pvRoot.AddChild(cam); cam.LookAt(new Vector3(0, 1.0f, 0));
        var light = new DirectionalLight3D { RotationDegrees = new Vector3(-30, 35, 0), LightColor = new Color("ffcf9a"), LightEnergy = 1.4f }; _pvRoot.AddChild(light);
        var env = new Godot.Environment { AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("6a5a7a"), AmbientLightEnergy = 0.9f, BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0, 0, 0, 0) };
        _pvRoot.AddChild(new WorldEnvironment { Environment = env });
        _name = new LineEdit { PlaceholderText = "Character name (3-14 letters)", MaxLength = 14 }; cb.AddChild(_name);
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10); cb.AddChild(row);
        _class = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill }; _race = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        int ci = 0; foreach (var (id, c) in M.Content.Classes) { _class.AddItem(c.Name); _class.SetItemMetadata(ci++, id); }
        _race.AddItem("Dusk-born (human)"); _race.SetItemMetadata(0, "dusk"); _race.AddItem("Karrow (stoneborn)"); _race.SetItemMetadata(1, "karrow");
        row.AddChild(_class); row.AddChild(_race);
        _blurb = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(440, 60) }; _blurb.AddThemeColorOverride("font_color", new Color("c9b8a8")); cb.AddChild(_blurb);
        var go = new Button { Text = "Awaken at the Hearthstone", CustomMinimumSize = new Vector2(0, 40) }; cb.AddChild(go);
        _class.ItemSelected += _ => RefreshPreview(); _race.ItemSelected += _ => RefreshPreview();
        go.Pressed += () => { Busy(true); M.Net.Send(new CreateCharacter { Name = _name.Text, Class = _selClass, Race = _selRace }); };

        // existing character
        var chb = new VBoxContainer(); chb.AddThemeConstantOverride("separation", 10); _charBox = chb; chb.Visible = false; vb.AddChild(chb);
        _charInfo = new Label { HorizontalAlignment = HorizontalAlignment.Center }; _charInfo.AddThemeFontSizeOverride("font_size", 22); chb.AddChild(_charInfo);
        var enter = new Button { Text = "Enter the Ashfen", CustomMinimumSize = new Vector2(0, 44) }; chb.AddChild(enter);
        var logout = new Button { Text = "Log Out" }; chb.AddChild(logout);
        enter.Pressed += () => { Busy(true); M.Net.Send(new EnterWorld()); };
        logout.Pressed += () => { M.Net.Disconnect(); _charBox.Visible = false; _loginBox.Visible = true; SetStatus("", false); };

        _status = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart }; _status.AddThemeColorOverride("font_color", new Color("e0b070")); vb.AddChild(_status);
        var ver = new Label { Text = "Ashes of the Hollow Crown  -  vertical slice  -  protocol v" + Const.ProtocolVersion, HorizontalAlignment = HorizontalAlignment.Center }; ver.AddThemeFontSizeOverride("font_size", 12); ver.AddThemeColorOverride("font_color", new Color("7a6e66"));
        ver.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); ver.OffsetTop = -28; AddChild(ver);
        RefreshPreview();
        _autoUser = M.AutoUser; _autoPass = M.AutoPass;
        if (_autoUser != null) _ = DoAutoLogin();
    }

    static string RandName() { var r = new Random(); var sb = new System.Text.StringBuilder("Auto"); for (int i = 0; i < 6; i++) sb.Append((char)('a' + r.Next(26))); return sb.ToString(); }
    public void AutoLogin(string u, string p) { _autoUser = u; _autoPass = p; }
    async System.Threading.Tasks.Task DoAutoLogin()
    {
        await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
        _user.Text = _autoUser!; _pass.Text = _autoPass!; Connect(true);
    }

    void RefreshPreview()
    {
        _selClass = (string)_class.GetItemMetadata(_class.Selected); _selRace = (string)_race.GetItemMetadata(_race.Selected);
        _blurb.Text = M.Content.Classes[_selClass].Blurb;
        _previewModel?.QueueFree();
        _previewModel = ModelLibrary.Instance($"player_{_selClass}_{_selRace}");
        if (_previewModel != null) { _pvRoot.AddChild(_previewModel); _previewModel.RotationDegrees = new Vector3(0, 160, 0); }
    }

    public override void _Process(double delta) { if (_previewModel != null && _createBox.Visible) _previewModel.RotateY((float)delta * 0.6f); }

    void Busy(bool b) { _busy = b; _login.Disabled = b; _register.Disabled = b; }
    public void SetStatus(string s, bool warn) { if (_status == null) return; _status.Text = s; _status.AddThemeColorOverride("font_color", warn ? new Color("e87a5a") : new Color("e0b070")); Busy(false); }

    async void Connect(bool register)
    {
        if (_busy) return;
        var parts = _server.Text.Trim().Split(':'); string host = parts[0]; int port = parts.Length > 1 && int.TryParse(parts[1], out var p) ? p : Const.DefaultPort;
        if (_user.Text.Length < 3 || _pass.Text.Length < 6) { SetStatus("Account name needs 3+ characters, password 6+.", true); return; }
        Busy(true); SetStatus("Connecting to " + host + ":" + port + "...", false); Busy(true);
        if (!await M.Net.ConnectAsync(host, port)) { SetStatus("Could not connect: " + M.Net.LastError, true); return; }
        M.Server = _server.Text.Trim(); M.SaveSettings();
        if (register) M.Net.Send(new Register { User = _user.Text, Pass = _pass.Text }); else M.Net.Send(new Login { User = _user.Text, Pass = _pass.Text });
    }

    public void OnMsg(Msg m)
    {
        if (m is AuthResult a)
        {
            Busy(false);
            if (!a.Ok) { if (_loginBox.Visible && !M.Net.Connected) { } SetStatus(a.Error, true); if (!M.Net.Connected) { _createBox.Visible = _charBox.Visible = false; _loginBox.Visible = true; } return; }
            _loginBox.Visible = false;
            if (a.Character == null) { _createBox.Visible = true; _charBox.Visible = false; SetStatus(a.Motd, false); if (_autoUser != null && !M.NoCreate) { _name.Text = RandName(); M.Net.Send(new CreateCharacter { Name = _name.Text, Class = _selClass, Race = _selRace }); } }
            else
            {
                _createBox.Visible = false; _charBox.Visible = true;
                _charInfo.Text = $"{a.Character.Name}\nLevel {a.Character.Level} {(a.Character.Race == "karrow" ? "Karrow" : "Dusk-born")} {M.Content.Classes[a.Character.Class].Name}";
                SetStatus(a.Motd, false);
                if (_autoUser != null) M.Net.Send(new EnterWorld());
            }
        }
    }
}
