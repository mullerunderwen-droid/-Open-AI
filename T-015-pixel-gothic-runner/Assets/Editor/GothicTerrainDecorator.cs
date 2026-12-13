using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GothicRunner.EditorTools
{
    /// <summary>
    /// Paints non-colliding gothic architectural depth (arches, pillars, bridge piers,
    /// floating-island tapered rock roots, recessed masonry & colonnades) on a background DecorTilemap.
    /// </summary>
    public static class GothicTerrainDecorator
    {
        public static Tilemap CreateDecorLayer(Transform gridParent, Material litMat, Color tint)
        {
            var go = new GameObject("DecorTilemap");
            go.transform.SetParent(gridParent, false);
            var tm = go.AddComponent<Tilemap>();
            tm.color = tint;
            var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingLayerName = "World";
            tr.sortingOrder = -1;
            if (litMat != null) tr.sharedMaterial = litMat;
            return tm;
        }

        public static void PaintBackWall(Tilemap decor, Dictionary<string, Tile> t, int x0, int x1, int y0, int y1, bool withWindows = true)
        {
            Tile stone = t["Wall_Stone"];
            Tile trim = t.GetValueOrDefault("Platform_Stone") ?? stone;
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    // Carve gothic arched windows periodically for architectural depth
                    if (withWindows)
                    {
                        int rx = (x - x0) % 6;
                        int ry = y - y0;
                        bool inWindow = (rx == 2 || rx == 3) && ry >= 2 && ry <= (y1 - y0 - 2);
                        if (inWindow) continue;
                    }
                    decor.SetTile(new Vector3Int(x, y, 0), (y == y1) ? trim : stone);
                }
            }
        }

        public static void PaintPillar(Tilemap decor, Dictionary<string, Tile> t, int x, int yBot, int yTop)
        {
            Tile shaft = t.GetValueOrDefault("Prop_Pillar") ?? t["Wall_Stone"];
            Tile cap = t.GetValueOrDefault("Wall_Stone") ?? shaft;
            for (int y = yBot; y <= yTop; y++)
                decor.SetTile(new Vector3Int(x, y, 0), (y == yBot || y == yTop) ? cap : shaft);
        }

        public static void PaintGothicArch(Tilemap decor, Dictionary<string, Tile> t, int xLeft, int xRight, int yBase, int yTop)
        {
            PaintPillar(decor, t, xLeft, yBase, yTop);
            PaintPillar(decor, t, xRight, yBase, yTop);
            Tile lintel = t["Wall_Stone"];
            Tile corbel = t.GetValueOrDefault("Platform_Stone") ?? lintel;
            for (int x = xLeft; x <= xRight; x++)
                decor.SetTile(new Vector3Int(x, yTop, 0), lintel);
            if (xRight - xLeft >= 4 && yTop - yBase >= 3)
            {
                decor.SetTile(new Vector3Int(xLeft + 1, yTop - 1, 0), corbel);
                decor.SetTile(new Vector3Int(xRight - 1, yTop - 1, 0), corbel);
            }
        }

        public static void PaintColonnade(Tilemap decor, Dictionary<string, Tile> t, int xStart, int xEnd, int spacing, int yBase, int yTop, bool withArchTrim = true)
        {
            Tile lintel = t["Wall_Stone"];
            Tile trim = t.GetValueOrDefault("Platform_Stone") ?? lintel;
            for (int x = xStart; x <= xEnd; x += spacing)
            {
                PaintPillar(decor, t, x, yBase, yTop);
                if (x + spacing <= xEnd)
                {
                    for (int lx = x; lx <= x + spacing; lx++)
                        decor.SetTile(new Vector3Int(lx, yTop, 0), lintel);
                    if (withArchTrim && spacing >= 5)
                    {
                        decor.SetTile(new Vector3Int(x + 1, yTop - 1, 0), trim);
                        decor.SetTile(new Vector3Int(x + spacing - 1, yTop - 1, 0), trim);
                    }
                }
            }
        }

        public static void PaintAqueductPiers(Tilemap decor, Dictionary<string, Tile> t, int xStart, int xEnd, int yBot, int yTop, int archSpan = 6)
        {
            Tile stone = t["Wall_Stone"];
            Tile trim = t.GetValueOrDefault("Platform_Stone") ?? stone;
            for (int x = xStart; x <= xEnd; x++)
            {
                int mod = (x - xStart) % archSpan;
                bool isPier = mod == 0 || mod == 1;
                for (int y = yBot; y <= yTop; y++)
                {
                    if (isPier || y == yTop || (y == yTop - 1 && (mod == 2 || mod == archSpan - 1)))
                        decor.SetTile(new Vector3Int(x, y, 0), isPier ? stone : trim);
                }
            }
        }

        public static void PaintFloatingIslandRoot(Tilemap decor, Dictionary<string, Tile> t, int x0, int x1, int yUnderSurface, int depth)
        {
            Tile stone = t["Wall_Stone"];
            Tile pillar = t.GetValueOrDefault("Prop_Pillar") ?? stone;
            int left = x0 + 1;
            int right = x1 - 1;
            for (int d = 0; d < depth && left <= right; d++)
            {
                int y = yUnderSurface - d;
                for (int x = left; x <= right; x++)
                {
                    if (d >= 2 && (x == left || x == right) && ((x + d) % 2 == 0)) continue;
                    decor.SetTile(new Vector3Int(x, y, 0), (d == depth - 1 && (right - left) <= 2) ? pillar : stone);
                }
                left += (d % 2 == 0) ? 1 : 2;
                right -= (d % 2 == 0) ? 1 : 2;
            }
        }

        public static void PaintSteppedRuins(Tilemap decor, Dictionary<string, Tile> t, int x0, int x1, int yBase, int maxH)
        {
            Tile stone = t["Wall_Stone"];
            Tile pillar = t.GetValueOrDefault("Prop_Pillar") ?? stone;
            for (int x = x0; x <= x1; x++)
            {
                int h = 1 + Mathf.Abs(((x * 7 + 3) % (maxH * 2)) - maxH);
                h = Mathf.Clamp(h, 1, maxH);
                for (int y = yBase; y < yBase + h; y++)
                    decor.SetTile(new Vector3Int(x, y, 0), (y == yBase + h - 1 && x % 3 == 0) ? pillar : stone);
            }
        }

        /// <summary>
        /// Places a real standable OneWay platform collider + stone trim along a horizontal ledge so
        /// players can freely jump onto gothic arch lintels, colonnade roofs, and upper parkour beams!
        /// </summary>
        public static void AddWalkableLedge(Tilemap plat, Transform colRoot, Tile tile, int x0, int x1, int y)
        {
            if (plat == null || colRoot == null || x1 < x0) return;
            for (int x = x0; x <= x1; x++) plat.SetTile(new Vector3Int(x, y, 0), tile);
            var go = new GameObject($"ArchLedge_{x0}_{x1}_Y{y}");
            go.transform.SetParent(colRoot, false);
            go.layer = LayerMask.NameToLayer("OneWayPlatform");
            go.transform.position = new Vector3((x0 + x1 + 1) * 0.5f, y + 0.84f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(x1 - x0 + 1, 0.32f);
            col.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }

        public static void PaintWalkableArch(Tilemap decor, Tilemap plat, Transform colRoot, Dictionary<string, Tile> t, int xLeft, int xRight, int yBase, int yTop)
        {
            PaintGothicArch(decor, t, xLeft, xRight, yBase, yTop);
            Tile platTile = t.GetValueOrDefault("Platform_Stone") ?? t["Wall_Stone"];
            AddWalkableLedge(plat, colRoot, platTile, xLeft, xRight, yTop);
            // Add an accessible mid-step ledge on taller arches so players can freely climb up
            if (yTop - yBase >= 5)
            {
                int midY = yBase + 2;
                int midR = Mathf.Min(xRight - 1, xLeft + 3);
                AddWalkableLedge(plat, colRoot, t.GetValueOrDefault("Platform_Wood") ?? platTile, xLeft, midR, midY);
            }
        }

        public static void PaintWalkableColonnade(Tilemap decor, Tilemap plat, Transform colRoot, Dictionary<string, Tile> t, int xStart, int xEnd, int spacing, int yBase, int yTop, bool withStepUps = true)
        {
            PaintColonnade(decor, t, xStart, xEnd, spacing, yBase, yTop, true);
            Tile stonePlat = t.GetValueOrDefault("Platform_Stone") ?? t["Wall_Stone"];
            Tile woodPlat = t.GetValueOrDefault("Platform_Wood") ?? stonePlat;
            // Make the entire upper colonnade roof beam walkable for high-road parkour & flanking!
            AddWalkableLedge(plat, colRoot, stonePlat, xStart, xEnd, yTop);
            if (withStepUps && yTop - yBase >= 4)
            {
                int stepY1 = yBase + 2;
                int stepY2 = yBase + 4;
                AddWalkableLedge(plat, colRoot, woodPlat, xStart, Mathf.Min(xEnd, xStart + 4), stepY1);
                if (yTop - yBase >= 6)
                    AddWalkableLedge(plat, colRoot, woodPlat, Mathf.Min(xEnd, xStart + 3), Mathf.Min(xEnd, xStart + 7), stepY2);
            }
        }
    }
}
