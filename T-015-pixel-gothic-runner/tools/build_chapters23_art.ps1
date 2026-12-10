$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$opus = Join-Path $root 'Assets\Art\OpusAssets'
$ch1 = Join-Path $root 'Assets\Art\Chapter1'
$out2 = Join-Path $root 'Assets\Art\Chapter2'
$out3 = Join-Path $root 'Assets\Art\Chapter3'
$srcRaw = Join-Path $root 'ArtSource\Chapters23\_raw'
New-Item -ItemType Directory -Force -Path $srcRaw | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $root 'ArtSource\Chapters23') | Out-Null
foreach ($o in @($out2, $out3)) {
    foreach ($sub in @('Backgrounds', 'Tiles', 'Enemies', 'Bosses')) {
        New-Item -ItemType Directory -Force -Path (Join-Path $o $sub) | Out-Null
    }
}

$alchSrc   = "C:\Users\rog\.gemini\antigravity\brain\4acf47d5-2a94-4614-91c5-e542a7826a36\plague_doctor_alchemist_spritesheet_1796866746298.jpg"
$archbSrc  = "C:\Users\rog\.gemini\antigravity\brain\4acf47d5-2a94-4614-91c5-e542a7826a36\crimson_plague_archbishop_sheet_1796866772044.jpg"
$archonSrc = "C:\Users\rog\.gemini\antigravity\brain\4acf47d5-2a94-4614-91c5-e542a7826a36\fallen_eclipse_seraph_archon_boss_sheet_1796866749010.jpg"
Copy-Item $alchSrc   (Join-Path $srcRaw 'alchemist_raw.jpg') -Force
Copy-Item $archbSrc  (Join-Path $srcRaw 'archbishop_raw.jpg') -Force
Copy-Item $archonSrc (Join-Path $srcRaw 'archon_raw.jpg') -Force

Add-Type -Path (Join-Path $PSScriptRoot 'SpriteTool.cs') -ReferencedAssemblies System.Drawing
Add-Type -AssemblyName System.Drawing

Add-Type -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;

