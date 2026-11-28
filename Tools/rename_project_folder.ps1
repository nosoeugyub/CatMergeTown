# 프로젝트 폴더 이름 변경: D:\Git\IdleRaising-\Farm_Survive → D:\Git\IdleRaising-\CatMergeTown
# 실행 전: Unity 에디터, GitHub Desktop, Claude 데스크톱 앱(이 프로젝트 대화), 게임공장 봇 창을 모두 닫으세요.
# 실행: PowerShell 에서  powershell -ExecutionPolicy Bypass -File "D:\Git\IdleRaising-\Farm_Survive\Tools\rename_project_folder.ps1"

$ErrorActionPreference = 'Stop'
$old = 'D:\Git\IdleRaising-\Farm_Survive'
$new = 'D:\Git\IdleRaising-\CatMergeTown'

if (-not (Test-Path $old)) { Write-Host "이미 바뀌었거나 $old 가 없습니다."; exit 1 }
if (Test-Path $new) { Write-Host "$new 가 이미 있습니다."; exit 1 }

# 1) 폴더를 쓰는 프로그램 확인
$busy = Get-CimInstance Win32_Process | Where-Object {
    ($_.Name -match '^(Unity|GitHubDesktop|python)\.exe$') -and ($_.CommandLine -match [regex]::Escape($old))
}
if ($busy) {
    Write-Host "아래 프로그램이 아직 이 폴더를 쓰고 있습니다. 닫고 다시 실행하세요:" -ForegroundColor Yellow
    $busy | ForEach-Object { Write-Host " - $($_.Name) (PID $($_.ProcessId))" }
    exit 1
}

# 2) 이름 변경
Rename-Item -LiteralPath $old -NewName 'CatMergeTown'
Write-Host "✅ 폴더 이름 변경: $new"

# 3) 봇의 작업 복사본(worktree) 연결 고치기
git -C $new worktree repair
git -C $new worktree prune
Write-Host "✅ git worktree 연결 복구"

# 4) Claude Code 메모리 옮기기 (새 폴더 = 새 프로젝트로 인식되므로)
$mOld = "$env:USERPROFILE\.claude\projects\D--Git-IdleRaising--Farm-Survive\memory"
$mNew = "$env:USERPROFILE\.claude\projects\D--Git-IdleRaising--CatMergeTown\memory"
if (Test-Path $mOld) {
    New-Item -ItemType Directory -Force $mNew | Out-Null
    Copy-Item "$mOld\*" $mNew -Recurse -Force
    Get-ChildItem $mNew -Filter *.md | ForEach-Object {
        (Get-Content $_.FullName -Raw -Encoding utf8).Replace('Farm_Survive', 'CatMergeTown') | Set-Content $_.FullName -Encoding utf8 -NoNewline
    }
    Write-Host "✅ Claude 메모리 복사"
}

# 5) 봇 다시 켜기 (새 창)
$bot = "$new\Tools\GameFactoryBot"
Start-Process -FilePath "$bot\.venv\Scripts\python.exe" -ArgumentList '-m', 'factory_bot' -WorkingDirectory $bot
Write-Host "✅ 게임공장 봇 실행 (새 창). 자동 진행은 재시작 후 이어서 합니다."

Write-Host ""
Write-Host "남은 일:" -ForegroundColor Cyan
Write-Host " - Unity Hub: Projects → Add → $new  (예전 Farm_Survive 항목은 Remove)"
Write-Host " - GitHub Desktop: File → Add local repository → $new"
Write-Host " - Claude 앱: 새 대화를 $new 폴더로 열기"
