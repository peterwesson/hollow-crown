using System.Collections.Generic;
using Godot;

namespace HollowClient;

/// <summary>Visual style: sky, lighting, terrain/water/grass shaders, fire and smoke particles, vignette.</summary>
public static class Look
{
    static readonly Dictionary<string, Texture2D> _tex = new();
    /// <summary>Loads a generated texture and builds mipmaps at runtime (imports of PNGs have none by default).</summary>
    public static Texture2D Tex(string name)
    {
        if (_tex.TryGetValue(name, out var t)) return t;
        var src = GD.Load<Texture2D>($"res://assets/textures/{name}.png");
        var img = src.GetImage(); if (img.IsCompressed()) img.Decompress();
        if (!img.HasMipmaps()) img.GenerateMipmaps();
        t = ImageTexture.CreateFromImage(img); _tex[name] = t; return t;
    }

    // ------------------------------------------------------------------ sky
    const string SkyShader = @"
shader_type sky;
uniform vec3 sun_dir = vec3(0.5, 0.2, 0.8);
uniform vec3 col_top : source_color = vec3(0.045, 0.04, 0.085);
uniform vec3 col_mid : source_color = vec3(0.24, 0.15, 0.22);
uniform vec3 col_hor : source_color = vec3(0.85, 0.42, 0.24);
uniform vec3 col_low : source_color = vec3(0.07, 0.05, 0.06);

float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f);
  return mix(mix(hash(i), hash(i+vec2(1,0)), f.x), mix(hash(i+vec2(0,1)), hash(i+vec2(1,1)), f.x), f.y); }
float fbm(vec2 p){ float a = 0.5, s = 0.0; for (int i = 0; i < 5; i++){ s += a*noise(p); p = p*2.07 + 11.3; a *= 0.5; } return s; }

void sky(){
  vec3 d = normalize(EYEDIR);
  float h = d.y;
  vec3 sd = normalize(sun_dir);
  float sdot = dot(d, sd);
  vec3 col;
  if (h >= 0.0) {
    col = mix(col_hor, col_mid, smoothstep(0.0, 0.22, h));
    col = mix(col, col_top, smoothstep(0.18, 0.85, h));
    // warm glow around the sun
    col += vec3(1.0, 0.45, 0.16) * pow(max(sdot, 0.0), 6.0) * 0.55;
    col += vec3(1.0, 0.3, 0.1) * pow(max(sdot, 0.0), 60.0) * 0.8;
    // clouds on a projected plane
    vec2 cuv = d.xz / (h + 0.22) * 1.15 + vec2(TIME * 0.004, TIME * 0.0015);
    float c1 = fbm(cuv * 1.6);
    float c2 = fbm(cuv * 3.4 + 4.0);
    float cl = smoothstep(0.42, 0.78, c1 * 0.75 + c2 * 0.35);
    float fade = smoothstep(0.0, 0.14, h);
    vec3 cdark = vec3(0.10, 0.07, 0.11);
    vec3 clit = mix(vec3(0.55, 0.22, 0.14), vec3(1.0, 0.55, 0.25), pow(max(sdot, 0.0), 3.0));
    float edge = smoothstep(0.35, 0.7, c1) - smoothstep(0.7, 0.95, c1);
    vec3 ccol = mix(cdark, clit, clamp(edge * 1.2 + pow(max(sdot, 0.0), 4.0) * 0.7, 0.0, 1.0));
    col = mix(col, ccol, cl * fade * 0.9);
    // faint stars high up
    float st = step(0.9965, hash(floor(d.xz / (h + 0.3) * 160.0))) * smoothstep(0.35, 0.8, h) * (1.0 - cl);
    col += vec3(0.8, 0.8, 0.95) * st * 0.6;
  } else {
    col = mix(col_hor * 0.45, col_low, smoothstep(0.0, -0.35, h));
  }
  // the Black Sun: a dark disc with a burning corona
  float ang = acos(clamp(sdot, -1.0, 1.0));
  float r = 0.075;
  float disc = 1.0 - smoothstep(r - 0.004, r, ang);
  float rim = smoothstep(r - 0.006, r + 0.004, ang) * (1.0 - smoothstep(r + 0.004, r + 0.03, ang));
  float corona = exp(-pow(max(ang - r, 0.0) * 9.0, 1.0)) * smoothstep(r - 0.01, r + 0.01, ang);
  col = mix(col, vec3(0.012, 0.008, 0.012), disc);
  col += vec3(1.0, 0.5, 0.18) * rim * 2.2 + vec3(1.0, 0.35, 0.1) * corona * 0.9;
  COLOR = col;
}";

    // ------------------------------------------------------------------ terrain
    const string TerrainShader = @"
