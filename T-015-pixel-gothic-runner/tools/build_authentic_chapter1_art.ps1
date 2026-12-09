$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$opus = Join-Path $root 'Assets\Art\OpusAssets'
$opusRaw = Join-Path $opus '_raw'
$out = Join-Path $root 'Assets\Art\Chapter1'
$srcRaw = Join-Path $root 'ArtSource\Chapter1\_raw'
New-Item -ItemType Directory -Force -Path $srcRaw | Out-Null

# Stage our 2 new AI-generated high-res sheets into ArtSource/Chapter1/_raw
$gargoyleSrc = "C:\Users\rog\.gemini\antigravity\brain\4acf47d5-2a94-4614-91c5-e542a7826a36\gargoyle_demon_sprite_sheet_v2_1796830269362.jpg"
$houndSrc    = "C:\Users\rog\.gemini\antigravity\brain\4acf47d5-2a94-4614-91c5-e542a7826a36\undead_plague_hound_spritesheet_1796830270997.jpg"
if (Test-Path $gargoyleSrc) { Copy-Item $gargoyleSrc (Join-Path $srcRaw 'gargoyle_raw.jpg') -Force }
if (Test-Path $houndSrc)    { Copy-Item $houndSrc    (Join-Path $srcRaw 'hound_raw.jpg') -Force }

Add-Type -Path (Join-Path $PSScriptRoot 'SpriteTool.cs') -ReferencedAssemblies System.Drawing
Add-Type -AssemblyName System.Drawing

Add-Type -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;

public static class AuthenticSheetHelper {
    public static Bitmap ResizeSheetNearest(string srcPath, int dstCellW, int cols, int rows) {
        using (var src = new Bitmap(srcPath)) {
            int dstW = cols * dstCellW, dstH = rows * dstCellW;
            var dst = new Bitmap(dstW, dstH, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(dst)) {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(src, new Rectangle(0, 0, dstW, dstH), new Rectangle(0, 0, src.Width, src.Height), GraphicsUnit.Pixel);
            }
            return dst;
        }
    }

    public static Bitmap ApplyHitAndDeathRows(Bitmap sheet, int cell) {
        // Apply white hit flash on Row 3 (2 frames), and crumbling fade-down on Row 4 (4 frames)
        for (int c = 0; c < 2; c++) ApplyFlash(sheet, c * cell, 3 * cell, cell);
        for (int c = 0; c < 4; c++) ApplyCollapse(sheet, c * cell, 4 * cell, cell, (c + 1) / 4f);
        return sheet;
    }

    public static Bitmap RecolorSheet(Bitmap src, float rMul, float gMul, float bMul, int hueShift) {
        var dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        for (int y = 0; y < src.Height; y++) {
            for (int x = 0; x < src.Width; x++) {
                var p = src.GetPixel(x, y);
                if (p.A < 20) { dst.SetPixel(x, y, Color.Transparent); continue; }
                int r = Math.Min(255, Math.Max(0, (int)(p.R * rMul + hueShift)));
                int g = Math.Min(255, Math.Max(0, (int)(p.G * gMul)));
                int b = Math.Min(255, Math.Max(0, (int)(p.B * bMul)));
                dst.SetPixel(x, y, Color.FromArgb(p.A, r, g, b));
            }
        }
        return dst;
    }

