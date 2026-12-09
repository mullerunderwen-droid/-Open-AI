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
$tV1 = "$fullApk.v1tmp.apk"
$tOrdered = "$fullApk.ordered.apk"
$tAligned = "$fullApk.aligned.apk"
Remove-Item $tV1, $tOrdered, $tAligned -Force -ErrorAction SilentlyContinue

# Step 1: Strip any existing META-INF/* via CanonicalApkSigner
& $java -cp $classDir CanonicalApkSigner $fullApk $tV1
if ($LASTEXITCODE -ne 0) { throw "Strip META-INF failed" }

# Step 2: Generate MANIFEST.MF, CERT.SF (with X-Android-APK-Signed: 2, 3!), and CERT.RSA via apksigner
& $java -jar $apksignerJar sign `
    --ks $ks --ks-key-alias $alias --ks-pass "pass:$pass" --key-pass "pass:$pass" `
    --v1-signing-enabled true --v1-signer-name CERT `
    --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false `
    --out $tV1 $tV1
if ($LASTEXITCODE -ne 0) { throw "apksigner step 2 failed" }

# Step 3: Canonical repack in Java: META-INF/MANIFEST.MF, CERT.SF, CERT.RSA FIRST + true ZipEntry.STORED for resources.arsc & *.so
& $java -cp $classDir CanonicalApkSigner $tV1 $tOrdered
if ($LASTEXITCODE -ne 0) { throw "CanonicalApkSigner reorder failed" }

# Step 4: Page-align uncompressed entries BEFORE appending v2/v3 APK Signing Block
& $zipalign -f -p 4 $tOrdered $tAligned
if ($LASTEXITCODE -ne 0) { throw "zipalign failed" }

# Step 5: Append v2 + v3 APK Signing Block WITHOUT touching META-INF at entries 0,1,2
& $java -jar $apksignerJar sign `
    --ks $ks --ks-key-alias $alias --ks-pass "pass:$pass" --key-pass "pass:$pass" `
    --append-signature `
    --v1-signing-enabled false --v2-signing-enabled true --v3-signing-enabled true --v4-signing-enabled false `
    --out $fullApk $tAligned
if ($LASTEXITCODE -ne 0) { throw "apksigner append-signature failed" }

Remove-Item $tV1, $tOrdered, $tAligned -Force -ErrorAction SilentlyContinue

# Strict 4-way verification
$verify = & $java -jar $apksignerJar verify --min-sdk-version 21 --verbose --print-certs $fullApk 2>&1 | Out-String
Write-Output $verify
if ($LASTEXITCODE -ne 0 -or
    $verify -notmatch 'Verified using v1 scheme \(JAR signing\): true' -or
    $verify -notmatch 'Verified using v2 scheme \(APK Signature Scheme v2\): true' -or
    $verify -notmatch 'Verified using v3 scheme \(APK Signature Scheme v3\): true') {
    throw "APK v1+v2+v3 verification failed"
}

$jsOut = & $jarsigner -verify -verbose $fullApk 2>&1 | Out-String
if ($jsOut -match 'not signed in JarInputStream') {
    throw "JarInputStream streaming check failed!`n$jsOut"
}

& $zipalign -c -v 4 $fullApk | Out-Null
if ($LASTEXITCODE -ne 0) { throw "zipalign check failed" }
Write-Output "ALL_APK_CHECKS_PASSED=$fullApk"
