using System.Collections.Generic;
using Godot;

namespace HollowClient;

/// <summary>Loads the generated .glb models, forces our vertex-colour material, and wires up emissive "Glow*" nodes.</summary>
public static class ModelLibrary
{
    static readonly Dictionary<string, PackedScene?> _cache = new();
    public static readonly StandardMaterial3D Glow = new() { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Emission = new Color(1, 1, 1), EmissionEnabled = false };

    public static Node3D? Instance(string name)
    {
        var skip = System.Environment.GetEnvironmentVariable("HOLLOW_SKIP"); if (skip != null && name.StartsWith(skip)) return null;
        if (!_cache.TryGetValue(name, out var ps)) { var path = $"res://assets/models/{name}.glb"; ps = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null; _cache[name] = ps; }
        if (ps == null) { GD.PushWarning("Missing model: " + name); return null; }
        var n = ps.Instantiate<Node3D>(); Fix(n, name.StartsWith("ph_")); return n;
    }

    static void Fix(Node n, bool scanned = false)
    {
        if (n is MeshInstance3D mi)
        {
            bool glow = false; for (Node? p = mi; p != null; p = p.GetParent()) if (p.Name.ToString().StartsWith("Glow")) { glow = true; break; }
            if (glow) { mi.MaterialOverride = Glow; mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
            else if (scanned)
            {
                mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
                if (mi.Mesh != null) for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++) if (mi.Mesh.SurfaceGetMaterial(s) is BaseMaterial3D bm) bm.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
            }
            else
            {
                mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
                if (mi.Mesh != null) for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++) if (mi.Mesh.SurfaceGetMaterial(s) is BaseMaterial3D bm) { bm.VertexColorUseAsAlbedo = true; bm.AlbedoColor = new Color(2.0f, 2.0f, 2.0f); bm.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic; bm.SpecularMode = BaseMaterial3D.SpecularModeEnum.SchlickGgx; }
            }
        }
        foreach (var c in n.GetChildren()) Fix(c, scanned);
    }

    public static Mesh? FirstMesh(Node n)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null) return mi.Mesh;
        foreach (var c in n.GetChildren()) { var m = FirstMesh(c); if (m != null) return m; }
        return null;
    }
}
