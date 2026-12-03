using SpartaPlanet.World;
using UnityEngine;

/// <summary>Renders a continuous surface without changing pathfinding or construction cells.</summary>
[DisallowMultipleComponent]
public sealed class CMapSurface : MonoBehaviour
{
    private const int PixelsPerCell = 16;
    private Material runtimeMaterial;
    private Texture2D roadMask;
    private SpriteRenderer target;
    private Material originalMaterial;

    public Texture2D RoadMask => roadMask;

    public bool Apply(SpriteRenderer renderer, MapLayout layout)
    {
        Release();
        var environment = layout.Environment;
        if (!environment.SurfaceMaterial || !environment.GroundTexture || !environment.RoadTexture)
        {
            return false;
        }

        target = renderer;
        originalMaterial = renderer.sharedMaterial;
        roadMask = CreateRoadMask(layout);
        runtimeMaterial = new Material(environment.SurfaceMaterial)
        {
            name = "Generated Terrain Surface",
            hideFlags = HideFlags.DontSave
        };
        runtimeMaterial.SetTexture("_GroundTex", environment.GroundTexture);
        runtimeMaterial.SetTexture("_RoadTex", environment.RoadTexture);
        runtimeMaterial.SetTexture("_RoadMask", roadMask);
        var bounds = layout.Bounds;
        runtimeMaterial.SetVector("_MapRect", new Vector4(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y));
        runtimeMaterial.SetFloat("_TextureScale", environment.TextureSizeCells * layout.CellSize);
        var random = new System.Random(layout.Seed ^ 27539);
        runtimeMaterial.SetVector("_TextureOffset", new Vector4((float)random.NextDouble() * 100f, (float)random.NextDouble() * 100f, 0f, 0f));
        renderer.sharedMaterial = runtimeMaterial;
        renderer.color = Color.white;
        return true;
    }

    public static Texture2D CreateRoadMask(MapLayout layout)
    {
        int width = layout.Width * PixelsPerCell;
        int height = layout.Height * PixelsPerCell;
        var distances = new float[width * height];
        for (int i = 0; i < distances.Length; i++)
        {
            distances[i] = float.MaxValue;
        }

        Vector2 minimum = layout.Bounds.min;
        foreach (var route in layout.Routes)
        {
            for (int i = 0; i < route.Length; i++)
            {
                Vector2 start = (route[i] - minimum) / layout.CellSize;
                Vector2 end = (route[Mathf.Min(i + 1, route.Length - 1)] - minimum) / layout.CellSize;
                RasterSegment(start, end, width, height, distances);
            }
        }

        var pixels = new Color32[distances.Length];
        float radius = layout.Environment.RoadWidthCells * 0.5f;
        float feather = layout.Environment.RoadFeatherCells;
        float seedOffset = (layout.Seed & 65535) * 0.013f;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = y * width + x;
                float noise = (Mathf.PerlinNoise(x * 0.12f + seedOffset, y * 0.12f + seedOffset) - 0.5f) * 0.1f;
                float blend = Mathf.Clamp01((radius + noise + feather * 0.5f - distances[index]) / feather);
                blend = blend * blend * (3f - 2f * blend);
                // Keep every visible road pixel inside the existing reserved road cells.
                if (!layout.Roads[x / PixelsPerCell, y / PixelsPerCell])
                {
                    blend = 0f;
                }
                byte value = (byte)Mathf.RoundToInt(blend * 255f);
                pixels[index] = new Color32(value, value, value, 255);
            }
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
        {
            name = "Generated Road Mask",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static void RasterSegment(Vector2 start, Vector2 end, int width, int height, float[] distances)
    {
        const float reach = 1.5f;
        int minX = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(start.x, end.x) - reach) * PixelsPerCell), 0, width - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(start.x, end.x) + reach) * PixelsPerCell), 0, width - 1);
        int minY = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(start.y, end.y) - reach) * PixelsPerCell), 0, height - 1);
        int maxY = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(start.y, end.y) + reach) * PixelsPerCell), 0, height - 1);
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                var point = new Vector2((x + 0.5f) / PixelsPerCell, (y + 0.5f) / PixelsPerCell);
                float t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared) : 0f;
                float distance = Vector2.Distance(point, start + segment * t);
                int index = y * width + x;
                distances[index] = Mathf.Min(distances[index], distance);
            }
        }
    }

    private void OnDestroy()
    {
        Release();
    }

    private void Release()
    {
        if (target && target.sharedMaterial == runtimeMaterial)
        {
            target.sharedMaterial = originalMaterial;
        }
        Dispose(runtimeMaterial);
        Dispose(roadMask);
        runtimeMaterial = null;
        roadMask = null;
        target = null;
        originalMaterial = null;
    }

    private static void Dispose(Object value)
    {
        if (!value)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Destroy(value);
        }
        else
        {
            DestroyImmediate(value);
        }
    }
}
