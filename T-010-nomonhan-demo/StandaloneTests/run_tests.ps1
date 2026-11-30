# ==============================================================================
# Nomonhan 1939 - Multi-Assembly Automated Test Compiler & Runner (Unity 6 / C# 9.0)
# PowerShell 5.1 Compatible (NO && syntax)
# ==============================================================================

[CmdletBinding()]
param(
    [string]$DataDirOverride = ""
)

$ErrorActionPreference = "Stop"

# Determine base paths relative to script location
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$DemoRootDir = Split-Path -Parent $ScriptDir
$BinDir = Join-Path $ScriptDir "bin"

Write-Host "================================================================================" -ForegroundColor Cyan
Write-Host " NOMONHAN 1939 - MULTI-ASSEMBLY COMPILER & TEST GATE (C# 9.0)" -ForegroundColor Cyan
Write-Host " Script Dir: $ScriptDir" -ForegroundColor DarkGray
Write-Host " Demo Root : $DemoRootDir" -ForegroundColor DarkGray
Write-Host " Output Bin: $BinDir" -ForegroundColor DarkGray
Write-Host "================================================================================" -ForegroundColor Cyan

# Locate C# Roslyn compiler
$RoslynCsc = "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
$NetFxCsc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

$CscPath = $null
if (Test-Path -LiteralPath $RoslynCsc) {
    $CscPath = $RoslynCsc
    Write-Host "[CSC] Using Roslyn Compiler: $CscPath" -ForegroundColor Green
} elseif (Test-Path -LiteralPath $NetFxCsc) {
    $CscPath = $NetFxCsc
    Write-Host "[CSC] Using .NET Framework Fallback Compiler: $CscPath" -ForegroundColor Yellow
} else {
    Write-Error "No suitable C# compiler (csc.exe) found at '$RoslynCsc' or '$NetFxCsc'."
    exit 1
}

# Ensure bin directory exists
if (-not (Test-Path -LiteralPath $BinDir)) {
    New-Item -ItemType Directory -Path $BinDir -Force | Out-Null
}

$CommonArgs = @(
    "-nologo",
    "-langversion:9.0",
    "-optimize+",
    "-nowarn:0169,0649"
)

# Helper function to invoke csc and check exit code
function Invoke-CscBuild {
    param(
        [string]$TargetName,
        [string[]]$CscArgs
    )

    Write-Host "[BUILD] Compiling $TargetName..." -ForegroundColor Cyan
    & $CscPath $CscArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Host ">>> [BUILD ERROR] Failed to compile $TargetName (exit code: $LASTEXITCODE)" -ForegroundColor Red
        exit $LASTEXITCODE
    }
    Write-Host "  -> [OK] $TargetName" -ForegroundColor Green
}

# ==============================================================================
# STEP A: Compile StandaloneTests/UnityStubs/*.cs -> UnityEngine.Stubs.dll
# ==============================================================================
$StubsDir = Join-Path $ScriptDir "UnityStubs"
$StubsDll = Join-Path $BinDir "UnityEngine.Stubs.dll"

