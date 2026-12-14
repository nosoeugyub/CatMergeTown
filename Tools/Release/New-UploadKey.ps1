# 구글 플레이 업로드 키 만들기 (처음 한 번만).
# 비밀번호는 keytool 이 직접 물어본다. 이 스크립트는 비밀번호를 읽거나 저장하지 않는다.
param([string]$KeyPath = "D:\Keys\CatMergeTown\upload.keystore")

$alias = "upload"
$keytool = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\2022.3.*\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $keytool) { Write-Host "유니티 2022.3 의 keytool 을 찾지 못했습니다. Android 모듈을 확인하세요." -ForegroundColor Red; exit 1 }
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\.."))
$KeyPath = [IO.Path]::GetFullPath($KeyPath)
if ($KeyPath.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) { Write-Host "키는 Git 폴더 밖에 만들어야 합니다." -ForegroundColor Red; exit 1 }
if (Test-Path $KeyPath) { Write-Host "이미 키가 있습니다. 덮어쓰지 않습니다: $KeyPath" -ForegroundColor Yellow; exit 1 }
New-Item -ItemType Directory -Force (Split-Path $KeyPath) | Out-Null

Write-Host "비밀번호를 두 번 입력하세요 (6자 이상, 화면에 안 보이는 것이 정상)." -ForegroundColor Cyan
& $keytool.FullName -genkeypair -keystore $KeyPath -alias $alias -storetype PKCS12 -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=CatMergeTown Upload"
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $KeyPath)) { Write-Host "키를 만들지 못했습니다." -ForegroundColor Red; exit 1 }

Write-Host ""
Write-Host "완료: $KeyPath  (별칭: $alias)" -ForegroundColor Green
Write-Host "1) 이 파일을 USB 나 개인 클라우드에 한 벌 더 복사하세요."
Write-Host "2) 비밀번호는 비밀번호 관리자에 적어 두세요."
Write-Host "3) 파일과 비밀번호를 Git·Discord·채팅에 올리지 마세요."
