param([switch]$DetectOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out  = Join-Path $root 'Assets\Art\OpusAssets'
$raw  = Join-Path $out '_raw'
Add-Type -Path (Join-Path $PSScriptRoot 'SpriteTool.cs') -ReferencedAssemblies System.Drawing
Add-Type -AssemblyName System.Drawing

function RawPath($name) { (Get-ChildItem $raw -Filter "$name*" | Select-Object -First 1).FullName }

function Load($name) {
  $px = $null
  $bmp = [SpriteTool]::KeyBitmap((RawPath $name), [ref]$px)
  $rows = [SpriteTool]::Detect($px, $bmp.Width, $bmp.Height)
  $desc = ($rows | ForEach-Object { $_.Count }) -join ','
  Write-Host ("{0}: {1}x{2} rows={3} [{4}]" -f $name, $bmp.Width, $bmp.Height, $rows.Count, $desc)
  return @{ bmp = $bmp; rows = $rows }
}

# Build rows list from (sourceIndex,rowIndex,expectedCount,tag,[splitStart,splitLen]) specs
function Spec($src, $specs) {
  $list = New-Object 'System.Collections.Generic.List[System.Collections.Generic.List[System.Drawing.Rectangle]]'
  foreach ($s in $specs) {
    $row = $src.rows[$s[0]]
    if ($s.Count -ge 5) {
      $fitted = [SpriteTool]::Fit($row, $s[4], $s[2])
      $row = $fitted.GetRange($s[3], $s[1])
      $list.Add($row)
    } else {
      $list.Add([SpriteTool]::Fit($row, $s[1], $s[2]))
    }
  }
  return ,$list
}

$names = 'player_raw_a','player_raw_b','enemy_melee','enemy_ranged','boss','tiles','icons','ui','projectile'
$L = @{}
foreach ($n in $names) { $L[$n] = Load $n }
if ($DetectOnly) { return }

# ---- Player: rows Idle4 Run6 Jump2 Fall2 Dash3 Atk1 Atk2 Atk3 Heavy4 Hit2 ----
$a = $L['player_raw_a']; $b = $L['player_raw_b']
$pa = Spec $a @(@(0,4,'Idle'),@(1,6,'Run'),@(2,2,'Jump',0,4),@(2,2,'Fall',2,4),@(3,3,'Dash'))
$pb = Spec $b @(@(0,4,'Attack1'),@(1,4,'Attack2'),@(2,4,'Attack3'),@(3,4,'HeavyAttack'),@(4,2,'Hit'))
# unify scale across both sources: build two sheets using the same max dims by merging rect lists into a combined bitmap
$cw = [Math]::Max($a.bmp.Width, $b.bmp.Width); $ch = $a.bmp.Height + $b.bmp.Height
$comb = New-Object System.Drawing.Bitmap $cw, $ch, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($comb); $g.Clear([System.Drawing.Color]::Transparent)
$g.DrawImageUnscaled($a.bmp, 0, 0); $g.DrawImageUnscaled($b.bmp, 0, $a.bmp.Height); $g.Dispose()
foreach ($r in $pb) { for ($i=0; $i -lt $r.Count; $i++) { $q=$r[$i]; $r[$i] = New-Object System.Drawing.Rectangle $q.X, ($q.Y + $a.bmp.Height), $q.Width, $q.Height } }
$all = New-Object 'System.Collections.Generic.List[System.Collections.Generic.List[System.Drawing.Rectangle]]'
foreach ($r in $pa) { $all.Add($r) }; foreach ($r in $pb) { $all.Add($r) }
[SpriteTool]::BuildSheet($comb, $all, 64, 6, 0.90).Save((Join-Path $out 'Player_Sheet.png'))

# ---- Enemies / Boss ----
$e = $L['enemy_melee']
[SpriteTool]::BuildSheet($e.bmp, (Spec $e @(@(0,4,'M_Idle'),@(1,4,'M_Move'),@(2,4,'M_Attack'),@(3,2,'M_Hit'),@(4,4,'M_Death'))), 64, 4, 0.90).Save((Join-Path $out 'Enemy_Melee.png'))
$e = $L['enemy_ranged']
[SpriteTool]::BuildSheet($e.bmp, (Spec $e @(@(0,4,'R_Idle'),@(1,4,'R_Shoot'),@(2,2,'R_Hit'),@(3,4,'R_Death'))), 64, 4, 0.90).Save((Join-Path $out 'Enemy_Ranged.png'))
$e = $L['boss']
[SpriteTool]::BuildSheet($e.bmp, (Spec $e @(@(0,4,'B_Idle'),@(1,4,'B_Move'),@(2,4,'B_AttackA'),@(3,4,'B_AttackB'),@(4,2,'B_Hit'),@(5,4,'B_Death'))), 128, 4, 0.92).Save((Join-Path $out 'Boss_Elite.png'))

# ---- Projectile 16x16 ----
$e = $L['projectile']
$one = New-Object 'System.Collections.Generic.List[System.Collections.Generic.List[System.Drawing.Rectangle]]'
$u = $e.rows[0][0]; foreach ($row in $e.rows) { foreach ($q in $row) { $u = [System.Drawing.Rectangle]::Union($u, $q) } }
$l1 = New-Object 'System.Collections.Generic.List[System.Drawing.Rectangle]'; $l1.Add($u); $one.Add($l1)
[SpriteTool]::BuildSheet($e.bmp, $one, 16, 1, 0.95).Save((Join-Path $out 'Projectile.png'))

# ---- Tileset 32x32 (each item fitted individually) ----
function Cells($src, $items, $cell, $cols, $modes, $file) {
  $n = $items.Count; $rowsN = [Math]::Ceiling($n / $cols)
  $sheet = New-Object System.Drawing.Bitmap ($cols*$cell), ($rowsN*$cell), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($sheet); $g.Clear([System.Drawing.Color]::Transparent)
  for ($i=0; $i -lt $n; $i++) {
    $q = $items[$i]; $m = $modes[$i]
    $crop = $src.Clone($q, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    if ($m -eq 'fill') { $w=$cell; $h=$cell }
    else { $s=[Math]::Min(($cell-2)/$q.Width, ($cell-2)/$q.Height); $w=[int][Math]::Max(1,[Math]::Round($q.Width*$s)); $h=[int][Math]::Max(1,[Math]::Round($q.Height*$s)) }
    if ($m -eq 'platform') { $w=$cell; $h=[int][Math]::Max(6,[Math]::Min($cell, [Math]::Round($q.Height*$cell/$q.Width))) }
    $sc = [SpriteTool]::Scale($crop, $w, $h, $true)
    $x = ($i % $cols)*$cell + [int](($cell-$w)/2); $y0 = [Math]::Floor($i / $cols)*$cell
    switch ($m) { 'platform' { $y=$y0 } 'center' { $y=$y0+[int](($cell-$h)/2) } default { $y=$y0+$cell-$h } }
    $g.DrawImageUnscaled($sc, $x, $y); $sc.Dispose(); $crop.Dispose()
  }
  $g.Dispose(); $sheet.Save((Join-Path $out $file))
}
$t = $L['tiles']; $ti = New-Object System.Collections.ArrayList
foreach ($row in $t.rows) { foreach ($q in $row) { [void]$ti.Add($q) } }
$tm = @('fill','fill','fill','fill','platform','platform','bottom','center','bottom','bottom','bottom','bottom','bottom','bottom','bottom','bottom')
Cells $t.bmp $ti 32 4 $tm 'Level_Tileset.png'
Write-Output ("tiles items=" + $ti.Count)

$ic = $L['icons']; $ii = New-Object System.Collections.ArrayList
foreach ($row in $ic.rows) { foreach ($q in $row) { [void]$ii.Add($q) } }
Cells $ic.bmp $ii 32 4 (@('center') * $ii.Count) 'Icons_Sheet.png'
Write-Output ("icons items=" + $ii.Count)

# ---- UI frames: row0 caps+middle scaled to 32 high; row1 full bar scaled to 32 high ----
$ui = $L['ui']; $uh = 32; $parts = New-Object System.Collections.ArrayList
foreach ($row in $ui.rows) { foreach ($q in $row) { [void]$parts.Add($q) } }
$scaled = @(); $tw = 0
foreach ($q in $parts) { $crop=$ui.bmp.Clone($q,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb); $w=[int][Math]::Max(1,[Math]::Round($q.Width*$uh/$q.Height)); $w=[int]([Math]::Ceiling($w/32)*32); $sc=[SpriteTool]::Scale($crop,$w,$uh,$true); $crop.Dispose(); $scaled += $sc }
$rowsUI = $scaled.Count; $maxw = ($scaled | Measure-Object -Property Width -Maximum).Maximum
$sheet = New-Object System.Drawing.Bitmap $maxw, ($rowsUI*$uh), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g=[System.Drawing.Graphics]::FromImage($sheet); $g.Clear([System.Drawing.Color]::Transparent)
for ($i=0;$i -lt $rowsUI;$i++){ $g.DrawImageUnscaled($scaled[$i],0,$i*$uh) }; $g.Dispose()
$sheet.Save((Join-Path $out 'UI_Frames.png'))
Write-Output ("ui parts=" + $parts.Count)

# ---- Backgrounds ----
[SpriteTool]::Seamless((RawPath 'bg_far'), 1920, 1080, 320, $false).Save((Join-Path $out 'BG_Far.png'))
[SpriteTool]::Seamless((RawPath 'bg_mid'), 1920, 1080, 320, $true ).Save((Join-Path $out 'BG_Mid.png'))
[SpriteTool]::Seamless((RawPath 'bg_near'),1920, 1080, 320, $true ).Save((Join-Path $out 'BG_Near.png'))

[SpriteTool]::Log | ForEach-Object { Write-Output "LOG $_" }
Write-Output 'DONE'