shader_type spatial;
render_mode specular_schlick_ggx;
uniform sampler2D t_ground : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D t_dirt   : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D t_rock   : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D t_mud    : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D t_moss   : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D n_ground : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D n_dirt   : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D n_rock   : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D n_mud    : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D noise    : repeat_enable, filter_linear_mipmap;
uniform vec3 tint_ground : source_color = vec3(0.34, 0.32, 0.34);
uniform vec3 tint_dirt   : source_color = vec3(0.52, 0.40, 0.30);
uniform vec3 tint_rock   : source_color = vec3(0.50, 0.49, 0.52);
uniform vec3 tint_mud    : source_color = vec3(0.25, 0.20, 0.17);
uniform vec3 tint_moss   : source_color = vec3(0.38, 0.46, 0.24);
varying vec3 wpos; varying vec3 wnorm; varying vec4 w4; varying vec2 w2;
void vertex(){
  wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  wnorm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
  w4 = COLOR; w2 = UV;
}
vec3 nrm(sampler2D t, vec2 uv){ return texture(t, uv).xyz * 2.0 - 1.0; }
void fragment(){
  vec2 p = wpos.xz;
  float macro  = texture(noise, p / 110.0).r;
  float macro2 = texture(noise, p / 27.0 + 7.3).r;
  float macro3 = texture(noise, p / 7.0 + 2.1).r;
  float slope = clamp(1.0 - wnorm.y, 0.0, 1.0);
  float wg = w4.r * (0.7 + macro2 * 0.6), wd = w4.g, wr = w4.b + smoothstep(0.16, 0.38, slope) * 1.6, wm = w4.a * (0.8 + macro3 * 0.5), wo = w2.x * (0.6 + macro2 * 0.9);
  float s = wg + wd + wr + wm + wo + 0.0001; wg /= s; wd /= s; wr /= s; wm /= s; wo /= s;
  // sharpen transitions a little with detail noise
  vec3 cg = texture(t_ground, p / 3.4).rgb * (0.55 + 0.9 * texture(t_ground, p / 19.0).r);
  vec3 cd = texture(t_dirt,   p / 4.5).rgb * (0.65 + 0.7 * texture(t_dirt, p / 15.0).r);
  vec3 cr = texture(t_rock,   p / 4.2).rgb;
  vec3 cm = texture(t_mud,    p / 3.2).rgb;
  vec3 co = texture(t_moss,   p / 2.6).rgb;
  vec3 alb = cg * tint_ground * wg + cd * tint_dirt * wd + cr * tint_rock * wr + cm * tint_mud * wm + co * tint_moss * wo;
  alb *= 0.78 + macro * 0.5;
  alb *= 1.0 - w2.y * 0.55;                       // scorched patches
  vec3 n = wg * nrm(n_ground, p / 3.4) + wd * nrm(n_dirt, p / 4.5) + wr * nrm(n_rock, p / 4.2) + wm * nrm(n_mud, p / 3.2) + wo * nrm(n_ground, p / 2.0 + 3.0);
  vec3 T = normalize(vec3(1.0, 0.0, 0.0) - wnorm * wnorm.x);
  vec3 B = -cross(wnorm, T);
  vec3 nw = normalize(wnorm + (T * n.x + B * n.y) * 0.7);
  NORMAL = normalize((VIEW_MATRIX * vec4(nw, 0.0)).xyz);
  ALBEDO = alb;
  ROUGHNESS = mix(0.95, 0.55, wm * (0.5 + macro3));
  SPECULAR = 0.25 + wm * 0.35;
}";

    // ------------------------------------------------------------------ water
    const string WaterShader = @"
