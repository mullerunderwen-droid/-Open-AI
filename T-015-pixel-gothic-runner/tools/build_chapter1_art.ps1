$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Add-Type -Path (Join-Path $PSScriptRoot 'Chapter1ArtGenerator.cs') -ReferencedAssemblies System.Drawing
Add-Type -AssemblyName System.Drawing
[Chapter1ArtGenerator]::GenerateAll($root)
Get-Content (Join-Path $root 'ArtSource\Chapter1\validation_report.json')
