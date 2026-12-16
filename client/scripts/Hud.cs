using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Hollow.Shared;

namespace HollowClient;

/// <summary>Custom-drawn bar with centred text.</summary>
public partial class Bar : Control
{
    public float Value, Max = 1; public Color Fill = Colors.Red, Back = new Color(0.08f, 0.06f, 0.07f, 0.9f); public string Text = "";
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Back); float f = Max > 0 ? Mathf.Clamp(Value / Max, 0, 1) : 0;
        DrawRect(new Rect2(1, 1, (Size.X - 2) * f, Size.Y - 2), Fill); DrawRect(new Rect2(1, 1, (Size.X - 2) * f, (Size.Y - 2) * 0.4f), new Color(1, 1, 1, 0.12f));
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.9f), false, 1.5f);
        if (Text != "") { var font = ThemeDB.FallbackFont; int fs = (int)Mathf.Min(14, Size.Y - 2); var ts = font.GetStringSize(Text, HorizontalAlignment.Left, -1, fs); DrawString(font, new Vector2((Size.X - ts.X) / 2, (Size.Y + ts.Y * 0.6f) / 2), Text, HorizontalAlignment.Left, -1, fs, Colors.White); }
    }
}

/// <summary>Hotbar slot: icon + hotkey + cooldown sweep.</summary>
public partial class Slot : Control
{
    public Texture2D? Icon; public string Key = ""; public float Cd, CdMax = 1; public bool Locked; public string LockText = ""; public int Count; public bool Dim; public string Title = "";
    public Action? OnClick;
    public override void _Ready() { CustomMinimumSize = new Vector2(52, 52); MouseFilter = MouseFilterEnum.Stop; }
    public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) OnClick?.Invoke(); }
    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size); DrawRect(r, new Color(0.05f, 0.04f, 0.05f, 0.92f));
        if (Icon != null) DrawTextureRect(Icon, new Rect2(3, 3, Size.X - 6, Size.Y - 6), false, Locked || Dim ? new Color(0.45f, 0.45f, 0.45f) : Colors.White);
        if (Cd > 0.01f)
        {
            float f = Mathf.Clamp(Cd / MathF.Max(0.1f, CdMax), 0, 1); DrawRect(new Rect2(3, 3 + (Size.Y - 6) * (1 - f), Size.X - 6, (Size.Y - 6) * f), new Color(0, 0, 0, 0.62f));
            var font = ThemeDB.FallbackFont; string t = Cd >= 10 ? ((int)Cd).ToString() : Cd.ToString("0.0"); var ts = font.GetStringSize(t, HorizontalAlignment.Left, -1, 18);
            DrawString(font, new Vector2((Size.X - ts.X) / 2, Size.Y / 2 + 6), t, HorizontalAlignment.Left, -1, 18, Colors.White);
        }
        DrawRect(r, Locked ? new Color("3a3030") : new Color("8a6a40"), false, 2f);
        var f2 = ThemeDB.FallbackFont;
        if (Key != "") DrawString(f2, new Vector2(5, 14), Key, HorizontalAlignment.Left, -1, 12, new Color("ffe9b8"));
        if (Count > 1) DrawString(f2, new Vector2(Size.X - 20, Size.Y - 5), Count.ToString(), HorizontalAlignment.Left, -1, 13, Colors.White);
        if (Locked) DrawString(f2, new Vector2(5, Size.Y - 6), LockText, HorizontalAlignment.Left, -1, 12, new Color("ff9a7a"));
    }
}

/// <summary>Full-screen overlay for nameplates, floating text, minimap and notices.</summary>
public partial class Overlay : Control
{
    public Hud H = null!;
    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta) => QueueRedraw();
    public override void _Draw() => H.DrawOverlay(this);
}

public partial class Hud : CanvasLayer
{
    public Main M = null!; public GameWorld World = null!;
    Overlay _ov = null!; Control _root = null!;
    Bar _hp = null!, _res = null!, _xp = null!, _thp = null!; Label _pname = null!, _tname = null!, _gold = null!, _loc = null!, _fps = null!;
    Control _targetFrame = null!;
    readonly Slot[] _slots = new Slot[5]; readonly string?[] _slotAbility = new string?[5];
    RichTextLabel _chat = null!, _tracker = null!; LineEdit _chatIn = null!;
    PanelContainer _dlg = null!; RichTextLabel _dlgText = null!; VBoxContainer _dlgOpts = null!, _shopList = null!; Label _dlgName = null!;
    PanelContainer _inv = null!, _qlog = null!, _death = null!, _menu = null!;
    GridContainer _bag = null!; VBoxContainer _equipBox = null!, _qlogList = null!; Label _stats = null!;
    Button _respawn = null!;
    public bool ChatFocused => _chatIn != null && _chatIn.HasFocus();
    bool _shopOpen; int _dlgNpc;
    readonly Dictionary<string, double> _cdUntil = new(); double _gcdUntil; double _now;
    readonly List<(string text, NoticeKind kind, double t)> _notices = new();
    readonly List<(Vector3 pos, string text, Color col, double t, float dx, int size)> _floats = new();
    readonly Dictionary<string, Texture2D?> _icons = new();
    double _deathAt = -1; bool _invDirty = true, _qDirty = true;

