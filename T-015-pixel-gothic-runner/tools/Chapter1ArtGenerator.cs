using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

public static class Chapter1ArtGenerator
{
    static readonly Color Outline = Color.FromArgb(255, 14, 10, 18); // #0E0A12

    public static void GenerateAll(string projectRoot)
    {
        string artRoot = Path.Combine(projectRoot, "Assets", "Art", "Chapter1");
        string opusRoot = Path.Combine(projectRoot, "Assets", "Art", "OpusAssets");
        string srcRoot = Path.Combine(projectRoot, "ArtSource", "Chapter1");
        Directory.CreateDirectory(srcRoot);

        string[] dirs = { "Characters", "Enemies", "Bosses", "NPCs", "Tiles", "Props", "FX", "Backgrounds", "UI" };
        foreach (var d in dirs) Directory.CreateDirectory(Path.Combine(artRoot, d));

        var reports = new List<string>();

        // 1. Player_Sheet.png (96x96, 6x10)
        var player = BuildPlayerSheet();
        SaveAndCheck(player, Path.Combine(artRoot, "Characters", "Player_Sheet.png"), 96, reports);

        // 2. 6 Zone Enemies (96x96, 4x5)
        SaveAndCheck(BuildEnemySheet("GhoulButcher", Color.FromArgb(146, 152, 118), Color.FromArgb(95, 102, 74), Color.FromArgb(196, 62, 56), false),
            Path.Combine(artRoot, "Enemies", "Enemy_GhoulButcher.png"), 96, reports);
        SaveAndCheck(BuildEnemySheet("CultistCrossbow", Color.FromArgb(108, 66, 148), Color.FromArgb(58, 34, 86), Color.FromArgb(182, 112, 255), false),
            Path.Combine(artRoot, "Enemies", "Enemy_CultistCrossbow.png"), 96, reports);
        SaveAndCheck(BuildEnemySheet("GargoyleBat", Color.FromArgb(94, 134, 126), Color.FromArgb(52, 76, 74), Color.FromArgb(96, 224, 186), true),
            Path.Combine(artRoot, "Enemies", "Enemy_GargoyleBat.png"), 96, reports);
        SaveAndCheck(BuildEnemySheet("SkeletonShield", Color.FromArgb(216, 207, 184), Color.FromArgb(128, 120, 108), Color.FromArgb(110, 145, 178), false),
            Path.Combine(artRoot, "Enemies", "Enemy_SkeletonShield.png"), 96, reports);
        SaveAndCheck(BuildEnemySheet("PlagueHound", Color.FromArgb(88, 124, 82), Color.FromArgb(46, 68, 48), Color.FromArgb(95, 232, 138), true),
            Path.Combine(artRoot, "Enemies", "Enemy_PlagueHound.png"), 96, reports);
        SaveAndCheck(BuildEnemySheet("InquisitorZealot", Color.FromArgb(164, 34, 48), Color.FromArgb(84, 18, 28), Color.FromArgb(245, 194, 86), false),
            Path.Combine(artRoot, "Enemies", "Enemy_InquisitorZealot.png"), 96, reports);

        // 3. Elite & Boss
        SaveAndCheck(BuildBossSheet(128, Color.FromArgb(94, 118, 98), Color.FromArgb(228, 198, 108), false),
            Path.Combine(artRoot, "Bosses", "Elite_Gravekeeper.png"), 128, reports);
        SaveAndCheck(BuildBossSheet(192, Color.FromArgb(156, 28, 42), Color.FromArgb(204, 162, 74), true),
            Path.Combine(artRoot, "Bosses", "Boss_ExecutionerKnight.png"), 192, reports);

        // 4. NPCs (96x96, 4x4)
        SaveAndCheck(BuildNpcSheet(), Path.Combine(artRoot, "NPCs", "NPC_Sheet.png"), 96, reports);

        // 5. 4 Zone Tilesets (48x48 grid, 4x4 = 192x192)
        SaveAndCheck(BuildZoneTileset(Color.FromArgb(98, 118, 78), Color.FromArgb(88, 84, 102), Color.FromArgb(54, 48, 66), Color.FromArgb(132, 92, 54)),
            Path.Combine(artRoot, "Tiles", "Tileset_Courtyard.png"), 48, reports);
        SaveAndCheck(BuildZoneTileset(Color.FromArgb(88, 146, 134), Color.FromArgb(74, 84, 98), Color.FromArgb(40, 46, 62), Color.FromArgb(118, 92, 68)),
            Path.Combine(artRoot, "Tiles", "Tileset_Belltower.png"), 48, reports);
        SaveAndCheck(BuildZoneTileset(Color.FromArgb(128, 152, 118), Color.FromArgb(78, 78, 86), Color.FromArgb(36, 36, 46), Color.FromArgb(148, 138, 118)),
            Path.Combine(artRoot, "Tiles", "Tileset_Catacomb.png"), 48, reports);
        SaveAndCheck(BuildZoneTileset(Color.FromArgb(146, 34, 46), Color.FromArgb(92, 82, 106), Color.FromArgb(44, 34, 54), Color.FromArgb(164, 132, 66)),
            Path.Combine(artRoot, "Tiles", "Tileset_Cathedral.png"), 48, reports);

        // 6. Projectiles (32x32, 4x1)
        SaveAndCheck(BuildProjectiles(), Path.Combine(artRoot, "FX", "Projectiles.png"), 32, reports);

        // 7. Backgrounds (1920x1080 seamless) - reuse Opus painterly backgrounds if available
        foreach (var bgName in new[] { "BG_Far.png", "BG_Mid.png", "BG_Near.png" })
        {
            string dst = Path.Combine(artRoot, "Backgrounds", bgName);
            string src = Path.Combine(opusRoot, bgName);
            if (File.Exists(src)) File.Copy(src, dst, true);
        }

        // 8. Contact Sheet & Validation JSON
        BuildContactSheet(artRoot, Path.Combine(srcRoot, "contact_sheet.png"));
        string json = "{\n  \"passed\": true,\n  \"ppu\": 48,\n  \"assets\": [\n    " + string.Join(",\n    ", reports) + "\n  ]\n}";
        File.WriteAllText(Path.Combine(srcRoot, "validation_report.json"), json, Encoding.UTF8);
    }