    public static Bitmap AddTowerShield(Bitmap src, int cell, int cols, int rows) {
        var dst = (Bitmap)src.Clone();
        using (var g = Graphics.FromImage(dst)) {
            g.SmoothingMode = SmoothingMode.None;
            for (int r = 0; r < rows; r++) {
                if (r == 4) continue; // death row
                int count = (r == 3) ? 2 : cols;
                for (int c = 0; c < count; c++) {
                    int sx = c * cell + (int)(cell * 0.56f);
                    int sy = r * cell + (int)(cell * 0.36f);
                    int sw = (int)(cell * 0.16f);
                    int sh = (int)(cell * 0.42f);
                    using (var bDark = new SolidBrush(Color.FromArgb(245, 22, 24, 34)))
                    using (var bIron = new SolidBrush(Color.FromArgb(255, 92, 108, 134)))
                    using (var bTrim = new SolidBrush(Color.FromArgb(255, 206, 174, 92))) {
                        g.FillRectangle(bDark, sx - 1, sy - 1, sw + 2, sh + 2);
                        g.FillRectangle(bIron, sx, sy, sw, sh);
                        g.FillRectangle(bTrim, sx + 2, sy + 2, sw - 4, 3);
                        g.FillRectangle(bTrim, sx + 2, sy + sh - 5, sw - 4, 3);
                        g.FillRectangle(bTrim, sx + sw / 2 - 1, sy + 6, 3, sh - 12);
                    }
                }
            }
        }
        return dst;
    }

    public static Bitmap BuildNpcFromTile(string tilesetPath, int cell) {
        using (var ts = new Bitmap(tilesetPath)) {
            // Prop_NPC is at col=2, row=2 in 128x96 Level_Tileset (32x32 cells)
            var npcCrop = ts.Clone(new Rectangle(64, 64, 32, 32), PixelFormat.Format32bppArgb);
            var sheet = new Bitmap(cell * 4, cell * 4, PixelFormat.Format32bppArgb);
            float[,] tints = {
                { 1.00f, 1.00f, 1.00f }, // Guide
                { 1.25f, 0.90f, 0.72f }, // Blacksmith
                { 0.80f, 1.05f, 1.25f }, // Scholar
                { 1.18f, 1.08f, 0.78f }  // Priestess
            };
            using (var g = Graphics.FromImage(sheet)) {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                for (int r = 0; r < 4; r++) {
                    var recolored = RecolorSheet(npcCrop, tints[r, 0], tints[r, 1], tints[r, 2], 0);
                    for (int c = 0; c < 4; c++) {
                        int bob = (c == 1 || c == 2) ? -2 : 0;
                        int sz = (int)(cell * 0.84f);
                        int dx = c * cell + (cell - sz) / 2;
                        int dy = r * cell + (cell - sz - 3) + bob;
                        g.DrawImage(recolored, new Rectangle(dx, dy, sz, sz), new Rectangle(0, 0, 32, 32), GraphicsUnit.Pixel);
                    }
                    recolored.Dispose();
                }
            }
            npcCrop.Dispose();
            return sheet;
        }
    }

