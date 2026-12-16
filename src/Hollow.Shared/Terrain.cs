namespace Hollow.Shared;

/// <summary>Deterministic ground height shared by client (rendering) and anything that needs Y.</summary>
public static class Terrain
{
    public static float Height(float x, float z)
    {
        // gentle rolling marsh, flattened around the village, raised barrow hill and mine pit
        float h = 0.9f * MathF.Sin(x * 0.045f + 1.3f) * MathF.Cos(z * 0.05f) + 0.5f * MathF.Sin(x * 0.11f + z * 0.07f) + 0.25f * MathF.Sin(z * 0.19f - x * 0.13f);
        float vill = Smooth(Dist(x, z, 0, 0), 24, 36);                  // flatten the village
        h *= vill;
        h += Bump(x, z, 86, 86, 22, 7.5f);                                 // barrow hill
        h += Bump(x, z, -68, -30, 16, 1.0f);                               // chapel mound
        h -= Bump(x, z, -58, 68, 14, 2.5f);                                // flooded mine pit
        return h;
    }
    static float Dist(float x, float z, float cx, float cz) => MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
    static float Smooth(float d, float a, float b) { float t = Math.Clamp((d - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    static float Bump(float x, float z, float cx, float cz, float r, float amp) { float d = Dist(x, z, cx, cz); if (d >= r) return 0; float t = 1 - d / r; return amp * t * t * (3 - 2 * t); }
}
