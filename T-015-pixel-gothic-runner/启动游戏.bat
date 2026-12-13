@echo off
if not exist "%~dp0Builds\Windows\PixelGothicRunner_Data" (
  mshta "javascript:alert('Please extract the full folder before launching!');close();"
  exit /b 1
)
cd /d "%~dp0Builds\Windows"
start "" "PixelGothicRunner.exe"