public static class Ch23ArtHelper {
    public static Bitmap ResizeNearest(string srcPath, int dstW, int dstH) {
        using (var src = new Bitmap(srcPath)) {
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

    public static Bitmap Recolor(Bitmap src, float rMul, float gMul, float bMul, int rAdd, int gAdd, int bAdd) {
        var dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        for (int y = 0; y < src.Height; y++) {
            for (int x = 0; x < src.Width; x++) {
                var p = src.GetPixel(x, y);
                if (p.A < 20) { dst.SetPixel(x, y, Color.Transparent); continue; }
                int r = Math.Min(255, Math.Max(0, (int)(p.R * rMul + rAdd)));
                int g = Math.Min(255, Math.Max(0, (int)(p.G * gMul + gAdd)));
                int b = Math.Min(255, Math.Max(0, (int)(p.B * bMul + bAdd)));
                dst.SetPixel(x, y, Color.FromArgb(p.A, r, g, b));
            }
        }
        return dst;
    }

    public static Bitmap RecolorBackground(string srcPath, float rMul, float gMul, float bMul, int rAdd, int gAdd, int bAdd) {
        using (var src = new Bitmap(srcPath)) {
            return Recolor(src, rMul, gMul, bMul, rAdd, gAdd, bAdd);
        }
    }

    public static Bitmap BuildZoneTileset(string opusTilesetPath, int cell, float rM, float gM, float bM, int rA, int gA, int bA) {
        using (var src = new Bitmap(opusTilesetPath)) {
            var sheet = new Bitmap(cell * 4, cell * 4, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(sheet)) {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                for (int r = 0; r < 3; r++) {
                    for (int c = 0; c < 4; c++) {
                        if (r == 2 && c == 3) continue;
                        var tile = src.Clone(new Rectangle(c * 32, r * 32, 32, 32), PixelFormat.Format32bppArgb);
                        var tinted = (r < 2 && !(r == 1 && c == 2)) ? Recolor(tile, rM, gM, bM, rA, gA, bA) : (Bitmap)tile.Clone();
                        g.DrawImage(tinted, new Rectangle(c * cell, r * cell, cell, cell), new Rectangle(0, 0, 32, 32), GraphicsUnit.Pixel);
                        tinted.Dispose();
                        tile.Dispose();
                    }
                }
                using (var bOut = new SolidBrush(Color.FromArgb(255, 14, 10, 18)))
                using (var bMetal = new SolidBrush(Color.FromArgb(255, 178, 188, 206)))
                using (var bHi = new SolidBrush(Color.FromArgb(255, 232, 240, 252))) {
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
                var pil = src.Clone(new Rectangle(0, 64, 32, 32), PixelFormat.Format32bppArgb);
                var shrine = Recolor(pil, rM * 1.25f, gM * 1.15f, bM * 1.25f, rA + 12, gA + 10, bA + 12);
                g.DrawImage(shrine, new Rectangle(2 * cell, 2 * cell, cell, cell), new Rectangle(0, 0, 32, 32), GraphicsUnit.Pixel);
                shrine.Dispose(); pil.Dispose();
            }
            return sheet;
        }
    }

    public static Bitmap AddCrescentScythe(Bitmap src, int cell, int cols, int rows) {
        var dst = (Bitmap)src.Clone();
        using (var g = Graphics.FromImage(dst)) {
            g.SmoothingMode = SmoothingMode.None;
            using (var pShaft = new Pen(Color.FromArgb(255, 70, 52, 96), 3f))
            using (var pBlade = new Pen(Color.FromArgb(255, 195, 130, 255), 3f))
            using (var pGlow  = new Pen(Color.FromArgb(255, 238, 210, 255), 1.5f)) {
                for (int r = 0; r < rows; r++) {
                    if (r == 4) continue;
                    int count = (r == 3) ? 2 : cols;
                    for (int c = 0; c < count; c++) {
                        int ox = c * cell;
                        int oy = r * cell;
                        int swing = (r == 2) ? (c - 1) * 8 : 0;
                        g.DrawLine(pShaft, ox + cell * 32 / 100, oy + cell * 74 / 100, ox + cell * 74 / 100, oy + cell * 22 / 100 + swing);
                        g.DrawArc(pBlade, ox + cell * 56 / 100, oy + cell * 14 / 100 + swing, cell * 32 / 100, cell * 30 / 100, 220, 155);
                        g.DrawArc(pGlow, ox + cell * 58 / 100, oy + cell * 16 / 100 + swing, cell * 28 / 100, cell * 26 / 100, 230, 130);
                    }
                }
            }
        }
        return dst;
    }

    public static Bitmap ApplyHitAndDeathRows(Bitmap sheet, int cell, int hitRow, int deathRow) {
        for (int c = 0; c < 2; c++) ApplyFlash(sheet, c * cell, hitRow * cell, cell);
        for (int c = 0; c < 4; c++) ApplyCollapse(sheet, c * cell, deathRow * cell, cell, (c + 1) / 4f);
        return sheet;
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

    public static List<List<Rectangle>> GridFallback2x4(int w, int h) {
        int cw = w / 4, ch = h / 2;
        var all = new List<List<Rectangle>>();
        for (int r = 0; r < 2; r++) {
            var row = new List<Rectangle>();
            for (int c = 0; c < 4; c++) row.Add(new Rectangle(c * cw + 4, r * ch + 4, cw - 8, ch - 8));
            all.Add(row);
        }
        return all;
    }
}
"@ -ReferencedAssemblies System.Drawing

function Get-Rows2x4($bmp, $px) {
    try {
        $rows = [SpriteTool]::Detect($px, $bmp.Width, $bmp.Height)
        if ($rows.Count -ge 2) {
            $r0 = [SpriteTool]::Fit($rows[0], 4, "R0")
            $r1 = [SpriteTool]::Fit($rows[1], 4, "R1")
            if ($r0.Count -eq 4 -and $r1.Count -eq 4) {
                return @($r0, $r1)
            }
        }
    } catch {}
    return [Ch23ArtHelper]::GridFallback2x4($bmp.Width, $bmp.Height)
}

function Build-Enemy4x5FromRaw($rawPath, $outPath, $cell) {
    $px = $null
    $bmp = [SpriteTool]::KeyBitmap($rawPath, [ref]$px)
    $rows = Get-Rows2x4 $bmp $px
    $r0 = $rows[0]; $r1 = $rows[1]
    $hit = New-Object 'System.Collections.Generic.List[System.Drawing.Rectangle]'
    $hit.Add($r0[0]); $hit.Add($r1[0])
    $all = New-Object 'System.Collections.Generic.List[System.Collections.Generic.List[System.Drawing.Rectangle]]'
    $all.Add($r0); $all.Add($r0); $all.Add($r1); $all.Add($hit); $all.Add($r1)
    $sheet = [SpriteTool]::BuildSheet($bmp, $all, $cell, 4, 0.90)
    $final = [Ch23ArtHelper]::ApplyHitAndDeathRows($sheet, $cell, 3, 4)
    $final.Save($outPath)
    $final.Dispose(); $bmp.Dispose()
}

function Build-Boss4x6FromRaw($rawPath, $outPath, $cell) {
    $px = $null
    $bmp = [SpriteTool]::KeyBitmap($rawPath, [ref]$px)
    $rows = Get-Rows2x4 $bmp $px
    $r0 = $rows[0]; $r1 = $rows[1]
    $atkB = New-Object 'System.Collections.Generic.List[System.Drawing.Rectangle]'
    $atkB.Add($r1[2]); $atkB.Add($r1[3]); $atkB.Add($r1[1]); $atkB.Add($r1[0])
    $hit = New-Object 'System.Collections.Generic.List[System.Drawing.Rectangle]'
    $hit.Add($r0[0]); $hit.Add($r1[0])
    $all = New-Object 'System.Collections.Generic.List[System.Collections.Generic.List[System.Drawing.Rectangle]]'
    $all.Add($r0); $all.Add($r0); $all.Add($r1); $all.Add($atkB); $all.Add($hit); $all.Add($r1)
    $sheet = [SpriteTool]::BuildSheet($bmp, $all, $cell, 4, 0.92)
    $final = [Ch23ArtHelper]::ApplyHitAndDeathRows($sheet, $cell, 4, 5)
    $final.Save($outPath)
    $final.Dispose(); $bmp.Dispose()
}

# === CHAPTER 2 ART ===
# Backgrounds (1920x1080 venomous emerald-crimson sewer/foundry grade)
[Ch23ArtHelper]::RecolorBackground((Join-Path $opus 'BG_Far.png'),  0.76, 1.08, 0.72, 8, 12, 0).Save((Join-Path $out2 'Backgrounds\BG_Far.png'))
[Ch23ArtHelper]::RecolorBackground((Join-Path $opus 'BG_Mid.png'),  0.80, 1.06, 0.70, 6, 8, 0).Save((Join-Path $out2 'Backgrounds\BG_Mid.png'))
[Ch23ArtHelper]::RecolorBackground((Join-Path $opus 'BG_Near.png'), 0.85, 1.04, 0.74, 4, 6, 0).Save((Join-Path $out2 'Backgrounds\BG_Near.png'))

# 4 Zone Tilesets
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 0.72, 1.18, 0.76, 0, 10, 0).Save((Join-Path $out2 'Tiles\Tileset_Sewers.png'))
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 1.24, 0.88, 0.62, 16, 4, 0).Save((Join-Path $out2 'Tiles\Tileset_Foundry.png'))
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 1.15, 0.72, 0.78, 14, 0, 4).Save((Join-Path $out2 'Tiles\Tileset_BloodPrison.png'))
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 1.30, 0.76, 0.86, 18, 0, 6).Save((Join-Path $out2 'Tiles\Tileset_PlagueSanctum.png'))

