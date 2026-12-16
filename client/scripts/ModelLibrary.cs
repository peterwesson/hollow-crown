using System.Collections.Generic;
using Godot;

namespace HollowClient;

/// <summary>Loads the generated .glb models, forces our vertex-colour material, and wires up emissive "Glow*" nodes.</summary>
public static class ModelLibrary
{
    static readonly Dictionary<string, PackedScene?> _cache = new();
    public static readonly StandardMaterial3D Glow = new() { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

    public static Node3D? Instance(string name)
    {
        if (!_cache.TryGetValue(name, out var ps)) { var path = $"res://assets/models/{name}.glb"; ps = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null; _cache[name] = ps; }
        if (ps == null) { GD.PushWarning("Missing model: " + name); return null; }
        var n = ps.Instantiate<Node3D>(); Fix(n); return n;
    }

    static void Fix(Node n)
    {
        if (n is MeshInstance3D mi)
        {
            bool glow = false; for (Node p = mi; p != null && p is not null; p = p.GetParent()) { if (p.Name.ToString().StartsWith("Glow")) { glow = true; break; } if (p.GetParent() == null) break; }
            mi.MaterialOverride = glow ? Glow : Main.VColMat; mi.CastShadow = glow ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
        }
        foreach (var c in n.GetChildren()) Fix(c);
    }

    public static Mesh? FirstMesh(Node n)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null) return mi.Mesh;
        foreach (var c in n.GetChildren()) { var m = FirstMesh(c); if (m != null) return m; }
        return null;
    }
}
