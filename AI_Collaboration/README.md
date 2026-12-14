# 회사와 집에서 이어서 작업하기

각 PC의 Claude Desktop Code 탭과 Codex가 같은 Git 프로젝트를 연다. 로그인은 각 PC에 유지한다. 회사가 허용한 환경에서만 사용한다. 두 앱의 대화는 공유되지 않는다. 별도의 자동 전달·예약·PC 원격 실행 기능은 이 도구에 없다.

## 준비

프로젝트 루트에서 PowerShell 7과 Git을 사용한다. origin은 양쪽에서 동일한 원격 저장소여야 한다. 작업자 구분은 회사 OFFICE, 집 HOME이다. 이 값은 사용자의 선언이며 계정 인증이나 Git 권한 설정은 아니다.

1. 두 PC에서 같은 작업 브랜치를 사용한다. 이 파일들과 작업을 검토해 원격에 올리고 미커밋 변경이 없는 상태에서 시작한다. 무관한 변경은 일괄 커밋하거나 되돌리지 않는다.
2. 아래 상태 확인은 프로젝트 파일을 바꾸지 않는다. Init 등 상태 변경 명령은 원격의 전용 ai-handoff-state 브랜치에 상태 JSON만 기록한다. 이 브랜치를 체크아웃하거나 main에 병합하지 않는다. 원격 브랜치 생성 권한과 CI 트리거 범위를 먼저 확인한다.
3. 회사 PC에서 처음 한 번만 Init을 실행한다. 이후 기존 상태를 매번 조회한다.

~~~powershell
./AI_Collaboration/Control.ps1 Status
./AI_Collaboration/Control.ps1 Init -Site OFFICE
./AI_Collaboration/Control.ps1 Claim -Site OFFICE -Task UI-01
~~~

## 퇴근 전

변경 파일과 HANDOFF.md를 검토하고 필요한 변경만 정상 커밋·푸시한다. Unity 저장을 마친 뒤 자동 작업을 멈춘다. 그 후 아래 명령으로 집에 넘긴다. 작업 브랜치의 실제 변경은 이 도구가 올리지 않는다.

~~~powershell
./AI_Collaboration/Control.ps1 Release -Site OFFICE -Next HOME -Note 'UI-01 검토 요청'
~~~

## 집에서 시작

Status의 브랜치와 커밋을 확인한다. 작업 폴더가 깨끗하고 해당 브랜치일 때만 최신 내용을 fast-forward로 받아 온다. 현재 PC가 HOME으로 지정된 READY일 때 Claim한다. 성공 후 HANDOFF.md를 읽고 이어간다.

~~~powershell
./AI_Collaboration/Control.ps1 Status
git status --short --branch
git pull --ff-only
./AI_Collaboration/Control.ps1 Claim -Site HOME -Task UI-01
~~~

회사로 돌려줄 때도 먼저 저장·검토·커밋·푸시한 다음 Release -Site HOME -Next OFFICE -Note '완료 내용'을 사용한다. 다음 담당자는 Status, 동기화, Claim 순서로 진행한다.

## 예외

- ACTIVE는 해당 PC가 작업 중이다. PAUSED는 같은 담당자가 잠시 멈춘 상태다. 예시 명령은 ./AI_Collaboration/Control.ps1 Pause -Site OFFICE 와 ./AI_Collaboration/Control.ps1 Resume -Site OFFICE 이다. PC의 실제 실행 중인 작업을 중단하는 명령은 아니다.
- 동시 갱신 시 Git의 일반 푸시가 뒤늦은 분기 변경을 거부한다. 실패·오프라인·다른 사람의 추가 커밋·브랜치 불일치 상황에서는 상태와 작업을 대조한다. 강제 푸시나 임의 재초기화를 하지 않는다. 담당 PC가 꺼져 있어도 자동으로 권한을 빼앗지 않는다.
- 이 방식은 협업 규칙을 따르는 작업자용이다. 수동 파일 편집이나 다른 Git 클라이언트의 작업은 막지 않는다. 동시 개발이 필요하면 별도 브랜치 운용을 먼저 설계한다.
- Dots를 연결한다면 처음에는 Status 조회와 요약만 맡긴다. 계정 간 대화 복사, 임의로 업무 시작, 자동 푸시는 기본 설정에 없다.