# Enemies & Bosses
Build-Enemy4x5FromRaw (Join-Path $srcRaw 'alchemist_raw.jpg') (Join-Path $out2 'Enemies\Enemy_PlagueAlchemist.png') 96
Build-Boss4x6FromRaw  (Join-Path $srcRaw 'archbishop_raw.jpg') (Join-Path $out2 'Bosses\Boss_CrimsonArchbishop.png') 192

$ghoulBmp = [Ch23ArtHelper]::ResizeNearest((Join-Path $opus 'Enemy_Melee.png'), 96*4, 96*5)
$assassin = [Ch23ArtHelper]::Recolor($ghoulBmp, 1.15, 0.62, 1.22, 12, 0, 14)
$assassin.Save((Join-Path $out2 'Enemies\Enemy_ShadowAssassin.png'))
$assassin.Dispose(); $ghoulBmp.Dispose()

$eliteBase = [Ch23ArtHelper]::ResizeNearest((Join-Path $opus 'Boss_Elite.png'), 128*4, 128*6)
$eliteCh2 = [Ch23ArtHelper]::Recolor($eliteBase, 1.28, 0.70, 0.74, 16, 0, 0)
$eliteCh2.Save((Join-Path $out2 'Bosses\Elite_BloodInquisitor.png'))
$eliteCh2.Dispose()

