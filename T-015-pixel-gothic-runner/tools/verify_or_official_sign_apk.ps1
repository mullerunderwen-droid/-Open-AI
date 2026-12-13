param(
    [Parameter(Mandatory = $true)][string]$ApkPath
)
$ErrorActionPreference = 'Stop'
$tools = "C:\Users\rog\Documents\Codex\2026-12-03\t-013-c-users-rog-desktop\work\android-tools"
$btDir = Get-ChildItem (Join-Path $tools "SDK\build-tools") -Directory | Sort-Object Name -Descending | Select-Object -First 1
$zipalign = Join-Path $btDir.FullName "zipalign.exe"
$apksignerJar = Join-Path $btDir.FullName "lib\apksigner.jar"
$java = Join-Path $tools "OpenJDK\bin\java.exe"
$jarsigner = Join-Path $tools "OpenJDK\bin\jarsigner.exe"
$ks = Join-Path $env:USERPROFILE ".android\gothic_release_2020.jks"
$alias = "gothicrelease"
$pass = "gothic123456"

if (-not (Test-Path $ks)) {
    throw "Missing backdated release keystore: $ks"
}

$fullApk = (Resolve-Path $ApkPath).Path

function Test-ApkStrict([string]$PathToTest) {
    $vOut = & $java -jar $apksignerJar verify --verbose --print-certs $PathToTest 2>&1 | Out-String
    $vOk = ($LASTEXITCODE -eq 0) -and
           ($vOut -match 'Verified using v1 scheme \(JAR signing\): true') -and
           ($vOut -match 'Verified using v2 scheme \(APK Signature Scheme v2\): true') -and
           ($vOut -match 'Verified using v3 scheme \(APK Signature Scheme v3\): true')
    & $zipalign -c -P 16 4 $PathToTest | Out-Null
    $z16Ok = ($LASTEXITCODE -eq 0)
    $jsOut = & $jarsigner -verify $PathToTest 2>&1 | Out-String
    $jsOk = ($LASTEXITCODE -eq 0)
    return @{ ok = ($vOk -and $z16Ok -and $jsOk); vOk = $vOk; z16Ok = $z16Ok; jsOk = $jsOk; out = $vOut }
}

Write-Output "=== CHECKING NATIVE UNITY/GRADLE SIGNED APK ==="
$nativeRes = Test-ApkStrict $fullApk
Write-Output $nativeRes.out
Write-Output "NATIVE_CHECK: v1v2v3=$($nativeRes.vOk) zipalign16KB=$($nativeRes.z16Ok) jarsigner=$($nativeRes.jsOk)"

if (-not $nativeRes.ok) {
    Write-Output "=== APPLYING OFFICIAL GOOGLE ZIPALIGN (-P 16 4) + SINGLE-PASS APKSIGNER (NO CUSTOM ZIP REPACK) ==="
    $aligned = "$fullApk.aligned.apk"
    $resigned = "$fullApk.resigned.apk"
    Remove-Item $aligned, $resigned -Force -ErrorAction SilentlyContinue

    & $zipalign -f -P 16 4 $fullApk $aligned
    if ($LASTEXITCODE -ne 0) { throw "official zipalign failed" }

    & $java -jar $apksignerJar sign `
        --ks $ks --ks-key-alias $alias --ks-pass "pass:$pass" --key-pass "pass:$pass" `
        --min-sdk-version 21 `
        --v1-signing-enabled true `
        --v2-signing-enabled true `
        --v3-signing-enabled true `
        --v4-signing-enabled false `
        --out $resigned $aligned
    if ($LASTEXITCODE -ne 0) { throw "official apksigner failed" }

    Move-Item $resigned $fullApk -Force
    Remove-Item $aligned -Force -ErrorAction SilentlyContinue

    $finalRes = Test-ApkStrict $fullApk
    Write-Output $finalRes.out
    if (-not $finalRes.ok) {
        throw "Final official APK verification failed! v1v2v3=$($finalRes.vOk) zipalign16KB=$($finalRes.z16Ok) jarsigner=$($finalRes.jsOk)"
    }
}

Write-Output "OFFICIAL_APK_SIGNATURE_VERIFIED=$fullApk"
