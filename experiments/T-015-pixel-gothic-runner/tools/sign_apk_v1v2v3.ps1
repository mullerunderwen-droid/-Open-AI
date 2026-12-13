param(
    [Parameter(Mandatory = $true)][string]$ApkPath
)
$ErrorActionPreference = 'Stop'
$tools = "C:\Users\rog\Documents\Codex\2026-12-03\t-013-c-users-rog-desktop\work\android-tools"
$zipalign = Join-Path $tools "SDK\build-tools\36.0.0\zipalign.exe"
$apksignerJar = Join-Path $tools "SDK\build-tools\36.0.0\lib\apksigner.jar"
$java = Join-Path $tools "OpenJDK\bin\java.exe"
$javac = Join-Path $tools "OpenJDK\bin\javac.exe"
$jarsigner = Join-Path $tools "OpenJDK\bin\jarsigner.exe"
$ks = Join-Path $env:USERPROFILE ".android\gothic_release.keystore"
$alias = "gothicrelease"
$pass = "gothic123456"

if (-not (Test-Path $ks)) {
    & (Join-Path $tools "OpenJDK\bin\keytool.exe") -genkeypair -keystore $ks -alias $alias -keyalg RSA -keysize 2048 -validity 10000 -storepass $pass -keypass $pass -dname "CN=OpusSandbox, OU=GameStudio, O=OpusSandbox, L=Shanghai, ST=Shanghai, C=CN" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "keytool failed" }
}

$javaSrc = Join-Path $PSScriptRoot "CanonicalApkSigner.java"
$classDir = Join-Path $env:TEMP "canonical_apk_signer_cls"
New-Item -ItemType Directory -Force -Path $classDir | Out-Null
& $javac -d $classDir $javaSrc
if ($LASTEXITCODE -ne 0) { throw "javac CanonicalApkSigner failed" }

$fullApk = (Resolve-Path $ApkPath).Path
$tClean = "$fullApk.clean.apk"
$tV1 = "$fullApk.v1tmp.apk"
$tOrdered = "$fullApk.ordered.apk"
Remove-Item $tClean, $tV1, $tOrdered -Force -ErrorAction SilentlyContinue

# Step 1: Strip any existing META-INF/* via raw-ZIP CanonicalApkSigner (gpFlag = 0x0000)
& $java -cp $classDir CanonicalApkSigner $fullApk $tClean
if ($LASTEXITCODE -ne 0) { throw "Strip META-INF failed" }

# Step 2: Generate MANIFEST.MF, CERT.SF (with X-Android-APK-Signed: 2, 3), and CERT.RSA via apksigner
& $java -jar $apksignerJar sign `
    --ks $ks --ks-key-alias $alias --ks-pass "pass:$pass" --key-pass "pass:$pass" `
    --min-sdk-version 21 `
    --v1-signing-enabled true --v1-signer-name CERT `
    --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false `
    --out $tV1 $tClean
if ($LASTEXITCODE -ne 0) { throw "apksigner step 2 failed" }

# Step 3: Canonical raw-ZIP repack: META-INF/MANIFEST.MF, CERT.SF, CERT.RSA FIRST, gpFlag=0x0000, 4-byte aligned STORED entries
& $java -cp $classDir CanonicalApkSigner $tV1 $tOrdered
if ($LASTEXITCODE -ne 0) { throw "CanonicalApkSigner reorder failed" }

# Step 4: Verify 4-byte alignment BEFORE appending v2/v3 APK Signing Block (without rewriting headers)
& $zipalign -c 4 $tOrdered | Out-Null
if ($LASTEXITCODE -ne 0) { throw "zipalign pre-check on CanonicalApkSigner output failed" }

# Step 5: Append v2 + v3 APK Signing Block WITHOUT touching META-INF at entries 0,1,2
& $java -jar $apksignerJar sign `
    --ks $ks --ks-key-alias $alias --ks-pass "pass:$pass" --key-pass "pass:$pass" `
    --append-signature `
    --v1-signing-enabled false --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false `
    --out $fullApk $tOrdered
if ($LASTEXITCODE -ne 0) { throw "apksigner append-signature failed" }

Remove-Item $tClean, $tV1, $tOrdered -Force -ErrorAction SilentlyContinue

# Strict Verification Gate (NO --min-sdk-version override!)
$verify = & $java -jar $apksignerJar verify --verbose --print-certs $fullApk 2>&1 | Out-String
Write-Output $verify
if ($LASTEXITCODE -ne 0 -or
    $verify -match 'WARNING:' -or
    $verify -notmatch 'Verified using v1 scheme \(JAR signing\): true' -or
    $verify -notmatch 'Verified using v2 scheme \(APK Signature Scheme v2\): true' -or
    $verify -notmatch 'Verified using v3 scheme \(APK Signature Scheme v3\): true') {
    throw "APK default v1+v2+v3 verification failed (or emitted WARNING)"
}

$jsOut = & $jarsigner -verify -verbose $fullApk 2>&1 | Out-String
if ($LASTEXITCODE -ne 0 -or $jsOut -match 'not signed in JarInputStream' -or $jsOut -match '\bunsigned\b') {
    throw "JarInputStream streaming check failed!`n$jsOut"
}

& $zipalign -c -v 4 $fullApk | Out-Null
if ($LASTEXITCODE -ne 0) { throw "zipalign check failed" }

$lfhVerify = & $java -cp $classDir CanonicalApkSigner --verify-lfh $fullApk 2>&1 | Out-String
Write-Output $lfhVerify
if ($LASTEXITCODE -ne 0 -or $lfhVerify -notmatch 'LFH_VERIFY_OK') {
    throw "Raw LFH binary verification failed!`n$lfhVerify"
}

Write-Output "ALL_APK_CHECKS_PASSED=$fullApk"