# === CHAPTER 3 ART ===
# Backgrounds (astral violet-eclipse grade)
[Ch23ArtHelper]::RecolorBackground((Join-Path $opus 'BG_Far.png'),  0.86, 0.78, 1.28, 6, 0, 16).Save((Join-Path $out3 'Backgrounds\BG_Far.png'))
[Ch23ArtHelper]::RecolorBackground((Join-Path $opus 'BG_Mid.png'),  0.88, 0.80, 1.26, 4, 0, 14).Save((Join-Path $out3 'Backgrounds\BG_Mid.png'))
[Ch23ArtHelper]::RecolorBackground((Join-Path $opus 'BG_Near.png'), 0.90, 0.84, 1.22, 4, 0, 12).Save((Join-Path $out3 'Backgrounds\BG_Near.png'))

# 4 Zone Tilesets
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 0.92, 0.96, 1.26, 4, 6, 16).Save((Join-Path $out3 'Tiles\Tileset_AstralBridge.png'))
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 0.82, 0.74, 1.30, 8, 0, 18).Save((Join-Path $out3 'Tiles\Tileset_VoidSpire.png'))
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 0.74, 0.68, 1.18, 6, 0, 14).Save((Join-Path $out3 'Tiles\Tileset_AbyssRift.png'))
[Ch23ArtHelper]::BuildZoneTileset((Join-Path $opus 'Level_Tileset.png'), 48, 1.22, 0.94, 1.28, 16, 8, 12).Save((Join-Path $out3 'Tiles\Tileset_EclipseThrone.png'))

# Enemies & Bosses
$culCh1 = New-Object System.Drawing.Bitmap (Join-Path $ch1 'Enemies\Enemy_CultistCrossbow.png')
$wraithBase = [Ch23ArtHelper]::Recolor($culCh1, 0.92, 0.78, 1.42, 10, 6, 28)
$wraithScythe = [Ch23ArtHelper]::AddCrescentScythe($wraithBase, 96, 4, 5)
$wraithScythe.Save((Join-Path $out3 'Enemies\Enemy_AbyssWraith.png'))
$wraithScythe.Dispose(); $wraithBase.Dispose(); $culCh1.Dispose()

$skCh1 = New-Object System.Drawing.Bitmap (Join-Path $ch1 'Enemies\Enemy_SkeletonShield.png')
$templar = [Ch23ArtHelper]::Recolor($skCh1, 1.24, 1.12, 1.30, 16, 10, 14)
$templar.Save((Join-Path $out3 'Enemies\Enemy_EclipseTemplar.png'))
$templar.Dispose(); $skCh1.Dispose()

$eliteCh3 = [Ch23ArtHelper]::Recolor($eliteBase, 0.94, 0.80, 1.36, 12, 4, 24)
$eliteCh3.Save((Join-Path $out3 'Bosses\Elite_EclipseTribunal.png'))
$eliteCh3.Dispose(); $eliteBase.Dispose()

Build-Boss4x6FromRaw (Join-Path $srcRaw 'archon_raw.jpg') (Join-Path $out3 'Bosses\Boss_EclipseArchon.png') 192

# Contact sheet for visual verification
$files = @(
    (Join-Path $out2 'Enemies\Enemy_PlagueAlchemist.png'),
    (Join-Path $out2 'Enemies\Enemy_ShadowAssassin.png'),
    (Join-Path $out2 'Bosses\Elite_BloodInquisitor.png'),
    (Join-Path $out2 'Bosses\Boss_CrimsonArchbishop.png'),
    (Join-Path $out3 'Enemies\Enemy_AbyssWraith.png'),
    (Join-Path $out3 'Enemies\Enemy_EclipseTemplar.png'),
    (Join-Path $out3 'Bosses\Elite_EclipseTribunal.png'),
    (Join-Path $out3 'Bosses\Boss_EclipseArchon.png')
)
$cs = New-Object System.Drawing.Bitmap 1280, 660, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$cg = [System.Drawing.Graphics]::FromImage($cs); $cg.Clear([System.Drawing.Color]::FromArgb(20, 18, 30))
$cg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
for ($i = 0; $i -lt $files.Count; $i++) {
    $img = New-Object System.Drawing.Bitmap $files[$i]
    $col = $i % 4; $row = [Math]::Floor($i / 4)
    $cg.DrawImage($img, (New-Object System.Drawing.Rectangle ($col*315+10), ($row*320+10), 295, 300))
    $img.Dispose()
}
$cg.Dispose()
$cs.Save((Join-Path $root 'ArtSource\Chapters23\contact_sheet_ch23.png')); $cs.Dispose()
Write-Output 'CHAPTERS_23_ART_DONE'