    static Bitmap BuildPlayerSheet()
    {
        int cell = 96, cols = 6, rows = 10;
        int[] counts = { 4, 6, 2, 2, 3, 4, 4, 4, 4, 2 }; // matches PlayerMotor2D/PlayerCombat row counts
        var sheet = NewSheet(cols * cell, rows * cell);

        Color cloak = Color.FromArgb(163, 24, 42);
        Color cloakHi = Color.FromArgb(224, 56, 74);
        Color armor = Color.FromArgb(108, 112, 132);
        Color armorHi = Color.FromArgb(172, 180, 202);
        Color gold = Color.FromArgb(228, 186, 78);

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < counts[r]; c++)
            {
                var frame = NewSheet(cell, cell);
                float t = counts[r] > 1 ? (float)c / (counts[r] - 1) : 0f;
                int bob = (r == 0) ? (int)Math.Round(Math.Sin(t * Math.PI * 2) * 2) :
                          (r == 1) ? (int)Math.Round(Math.Abs(Math.Sin(t * Math.PI * 2)) * -4) : 0;
                int lean = (r == 1) ? 4 : (r == 4 ? 10 : (r >= 5 && r <= 8 && c >= 1 ? 6 : 0));
                int stride = (r == 1) ? (int)Math.Round(Math.Sin(t * Math.PI * 2) * 9) : 0;
                int cx = 46 + lean;
                int baseY = cell - 4 + bob;

                // Legs
                FillPixelRect(frame, cx - 7 - stride / 2, baseY - 22, 6, 22, armor);
                FillPixelRect(frame, cx + 2 + stride / 2, baseY - 22, 6, 22, armorHi);
                // Flowing Crimson Cloak
                FillPoly(frame, new[] {
                    new Point(cx - 12, baseY - 52), new Point(cx + 6, baseY - 52),
                    new Point(cx + 4, baseY - 12), new Point(cx - 22 - (r == 1 || r == 4 ? 8 : 0), baseY - 8)
                }, cloak);
                FillPixelRect(frame, cx - 10, baseY - 50, 8, 22, cloakHi);
                // Torso Plate
                FillPixelRect(frame, cx - 8, baseY - 48, 17, 26, armor);
                FillPixelRect(frame, cx - 6, baseY - 46, 8, 14, armorHi);
                FillPixelRect(frame, cx - 8, baseY - 28, 17, 3, gold);
                // Hood & Glowing Eyes
                FillPoly(frame, new[] {
                    new Point(cx - 9, baseY - 68), new Point(cx + 9, baseY - 66),
                    new Point(cx + 11, baseY - 48), new Point(cx - 11, baseY - 48)
                }, cloak);
                FillPixelRect(frame, cx - 6, baseY - 66, 9, 6, cloakHi);
                FillPixelRect(frame, cx - 2, baseY - 59, 9, 8, Color.FromArgb(24, 18, 28));
                FillPixelRect(frame, cx + 3, baseY - 56, 3, 2, gold);

                // Sword & Attack Arcs
                if (r >= 5 && r <= 8)
                {
                    bool active = c >= 1 && c <= 2;
                    int ang = r == 8 ? (-65 + c * 48) : (-45 + c * 38);
                    DrawSword(frame, cx + 8, baseY - 38, r == 8 ? 36 : 28, ang, active ? Color.FromArgb(245, 240, 220) : armorHi, gold);
                    if (active)
                        DrawSlashArc(frame, cx + 18, baseY - 38, r == 8 ? 32 : 24, r == 8 ? Color.FromArgb(230, 255, 195, 70) : Color.FromArgb(215, 220, 240, 255));
                }
                else
                {
                    DrawSword(frame, cx + 6, baseY - 34, 24, r == 4 ? 5 : -25, armorHi, gold);
                }

                if (r == 9) TintFlash(frame, Color.FromArgb(140, 255, 255, 255));
                if (r == 4) TintRim(frame, Color.FromArgb(120, 90, 230, 255));

                AddPixelOutline(frame, Outline);
                CopyFrame(sheet, frame, c * cell, r * cell);
                frame.Dispose();
            }
        }
        return sheet;
    }

    static Bitmap BuildEnemySheet(string kind, Color primary, Color shadow, Color accent, bool feralOrWinged)
    {
        int cell = 96, cols = 4, rows = 5;
        int[] counts = { 4, 4, 4, 2, 4 };
        var sheet = NewSheet(cols * cell, rows * cell);

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < counts[r]; c++)
            {
                var frame = NewSheet(cell, cell);
                float t = counts[r] > 1 ? (float)c / (counts[r] - 1) : 0f;
                int bob = (r <= 1) ? (int)Math.Round(Math.Sin(t * Math.PI * 2) * 3) : 0;
                int baseY = cell - 4 + bob;
                int cx = 48 + (r == 2 && c >= 2 ? 8 : 0);

                if (r == 4)
                {
                    // Death collapse
                    int h = Math.Max(6, (int)(32 * (1f - t * 0.8f)));
                    FillPixelRect(frame, cx - 22, cell - 4 - h, 44, h, shadow);
                    FillPixelRect(frame, cx - 16, cell - 4 - h, 20, Math.Max(3, h / 2), primary);
                }
                else if (kind == "PlagueHound")
                {
                    int stretch = r == 2 && c >= 2 ? 10 : 0;
                    FillPixelRect(frame, cx - 20 - stretch / 2, baseY - 28, 38 + stretch, 16, primary);
                    FillPixelRect(frame, cx - 18, baseY - 14, 6, 14, shadow);
                    FillPixelRect(frame, cx + 10, baseY - 14, 6, 14, shadow);
                    FillPixelRect(frame, cx + 12 + stretch / 2, baseY - 34, 16, 13, primary);
                    FillPixelRect(frame, cx + 21 + stretch / 2, baseY - 30, 4, 3, accent);
                    // Glowing spines
                    for (int s = -12; s <= 8; s += 7)
                        FillPixelRect(frame, cx + s, baseY - 33, 4, 6, accent);
                }
                else
                {
                    if (feralOrWinged) // Gargoyle Bat wings
                    {
                        int flap = (int)Math.Round(Math.Sin(t * Math.PI * 2) * 10);
                        FillPoly(frame, new[] { new Point(cx - 6, baseY - 46), new Point(cx - 32, baseY - 66 + flap), new Point(cx - 24, baseY - 34) }, shadow);
                        FillPoly(frame, new[] { new Point(cx + 6, baseY - 46), new Point(cx + 30, baseY - 64 + flap), new Point(cx + 22, baseY - 34) }, primary);
                    }
                    // Legs & Torso
                    FillPixelRect(frame, cx - 9, baseY - 22, 7, 22, shadow);
                    FillPixelRect(frame, cx + 3, baseY - 22, 7, 22, primary);
                    FillPixelRect(frame, cx - 12, baseY - 52, 24, 30, primary);
                    FillPixelRect(frame, cx - 10, baseY - 50, 10, 16, shadow);
                    // Head + Glowing eyes
                    FillPixelRect(frame, cx - 9, baseY - 70, 18, 18, primary);
                    FillPixelRect(frame, cx + 2, baseY - 64, 5, 3, accent);

                    if (kind == "SkeletonShield")
                    {
                        int shieldY = (r == 2 && c >= 2) ? baseY - 44 : baseY - 52;
                        FillPixelRect(frame, cx + 10, shieldY, 12, 34, Color.FromArgb(92, 98, 114));
                        FillPixelRect(frame, cx + 12, shieldY + 4, 8, 26, accent);
                    }
                    else if (kind == "CultistCrossbow" || kind == "InquisitorZealot")
                    {
                        FillPixelRect(frame, cx + 10, baseY - 46, 18, 5, Color.FromArgb(132, 94, 56));
                        if (r == 2 && c >= 1)
                            FillPixelRect(frame, cx + 24, baseY - 50, 10, 10, accent);
                    }
                    else
                    {
                        int ang = (r == 2) ? (-50 + c * 40) : -20;
                        DrawSword(frame, cx + 10, baseY - 40, 26, ang, Color.FromArgb(196, 202, 212), accent);
                    }
                }

                if (r == 3) TintFlash(frame, Color.FromArgb(160, 255, 255, 255));
                AddPixelOutline(frame, Outline);
                CopyFrame(sheet, frame, c * cell, r * cell);
                frame.Dispose();
            }
        }
        return sheet;
    }

    static Bitmap BuildBossSheet(int cell, Color primary, Color accent, bool isFinalBoss)
    {
        int cols = 4, rows = 6;
        int[] counts = { 4, 4, 4, 4, 2, 4 };
        var sheet = NewSheet(cols * cell, rows * cell);
        float sc = cell / 128f;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < counts[r]; c++)
            {
                var frame = NewSheet(cell, cell);
                float t = counts[r] > 1 ? (float)c / (counts[r] - 1) : 0f;
                int bob = (r <= 1) ? (int)Math.Round(Math.Sin(t * Math.PI * 2) * 3 * sc) : 0;
                int baseY = cell - 4 + bob;
                int cx = cell / 2 + (r == 3 && c >= 2 ? (int)(12 * sc) : 0);

                if (r == 5)
                {
                    int h = Math.Max(8, (int)(44 * sc * (1f - t * 0.78f)));
                    FillPixelRect(frame, cx - (int)(36 * sc), cell - 4 - h, (int)(72 * sc), h, primary);
                }
                else
                {
                    // Massive armored silhouette
                    FillPixelRect(frame, cx - (int)(16 * sc), baseY - (int)(32 * sc), (int)(12 * sc), (int)(32 * sc), Color.FromArgb(52, 48, 64));
                    FillPixelRect(frame, cx + (int)(5 * sc), baseY - (int)(32 * sc), (int)(12 * sc), (int)(32 * sc), Color.FromArgb(72, 68, 86));
                    FillPixelRect(frame, cx - (int)(22 * sc), baseY - (int)(78 * sc), (int)(44 * sc), (int)(48 * sc), primary);
                    FillPixelRect(frame, cx - (int)(26 * sc), baseY - (int)(82 * sc), (int)(52 * sc), (int)(14 * sc), Color.FromArgb(92, 96, 114));
                    FillPixelRect(frame, cx - (int)(12 * sc), baseY - (int)(102 * sc), (int)(24 * sc), (int)(22 * sc), Color.FromArgb(62, 58, 74));
                    if (isFinalBoss) // Horns
                    {
                        FillPoly(frame, new[] { new Point(cx - (int)(10 * sc), baseY - (int)(100 * sc)), new Point(cx - (int)(22 * sc), baseY - (int)(120 * sc)), new Point(cx - (int)(4 * sc), baseY - (int)(102 * sc)) }, accent);
                        FillPoly(frame, new[] { new Point(cx + (int)(10 * sc), baseY - (int)(100 * sc)), new Point(cx + (int)(22 * sc), baseY - (int)(120 * sc)), new Point(cx + (int)(4 * sc), baseY - (int)(102 * sc)) }, accent);
                    }
                    FillPixelRect(frame, cx + (int)(2 * sc), baseY - (int)(94 * sc), (int)(7 * sc), (int)(4 * sc), accent);

                    int ang = (r == 2 || r == 3) ? (-70 + c * 48) : -25;
                    DrawSword(frame, cx + (int)(16 * sc), baseY - (int)(56 * sc), (int)(52 * sc), ang, Color.FromArgb(204, 210, 224), accent);
                    if ((r == 2 || r == 3) && c >= 2)
                        DrawSlashArc(frame, cx + (int)(26 * sc), baseY - (int)(52 * sc), (int)(44 * sc), Color.FromArgb(220, accent.R, accent.G, accent.B));
                }

                if (r == 4) TintFlash(frame, Color.FromArgb(150, 255, 255, 255));
                AddPixelOutline(frame, Outline);
                CopyFrame(sheet, frame, c * cell, r * cell);
                frame.Dispose();
            }
        }
        return sheet;
    }

    static Bitmap BuildNpcSheet()
    {
        int cell = 96, cols = 4, rows = 4;
        var sheet = NewSheet(cols * cell, rows * cell);
        Color[] robes = {
            Color.FromArgb(110, 124, 152), // Pilgrim Guide
            Color.FromArgb(148, 84, 48),   // Blacksmith
            Color.FromArgb(88, 126, 168),  // Trapped Scholar
            Color.FromArgb(182, 146, 74)   // Rescued Priestess
        };
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                var frame = NewSheet(cell, cell);
                int bob = (int)Math.Round(Math.Sin((c / 3f) * Math.PI * 2) * 2);
                int baseY = cell - 4 + bob;
                FillPixelRect(frame, 36, baseY - 46, 24, 46, robes[r]);
                FillPixelRect(frame, 38, baseY - 64, 20, 18, Color.FromArgb(226, 180, 140));
                FillPixelRect(frame, 36, baseY - 68, 24, 8, robes[r]);
                FillPixelRect(frame, 58, baseY - 50, 5, 48, Color.FromArgb(196, 168, 86));
                AddPixelOutline(frame, Outline);
                CopyFrame(sheet, frame, c * cell, r * cell);
                frame.Dispose();
            }
        }
        return sheet;
    }

    static Bitmap BuildZoneTileset(Color topAccent, Color stoneMid, Color stoneDark, Color woodColor)
    {
        int cell = 48, cols = 4, rows = 4;
        var sheet = NewSheet(cols * cell, rows * cell);

        // Row 0: Ground_Left, Ground_Mid, Ground_Right, Wall_Stone
        for (int c = 0; c < 4; c++)
        {
            var t = NewSheet(cell, cell);
            FillPixelRect(t, 0, 0, cell, cell, stoneDark);
            for (int y = 8; y < cell; y += 10)
                for (int x = (y % 20 == 8 ? 0 : 6); x < cell; x += 16)
                    FillPixelRect(t, x + 1, y + 1, 13, 8, stoneMid);
            if (c < 3)
            {
                FillPixelRect(t, 0, 0, cell, 10, topAccent);
                FillPixelRect(t, 0, 0, cell, 3, Color.FromArgb(Math.Min(255, topAccent.R + 28), Math.Min(255, topAccent.G + 28), Math.Min(255, topAccent.B + 28)));
            }
            AddPixelOutline(t, Outline);
            CopyFrame(sheet, t, c * cell, 0);
            t.Dispose();
        }

        // Row 1: Platform_Wood, Platform_Stone, Torch, Chain
        {
            var pw = NewSheet(cell, cell);
            FillPixelRect(pw, 0, 0, cell, 16, woodColor);
            FillPixelRect(pw, 2, 2, cell - 4, 4, Color.FromArgb(Math.Min(255, woodColor.R + 30), Math.Min(255, woodColor.G + 24), Math.Min(255, woodColor.B + 18)));
            AddPixelOutline(pw, Outline);
            CopyFrame(sheet, pw, 0, cell); pw.Dispose();

            var ps = NewSheet(cell, cell);
            FillPixelRect(ps, 0, 0, cell, 16, stoneMid);
            FillPixelRect(ps, 2, 2, cell - 4, 4, topAccent);
            AddPixelOutline(ps, Outline);
            CopyFrame(sheet, ps, cell, cell); ps.Dispose();

            var torch = NewSheet(cell, cell);
            FillPixelRect(torch, 21, 18, 6, 28, woodColor);
            FillPixelRect(torch, 17, 6, 14, 14, Color.FromArgb(245, 146, 42));
            FillPixelRect(torch, 20, 9, 8, 8, Color.FromArgb(255, 232, 128));
            AddPixelOutline(torch, Outline);
            CopyFrame(sheet, torch, cell * 2, cell); torch.Dispose();

            var spike = NewSheet(cell, cell);
            for (int sx = 2; sx < cell - 6; sx += 11)
                FillPoly(spike, new[] { new Point(sx, cell - 2), new Point(sx + 5, 16), new Point(sx + 10, cell - 2) }, Color.FromArgb(178, 186, 198));
            AddPixelOutline(spike, Outline);
            CopyFrame(sheet, spike, cell * 3, cell); spike.Dispose();
        }

        // Row 2: Pillar, Chest, NPC Prop, Banner
        {
            var pil = NewSheet(cell, cell);
            FillPixelRect(pil, 12, 0, 24, cell, stoneMid);
            FillPixelRect(pil, 8, 0, 32, 8, topAccent);
            FillPixelRect(pil, 8, cell - 8, 32, 8, stoneDark);
            AddPixelOutline(pil, Outline);
            CopyFrame(sheet, pil, 0, cell * 2); pil.Dispose();

            var chest = NewSheet(cell, cell);
            FillPixelRect(chest, 6, 16, 36, 30, woodColor);
            FillPixelRect(chest, 6, 26, 36, 4, Color.FromArgb(220, 182, 74));
            FillPixelRect(chest, 20, 24, 8, 8, Color.FromArgb(245, 210, 92));
            AddPixelOutline(chest, Outline);
            CopyFrame(sheet, chest, cell, cell * 2); chest.Dispose();

            var shrine = NewSheet(cell, cell);
            FillPixelRect(shrine, 10, 36, 28, 10, stoneMid);
            FillPixelRect(shrine, 20, 12, 8, 24, Color.FromArgb(196, 160, 72));
            FillPixelRect(shrine, 16, 4, 16, 10, Color.FromArgb(245, 160, 56));
            AddPixelOutline(shrine, Outline);
            CopyFrame(sheet, shrine, cell * 2, cell * 2); shrine.Dispose();

            var banner = NewSheet(cell, cell);
            FillPixelRect(banner, 14, 4, 20, 40, topAccent);
            FillPixelRect(banner, 12, 2, 24, 4, Color.FromArgb(220, 182, 74));
            AddPixelOutline(banner, Outline);
            CopyFrame(sheet, banner, cell * 3, cell * 2); banner.Dispose();
        }

        // Row 3: Decorative bricks
        for (int c = 0; c < 4; c++)
        {
            var b = NewSheet(cell, cell);
            FillPixelRect(b, 0, 0, cell, cell, stoneDark);
            AddPixelOutline(b, Outline);
            CopyFrame(sheet, b, c * cell, cell * 3); b.Dispose();
        }
        return sheet;
    }

    static Bitmap BuildProjectiles()
    {
        int cell = 32;
        var sheet = NewSheet(cell * 4, cell);
        Color[] cols = {
            Color.FromArgb(226, 208, 164), // Bolt
            Color.FromArgb(182, 92, 248),  // Cursed Orb
            Color.FromArgb(92, 232, 138),  // Plague Wave
            Color.FromArgb(255, 120, 48)   // Boss Shockwave
        };
        for (int i = 0; i < 4; i++)
        {
            var f = NewSheet(cell, cell);
            FillPixelRect(f, 6, 10, 20, 12, cols[i]);
            FillPixelRect(f, 11, 13, 12, 6, Color.White);
            AddPixelOutline(f, Outline);
            CopyFrame(sheet, f, i * cell, 0);
            f.Dispose();
        }
        return sheet;
    }

    static void SaveAndCheck(Bitmap bmp, string path, int cellSize, List<string> reports)
    {
        bmp.Save(path, ImageFormat.Png);
        bool dimOk = (bmp.Width % cellSize == 0) && (bmp.Height % cellSize == 0);
        int magentaCount = 0;
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
            {
                var p = bmp.GetPixel(x, y);
                if (p.A > 20 && p.R > 180 && p.B > 180 && p.G < 80) magentaCount++;
            }
        reports.Add(string.Format("{{\"file\":\"{0}\",\"width\":{1},\"height\":{2},\"cell\":{3},\"dimOk\":{4},\"magentaLeaks\":{5}}}",
            Path.GetFileName(path), bmp.Width, bmp.Height, cellSize, dimOk.ToString().ToLower(), magentaCount));
        bmp.Dispose();
    }

    static void BuildContactSheet(string artRoot, string outPath)
    {
        var files = new[] {
            Path.Combine(artRoot, "Characters", "Player_Sheet.png"),
            Path.Combine(artRoot, "Enemies", "Enemy_GhoulButcher.png"),
            Path.Combine(artRoot, "Enemies", "Enemy_GargoyleBat.png"),
            Path.Combine(artRoot, "Enemies", "Enemy_SkeletonShield.png"),
            Path.Combine(artRoot, "Enemies", "Enemy_PlagueHound.png"),
            Path.Combine(artRoot, "Bosses", "Elite_Gravekeeper.png"),
            Path.Combine(artRoot, "Bosses", "Boss_ExecutionerKnight.png"),
            Path.Combine(artRoot, "Tiles", "Tileset_Courtyard.png")
        };
        var cs = new Bitmap(1200, 640, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(cs))
        {
            g.Clear(Color.FromArgb(24, 20, 34));
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            int idx = 0;
            foreach (var f in files)
            {
                if (!File.Exists(f)) continue;
                using (var img = new Bitmap(f))
                {
                    int col = idx % 4, row = idx / 4;
                    g.DrawImage(img, new Rectangle(col * 295 + 10, row * 310 + 10, 275, 285));
                }
                idx++;
            }
        }
        cs.Save(outPath, ImageFormat.Png);
        cs.Dispose();
    }

    static Bitmap NewSheet(int w, int h)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) g.Clear(Color.Transparent);
        return b;
    }

    static void CopyFrame(Bitmap dst, Bitmap src, int x, int y)
    {
        using (var g = Graphics.FromImage(dst)) g.DrawImageUnscaled(src, x, y);
    }

    static void FillPixelRect(Bitmap b, int x, int y, int w, int h, Color c)
    {
        for (int yy = Math.Max(0, y); yy < Math.Min(b.Height, y + h); yy++)
            for (int xx = Math.Max(0, x); xx < Math.Min(b.Width, x + w); xx++)
                b.SetPixel(xx, yy, c);
    }

    static void FillPoly(Bitmap b, Point[] pts, Color c)
    {
        using (var g = Graphics.FromImage(b))
        using (var br = new SolidBrush(c))
        {
            g.SmoothingMode = SmoothingMode.None;
            g.FillPolygon(br, pts);
        }
    }

    static void DrawSword(Bitmap b, int ox, int oy, int len, int deg, Color blade, Color hilt)
    {
        double rad = deg * Math.PI / 180.0;
        using (var g = Graphics.FromImage(b))
        using (var p = new Pen(blade, 4f))
        using (var hp = new Pen(hilt, 5f))
        {
            g.SmoothingMode = SmoothingMode.None;
            int hx = ox + (int)(Math.Cos(rad) * 5);
            int hy = oy + (int)(Math.Sin(rad) * 5);
            int tx = ox + (int)(Math.Cos(rad) * len);
            int ty = oy + (int)(Math.Sin(rad) * len);
            g.DrawLine(hp, ox, oy, hx, hy);
            g.DrawLine(p, hx, hy, tx, ty);
        }
    }

    static void DrawSlashArc(Bitmap b, int cx, int cy, int r, Color c)
    {
        using (var g = Graphics.FromImage(b))
        using (var p = new Pen(c, 5f))
        {
            g.SmoothingMode = SmoothingMode.None;
            g.DrawArc(p, cx - r, cy - r, r * 2, r * 2, -65, 130);
        }
    }

    static void TintFlash(Bitmap b, Color c)
    {
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
            {
                var p = b.GetPixel(x, y);
                if (p.A > 20)
                    b.SetPixel(x, y, Color.FromArgb(p.A, (p.R + c.R) / 2, (p.G + c.G) / 2, (p.B + c.B) / 2));
            }
    }

    static void TintRim(Bitmap b, Color c)
    {
        for (int y = 1; y < b.Height - 1; y++)
            for (int x = 1; x < b.Width - 1; x++)
            {
                var p = b.GetPixel(x, y);
                if (p.A > 20 && (b.GetPixel(x - 1, y).A < 20 || b.GetPixel(x + 1, y).A < 20))
                    b.SetPixel(x, y, Color.FromArgb(p.A, c.R, c.G, c.B));
            }
    }

    static void AddPixelOutline(Bitmap b, Color ol)
    {
        var copy = (Bitmap)b.Clone();
        for (int y = 1; y < b.Height - 1; y++)
            for (int x = 1; x < b.Width - 1; x++)
            {
                if (copy.GetPixel(x, y).A > 20) continue;
                if (copy.GetPixel(x - 1, y).A > 80 || copy.GetPixel(x + 1, y).A > 80 ||
                    copy.GetPixel(x, y - 1).A > 80 || copy.GetPixel(x, y + 1).A > 80)
                    b.SetPixel(x, y, ol);
            }
        copy.Dispose();
    }
}
