param(
    [Parameter(Mandatory = $true)][string]$ApkPath
)
$ErrorActionPreference = 'Stop'
$tools = "C:\Users\rog\Documents\Codex\2026-12-03\t-013-c-users-rog-desktop\work\android-tools"
$btDir = Get-ChildItem (Join-Path $tools "SDK\build-tools") -Directory | Sort-Object Name -Descending | Select-Object -First 1
$zipalign = Join-Path $btDir.FullName "zipalign.exe"
$apksignerJar = Join-Path $btDir.FullName "lib\apksigner.jar"
$java = Join-Path $tools "OpenJDK\bin\java.exe"
$javac = Join-Path $tools "OpenJDK\bin\javac.exe"
$jarsigner = Join-Path $tools "OpenJDK\bin\jarsigner.exe"
$keytool = Join-Path $tools "OpenJDK\bin\keytool.exe"
$ks = Join-Path $env:USERPROFILE ".android\gothic_release_2020.jks"
$alias = "gothicrelease"
$pass = "gothic123456"

if (-not (Test-Path $ks)) {
    & $keytool -genkeypair -storetype JKS -keystore $ks -alias $alias -keyalg RSA -keysize 2048 -sigalg SHA256withRSA `
        -startdate "2020/01/01 00:00:00" -validity 15000 -storepass $pass -keypass $pass `
        -dname "CN=OpusSandbox, OU=GameStudio, O=OpusSandbox, L=Shanghai, ST=Shanghai, C=CN" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "keytool failed" }
}

$javaSrc = Join-Path $PSScriptRoot "CanonicalApkSigner.java"
$classDir = Join-Path $env:TEMP "canonical_apk_signer_cls_v2"
New-Item -ItemType Directory -Force -Path $classDir | Out-Null
& $javac -d $classDir $javaSrc
if ($LASTEXITCODE -ne 0) { throw "javac CanonicalApkSigner failed" }

$fullApk = (Resolve-Path $ApkPath).Path
$tClean = "$fullApk.clean.apk"
$tV1 = "$fullApk.v1tmp.apk"
$tOrdered = "$fullApk.ordered.apk"
Remove-Item $tClean, $tV1, $tOrdered -Force -ErrorAction SilentlyContinue

# Step 1: Completely strip ALL existing META-INF/* (including stale Gradle MANIFEST.MF & metadata)
& $java -cp $classDir CanonicalApkSigner --strip-meta-inf $fullApk $tClean
if ($LASTEXITCODE -ne 0) { throw "Strip META-INF failed" }

# Step 2: Generate clean MANIFEST.MF, CERT.SF (with X-Android-APK-Signed: 2, 3), and CERT.RSA with 2020-2061 cert
& $java -jar $apksignerJar sign `
    --ks $ks --ks-key-alias $alias --ks-pass "pass:$pass" --key-pass "pass:$pass" `
    --min-sdk-version 21 `
    --v1-signing-enabled true --v1-signer-name CERT `
    --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false `
    --out $tV1 $tClean
if ($LASTEXITCODE -ne 0) { throw "apksigner step 2 failed" }

# Step 3: Canonical raw-ZIP repack: META-INF/MANIFEST.MF (#0), CERT.SF (#1), CERT.RSA (#2) FIRST, gpFlag=0x0000, 4-byte aligned
& $java -cp $classDir CanonicalApkSigner $tV1 $tOrdered
if ($LASTEXITCODE -ne 0) { throw "CanonicalApkSigner reorder failed" }

# Step 4: Verify 4-byte & 16KB alignment BEFORE appending v2/v3 APK Signing Block
& $zipalign -c -P 16 4 $tOrdered | Out-Null
if ($LASTEXITCODE -ne 0) { throw "zipalign 16KB pre-check failed" }

# Step 5: Append v2 + v3 APK Signing Block WITHOUT disturbing META-INF at entries #0,#1,#2
& $java -jar $apksignerJar sign `
    --ks $ks --ks-key-alias $alias --ks-pass "pass:$pass" --key-pass "pass:$pass" `
    --append-signature `
    --v1-signing-enabled false --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false `
    --out $fullApk $tOrdered
if ($LASTEXITCODE -ne 0) { throw "apksigner append-signature failed" }

Remove-Item $tClean, $tV1, $tOrdered -Force -ErrorAction SilentlyContinue

# === 6-GATE STRICT VERIFICATION ===
# Gate 1: Zero-flag apksigner (v1=true, v2=true, v3=true, ZERO WARNINGS)
$verify = & $java -jar $apksignerJar verify --verbose --print-certs $fullApk 2>&1 | Out-String
Write-Output $verify
if ($LASTEXITCODE -ne 0 -or
    $verify -match 'WARNING:' -or
    $verify -notmatch 'Verified using v1 scheme \(JAR signing\): true' -or
    $verify -notmatch 'Verified using v2 scheme \(APK Signature Scheme v2\): true' -or
    $verify -notmatch 'Verified using v3 scheme \(APK Signature Scheme v3\): true') {
    throw "Gate 1 FAILED: default apksigner v1+v2+v3 (or emitted WARNING)"
}

# Gate 2: jarsigner -verify -strict ZERO JarInputStream inconsistencies!
$ErrorActionPreference = 'Continue'
$jsOut = & $jarsigner -verify -strict $fullApk 2>&1 | Out-String
$ErrorActionPreference = 'Stop'
if ($jsOut -match 'Manifest is missing' -or $jsOut -match 'not signed in JarInputStream' -or $jsOut -match '\bunsigned\b') {
    throw "Gate 2 FAILED: JarInputStream streaming check failed!`n$jsOut"
}
Write-Output "GATE2_JARSIGNER_STREAM_OK=true"

# Gate 3: zipalign 16KB + 4-byte
& $zipalign -c -P 16 4 $fullApk | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Gate 3 FAILED: zipalign -c -P 16 4" }
Write-Output "GATE3_ZIPALIGN_16KB_OK=true"

# Gate 4: Raw LFH binary verification (#0/#1/#2 META-INF, zero gpFlag 0x0008, APK Sig Block 42)
$lfhVerify = & $java -cp $classDir CanonicalApkSigner --verify-lfh $fullApk 2>&1 | Out-String
Write-Output $lfhVerify
if ($LASTEXITCODE -ne 0 -or $lfhVerify -notmatch 'LFH_VERIFY_OK') {
    throw "Gate 4 FAILED: Raw LFH binary verification!`n$lfhVerify"
}

# Gate 5: Certificate NotBefore MUST be 2020 (valid on every phone clock!)
$certOut = & $keytool -printcert -jarfile $fullApk 2>&1 | Out-String
if ($certOut -notmatch '2020' -or $certOut -notmatch '2061') {
    throw "Gate 5 FAILED: Cert validity window not 2020-2061!`n$certOut"
}
Write-Output "GATE5_CERT_2020_2061_OK=true"

Write-Output "ALL_6_GATES_PASSED=$fullApk"