    public static Bitmap BuildAuthenticZoneTileset(string opusTilesetPath, int cell, float rM, float gM, float bM) {
        // Source Level_Tileset.png is 128x96 (4x3 of 32x32); output is 192x192 (4x4 of 48x48)
        using (var src = new Bitmap(opusTilesetPath)) {
            var sheet = new Bitmap(cell * 4, cell * 4, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(sheet)) {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                // Copy first 3 rows (Ground_Left/Mid/Right/Wall, Platform_Wood/Stone/Torch/Chain, Pillar/Chest/NPC)
                for (int r = 0; r < 3; r++) {
                    for (int c = 0; c < 4; c++) {
                        if (r == 2 && c == 3) continue;
                        var tile = src.Clone(new Rectangle(c * 32, r * 32, 32, 32), PixelFormat.Format32bppArgb);
                        var tinted = (r < 2 && !(r == 1 && c == 2)) ? RecolorSheet(tile, rM, gM, bM, 0) : (Bitmap)tile.Clone();
                        g.DrawImage(tinted, new Rectangle(c * cell, r * cell, cell, cell), new Rectangle(0, 0, 32, 32), GraphicsUnit.Pixel);
                        tinted.Dispose();
                        tile.Dispose();
                    }
                }
                // Put crisp pixel-shaded iron spikes at (3, 1) replacing Chain for SpikeTrap!
                using (var bOut = new SolidBrush(Color.FromArgb(255, 14, 10, 18)))
                using (var bMetal = new SolidBrush(Color.FromArgb(255, 168, 178, 194)))
                using (var bHi = new SolidBrush(Color.FromArgb(255, 224, 232, 245))) {
                    int ox = 3 * cell, oy = 1 * cell;
                    g.SetClip(new Rectangle(ox, oy, cell, cell));
                    g.Clear(Color.Transparent);
                    g.ResetClip();
                    for (int sx = 2; sx < cell - 4; sx += 11) {
                        var pts = new[] { new Point(ox + sx, oy + cell - 2), new Point(ox + sx + 5, oy + 12), new Point(ox + sx + 10, oy + cell - 2) };
                        g.FillPolygon(bOut, new[] { new Point(ox + sx - 1, oy + cell - 1), new Point(ox + sx + 5, oy + 10), new Point(ox + sx + 11, oy + cell - 1) });
                        g.FillPolygon(bMetal, pts);
                        g.DrawLine(new Pen(bHi, 2f), ox + sx + 5, oy + 14, ox + sx + 3, oy + cell - 3);
                    }
                }
                // Put Banner & Shrine at (2, 2) and (3, 2)
                var pil = src.Clone(new Rectangle(0, 64, 32, 32), PixelFormat.Format32bppArgb);
                var shrine = RecolorSheet(pil, 1.35f, 1.15f, 0.75f, 10);
                g.DrawImage(shrine, new Rectangle(2 * cell, 2 * cell, cell, cell), new Rectangle(0, 0, 32, 32), GraphicsUnit.Pixel);
                shrine.Dispose(); pil.Dispose();
            }
            return sheet;
        }
    }

    static void ApplyFlash(Bitmap b, int ox, int oy, int cell) {
        for (int y = oy; y < oy + cell; y++)
            for (int x = ox; x < ox + cell; x++) {
                var p = b.GetPixel(x, y);
                if (p.A > 20) b.SetPixel(x, y, Color.FromArgb(p.A, Math.Min(255, (p.R + 245) / 2), Math.Min(255, (p.G + 245) / 2), Math.Min(255, (p.B + 245) / 2)));
            }
    }

    static void ApplyCollapse(Bitmap b, int ox, int oy, int cell, float prog) {
        var slice = b.Clone(new Rectangle(ox, oy, cell, cell), PixelFormat.Format32bppArgb);
        for (int y = oy; y < oy + cell; y++)
            for (int x = ox; x < ox + cell; x++) b.SetPixel(x, y, Color.Transparent);
        int newH = Math.Max(8, (int)(cell * (1f - prog * 0.72f)));
        using (var g = Graphics.FromImage(b)) {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(slice, new Rectangle(ox, oy + cell - newH, cell, newH), new Rectangle(0, 0, cell, cell), GraphicsUnit.Pixel);
        }
        slice.Dispose();
    }
}
"@ -ReferencedAssemblies System.Drawing

# 1. Player_Sheet.png (96x96) from authentic OpusAssets Player_Sheet.png (exact same beloved Demo Knight!)
$pDst = Join-Path $out 'Characters\Player_Sheet.png'
$pBmp = [AuthenticSheetHelper]::ResizeSheetNearest((Join-Path $opus 'Player_Sheet.png'), 96, 6, 10)
$pBmp.Save($pDst); $pBmp.Dispose()

# 2. Enemy_GhoulButcher.png (96x96) & Enemy_CultistCrossbow.png (96x96) from authentic OpusAssets
$gBmp = [AuthenticSheetHelper]::ResizeSheetNearest((Join-Path $opus 'Enemy_Melee.png'), 96, 4, 5)
$gBmp.Save((Join-Path $out 'Enemies\Enemy_GhoulButcher.png'))