    Texture2D? Icon(string name) { if (!_icons.TryGetValue(name, out var t)) { var p = $"res://assets/ui/{name}.png"; t = ResourceLoader.Exists(p) ? GD.Load<Texture2D>(p) : null; _icons[name] = t; } return t; }
    ContentDb C => M.Content;

    // ============ build ============
    public override void _Ready()
    {
        Layer = 10;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiTheme.Make() }; _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); AddChild(_root);
        _ov = new Overlay { H = this }; _root.AddChild(_ov);
        BuildFrames(); BuildHotbar(); BuildChat(); BuildTracker(); BuildDialogue(); BuildInventory(); BuildQuestLog(); BuildDeath(); BuildMenu();
        AddSystem("Welcome. WASD to move, right-mouse to turn the camera, click to target, 1-4 for abilities, F to talk, I bag, L quests.");
    }

    PanelContainer MakePanel(Vector2 size, Control.LayoutPreset preset, Vector2 offset)
    {
        var p = new PanelContainer { CustomMinimumSize = size }; p.SetAnchorsAndOffsetsPreset(preset); p.Position += offset; _root.AddChild(p); return p;
    }

    void BuildFrames()
    {
        var pf = new PanelContainer { Position = new Vector2(12, 12), CustomMinimumSize = new Vector2(250, 0) }; _root.AddChild(pf);
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 3); pf.AddChild(v);
        _pname = new Label { Text = "" }; _pname.AddThemeColorOverride("font_color", UiTheme.Gold); v.AddChild(_pname);
        _hp = new Bar { CustomMinimumSize = new Vector2(0, 18), Fill = new Color("a83a30") }; v.AddChild(_hp);
        _res = new Bar { CustomMinimumSize = new Vector2(0, 12), Fill = new Color("c97a2a") }; v.AddChild(_res);
        _gold = new Label { Text = "" }; _gold.AddThemeFontSizeOverride("font_size", 13); _gold.AddThemeColorOverride("font_color", new Color("d9b85a")); v.AddChild(_gold);

        var tf = new PanelContainer { Position = new Vector2(276, 12), CustomMinimumSize = new Vector2(230, 0), Visible = false }; _root.AddChild(tf); _targetFrame = tf;
        var tv = new VBoxContainer(); tv.AddThemeConstantOverride("separation", 3); tf.AddChild(tv);
        _tname = new Label(); tv.AddChild(_tname); _thp = new Bar { CustomMinimumSize = new Vector2(0, 16), Fill = new Color("a83a30") }; tv.AddChild(_thp);

        _xp = new Bar { Fill = new Color("7a4aa8"), CustomMinimumSize = new Vector2(380, 8) }; _xp.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom); _xp.Position = new Vector2(-190, -14); _root.AddChild(_xp);
        _loc = new Label { HorizontalAlignment = HorizontalAlignment.Right }; _loc.AddThemeColorOverride("font_color", UiTheme.Parchment); _loc.AddThemeColorOverride("font_outline_color", Colors.Black); _loc.AddThemeConstantOverride("outline_size", 5); _loc.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight); _loc.Position = new Vector2(-232, 168); _loc.CustomMinimumSize = new Vector2(220, 20); _root.AddChild(_loc);
        _fps = new Label { HorizontalAlignment = HorizontalAlignment.Right }; _fps.AddThemeFontSizeOverride("font_size", 11); _fps.AddThemeColorOverride("font_color", new Color("7a6e66")); _fps.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight); _fps.Position = new Vector2(-170, -24); _fps.CustomMinimumSize = new Vector2(160, 16); _root.AddChild(_fps);
    }

    void BuildHotbar()
    {
        var hb = new HBoxContainer(); hb.AddThemeConstantOverride("separation", 6); hb.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom); hb.Position = new Vector2(-170, -80); _root.AddChild(hb);
        for (int i = 0; i < 5; i++) { int idx = i; var s = new Slot { Key = (i + 1).ToString(), OnClick = () => UseSlot(idx) }; _slots[i] = s; hb.AddChild(s); }
    }

    void BuildChat()
    {
        var p = new PanelContainer { Position = new Vector2(12, 0) }; p.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft); p.Position = new Vector2(12, -228); p.CustomMinimumSize = new Vector2(430, 216); _root.AddChild(p);
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.04f, 0.04f, 0.05f, 0.55f), new Color("3a3030"), 1, 3, 6));
        var v = new VBoxContainer(); p.AddChild(v);
        _chat = new RichTextLabel { BbcodeEnabled = true, ScrollFollowing = true, SizeFlagsVertical = Control.SizeFlags.ExpandFill, SelectionEnabled = false, MouseFilter = Control.MouseFilterEnum.Ignore }; _chat.AddThemeFontSizeOverride("normal_font_size", 14); v.AddChild(_chat);
        _chatIn = new LineEdit { PlaceholderText = "Press Enter to chat  (/z zone, /w name msg)", MaxLength = Const.MaxChat }; v.AddChild(_chatIn);
        _chatIn.TextSubmitted += SubmitChat; _chatIn.FocusExited += () => { };
    }

    void BuildTracker()
    {
        var p = new PanelContainer { CustomMinimumSize = new Vector2(250, 0) }; p.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight); p.Position = new Vector2(-262, 200); _root.AddChild(p);
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.04f, 0.04f, 0.05f, 0.5f), new Color("3a3030"), 1, 3, 8)); p.MouseFilter = Control.MouseFilterEnum.Ignore;
        _tracker = new RichTextLabel { BbcodeEnabled = true, FitContent = true, MouseFilter = Control.MouseFilterEnum.Ignore, ScrollActive = false }; _tracker.AddThemeFontSizeOverride("normal_font_size", 13); p.AddChild(_tracker);
    }

    void BuildDialogue()
    {
        _dlg = new PanelContainer { CustomMinimumSize = new Vector2(660, 0), Visible = false }; _dlg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom); _dlg.Position = new Vector2(-330, -420); _root.AddChild(_dlg);
        _dlg.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.07f, 0.055f, 0.06f, 0.96f), new Color("8a6a40"), 2, 4, 14));
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 8); _dlg.AddChild(v);
        _dlgName = new Label(); _dlgName.AddThemeFontSizeOverride("font_size", 22); _dlgName.AddThemeColorOverride("font_color", UiTheme.Gold); v.AddChild(_dlgName);
        _dlgText = new RichTextLabel { BbcodeEnabled = true, FitContent = true, CustomMinimumSize = new Vector2(620, 60) }; _dlgText.AddThemeFontSizeOverride("normal_font_size", 16); v.AddChild(_dlgText);
        _shopList = new VBoxContainer(); _shopList.AddThemeConstantOverride("separation", 4); v.AddChild(_shopList);
        _dlgOpts = new VBoxContainer(); _dlgOpts.AddThemeConstantOverride("separation", 5); v.AddChild(_dlgOpts);
    }

    void BuildInventory()
    {
        _inv = new PanelContainer { CustomMinimumSize = new Vector2(330, 0), Visible = false }; _inv.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterLeft); _inv.Position = new Vector2(12, -300); _root.AddChild(_inv);
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 6); _inv.AddChild(v);
        var t = new Label { Text = "Character" }; t.AddThemeColorOverride("font_color", UiTheme.Gold); t.AddThemeFontSizeOverride("font_size", 20); v.AddChild(t);
        _stats = new Label(); _stats.AddThemeFontSizeOverride("font_size", 13); v.AddChild(_stats);
        v.AddChild(new Label { Text = "Equipment" }); _equipBox = new VBoxContainer(); v.AddChild(_equipBox);
        v.AddChild(new Label { Text = "Bag   (click: use / equip; sell when trading)" }); _bag = new GridContainer { Columns = 5 }; _bag.AddThemeConstantOverride("h_separation", 5); _bag.AddThemeConstantOverride("v_separation", 5); v.AddChild(_bag);
    }

    void BuildQuestLog()
    {
        _qlog = new PanelContainer { CustomMinimumSize = new Vector2(440, 0), Visible = false }; _qlog.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); _qlog.Position = new Vector2(-220, -240); _root.AddChild(_qlog);
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 6); _qlog.AddChild(v);
        var t = new Label { Text = "Quest Log" }; t.AddThemeColorOverride("font_color", UiTheme.Gold); t.AddThemeFontSizeOverride("font_size", 20); v.AddChild(t);
        _qlogList = new VBoxContainer(); _qlogList.AddThemeConstantOverride("separation", 10); v.AddChild(_qlogList);
    }

    void BuildDeath()
    {
        _death = new PanelContainer { CustomMinimumSize = new Vector2(380, 0), Visible = false }; _death.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); _death.Position = new Vector2(-190, -120); _root.AddChild(_death);
        _death.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.12f, 0.03f, 0.03f, 0.92f), new Color("a83a30"), 2, 4, 18));
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 10); _death.AddChild(v);
        var l = new Label { Text = "You have fallen.", HorizontalAlignment = HorizontalAlignment.Center }; l.AddThemeFontSizeOverride("font_size", 26); l.AddThemeColorOverride("font_color", new Color("e87a6a")); v.AddChild(l);
        var s = new Label { Text = "The Ember is not finished with you.", HorizontalAlignment = HorizontalAlignment.Center }; s.AddThemeColorOverride("font_color", UiTheme.Dim); v.AddChild(s);
        _respawn = new Button { Text = "Wake at the Hearthstone", CustomMinimumSize = new Vector2(0, 40) }; _respawn.Pressed += () => M.Net.Send(new RespawnRequest()); v.AddChild(_respawn);
    }

    void BuildMenu()
    {
        _menu = new PanelContainer { CustomMinimumSize = new Vector2(280, 0), Visible = false }; _menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); _menu.Position = new Vector2(-140, -100); _root.AddChild(_menu);
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 8); _menu.AddChild(v);
        var t = new Label { Text = "Menu", HorizontalAlignment = HorizontalAlignment.Center }; t.AddThemeColorOverride("font_color", UiTheme.Gold); v.AddChild(t);
        var r = new Button { Text = "Resume" }; r.Pressed += () => _menu.Visible = false; v.AddChild(r);
        var lo = new Button { Text = "Log Out" }; lo.Pressed += () => { M.Net.Disconnect(); M.ShowTitle(); }; v.AddChild(lo);
        var q = new Button { Text = "Quit Game" }; q.Pressed += () => { M.Net.Disconnect(); GetTree().Quit(); }; v.AddChild(q);
    }

    // ============ actions ============
    public void Escape()
    {
        if (_chatIn.HasFocus()) { _chatIn.ReleaseFocus(); return; }
        if (_dlg.Visible) { M.Net.Send(new DialogueClose()); CloseDialogue(); return; }
        if (_inv.Visible) { _inv.Visible = false; return; }
        if (_qlog.Visible) { _qlog.Visible = false; return; }
        _menu.Visible = !_menu.Visible;
    }
    public void ToggleInventory() { _inv.Visible = !_inv.Visible; _invDirty = true; }
    public void ToggleQuests() { _qlog.Visible = !_qlog.Visible; _qDirty = true; }
    public void FocusChat(string prefill = "") { _chatIn.GrabFocus(); if (prefill != "") { _chatIn.Text = prefill; _chatIn.CaretColumn = prefill.Length; } }

    public void UseSlot(int i)
    {
        if (!World.HasSelf || World.Self.Dead) return;
        if (i < 0) return;
        if (i < 4) { var a = _slotAbility[i]; if (a != null) M.Net.Send(new UseAbility { Ability = a }); }
        else if (World.Self.Inventory.Any(s => s.Item == "hearth_bread")) M.Net.Send(new UseItem { Item = "hearth_bread" });
    }

    public void TryInteract()
    {
        var me = World.SelfView; if (me == null || World.Self.Dead) return;
        EntityView? npc = World.TargetView is { S.Kind: EntityKind.Npc } tv ? tv : null;
        if (npc == null) npc = World.Views.Values.Where(v => v.S.Kind == EntityKind.Npc && v.Position.DistanceTo(me.Position) < 6).OrderBy(v => v.Position.DistanceTo(me.Position)).FirstOrDefault();
        if (npc == null) { AddSystem("There is no one close enough to talk to."); return; }
        if (npc.Position.DistanceTo(me.Position) > 6.5f) { AddSystem($"You are too far from {npc.S.Name}."); return; }
        World.SetTarget(npc.Id); M.Net.Send(new Interact { NpcId = npc.Id });
    }

    void SubmitChat(string text)
    {
        _chatIn.Text = ""; _chatIn.ReleaseFocus(); text = text.Trim(); if (text == "") return;
        var ch = ChatChannel.Say; string to = "";
        if (text.StartsWith("/z ")) { ch = ChatChannel.Zone; text = text[3..]; }
        else if (text.StartsWith("/s ")) { text = text[3..]; }
        else if (text.StartsWith("/w ") || text.StartsWith("/t ")) { var parts = text[3..].Split(' ', 2); if (parts.Length < 2) return; ch = ChatChannel.Whisper; to = parts[0]; text = parts[1]; }
        M.Net.Send(new ChatSend { Channel = ch, Text = text, To = to });
    }

    void CloseDialogue() { _dlg.Visible = false; _shopOpen = false; }

    // ============ messages ============
    static string Esc(string s) => s.Replace("[", "[lb]");
    void AddChat(string bb) { _chat.AppendText(bb + "\n"); }
    void AddSystem(string s) => AddChat($"[color=#c9b070]{Esc(s)}[/color]");
    public void OnMsg(Msg m)
    {
        switch (m)
        {
            case ChatRecv c:
                switch (c.Channel)
                {
                    case ChatChannel.Say: AddChat($"[color=#e8e0d0]{Esc(c.From)} says: {Esc(c.Text)}[/color]"); break;
                    case ChatChannel.Zone: AddChat($"[color=#ffa860][Zone] {Esc(c.From)}: {Esc(c.Text)}[/color]"); break;
                    case ChatChannel.Whisper: AddChat($"[color=#e88ad8][{Esc(c.From)}] {Esc(c.Text)}[/color]"); break;
                    default: AddSystem(c.Text); break;
                }
                break;
            case Notice n: _notices.Add((n.Text, n.Kind, _now)); AddChat($"[color=#{NoticeColor(n.Kind).ToHtml(false)}]{Esc(n.Text)}[/color]"); if (n.Kind == NoticeKind.LevelUp) _invDirty = true; break;
            case DialogueOpen d: ShowDialogue(d); break;
            case DialogueClose: CloseDialogue(); break;
            case SelfState: _invDirty = true; _qDirty = true; SyncCooldowns(); break;
            case CombatEvent ce: AddFloat(ce); break;
        }
    }

    static Color NoticeColor(NoticeKind k) => k switch { NoticeKind.Loot => new Color("e8c85a"), NoticeKind.Xp => new Color("b08aff"), NoticeKind.Quest => new Color("7ad0ff"), NoticeKind.Warning => new Color("ff8a7a"), NoticeKind.LevelUp => new Color("ffe070"), _ => new Color("d0c8b8") };

    void SyncCooldowns()
    {
        var s = World.Self; foreach (var (k, v) in s.Cooldowns) { if (k == "_gcd") _gcdUntil = _now + v; else _cdUntil[k] = _now + v; }
    }

    void AddFloat(CombatEvent ce)
    {
        if (!World.Views.TryGetValue(ce.Target, out var tv)) return;
        bool mine = ce.Source == World.SelfId, onMe = ce.Target == World.SelfId; if (!mine && !onMe) return;
        string text; Color col; int size = 20;
        switch (ce.Kind)
        {
            case CombatKind.Damage: text = ce.Amount.ToString(); col = onMe ? new Color("ff5a4a") : new Color("ffe9a8"); size = onMe ? 22 : (ce.Ability == "auto" ? 18 : 24); break;
            case CombatKind.Heal: text = "+" + ce.Amount; col = new Color("6aff8a"); break;
            case CombatKind.Absorb: text = $"({ce.Amount} absorbed)"; col = new Color("b8b8d0"); size = 15; break;
            case CombatKind.Stun: text = "Stunned"; col = new Color("ffd060"); break;
            default: text = "Miss"; col = Colors.Gray; break;
        }
        _floats.Add((tv.GlobalPosition + Vector3.Up * tv.Height, text, col, _now, (float)GD.RandRange(-18, 18), size));
    }

    // ============ dialogue / shop ============
    void ShowDialogue(DialogueOpen d)
    {
        _dlg.Visible = true; _dlgNpc = d.NpcId; _dlgName.Text = d.NpcName + (d.NpcTitle != "" ? $"   [{d.NpcTitle}]" : "");
        _dlgText.Text = ""; _dlgText.AppendText(Esc(d.Text).Replace("\n", "\n"));
        foreach (var c in _dlgOpts.GetChildren()) c.QueueFree(); foreach (var c in _shopList.GetChildren()) c.QueueFree();
        _shopOpen = d.Shop != null; _inv.Visible = _shopOpen || _inv.Visible; if (_shopOpen) _invDirty = true;
        if (d.Shop != null)
            foreach (var e in d.Shop)
            {
                var def = C.Items[e.Item]; var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8);
                row.AddChild(new TextureRect { Texture = Icon(def.Icon), CustomMinimumSize = new Vector2(32, 32), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect });
                var nm = new Label { Text = def.Name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, TooltipText = ItemTip(e.Item) }; nm.MouseFilter = Control.MouseFilterEnum.Stop; row.AddChild(nm);
                row.AddChild(new Label { Text = e.Price + " gold" }); var buy = new Button { Text = "Buy" }; string item = e.Item; buy.Pressed += () => M.Net.Send(new ShopBuy { Item = item }); row.AddChild(buy); _shopList.AddChild(row);
            }
        for (int i = 0; i < d.Options.Count; i++)
        {
            int idx = i; var b = new Button { Text = $"{i + 1}.  {d.Options[i]}", Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 32) }; b.Pressed += () => M.Net.Send(new DialogueChoice { Index = idx }); _dlgOpts.AddChild(b);
        }
    }

    // ============ per-frame refresh ============
    public override void _Process(double delta)
    {
        _now += delta;
        _fps.Text = $"{Engine.GetFramesPerSecond()} fps   {(M.Net.PingMs > 0 ? (int)M.Net.PingMs + " ms" : "")}";
        if (!World.HasSelf) return;
        var s = World.Self; var cd = C.Classes[s.Class];
        _pname.Text = $"{s.Name}   Lv {s.Level} {cd.Name}"; _hp.Value = s.Hp; _hp.Max = s.MaxHp; _hp.Text = $"{s.Hp} / {s.MaxHp}"; _hp.QueueRedraw();
        _res.Value = s.Resource; _res.Max = s.ResourceMax; _res.Fill = s.Class == "warden" ? new Color("b8862a") : new Color("e0622a"); _res.Text = $"{cd.Resource} {(int)s.Resource}"; _res.QueueRedraw();
        _xp.Value = s.XpNext > 0 ? s.Xp : 1; _xp.Max = s.XpNext > 0 ? s.XpNext : 1; _xp.QueueRedraw(); _gold.Text = $"{s.Gold} gold"; _loc.Text = s.Location;
        // target frame
        var tv = World.TargetView;
        if (tv != null) { _targetFrame.Visible = true; _tname.Text = tv.S.Kind == EntityKind.Npc ? tv.S.Name : $"{tv.S.Name}  (Lv {tv.S.Level})"; _tname.AddThemeColorOverride("font_color", tv.S.Kind == EntityKind.Mob ? new Color("ff8a7a") : tv.S.Kind == EntityKind.Npc ? UiTheme.Gold : new Color("8ac0ff")); _thp.Visible = tv.S.Kind != EntityKind.Npc; _thp.Value = tv.S.Hp; _thp.Max = tv.S.MaxHp; _thp.Text = $"{tv.S.Hp} / {tv.S.MaxHp}"; _thp.QueueRedraw(); }
        else _targetFrame.Visible = false;
        // hotbar
        var abil = cd.Abilities;
        for (int i = 0; i < 4; i++)
        {
            var sl = _slots[i]; string id = i < abil.Count ? abil[i] : ""; _slotAbility[i] = id == "" ? null : id;
            if (id == "") { sl.Visible = false; continue; }
            var ab = C.Abilities[id]; sl.Icon = Icon(ab.Icon); sl.Locked = s.Level < ab.Level; sl.LockText = sl.Locked ? "Lv" + ab.Level : "";
            sl.Cd = (float)Math.Max(0, _cdUntil.GetValueOrDefault(id) - _now); if (sl.Cd <= 0) sl.Cd = (float)Math.Max(0, _gcdUntil - _now) * 0.0f; sl.CdMax = MathF.Max(ab.Cooldown, 0.8f);
            sl.Dim = ab.Cost > 0 && s.Resource < ab.Cost; sl.TooltipText = $"{ab.Name}\n{ab.Desc}\nCooldown {ab.Cooldown}s" + (ab.Range > 0 ? $"   Range {ab.Range}" : ""); sl.QueueRedraw();
        }
        var bread = s.Inventory.FirstOrDefault(x => x.Item == "hearth_bread"); _slots[4].Icon = Icon("icon_bread"); _slots[4].Count = bread?.Count ?? 0; _slots[4].Dim = bread == null; _slots[4].TooltipText = "Hearth Bread\nRestores 60 health."; _slots[4].QueueRedraw();
        // death
        if (s.Dead) { if (_deathAt < 0) _deathAt = _now; _death.Visible = true; _respawn.Disabled = _now - _deathAt < 2; } else { _deathAt = -1; _death.Visible = false; }
        if (_invDirty) { _invDirty = false; if (_inv.Visible) RefreshInventory(); }
        if (_qDirty) { _qDirty = false; RefreshTracker(); if (_qlog.Visible) RefreshQuestLog(); }
        _notices.RemoveAll(n => _now - n.t > 5); _floats.RemoveAll(f => _now - f.t > 1.4);
        if (_dlg.Visible && Input.IsKeyPressed(Key.Escape) == false) { for (int k = 0; k < Math.Min(9, _dlgOpts.GetChildCount()); k++) if (Input.IsKeyPressed((Key)((int)Key.Key1 + k)) && !_digitHeld[k]) { _digitHeld[k] = true; M.Net.Send(new DialogueChoice { Index = k }); } else if (!Input.IsKeyPressed((Key)((int)Key.Key1 + k))) _digitHeld[k] = false; }
    }
    readonly bool[] _digitHeld = new bool[9];

    string ItemTip(string id)
    {
        var d = C.Items[id]; var sb = new StringBuilder(d.Name); sb.Append('\n').Append(d.Desc);
        if (d.Power > 0) sb.Append($"\n+{d.Power} Power"); if (d.Armor > 0) sb.Append($"\n+{d.Armor} Armor"); if (d.Hp > 0) sb.Append($"\n+{d.Hp} Health"); if (d.Heal > 0) sb.Append($"\nRestores {d.Heal} health");
        if (d.Class != "") sb.Append($"\nClass: {C.Classes[d.Class].Name}"); if (d.Type != "quest") sb.Append($"\nValue: {d.Value} gold");
        return sb.ToString();
    }

    void RefreshInventory()
    {
        var s = World.Self; _stats.Text = $"Level {s.Level} {(s.Race == "karrow" ? "Karrow" : "Dusk-born")} {C.Classes[s.Class].Name}\nHealth {s.MaxHp}    Armor {s.Armor}    Power {s.Power}\nGold {s.Gold}";
        foreach (var c in _equipBox.GetChildren()) c.QueueFree(); foreach (var c in _bag.GetChildren()) c.QueueFree();
        foreach (var slot in new[] { "weapon", "chest" })
        {
            var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); _equipBox.AddChild(row);
            s.Equipment.TryGetValue(slot, out var item); var sl = new Slot { Icon = item != null ? Icon(C.Items[item].Icon) : null }; if (item != null) sl.TooltipText = ItemTip(item); row.AddChild(sl);
            row.AddChild(new Label { Text = item != null ? C.Items[item].Name : $"({slot})", VerticalAlignment = VerticalAlignment.Center });
        }
        int cells = 20; int n = 0;
        foreach (var inv in s.Inventory.OrderBy(i => C.Items[i.Item].Type).ThenBy(i => C.Items[i.Item].Name))
        {
            var def = C.Items[inv.Item]; string id = inv.Item;
            var sl = new Slot { Icon = Icon(def.Icon), Count = inv.Count, TooltipText = ItemTip(id) };
            sl.OnClick = () => { if (_shopOpen) M.Net.Send(new ShopSell { Item = id }); else M.Net.Send(new UseItem { Item = id }); };
            _bag.AddChild(sl); n++;
        }
        for (; n < cells; n++) _bag.AddChild(new Slot());
    }

    void RefreshTracker()
    {
        var s = World.Self; var sb = new StringBuilder();
        foreach (var q in s.Quests)
        {
            var def = C.Quests[q.Quest]; sb.Append($"[color=#e8b96a][b]{Esc(def.Name)}[/b][/color]\n");
            for (int i = 0; i < def.Objectives.Count; i++)
            {
                var o = def.Objectives[i]; int have = i < q.Progress.Count ? q.Progress[i] : 0; bool done = have >= o.Count;
                sb.Append($"[color=#{(done ? "6ab04a" : "d8c8b0")}]  {Esc(o.Text)}: {have}/{o.Count}[/color]\n");
            }
            if (q.Ready) sb.Append($"[color=#7ad0ff]  Return to {Esc(TurnInName(def))}[/color]\n");
            sb.Append('\n');
        }
        _tracker.GetParent<Control>().Visible = s.Quests.Count > 0; _tracker.Text = ""; _tracker.AppendText(sb.ToString().TrimEnd());
    }
    string TurnInName(QuestDef q) => q.TurnIn == "maren_or_edric" ? "Captain Voss or Brother Edric" : C.Npcs[q.TurnIn].Name;

    void RefreshQuestLog()
    {
        foreach (var c in _qlogList.GetChildren()) c.QueueFree(); var s = World.Self;
        if (s.Quests.Count == 0) _qlogList.AddChild(new Label { Text = "No active quests. Speak to the people of Harrow's End.", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        foreach (var q in s.Quests)
        {
            var def = C.Quests[q.Quest]; var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 2);
            var h = new Label { Text = def.Name }; h.AddThemeColorOverride("font_color", UiTheme.Gold); h.AddThemeFontSizeOverride("font_size", 17); box.AddChild(h);
            var sm = new Label { Text = def.Summary, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 0) }; sm.AddThemeColorOverride("font_color", new Color("b0a498")); box.AddChild(sm);
            for (int i = 0; i < def.Objectives.Count; i++) box.AddChild(new Label { Text = $"   - {def.Objectives[i].Text}: {(i < q.Progress.Count ? q.Progress[i] : 0)}/{def.Objectives[i].Count}" });
            string qid = q.Quest; var ab = new Button { Text = "Abandon", SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin }; ab.Pressed += () => M.Net.Send(new AbandonQuest { Quest = qid }); box.AddChild(ab);
            _qlogList.AddChild(box);
        }
        _qlogList.AddChild(new Label { Text = $"Completed: {s.CompletedQuests.Count}", Modulate = new Color(1, 1, 1, 0.6f) });
    }

    // ============ overlay drawing ============
    public void DrawOverlay(Control c)
    {
        var cam = World.Cam; var font = ThemeDB.FallbackFont; var vp = c.GetViewportRect().Size; if (cam == null) return;
        foreach (var v in World.Views.Values)
        {
            if (v.IsSelf && false) continue;
            var wp = v.GlobalPosition + Vector3.Up * (v.Height + 0.35f); if (cam.IsPositionBehind(wp)) continue;
            float dist = cam.GlobalPosition.DistanceTo(v.GlobalPosition); if (dist > 48 && v.Id != World.TargetId) continue;
            if (v.S.Dead && v.S.Kind == EntityKind.Mob) continue;
            var sp = cam.UnprojectPosition(wp); if (sp.X < -50 || sp.X > vp.X + 50 || sp.Y < -50 || sp.Y > vp.Y + 50) continue;
            string name = v.S.Name; Color col = v.S.Kind switch { EntityKind.Npc => UiTheme.Gold, EntityKind.Mob => LevelColor(v.S.Level), _ => v.IsSelf ? new Color("e0f0ff") : new Color("8ac0ff") };
            int fs = 14; var ts = font.GetStringSize(name, HorizontalAlignment.Left, -1, fs); var pos = new Vector2(sp.X - ts.X / 2, sp.Y);
            c.DrawString(font, pos + new Vector2(1, 1), name, HorizontalAlignment.Left, -1, fs, new Color(0, 0, 0, 0.9f)); c.DrawString(font, pos, name, HorizontalAlignment.Left, -1, fs, col);
            if (v.S.Kind != EntityKind.Npc && (v.S.Hp < v.S.MaxHp || v.Id == World.TargetId))
            {
                float w = v.S.Type == "orsolt" ? 110 : 58; var r = new Rect2(sp.X - w / 2, sp.Y + 4, w, 6); c.DrawRect(r, new Color(0, 0, 0, 0.8f)); c.DrawRect(new Rect2(r.Position + Vector2.One, new Vector2((w - 2) * Mathf.Clamp((float)v.S.Hp / MathF.Max(1, v.S.MaxHp), 0, 1), 4)), v.S.Kind == EntityKind.Mob ? new Color("c83a2a") : new Color("4ab04a"));
            }
            if (v.S.Kind == EntityKind.Npc && (v.S.QuestMark || v.S.QuestTurnIn))
            {
                string q = v.S.QuestTurnIn ? "?" : "!"; var qc = v.S.QuestTurnIn ? new Color("e8e8ff") : new Color("ffd24a"); float bob = MathF.Sin((float)World.Time * 4f) * 3;
                c.DrawString(font, new Vector2(sp.X - 6, sp.Y - 14 + bob) + new Vector2(1, 1), q, HorizontalAlignment.Left, -1, 30, Colors.Black); c.DrawString(font, new Vector2(sp.X - 6, sp.Y - 14 + bob), q, HorizontalAlignment.Left, -1, 30, qc);
            }
        }
        foreach (var f in _floats)
        {
            float age = (float)(_now - f.t); var wp = f.pos + Vector3.Up * (age * 1.6f); if (cam.IsPositionBehind(wp)) continue; var sp = cam.UnprojectPosition(wp) + new Vector2(f.dx, 0);
            float a = 1f - Mathf.Clamp((age - 0.8f) / 0.6f, 0, 1); var ts = font.GetStringSize(f.text, HorizontalAlignment.Left, -1, f.size);
            c.DrawString(font, sp - new Vector2(ts.X / 2, 0) + new Vector2(1.5f, 1.5f), f.text, HorizontalAlignment.Left, -1, f.size, new Color(0, 0, 0, a)); c.DrawString(font, sp - new Vector2(ts.X / 2, 0), f.text, HorizontalAlignment.Left, -1, f.size, new Color(f.col, a));
        }
        // notices
        float y = 120; foreach (var n in _notices.TakeLast(5))
        {
            float a = 1f - Mathf.Clamp((float)(_now - n.t - 3.5) / 1.5f, 0, 1); var ts = font.GetStringSize(n.text, HorizontalAlignment.Left, -1, 18); var p = new Vector2((vp.X - ts.X) / 2, y);
            c.DrawString(font, p + new Vector2(1, 1), n.text, HorizontalAlignment.Left, -1, 18, new Color(0, 0, 0, a)); c.DrawString(font, p, n.text, HorizontalAlignment.Left, -1, 18, new Color(NoticeColor(n.kind), a)); y += 24;
        }
        DrawMinimap(c);
    }

    static Color LevelColor(int lvl) => new Color("ff8a7a");

    void DrawMinimap(Control c)
    {
        var me = World.SelfView; if (me == null) return; var vp = c.GetViewportRect().Size; float R = 76; var ctr = new Vector2(vp.X - R - 14, R + 14);
        c.DrawCircle(ctr, R + 3, new Color("5a4636")); c.DrawCircle(ctr, R, new Color(0.06f, 0.05f, 0.07f, 0.88f));
        float yaw = World.Cam.GlobalRotation.Y; float scale = R / 55f; var cosA = MathF.Cos(-yaw); var sinA = MathF.Sin(-yaw);
        // zone locations
        foreach (var l in C.Zone.Locations) { var d = new Vector2(l.Pos[0] - me.Position.X, l.Pos[1] - me.Position.Z); var rp = new Vector2(d.X * cosA - d.Y * sinA, d.X * sinA + d.Y * cosA) * scale; float rr = l.Radius * scale * 0.55f; if (rp.Length() < R + rr) c.DrawArc(ctr + rp, rr, 0, MathF.Tau, 20, new Color(0.45f, 0.35f, 0.28f, 0.5f), 1.5f); }
        foreach (var v in World.Views.Values)
        {
            if (v.IsSelf) continue; var d = new Vector2(v.Position.X - me.Position.X, v.Position.Z - me.Position.Z); var rp = new Vector2(d.X * cosA - d.Y * sinA, d.X * sinA + d.Y * cosA) * scale; if (rp.Length() > R - 3) continue;
            if (v.S.Dead) continue; Color col = v.S.Kind == EntityKind.Mob ? new Color("e04a3a") : v.S.Kind == EntityKind.Npc ? new Color("ffd24a") : new Color("6ab0ff"); c.DrawCircle(ctr + rp, v.S.Type == "orsolt" ? 4.5f : 2.4f, col);
        }
        // self arrow
        float face = me.Rotation.Y - yaw; var dirv = new Vector2(MathF.Sin(face), MathF.Cos(face)); var perp = new Vector2(-dirv.Y, dirv.X);
        c.DrawColoredPolygon(new[] { ctr + dirv * 6, ctr - dirv * 4 + perp * 4, ctr - dirv * 4 - perp * 4 }, Colors.White);
        c.DrawString(ThemeDB.FallbackFont, ctr + new Vector2(-4, -R + 12), "N", HorizontalAlignment.Left, -1, 12, new Color("ff9a7a"));
    }
}