shader_type spatial;
render_mode specular_schlick_ggx, depth_draw_opaque;
uniform sampler2D wnorm : hint_normal, repeat_enable, filter_linear_mipmap;
uniform vec3 deep : source_color = vec3(0.05, 0.08, 0.09);
uniform vec3 sky_c : source_color = vec3(0.55, 0.30, 0.25);
varying vec3 wpos;
void vertex(){ wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment(){
  vec2 uv = wpos.xz * 0.07;
  vec3 n1 = texture(wnorm, uv + vec2(TIME * 0.012, TIME * 0.007)).xyz * 2.0 - 1.0;
  vec3 n2 = texture(wnorm, uv * 2.3 - vec2(TIME * 0.009, -TIME * 0.013)).xyz * 2.0 - 1.0;
  vec3 n = normalize(vec3((n1.xy + n2.xy) * 0.55, 1.0));
  NORMAL = normalize(NORMAL + vec3(n.x, n.y, 0.0) * 0.6);
  float f = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);
  ALBEDO = mix(deep, sky_c, f * 0.8);
  ROUGHNESS = 0.06; SPECULAR = 0.9; METALLIC = 0.0;
  ALPHA = mix(0.80, 0.97, f);
}";

    // ------------------------------------------------------------------ grass cards
    const string GrassShader = @"
shader_type spatial;
render_mode cull_disabled, depth_draw_opaque, specular_disabled;
uniform sampler2D blades : source_color, repeat_disable, filter_linear_mipmap;
uniform float sway = 0.12;
varying float tipw;
void vertex(){
  tipw = 1.0 - UV.y;
  vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
  float ph = wp.x * 0.7 + wp.z * 0.5;
  VERTEX.x += sin(TIME * 1.6 + ph) * sway * tipw * tipw + sin(TIME * 3.7 + ph * 2.0) * sway * 0.3 * tipw;
  VERTEX.z += cos(TIME * 1.3 + ph) * sway * 0.7 * tipw * tipw;
}
void fragment(){
  vec4 t = texture(blades, UV);
  if (t.a < 0.5) discard;
  ALBEDO = t.rgb * COLOR.rgb * mix(0.45, 1.0, tipw);
  NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
  ROUGHNESS = 1.0;
}";

    const string VignetteShader = @"