$cBmp = [AuthenticSheetHelper]::ResizeSheetNearest((Join-Path $opus 'Enemy_Ranged.png'), 96, 4, 4)
# Expand 4x4 Cultist to 4x5 by adding Hit (row 3) & Death (row 4) properly (already has Idle, Shoot, Hit, Death at 0..3 -> map Attack=Shoot, Hit=Hit, Death=Death, Move=Idle)
$c5 = New-Object System.Drawing.Bitmap (96*4), (96*5), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$cg = [System.Drawing.Graphics]::FromImage($c5); $cg.Clear([System.Drawing.Color]::Transparent)
$cg.DrawImage($cBmp, (New-Object System.Drawing.Rectangle 0, 0, (96*4), 96), (New-Object System.Drawing.Rectangle 0, 0, (96*4), 96), [System.Drawing.GraphicsUnit]::Pixel) # Idle -> 0
$cg.DrawImage($cBmp, (New-Object System.Drawing.Rectangle 0, 96, (96*4), 96), (New-Object System.Drawing.Rectangle 0, 0, (96*4), 96), [System.Drawing.GraphicsUnit]::Pixel) # Move -> 1
$cg.DrawImage($cBmp, (New-Object System.Drawing.Rectangle 0, (96*2), (96*4), (96*3)), (New-Object System.Drawing.Rectangle 0, 96, (96*4), (96*3)), [System.Drawing.GraphicsUnit]::Pixel) # Shoot,Hit,Death -> 2..4
$cg.Dispose(); $cBmp.Dispose()
$c5.Save((Join-Path $out 'Enemies\Enemy_CultistCrossbow.png'))

# 3. Enemy_GargoyleBat.png & Enemy_PlagueHound.png from our brand-new AI-generated high-res pixel sheets!
function Build4x5Sheet($rawBmp, $rows2x4, $cell) {
    $r0 = [SpriteTool]::Fit($rows2x4[0], 4, "R0")
    $r1 = [SpriteTool]::Fit($rows2x4[1], 4, "R1")
    $hit = New-Object 'System.Collections.Generic.List[System.Drawing.Rectangle]'
    $hit.Add($r0[0]); $hit.Add($r1[0])
    $all = New-Object 'System.Collections.Generic.List[System.Collections.Generic.List[System.Drawing.Rectangle]]'
    $all.Add($r0); $all.Add($r0); $all.Add($r1); $all.Add($hit); $all.Add($r1)
    $sheet = [SpriteTool]::BuildSheet($rawBmp, $all, $cell, 4, 0.90)
    return [AuthenticSheetHelper]::ApplyHitAndDeathRows($sheet, $cell)
}

$px = $null
$garBmp = [SpriteTool]::KeyBitmap((Join-Path $srcRaw 'gargoyle_raw.jpg'), [ref]$px)
$grows = [SpriteTool]::Detect($px, $garBmp.Width, $garBmp.Height)
$gSheet = Build4x5Sheet $garBmp $grows 96
$gSheet.Save((Join-Path $out 'Enemies\Enemy_GargoyleBat.png')); $gSheet.Dispose(); $garBmp.Dispose()

$px = $null
$hbmp = [SpriteTool]::KeyBitmap((Join-Path $srcRaw 'hound_raw.jpg'), [ref]$px)
$hrows = [SpriteTool]::Detect($px, $hbmp.Width, $hbmp.Height)
$hSheet = Build4x5Sheet $hbmp $hrows 96
$hSheet.Save((Join-Path $out 'Enemies\Enemy_PlagueHound.png')); $hSheet.Dispose(); $hbmp.Dispose()

# 4. Enemy_SkeletonShield.png (96x96 iron-armored shield guard derived from Boss/Ghoul shaded pixels + gothic tower shield)
$sRecol = [AuthenticSheetHelper]::RecolorSheet($gBmp, 1.32, 1.28, 1.22, 15)
$sShield = [AuthenticSheetHelper]::AddTowerShield($sRecol, 96, 4, 5)
$sShield.Save((Join-Path $out 'Enemies\Enemy_SkeletonShield.png')); $sRecol.Dispose(); $sShield.Dispose(); $gBmp.Dispose()

