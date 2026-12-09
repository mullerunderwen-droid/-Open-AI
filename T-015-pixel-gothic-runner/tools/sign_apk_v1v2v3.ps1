param(
    [Parameter(Mandatory = $true)][string]$ApkPath
)
$ErrorActionPreference = 'Stop'
$tools = "C:\Users\rog\Documents\Codex\2026-12-03\t-013-c-users-rog-desktop\work\android-tools"
$zipalign = Join-Path $tools "SDK\build-tools\36.0.0\zipalign.exe"
$apksignerJar = Join-Path $tools "SDK\build-tools\36.0.0\lib\apksigner.jar"
$java = Join-Path $tools "OpenJDK\bin\java.exe"
$ks = Join-Path $env:USERPROFILE ".android\debug.keystore"

$fullApk = (Resolve-Path $ApkPath).Path
$aligned = "$fullApk.aligned.apk"
if (Test-Path $aligned) { Remove-Item $aligned -Force }

& $zipalign -f -p 4 $fullApk $aligned
if ($LASTEXITCODE -ne 0) { throw "zipalign failed ($LASTEXITCODE)" }

& $java -jar $apksignerJar sign `
    --ks $ks `
    --ks-key-alias androiddebugkey `
    --ks-pass pass:android `
    --key-pass pass:android `
    --v1-signing-enabled true `
    --v2-signing-enabled true `
    --v3-signing-enabled true `
    --v4-signing-enabled false `
    --out $fullApk `
    $aligned
if ($LASTEXITCODE -ne 0) { throw "apksigner sign failed ($LASTEXITCODE)" }
if (Test-Path $aligned) { Remove-Item $aligned -Force }

$verify = & $java -jar $apksignerJar verify --min-sdk-version 21 --verbose --print-certs $fullApk 2>&1 | Out-String
Write-Output $verify
if ($LASTEXITCODE -ne 0 -or
    $verify -notmatch 'Verified using v1 scheme \(JAR signing\): true' -or
    $verify -notmatch 'Verified using v2 scheme \(APK Signature Scheme v2\): true' -or
    $verify -notmatch 'Verified using v3 scheme \(APK Signature Scheme v3\): true') {
    throw "APK v1+v2+v3 verification failed for $fullApk"
}
& $zipalign -c -v 4 $fullApk | Out-Null
if ($LASTEXITCODE -ne 0) { throw "zipalign check failed ($LASTEXITCODE)" }
Write-Output "VERIFIED_ALIGN_AND_V1_V2_V3=$fullApk"