if (Test-Path -LiteralPath $StubsDir) {
    $StubFiles = Get-ChildItem -Path $StubsDir -Filter "*.cs" -File | Select-Object -ExpandProperty FullName
    if ($StubFiles.Count -gt 0) {
        $StubsArgs = @(
            "-target:library",
            "-out:$StubsDll",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs + $StubFiles

        Invoke-CscBuild "UnityEngine.Stubs.dll" $StubsArgs
    } else {
        Write-Error "UnityStubs directory exists but contains no .cs files."
        exit 1
    }
} else {
    Write-Error "UnityStubs directory not found at '$StubsDir'."
    exit 1
}

# ==============================================================================
# STEP B: Compile Nomonhan.Core.dll and Nomonhan.Data.dll
# ==============================================================================
$CoreDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\_Nomonhan\Core"
$CoreDll = Join-Path $BinDir "Nomonhan.Core.dll"

if (Test-Path -LiteralPath $CoreDir) {
    $CoreFiles = Get-ChildItem -Path $CoreDir -Filter "*.cs" -Recurse -File | Select-Object -ExpandProperty FullName
    if ($CoreFiles.Count -gt 0) {
        $CoreArgs = @(
            "-target:library",
            "-out:$CoreDll",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs + $CoreFiles

        Invoke-CscBuild "Nomonhan.Core.dll" $CoreArgs
    } else {
        Write-Warning "Core directory exists but has no .cs files."
    }
} else {
    Write-Warning "Core directory not found at '$CoreDir'."
}

$DataDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\_Nomonhan\Data"
$DataDll = Join-Path $BinDir "Nomonhan.Data.dll"

if (Test-Path -LiteralPath $DataDir) {
    $DataFiles = Get-ChildItem -Path $DataDir -Filter "*.cs" -Recurse -File | Select-Object -ExpandProperty FullName
    if ($DataFiles.Count -gt 0) {
        $DataArgs = @(
            "-target:library",
            "-out:$DataDll",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs + $DataFiles

        Invoke-CscBuild "Nomonhan.Data.dll" $DataArgs
    } else {
        Write-Warning "Data directory exists but has no .cs files."
    }
} else {
    Write-Warning "Data directory not found at '$DataDir'."
}

# ==============================================================================
# STEP C: Automatically detect and compile each Unity assembly present in order
# ==============================================================================
$RuntimeAssemblies = [System.Collections.Generic.List[string]]::new()
if (Test-Path -LiteralPath $StubsDll) { $RuntimeAssemblies.Add($StubsDll) }
if (Test-Path -LiteralPath $CoreDll) { $RuntimeAssemblies.Add($CoreDll) }
if (Test-Path -LiteralPath $DataDll) { $RuntimeAssemblies.Add($DataDll) }

# 1. TerrainArt -> Nomonhan.TerrainArt.dll
$TerrainArtDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\_Nomonhan\TerrainArt"
$TerrainArtDll = Join-Path $BinDir "Nomonhan.TerrainArt.dll"
if (Test-Path -LiteralPath $TerrainArtDir) {
    $TerrainFiles = Get-ChildItem -Path $TerrainArtDir -Filter "*.cs" -Recurse -File | Select-Object -ExpandProperty FullName
    if ($TerrainFiles.Count -gt 0) {
        $TerrainArgs = @(
            "-target:library",
            "-out:$TerrainArtDll",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs
        foreach ($r in $RuntimeAssemblies) { $TerrainArgs += "-r:$r" }
        $TerrainArgs += $TerrainFiles

        Invoke-CscBuild "Nomonhan.TerrainArt.dll" $TerrainArgs
        $RuntimeAssemblies.Add($TerrainArtDll)
    }
}

# 2. Gameplay -> Nomonhan.Gameplay.dll
$GameplayDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\_Nomonhan\Gameplay"
$GameplayDll = Join-Path $BinDir "Nomonhan.Gameplay.dll"
if (Test-Path -LiteralPath $GameplayDir) {
    $GameplayFiles = Get-ChildItem -Path $GameplayDir -Filter "*.cs" -Recurse -File | Select-Object -ExpandProperty FullName
    if ($GameplayFiles.Count -gt 0) {
        $GameplayArgs = @(
            "-target:library",
            "-out:$GameplayDll",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs
        foreach ($r in $RuntimeAssemblies) { $GameplayArgs += "-r:$r" }
        $GameplayArgs += $GameplayFiles

        Invoke-CscBuild "Nomonhan.Gameplay.dll" $GameplayArgs
        $RuntimeAssemblies.Add($GameplayDll)
    }
}

# 3. UI -> Nomonhan.UI.dll
$UiDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\_Nomonhan\UI"
$UiDll = Join-Path $BinDir "Nomonhan.UI.dll"
if (Test-Path -LiteralPath $UiDir) {
    $UiFiles = Get-ChildItem -Path $UiDir -Filter "*.cs" -Recurse -File | Select-Object -ExpandProperty FullName
    if ($UiFiles.Count -gt 0) {
        $UiArgs = @(
            "-target:library",
            "-out:$UiDll",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs
        foreach ($r in $RuntimeAssemblies) { $UiArgs += "-r:$r" }
        $UiArgs += $UiFiles

        Invoke-CscBuild "Nomonhan.UI.dll" $UiArgs
        $RuntimeAssemblies.Add($UiDll)
    }
}

# 4. Bootstrap -> Nomonhan.Bootstrap.dll
$BootstrapDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\_Nomonhan\Bootstrap"
$BootstrapDll = Join-Path $BinDir "Nomonhan.Bootstrap.dll"
if (Test-Path -LiteralPath $BootstrapDir) {
    $BootstrapFiles = Get-ChildItem -Path $BootstrapDir -Filter "*.cs" -Recurse -File | Select-Object -ExpandProperty FullName
    if ($BootstrapFiles.Count -gt 0) {
        $BootstrapArgs = @(
            "-target:library",
            "-out:$BootstrapDll",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs
        foreach ($r in $RuntimeAssemblies) { $BootstrapArgs += "-r:$r" }
        $BootstrapArgs += $BootstrapFiles

        Invoke-CscBuild "Nomonhan.Bootstrap.dll" $BootstrapArgs
        $RuntimeAssemblies.Add($BootstrapDll)
    }
}

# 5. Editor -> Nomonhan.Editor.dll (-define:UNITY_EDITOR)
$EditorDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\_Nomonhan\Editor"
$EditorDll = Join-Path $BinDir "Nomonhan.Editor.dll"
if (Test-Path -LiteralPath $EditorDir) {
    $EditorFiles = Get-ChildItem -Path $EditorDir -Filter "*.cs" -Recurse -File | Select-Object -ExpandProperty FullName
    if ($EditorFiles.Count -gt 0) {
        $EditorArgs = @(
            "-target:library",
            "-out:$EditorDll",
            "-define:UNITY_EDITOR",
            "-r:System.dll",
            "-r:System.Core.dll"
        ) + $CommonArgs
        foreach ($r in $RuntimeAssemblies) { $EditorArgs += "-r:$r" }
        $EditorArgs += $EditorFiles

        Invoke-CscBuild "Nomonhan.Editor.dll" $EditorArgs
    }
}

# ==============================================================================
# STEP D: Compile & run StandaloneTests/bin/NomonhanTests.exe
# ==============================================================================
$TestFiles = Get-ChildItem -Path $ScriptDir -Filter "*.cs" -File -Recurse | Where-Object {
    $_.FullName -notmatch "[\\/]bin[\\/]" -and
    $_.FullName -notmatch "[\\/]obj[\\/]" -and
    $_.FullName -notmatch "[\\/]UnityStubs[\\/]"
} | Select-Object -ExpandProperty FullName

$OutExe = Join-Path $BinDir "NomonhanTests.exe"

$TestArgs = @(
    "-target:exe",
    "-out:$OutExe",
    "-r:System.dll",
    "-r:System.Core.dll"
) + $CommonArgs

foreach ($r in $RuntimeAssemblies) {
    $TestArgs += "-r:$r"
}
$TestArgs += $TestFiles

Invoke-CscBuild "NomonhanTests.exe" $TestArgs

Write-Host ""
Write-Host "================================================================================" -ForegroundColor Cyan
Write-Host " RUNNING STANDALONE TEST SUITE EXECUTION" -ForegroundColor Cyan
Write-Host "================================================================================" -ForegroundColor Cyan

$StreamingDataDir = Join-Path $DemoRootDir "Nomonhan1939\Assets\StreamingAssets\NomonhanData"
if (-not [string]::IsNullOrEmpty($DataDirOverride)) {
    $StreamingDataDir = $DataDirOverride
}

# Tests using Application.streamingAssetsPath resolve data relative to the test exe.
$StubStreamingAssets = Join-Path $BinDir "StreamingAssets\NomonhanData"
New-Item -ItemType Directory -Path $StubStreamingAssets -Force | Out-Null
Get-ChildItem -LiteralPath $StreamingDataDir | Copy-Item -Destination $StubStreamingAssets -Recurse -Force

& $OutExe "$StreamingDataDir"
$RunnerExitCode = $LASTEXITCODE

if ($RunnerExitCode -eq 0) {
    Write-Host ""
    Write-Host ">>> ALL TESTS PASSED CLEANLY (exit code: 0)" -ForegroundColor Green
} else {
    Write-Host ""
    Write-Host ">>> TESTS FAILED (exit code: $RunnerExitCode)" -ForegroundColor Red
}

exit $RunnerExitCode