# 5. Enemy_InquisitorZealot.png (96x96 crimson-gold cathedral priest derived from authentic Cultist shaded pixels)
$zRecol = [AuthenticSheetHelper]::RecolorSheet($c5, 1.48, 0.72, 0.78, 18)
$zRecol.Save((Join-Path $out 'Enemies\Enemy_InquisitorZealot.png')); $zRecol.Dispose(); $c5.Dispose()

# 6. Bosses: Boss_ExecutionerKnight.png (192x192) & Elite_Gravekeeper.png (128x128) from authentic OpusAssets Boss_Elite.png!
$bBmp = [AuthenticSheetHelper]::ResizeSheetNearest((Join-Path $opus 'Boss_Elite.png'), 192, 4, 6)
$bBmp.Save((Join-Path $out 'Bosses\Boss_ExecutionerKnight.png')); $bBmp.Dispose()

$eBase = [AuthenticSheetHelper]::ResizeSheetNearest((Join-Path $opus 'Boss_Elite.png'), 128, 4, 6)
$eRecol = [AuthenticSheetHelper]::RecolorSheet($eBase, 0.76, 1.18, 0.96, 0)
$eRecol.Save((Join-Path $out 'Bosses\Elite_Gravekeeper.png')); $eBase.Dispose(); $eRecol.Dispose()

# 7. NPC_Sheet.png & 4 Zone Tilesets from authentic OpusAssets Level_Tileset.png!
$npcBmp = [AuthenticSheetHelper]::BuildNpcFromTile((Join-Path $opus 'Level_Tileset.png'), 96)
$npcBmp.Save((Join-Path $out 'NPCs\NPC_Sheet.png')); $npcBmp.Dispose()

[AuthenticSheetHelper]::BuildAuthenticZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 1.00, 1.00, 1.00).Save((Join-Path $out 'Tiles\Tileset_Courtyard.png'))
[AuthenticSheetHelper]::BuildAuthenticZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 0.82, 1.08, 1.15).Save((Join-Path $out 'Tiles\Tileset_Belltower.png'))
[AuthenticSheetHelper]::BuildAuthenticZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 0.88, 1.12, 0.96).Save((Join-Path $out 'Tiles\Tileset_Catacomb.png'))
[AuthenticSheetHelper]::BuildAuthenticZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 1.25, 0.84, 0.90).Save((Join-Path $out 'Tiles\Tileset_Cathedral.png'))

# 8. Contact sheet for visual inspection
$files = @(
    (Join-Path $out 'Characters\Player_Sheet.png'),
    (Join-Path $out 'Enemies\Enemy_GhoulButcher.png'),
    (Join-Path $out 'Enemies\Enemy_GargoyleBat.png'),
    (Join-Path $out 'Enemies\Enemy_PlagueHound.png'),
    (Join-Path $out 'Enemies\Enemy_SkeletonShield.png'),
    (Join-Path $out 'Enemies\Enemy_InquisitorZealot.png'),
    (Join-Path $out 'Bosses\Boss_ExecutionerKnight.png'),
    (Join-Path $out 'Tiles\Tileset_Courtyard.png')
)
$cs = New-Object System.Drawing.Bitmap 1280, 660, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$cg = [System.Drawing.Graphics]::FromImage($cs); $cg.Clear([System.Drawing.Color]::FromArgb(24,20,34))
$cg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
for ($i = 0; $i -lt $files.Count; $i++) {
    $img = New-Object System.Drawing.Bitmap $files[$i]
    $col = $i % 4; $row = [Math]::Floor($i / 4)
    $cg.DrawImage($img, (New-Object System.Drawing.Rectangle ($col*315+10), ($row*320+10), 295, 300))
    $img.Dispose()
}
$cg.Dispose()
$cs.Save((Join-Path $root 'ArtSource\Chapter1\contact_sheet.png')); $cs.Dispose()
Write-Output 'AUTHENTIC_CHAPTER1_ART_DONE'
