using DoeMapShare.Models;
using UnityEngine;

namespace DoeMapShare.UI;

/// <summary>
/// Renders a MapLayout (MapShellSlab 2D polygons + doors + room roles) onto a crisp 256x256 Texture2D
/// for live in-VR dungeon schematic preview right on the catalog panel.
/// </summary>
public static class VrBlueprintRenderer
{
    public const int Size = 256;

    private static readonly Color32 BgColor = new(10, 15, 23, 255);
    private static readonly Color32 GridColor = new(22, 32, 48, 255);
    private static readonly Color32 BorderColor = new(45, 65, 95, 255);
    private static readonly Color32 DoorColor = new(248, 250, 252, 255);

    public static Texture2D CreateTexture()
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        Clear(tex);
        return tex;
    }

    public static void Clear(Texture2D tex)
    {
        var pixels = new Color32[Size * Size];
        FillBackground(pixels);
        tex.SetPixels32(pixels);
        tex.Apply(false, false);
    }

    public static void Render(Texture2D tex, MapLayout? layout)
    {
        var pixels = new Color32[Size * Size];
        FillBackground(pixels);

        if (layout == null || layout.Rooms == null || layout.Rooms.Count == 0)
        {
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return;
        }

        float minX = float.MaxValue, maxX = float.MinValue;
        float minZ = float.MaxValue, maxZ = float.MinValue;

        foreach (var r in layout.Rooms)
        {
            if (r.Polygons == null) continue;
            foreach (var poly in r.Polygons)
            {
                foreach (var pt in poly)
                {
                    if (pt.Length < 2) continue;
                    if (pt[0] < minX) minX = pt[0];
                    if (pt[0] > maxX) maxX = pt[0];
                    if (pt[1] < minZ) minZ = pt[1];
                    if (pt[1] > maxZ) maxZ = pt[1];
                }
            }
        }

        if (minX >= maxX || minZ >= maxZ)
        {
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return;
        }

        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;
        float span = Math.Max(spanX, spanZ);
        float margin = 18f;
        float scale = (Size - margin * 2f) / Math.Max(1f, span);
        float offsetX = (Size - spanX * scale) * 0.5f;
        float offsetY = (Size - spanZ * scale) * 0.5f;

        int ToPxX(float x) => (int)Math.Round(offsetX + (x - minX) * scale);
        int ToPxY(float z) => (int)Math.Round(offsetY + (z - minZ) * scale);

        // 1. Fill & outline room polygons
        foreach (var r in layout.Rooms)
        {
            if (r.Polygons == null) continue;
            (Color32 fill, Color32 stroke) = GetRoleColors(r.Role);

            foreach (var poly in r.Polygons)
            {
                if (poly.Count < 3) continue;
                var pts = new (int x, int y)[poly.Count];
                for (int i = 0; i < poly.Count; i++)
                    pts[i] = (ToPxX(poly[i][0]), ToPxY(poly[i][1]));

                FillPolygon(pixels, pts, fill);
                for (int i = 0; i < pts.Length; i++)
                {
                    var a = pts[i];
                    var b = pts[(i + 1) % pts.Length];
                    DrawLine(pixels, a.x, a.y, b.x, b.y, stroke, 2);
                }
            }
        }

        // 2. Draw doors as crisp white dots
        if (layout.Doors != null)
        {
            foreach (var d in layout.Doors)
            {
                if (d.Length < 2) continue;
                DrawDisc(pixels, ToPxX(d[0]), ToPxY(d[1]), 3, DoorColor);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
    }

    private static (Color32 fill, Color32 stroke) GetRoleColors(string role) => role switch
    {
        "start"  => (new Color32(25, 110, 82, 255),  new Color32(52, 211, 153, 255)),
        "main"   => (new Color32(24, 78, 115, 255),  new Color32(56, 189, 248, 255)),
        "boss"   => (new Color32(130, 38, 46, 255),  new Color32(248, 113, 113, 255)),
        "exit"   => (new Color32(18, 105, 120, 255), new Color32(34, 211, 238, 255)),
        "key"    => (new Color32(125, 92, 24, 255),  new Color32(251, 191, 36, 255)),
        "secret" => (new Color32(95, 48, 130, 255),  new Color32(192, 132, 252, 255)),
        _        => (new Color32(42, 54, 72, 255),   new Color32(115, 138, 168, 255))
    };

    private static void FillBackground(Color32[] pixels)
    {
        for (int y = 0; y < Size; y++)
        {
            bool gridY = (y % 24) == 0;
            bool borderY = y < 2 || y >= Size - 2;
            int row = y * Size;
            for (int x = 0; x < Size; x++)
            {
                if (borderY || x < 2 || x >= Size - 2)
                    pixels[row + x] = BorderColor;
                else if (gridY || (x % 24) == 0)
                    pixels[row + x] = GridColor;
                else
                    pixels[row + x] = BgColor;
            }
        }
    }

    private static void FillPolygon(Color32[] pixels, (int x, int y)[] pts, Color32 color)
    {
        int minY = Size - 1, maxY = 0;
        for (int i = 0; i < pts.Length; i++)
        {
            if (pts[i].y < minY) minY = pts[i].y;
            if (pts[i].y > maxY) maxY = pts[i].y;
        }
        minY = Math.Clamp(minY, 0, Size - 1);
        maxY = Math.Clamp(maxY, 0, Size - 1);

        var nodes = new List<int>(16);
        for (int y = minY; y <= maxY; y++)
        {
            nodes.Clear();
            int j = pts.Length - 1;
            for (int i = 0; i < pts.Length; i++)
            {
                int yi = pts[i].y, yj = pts[j].y;
                if ((yi < y && yj >= y) || (yj < y && yi >= y))
                {
                    int x = pts[i].x + (int)((float)(y - yi) / (yj - yi) * (pts[j].x - pts[i].x));
                    nodes.Add(x);
                }
                j = i;
            }
            nodes.Sort();
            int row = y * Size;
            for (int i = 0; i + 1 < nodes.Count; i += 2)
            {
                int x0 = Math.Clamp(nodes[i], 0, Size - 1);
                int x1 = Math.Clamp(nodes[i + 1], 0, Size - 1);
                for (int x = x0; x <= x1; x++)
                    pixels[row + x] = color;
            }
        }
    }

    private static void DrawLine(Color32[] pixels, int x0, int y0, int x1, int y1, Color32 color, int thickness)
    {
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            DrawDisc(pixels, x0, y0, thickness / 2, color);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    private static void DrawDisc(Color32[] pixels, int cx, int cy, int r, Color32 color)
    {
        int r2 = r * r;
        for (int dy = -r; dy <= r; dy++)
        {
            int y = cy + dy;
            if (y < 0 || y >= Size) continue;
            int row = y * Size;
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dy * dy > r2) continue;
                int x = cx + dx;
                if (x < 0 || x >= Size) continue;
                pixels[row + x] = color;
            }
        }
    }
}
