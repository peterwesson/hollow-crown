using Godot;

namespace HollowClient;

public static class UiTheme
{
    public static readonly Color Gold = new("e8b96a"), Rust = new("a8532b"), Parchment = new("d8c8b0"), Dim = new("8a7e76"), Red = new("c84a3a"), Green = new("6ab04a"), Blue = new("5a8ad8"), Ember = new("ff8a3a");
    static Theme? _t;
    public static StyleBoxFlat Box(Color bg, Color border, int bw = 2, int radius = 3, int margin = 8)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border }; s.SetBorderWidthAll(bw); s.SetCornerRadiusAll(radius); s.SetContentMarginAll(margin); return s;
    }
    public static Theme Make()
    {
        if (_t != null) return _t;
        var t = new Theme { DefaultFontSize = 15 };
        t.SetStylebox("panel", "PanelContainer", Box(new Color(0.07f, 0.06f, 0.08f, 0.88f), new Color("5a4636")));
        t.SetStylebox("panel", "Panel", Box(new Color(0.07f, 0.06f, 0.08f, 0.9f), new Color("5a4636")));
        t.SetStylebox("normal", "Button", Box(new Color("2a2226"), new Color("6a5040"), 2, 3, 6));
        t.SetStylebox("hover", "Button", Box(new Color("3d2f2d"), new Color("c9a25a"), 2, 3, 6));
        t.SetStylebox("pressed", "Button", Box(new Color("55301f"), new Color("e8b96a"), 2, 3, 6));
        t.SetStylebox("disabled", "Button", Box(new Color("1c181a"), new Color("3a3030"), 2, 3, 6));
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
        t.SetColor("font_color", "Button", new Color("e6d8c4")); t.SetColor("font_hover_color", "Button", new Color("ffe9b8")); t.SetColor("font_disabled_color", "Button", new Color("6a605a"));
        t.SetStylebox("normal", "LineEdit", Box(new Color("141114"), new Color("4a3a30"), 2, 3, 6));
        t.SetStylebox("focus", "LineEdit", Box(new Color("1c171a"), new Color("c9a25a"), 2, 3, 6));
        t.SetColor("font_color", "LineEdit", new Color("f0e4d0")); t.SetColor("caret_color", "LineEdit", new Color("ffcf8a"));
        t.SetStylebox("normal", "OptionButton", Box(new Color("2a2226"), new Color("6a5040"), 2, 3, 6)); t.SetStylebox("hover", "OptionButton", Box(new Color("3d2f2d"), new Color("c9a25a"), 2, 3, 6));
        t.SetStylebox("pressed", "OptionButton", Box(new Color("55301f"), new Color("e8b96a"), 2, 3, 6));
        t.SetColor("font_color", "Label", new Color("e6d8c4")); t.SetColor("default_color", "RichTextLabel", new Color("e6d8c4"));
        _t = t; return t;
    }
}