shader_type canvas_item;
void fragment(){
  vec2 uv = UV - 0.5; uv.x *= 1.15;
  float v = smoothstep(0.35, 0.95, length(uv));
  COLOR = vec4(0.02, 0.01, 0.03, v * 0.62);
}";

    static Shader Make(string code) => new() { Code = code };

    public static ShaderMaterial TerrainMaterial()
    {
        var m = new ShaderMaterial { Shader = Make(TerrainShader) };
        m.SetShaderParameter("t_ground", Tex("g_ash")); m.SetShaderParameter("n_ground", Tex("g_ash_n"));
        m.SetShaderParameter("t_dirt", Tex("g_dirt")); m.SetShaderParameter("n_dirt", Tex("g_dirt_n"));
        m.SetShaderParameter("t_rock", Tex("g_rock")); m.SetShaderParameter("n_rock", Tex("g_rock_n"));
        m.SetShaderParameter("t_mud", Tex("g_mud")); m.SetShaderParameter("n_mud", Tex("g_mud_n"));
        m.SetShaderParameter("t_moss", Tex("g_moss")); m.SetShaderParameter("noise", Tex("noise"));
        return m;
    }

    public static ShaderMaterial WaterMaterial()
    {
        var m = new ShaderMaterial { Shader = Make(WaterShader) }; m.SetShaderParameter("wnorm", Tex("water_n")); return m;
    }

    public static ShaderMaterial GrassMaterial()
    {
        var m = new ShaderMaterial { Shader = Make(GrassShader) }; m.SetShaderParameter("blades", Tex("grass_blades")); return m;
    }

    // ------------------------------------------------------------------ environment
    public static DirectionalLight3D BuildEnvironment(Node3D parent)
    {
        var sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-22, -118, 0), LightColor = new Color("ffd2a8"), LightEnergy = 1.7f, ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowMaxDistance = 130, ShadowBlur = 1.6f, ShadowBias = 0.04f, ShadowNormalBias = 1.2f,
            DirectionalShadowSplit1 = 0.06f, DirectionalShadowSplit2 = 0.2f, DirectionalShadowSplit3 = 0.5f,
        };
        parent.AddChild(sun);
        var fill = new DirectionalLight3D { RotationDegrees = new Vector3(-35, 62, 0), LightColor = new Color("8ea0e0"), LightEnergy = 0.5f, ShadowEnabled = false };
        parent.AddChild(fill);
        var skyMat = new ShaderMaterial { Shader = Make(SkyShader) };
        var sunDir = sun.GlobalTransform.Basis.Z; if (!sun.IsInsideTree()) sunDir = new Basis(Quaternion.FromEuler(new Vector3(Mathf.DegToRad(-22), Mathf.DegToRad(-118), 0))).Z;
        skyMat.SetShaderParameter("sun_dir", sunDir);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = skyMat, RadianceSize = Sky.RadianceSizeEnum.Size128 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightSkyContribution = 0.45f, AmbientLightColor = new Color("8c93b8"), AmbientLightEnergy = 1.1f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapExposure = 1.05f, TonemapWhite = 6.0f,
            FogEnabled = true, FogLightColor = new Color("6d4d5a"), FogDensity = 0.0075f, FogSkyAffect = 0.55f, FogSunScatter = 0.5f, FogAerialPerspective = 0.3f,
            GlowEnabled = true, GlowIntensity = 0.7f, GlowStrength = 1.0f, GlowBloom = 0.08f, GlowHdrThreshold = 1.0f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            AdjustmentEnabled = true, AdjustmentContrast = 1.12f, AdjustmentSaturation = 0.95f, AdjustmentBrightness = 1.0f,
        };
        parent.AddChild(new WorldEnvironment { Environment = env });
        return sun;
    }

    public static void AddVignette(Node parent)
    {
        var layer = new CanvasLayer { Layer = 0 };
        var rect = new ColorRect { Material = new ShaderMaterial { Shader = Make(VignetteShader) }, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect); layer.AddChild(rect); parent.AddChild(layer);
    }

    // ------------------------------------------------------------------ particles
    static StandardMaterial3D? _flameMat, _puffMat, _sparkMat;
    static StandardMaterial3D FlameMat() => _flameMat ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = Tex("flame"), VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled };
    static StandardMaterial3D PuffMat() => _puffMat ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = Tex("puff"), VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled };
    static StandardMaterial3D SparkMat() => _sparkMat ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, AlbedoColor = new Color(1, 0.7f, 0.3f), BlendMode = BaseMaterial3D.BlendModeEnum.Add, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles };

    static Curve GrowCurve(float a, float b) { var c = new Curve(); c.AddPoint(new Vector2(0, a)); c.AddPoint(new Vector2(1, b)); return c; }
    static Gradient Ramp(params (float t, Color c)[] stops) { var g = new Gradient(); g.Offsets = new float[stops.Length]; g.Colors = new Color[stops.Length]; for (int i = 0; i < stops.Length; i++) { g.SetOffset(i, stops[i].t); g.SetColor(i, stops[i].c); } return g; }

    /// <summary>Billboarded fire with embers. size = flame height in metres.</summary>
    public static void AddFlame(Node3D at, float size)
    {
        var flame = new CpuParticles3D
        {
            Amount = (int)(14 + size * 14), Lifetime = 0.85f, Mesh = new QuadMesh { Size = new Vector2(size * 0.7f, size), Material = FlameMat() },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = size * 0.12f, Direction = Vector3.Up, Spread = 12, InitialVelocityMin = size * 0.35f, InitialVelocityMax = size * 0.9f,
            Gravity = new Vector3(0, 0.5f, 0), ScaleAmountMin = 0.7f, ScaleAmountMax = 1.2f, ScaleAmountCurve = GrowCurve(1.0f, 0.25f), ColorRamp = Ramp((0f, new Color(1, 1, 1, 0.0f)), (0.12f, new Color(1, 1, 1, 0.95f)), (0.7f, new Color(1, 0.75f, 0.5f, 0.6f)), (1f, new Color(1, 0.4f, 0.1f, 0f))),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, LocalCoords = false, Position = new Vector3(0, size * 0.45f, 0),
        };
        var sparks = new CpuParticles3D
        {
            Amount = 10, Lifetime = 1.8f, Mesh = new QuadMesh { Size = new Vector2(0.045f, 0.045f), Material = SparkMat() },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = size * 0.15f, Direction = Vector3.Up, Spread = 35, InitialVelocityMin = 0.6f, InitialVelocityMax = 1.6f * (0.6f + size * 0.5f),
            Gravity = new Vector3(0.15f, 0.25f, 0), ColorRamp = Ramp((0f, new Color(1, 0.8f, 0.4f, 1)), (1f, new Color(1, 0.3f, 0.05f, 0))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, LocalCoords = false, Position = new Vector3(0, size * 0.6f, 0),
        };
        at.AddChild(flame); at.AddChild(sparks);
    }

    public static void AddSmoke(Node3D at)
    {
        var smoke = new CpuParticles3D
        {
            Amount = 16, Lifetime = 9f, Mesh = new QuadMesh { Size = new Vector2(1.6f, 1.6f), Material = PuffMat() }, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.15f,
            Direction = new Vector3(0.25f, 1, 0.1f), Spread = 10, InitialVelocityMin = 0.5f, InitialVelocityMax = 0.8f, Gravity = new Vector3(0.12f, 0.0f, 0.05f), ScaleAmountMin = 0.5f, ScaleAmountMax = 0.9f, ScaleAmountCurve = GrowCurve(0.4f, 2.6f),
            ColorRamp = Ramp((0f, new Color(0.35f, 0.32f, 0.34f, 0f)), (0.15f, new Color(0.30f, 0.27f, 0.3f, 0.32f)), (1f, new Color(0.18f, 0.16f, 0.2f, 0f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, LocalCoords = false, Preprocess = 9,
        };
        at.AddChild(smoke);
    }

    /// <summary>Low drifting mist that follows the camera.</summary>
    public static CpuParticles3D MakeMist()
    {
        return new CpuParticles3D
        {
            Amount = 56, Lifetime = 18f, Preprocess = 18f, Mesh = new QuadMesh { Size = new Vector2(14, 5), Material = PuffMat() }, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(55, 0.3f, 55),
            Direction = new Vector3(1, 0, 0.2f), Spread = 20, InitialVelocityMin = 0.2f, InitialVelocityMax = 0.5f, Gravity = Vector3.Zero, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.5f,
            ColorRamp = Ramp((0f, new Color(0.45f, 0.36f, 0.42f, 0f)), (0.25f, new Color(0.45f, 0.36f, 0.42f, 0.16f)), (0.75f, new Color(0.45f, 0.36f, 0.42f, 0.16f)), (1f, new Color(0.45f, 0.36f, 0.42f, 0f))),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, LocalCoords = false,
        };
    }
}
