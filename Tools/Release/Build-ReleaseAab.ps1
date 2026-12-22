# 스토어에 올릴 AAB 빌드. 실행할 때마다 빌드 1번.
# 비밀번호는 실행할 때 물어보고, 이 창의 빌드에만 쓴 뒤 지운다 (파일·레지스트리에 저장하지 않음).
param(
    [Parameter(Mandatory)][int]$BuildNumber,   # 스토어에 올릴 때마다 전보다 커야 한다
    [string]$KeyPath = "D:\Keys\CatMergeTown\upload.keystore",
    [switch]$AlphaDemo,
    [switch]$YouthDemo,
    [switch]$ClosedNoAgeDemo
)
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\.."))
$unity = & "$PSScriptRoot/Find-ProjectUnity.ps1"
if (-not $unity) { Write-Host "유니티 6000.3 을 찾지 못했습니다." -ForegroundColor Red; exit 1 }
if (-not (Test-Path $KeyPath)) { Write-Host "서명 키가 없습니다. New-UploadKey.ps1 을 먼저 실행하세요: $KeyPath" -ForegroundColor Red; exit 1 }
if (git -C $repo status --porcelain) { Write-Host "커밋하지 않은 변경이 있습니다. 정리한 뒤 다시 실행하세요." -ForegroundColor Red; exit 1 }

$keytool = Join-Path $unity.Directory.FullName "Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe"
$sha = git -C $repo rev-parse --short=8 HEAD
if ($YouthDemo -and -not $AlphaDemo) { throw "Youth demo requires -AlphaDemo." }
if ($ClosedNoAgeDemo -and (!$AlphaDemo -or $YouthDemo)) { throw "Closed no-age demo requires -AlphaDemo and excludes -YouthDemo." }
$artifactKind = if ($ClosedNoAgeDemo) { "closed_qa_no_age_demo" } elseif ($YouthDemo) { "alpha_youth_demo" } elseif ($AlphaDemo) { "alpha_demo" } else { "release" }
$out = "D:\WorkSpace\CatMergeTown_Builds\release\CatMergeTown_${artifactKind}_${BuildNumber}_$sha.aab"
$log = Join-Path $repo "Logs\release_$BuildNumber.log"
New-Item -ItemType Directory -Force (Split-Path $out), (Split-Path $log) | Out-Null
$names = "CMT_KEYSTORE_PATH", "CMT_KEYSTORE_PASS", "CMT_KEY_ALIAS", "CMT_KEY_PASS"
try {
    $pw = [Net.NetworkCredential]::new("", (Read-Host "서명 키 비밀번호" -AsSecureString)).Password
    $env:CMT_KEYSTORE_PATH = $KeyPath; $env:CMT_KEYSTORE_PASS = $pw; $env:CMT_KEY_ALIAS = "upload"; $env:CMT_KEY_PASS = $pw
    & $keytool -list -keystore $KeyPath -alias upload -storepass:env CMT_KEYSTORE_PASS | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host "비밀번호가 맞지 않습니다." -ForegroundColor Red; exit 1 }
    Write-Host "빌드 중입니다. 20분쯤 걸립니다. 기록: $log"
    $unityArgs = @("-batchmode", "-nographics", "-projectPath", "`"$repo`"", "-buildTarget", "Android",
        "-executeMethod", "CatMergeTown.Editor.CatMergeTownBuild.BuildAndroid", "-cmtOutput", "`"$out`"", "-cmtFlavor", "release", "-cmtBuildNumber", $BuildNumber, "-logFile", "`"$log`"")
    if ($AlphaDemo) { $unityArgs += @("-cmtAlphaDemo", "on") }
    if ($YouthDemo) { $unityArgs += @("-cmtYouthDemo", "on") }
    if ($ClosedNoAgeDemo) { $unityArgs += @("-cmtClosedNoAgeDemo", "on") }
    $p = Start-Process $unity.FullName -WindowStyle Hidden -Wait -PassThru -ArgumentList $unityArgs
    if ($p.ExitCode -ne 0 -or -not (Test-Path $out)) { Write-Host "빌드 실패. 기록을 확인하세요: $log" -ForegroundColor Red; exit 1 }
    # 업로드 키로 서명됐는지 확인
    if (-not ((& $keytool -printcert -jarfile $out) -match "CN=CatMergeTown Upload")) { Write-Host "서명이 업로드 키가 아닙니다. 올리지 마세요." -ForegroundColor Red; exit 1 }
    Write-Host "완료: $out" -ForegroundColor Green
}
finally {
    $pw = $null
    foreach ($n in $names) { Remove-Item "Env:$n" -ErrorAction SilentlyContinue }
    # 빌드가 바꾼 설정 되돌리기 (시작할 때 변경이 없음을 확인했다)
    git -C $repo restore -- ProjectSettings
    Write-Host "빌드 뒤 남은 변경:"; git -C $repo status --short
}
