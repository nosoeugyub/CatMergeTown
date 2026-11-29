# Jenkins 설치 (한 번만) — CatMergeTown AOS 빌드용
# 실행: powershell -ExecutionPolicy Bypass -File "D:\Git\IdleRaising-\Farm_Survive\Tools\Jenkins\setup_jenkins.ps1"
#
# 하는 일
#  1) Java 21 (Eclipse Temurin JRE) 설치 — winget, 관리자 승인 창이 뜰 수 있음
#  2) jenkins.war (LTS) 를 D:\Jenkins 에 내려받기 (get.jenkins.io, 약 90MB)
#  3) D:\Jenkins\start_jenkins.cmd 만들기 — 내 계정으로 실행 (Unity 라이선스를 그대로 쓰기 위해 서비스로 설치하지 않음)
#     · 사용자 이름에 한글이 있어 Gradle 이 깨지지 않도록 TEMP·GRADLE_USER_HOME 을 D:\Jenkins 아래로 둔다
#     · 이 PC 에서만 접속 (127.0.0.1:8080)
#  4) Jenkins 를 켜고 첫 설정 비밀번호를 보여줌
# 이후 봇이 /빌드 때 Jenkins 가 꺼져 있으면 start_jenkins.cmd 로 자동으로 켠다.

$ErrorActionPreference = 'Stop'
$root = 'D:\Jenkins'
New-Item -ItemType Directory -Force $root, "$root\home", "$root\tmp", "$root\gradle" | Out-Null

# 1) Java 21
function Find-Java {
    $c = Get-ChildItem 'C:\Program Files\Eclipse Adoptium' -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^(jdk|jre)-(2[1-9]|1[7-9])' } | Sort-Object Name -Descending | Select-Object -First 1
    if ($c) { return Join-Path $c.FullName 'bin\java.exe' }
    return $null
}
$java = Find-Java
if (-not $java) {
    Write-Host "Java 21 설치 중 (winget)..." -ForegroundColor Cyan
    winget install --id EclipseAdoptium.Temurin.21.JRE -e --accept-package-agreements --accept-source-agreements
    $java = Find-Java
    if (-not $java) { Write-Host "Java 를 찾지 못했습니다. 설치가 끝났는지 확인하고 다시 실행하세요." -ForegroundColor Red; exit 1 }
}
Write-Host "✅ Java: $java"

# 2) jenkins.war
$war = "$root\jenkins.war"
if (-not (Test-Path $war)) {
    Write-Host "jenkins.war 내려받는 중..." -ForegroundColor Cyan
    Invoke-WebRequest -Uri 'https://get.jenkins.io/war-stable/latest/jenkins.war' -OutFile $war -UseBasicParsing
}
Write-Host "✅ Jenkins: $war"

# 3) 실행 스크립트
@"
@echo off
rem CatMergeTown Jenkins — 내 계정으로 실행 (창을 닫으면 Jenkins 도 꺼짐)
set JENKINS_HOME=$root\home
set TEMP=$root\tmp
set TMP=$root\tmp
set GRADLE_USER_HOME=$root\gradle
"$java" -Dfile.encoding=UTF-8 -Djava.io.tmpdir=$root\tmp -jar "$war" --httpPort=8080 --httpListenAddress=127.0.0.1 >> "$root\jenkins.log" 2>&1
"@ | Set-Content "$root\start_jenkins.cmd" -Encoding ascii
Write-Host "✅ 실행 스크립트: $root\start_jenkins.cmd"

# 4) 켜기
$up = $false
try { Invoke-WebRequest 'http://127.0.0.1:8080/login' -UseBasicParsing -TimeoutSec 3 | Out-Null; $up = $true } catch {}
if (-not $up) {
    Start-Process -FilePath "$root\start_jenkins.cmd" -WindowStyle Minimized
    Write-Host "Jenkins 켜는 중 (1~2분)..." -ForegroundColor Cyan
    for ($i = 0; $i -lt 60 -and -not (Test-Path "$root\home\secrets\initialAdminPassword"); $i++) { Start-Sleep 3 }
}
$pw = "$root\home\secrets\initialAdminPassword"
Write-Host ""
Write-Host "남은 설정 (브라우저):" -ForegroundColor Cyan
Write-Host " 1. http://localhost:8080 열기"
if (Test-Path $pw) { Write-Host "    첫 화면 비밀번호: $(Get-Content $pw)" -ForegroundColor Yellow }
Write-Host " 2. 'Install suggested plugins' (추천 플러그인) 설치"
Write-Host " 3. 관리자 계정 만들기 (아이디·비밀번호는 직접 정하세요)"
Write-Host " 4. 오른쪽 위 내 이름 → Security → API Token → Add new Token → 만든 토큰 복사"
Write-Host "    → Tools\GameFactoryBot\.env 에  JENKINS_USER=아이디 / JENKINS_API_TOKEN=토큰  입력"
Write-Host " 5. (비공개 GitHub 저장소) Manage Jenkins → Credentials → System → Global → Add Credentials"
Write-Host "    종류 'Username with password', Username = GitHub 아이디, Password = GitHub 토큰(repo 읽기), ID = github-catmergetown"
Write-Host " 6. 봇 폴더에서:  .venv\Scripts\python.exe -m factory_bot jenkins-setup   (Jenkins 작업 생성)"
