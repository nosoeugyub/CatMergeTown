# 게임 제작 공장 봇 (GameFactoryBot)

Discord 를 업무 접수·진행 공간으로, Google Drive 를 기획서 저장소로 사용하는 봇입니다.
OpenAI API 와 Claude API 를 **공식 API 키**로 호출해 기획서를 교차 검토하고,
`/기획업데이트` 승인 시 개발·아트 작업을 생성합니다. (ChatGPT / Claude 구독 계정 로그인은 사용하지 않습니다.)

- Unity 프로젝트와 분리: `Farm_Survive/Tools/GameFactoryBot/` 는 `Assets/` 밖이라 Unity 가 임포트하지 않습니다.
- 봇은 **Git 커밋·푸시·병합·배포를 하지 않습니다.** 관련 코드가 없습니다.

```
Tools/GameFactoryBot/
├─ config/ai.yaml            모델 이름, 역할별 담당 모델, 웹검색, 호출 규칙
├─ config/prompts/*.md       역할 지침 (reviewer / critic / task_planner / task_checker / query_planner)
├─ templates/                기획서 템플릿 5종 + 작업 요청 양식
├─ sample_docs/              테스트 모드에서 Drive 대신 읽는 예시 문서
├─ factory_bot/
│  ├─ discord_bot.py         슬래시 명령, 채널/권한 제한, 스레드 게시
│  ├─ pipeline.py            검토 → 재검토 → 보고서 / 확정 → 작업 분해 → 교차 검토
│  ├─ ai/                    openai_client · claude_client · mock_client · router
│  ├─ drive/                 google_drive (실제) · local_drive (테스트)
│  ├─ research/              GitHub / YouTube 조사
│  └─ store.py               문서 버전 · 검토 기록 · 확정 버전 · 작업 상태
├─ .env.example              환경변수 목록 (실제 값 없음)
└─ data/                     (자동 생성, Git 제외) state.json, audit.jsonl, snapshots/, bot.log
```

---

## Discord 없이 쓰기

Discord 봇과 OpenAI·Claude API 키가 없어도 빌드·업로드·점검은 콘솔에서 돕니다. 필요한 것은 Jenkins 토큰과 Google 로그인뿐입니다.

- `python -m factory_bot ship --game <게임>` — Jenkins 빌드 → Drive `<게임>/빌드/AOS` 업로드 → 자동 점검
- `python -m factory_bot confirm <기획서 폴더> <작업 JSON> --game <게임>` — 기획서 5종 확정 + T-번호 작업·일정 등록 (JSON 양식은 `factory_bot/plans.py`)
- `python -m factory_bot add <기획서 폴더> <작업 JSON> --game <게임>` — 바뀐 기획서를 새 기준으로 올리고 작업 추가 (완료 기록 유지)
- `python -m factory_bot task [T-번호] [상태] [비고] --game <게임>` — 일정 보기 / 작업 보기 / 상태 변경
- `python -m factory_bot inspect [브랜치] --game <게임>` — 자동 점검만

로그인 정보(`.env`, Google 파일)는 작업 폴더 밖 `D:/GameFactory` 에 둡니다. 다른 곳이면 환경변수 `FACTORY_HOME` 으로 정합니다.

## 새 게임 추가하기

공장은 하나이고, 게임은 `config/games.yaml` 에 블록을 추가해 등록합니다. 코드는 고치지 않습니다.

1. `games.yaml` 의 `list` 에 게임을 추가합니다 (저장소, 코드 폴더, 빌드 함수, Drive 폴더). 빠진 값이 있으면 다른 게임 것을 쓰지 않고 멈춥니다.
2. 개발 에이전트가 지킬 그 게임만의 규칙을 `config/prompts/games/<게임>.md` 에 적습니다.
3. 게임 프로젝트에 `-cmtOutput <파일> -cmtFlavor dev|release -cmtBuildNumber <번호>` 를 받는 빌드 함수를 둡니다.
4. `python -m factory_bot jenkins-setup --game <게임>` 으로 Jenkins 작업을 만듭니다.

- 기획서와 T-번호 작업은 문서의 게임을 따라가므로 `/개발시작` 등에는 게임을 적지 않습니다.
- `/빌드` `/점검` `/일정` `/일정생성` `/일정추가` `/빌드설정` `/아트반영` 등은 `게임` 을 고릅니다. 비우면 기본 게임(`default`)입니다.
- 콘솔 명령은 `--game <게임>` 을 붙입니다. 예: `python -m factory_bot build --game 주식용병단`
- 시험: `python -m unittest discover -s tests` (키·네트워크·AI 사용 없음)

## 1. 채널과 명령

| 채널 | 용도 |
|---|---|
| `#기획-템플릿` | 기획서 템플릿 5종 + 작업 요청 양식 (`python -m factory_bot post-templates` 로 게시) |
| `#기획-업데이트` | 작성한 기획서 파일 제출 |
| `#기획-검토` | 문서별 검토 스레드 (결과·이견·출처·검토본) |
| `#개발-아트-작업` | 확정 후 작업 목록 스레드 |

채널 ID 는 `.env` 의 `DISCORD_TEMPLATE/SUBMIT/REVIEW/TASK_CHANNEL_ID` 로 지정하며, 자동으로 허용 채널에 포함됩니다.

| 명령 | 권한 | 하는 일 |
|---|---|---|
| `/템플릿 [종류]` | 채널 사용자 | 템플릿 파일 받기 (비우면 전체) |
| `/기획업데이트 종류 파일 [리서치]` | 허용 사용자 | 작성한 .md/.txt/.docx 제출 → 검색어 생성·GitHub/YouTube 조사 → GPT 1차 검토 → Claude 비판적 재검토 → **검토가 끝나면 기획서를 Drive 기획 폴더에 업로드** (문서 제목은 `게임_종류`[`_제목`]. 같은 조합으로 다시 내면 같은 Drive 문서의 새 버전. Discord 가 첨부 파일 이름의 한글을 지우므로 파일 이름은 쓰지 않음) → 검토본을 Drive 검토 폴더에 저장 → `#기획-검토` 스레드에 요약·**두 모델의 이견**·출처 게시 |
| `/기획검토 종류 문서 [리서치]` | 허용 사용자 | 이미 Drive 에 있는 문서를 다시 검토 (Drive 에서 직접 고쳤을 때) |
| `/기획수정 요청 [문서] [재검토]` | 허용 사용자 | 채팅으로 적은 수정 요청을 Claude 가 Drive 기획서에 반영한 **수정안**(바뀐 내용 요약·diff·수정본)을 문서 스레드에 게시 → **[반영] 버튼**을 눌러야 Drive 에 새 버전으로 저장. 문서 스레드 안에서는 `문서` 생략 가능. `재검토:True` 면 반영 후 GPT·Claude 검토를 다시 실행 |
| `/사용량 [문서]` | 허용 사용자 | OpenAI·Claude 예상 사용 금액(오늘/이번 달/전체, 작업 종류별, 문서별). 모든 AI 호출의 토큰 수를 data/usage.jsonl 에 기록하고 config/ai.yaml 의 pricing 단가로 계산한 추정치 |
| `/기획확정 문서 [종류]` | 허용 사용자 | 버튼 승인 → 현재 내용을 **제작 기준 vN** 으로 확정 (링크·Drive 버전·해시·승인자 기록, 원문 스냅샷) → 작업 분해 → 교차 검토 → `#개발-아트-작업` 에 `[제작] 문서 vN` 스레드 |
| `/상태 [문서]` | 채널 사용자 (설정 가능) | 문서별 상태, 검토 횟수, 기준 버전, 작업 진행률 |
| `/작업변경 작업 상태 [메모]` | 허용 사용자 | 작업 상태 변경 (대기/진행/검토/완료/보류) |
| `/연동확인` | 허용 사용자 | 연동 상태와 역할별 모델 (본인에게만 보임) |

### 작업 흐름
1. `#기획-템플릿` 에서 템플릿을 받아 작성 (파일 이름은 상관없음)
2. `#기획-업데이트` 에서 `/기획업데이트` → 검토 결과는 `#기획-검토` 스레드, 기획서·검토본은 Drive
3. 고칠 점이 있으면 파일을 고쳐 같은 게임·종류로 다시 `/기획업데이트`
4. `/기획확정 문서:<게임_종류>` (예: CatMergeTown_컨셉) → `#개발-아트-작업` 에 작업 목록
5. 진행하면서 `/작업변경`, 전체 현황은 `/상태`

### 기록 / 버전 추적
- `data/state.json` — 문서별 검토 기록(R-번호, Drive 버전, 내용 해시, 모델, 결과 링크), 확정 버전(vN), 작업
- `data/audit.jsonl` — 모든 변경 이벤트를 한 줄씩 추가 (누가, 언제, 무엇을)
- `data/snapshots/<문서>/vN.md` — 확정 시점 원문. Drive 기준 폴더에도 `확정본_..._vN` 으로 저장
- Drive 자체 버전 번호(`version`)와 SHA-256 해시를 함께 기록하므로, 확정 후 문서가 바뀌었는지 비교할 수 있습니다.

---

## 2. 로컬 실행 준비

### 2-1. Python 설치 (최초 1회)
이 PC 에는 현재 Python 이 없습니다.
1. https://www.python.org/downloads/ 에서 **Python 3.11 이상** Windows 설치 파일을 받습니다.
2. 설치 첫 화면에서 **"Add python.exe to PATH"** 를 체크하고 설치합니다.
3. 새 터미널에서 확인: `python --version`
   - Microsoft Store 가 열리면: 설정 → 앱 → 고급 앱 설정 → **앱 실행 별칭**에서 `python.exe`, `python3.exe` 를 끄세요.

### 2-2. 가상환경과 패키지

```bash
cd Tools/GameFactoryBot
python -m venv .venv
.venv\Scripts\activate
pip install -r requirements.txt
copy .env.example .env
```

### 2-3. 테스트 모드로 먼저 확인 (키 없이)
`.env` 에서 `FACTORY_TEST_MODE=true` (기본값) 상태로:

```bash
python -m factory_bot selftest
```

`sample_docs/예시_컨셉_냥이원정대.md` 로 검토 → 확정 → 작업 분해를 mock AI 로 실행하고
`data/selftest/review.md`, `data/selftest/baseline.md` 를 만듭니다. 형식이 마음에 드는지 여기서 먼저 보세요.

테스트 모드 동작:
- 키가 없는 AI 공급자 → `mock` 고정 응답 (키가 있는 쪽은 실제 호출)
- Drive 설정이 없으면 → `sample_docs/` 에서 읽고 `data/mock_drive/` 에 결과 저장
- GitHub/YouTube 키가 모두 없으면 외부 조사를 생략

실제 API 를 하나씩 붙인 뒤 `python -m factory_bot check` 로 점검합니다.
모든 연동이 준비되면 `FACTORY_TEST_MODE=false` 로 바꾸세요. 그러면 설정이 빠진 연동은 mock 으로 대체되지 않고 안내 메시지를 띄웁니다.

---

## 3. Discord 앱 설정

1. https://discord.com/developers/applications → **New Application** (이름 예: 제작공장)
2. 왼쪽 **Bot** 메뉴
   - **Reset Token** → 토큰 복사 → `.env` 의 `DISCORD_BOT_TOKEN=` 에 붙여 넣기 (토큰은 다른 곳에 공유하지 마세요)
   - Privileged Gateway Intents 는 **모두 꺼둔 채로** 두어도 됩니다 (슬래시 명령만 사용)
   - 공개 봇이 필요 없다면 **Public Bot** 을 끄세요
3. 왼쪽 **OAuth2 → URL Generator**
   - Scopes: `bot`, `applications.commands`
   - Bot Permissions: `View Channels`, `Send Messages`, `Send Messages in Threads`, `Create Public Threads`, `Attach Files`, `Read Message History`, `Embed Links`
   - 생성된 URL 로 내 서버에 봇 초대
4. Discord 앱 → 사용자 설정 → 고급 → **개발자 모드** 켜기
5. ID 복사 (우클릭 → ID 복사) 후 `.env` 에 입력
   - 서버 아이콘 → `DISCORD_GUILD_ID`
   - 봇을 쓸 채널 → `DISCORD_ALLOWED_CHANNEL_IDS` (여러 개면 쉼표)
   - 명령을 쓸 사람 → `DISCORD_ALLOWED_USER_IDS` 또는 역할 → `DISCORD_ALLOWED_ROLE_IDS`
   - `DISCORD_ALLOW_ADMINS=true` 면 서버 관리자도 허용
6. 채널 권한에서 봇 역할이 위 권한을 실제로 가지고 있는지 확인 (채널별 권한 덮어쓰기 주의)

봇은 **지정된 채널과 그 아래 스레드에서만** 명령을 받습니다. 다른 채널·DM 에서는 거부 메시지를 보냅니다.

---

## 4. API 키 설정

### OpenAI
1. https://platform.openai.com → API keys → **Create new secret key**
2. `.env` 의 `OPENAI_API_KEY=` 에 입력
3. Billing 에 결제 수단/크레딧이 있어야 호출됩니다 (ChatGPT Plus 구독과 별개)
4. `config/ai.yaml` 의 `providers.openai.model` 을 내 계정에서 쓸 수 있는 모델로 바꾸세요. 추론 모델이 아니면 `reasoning_effort: ""`

### Claude (Anthropic)
1. https://console.anthropic.com → **API Keys** → Create Key
2. `.env` 의 `ANTHROPIC_API_KEY=` 에 입력
3. Plans & Billing 에 크레딧이 있어야 호출됩니다 (Claude Pro/Max 구독과 별개)
4. 기본 모델은 `claude-opus-5-5`. `config/ai.yaml` 의 `providers.claude.model` 로 바꿀 수 있습니다
5. `refusal_fallback: true` 는 안전 분류기가 요청을 거절할 때 서버가 다른 모델로 자동 재시도하는 Claude API 기능입니다. 계정에서 지원하지 않는다는 오류가 나면 `false` 로 바꾸세요.

### 역할 / 모델 바꾸기 (코드 수정 없음)
`config/ai.yaml` 의 `roles.<역할>.provider` 를 `openai` / `claude` / `mock` 중 하나로 바꿉니다.
예를 들어 1차 검토를 Claude, 재검토를 OpenAI 로 바꾸려면 `reviewer.provider: claude`, `critic.provider: openai`.
역할 지침은 `config/prompts/*.md` 를 직접 고치면 됩니다. 결과 파싱에 쓰는 제목(`## 요약`, `## 이견` 등)은 유지하세요.

### 레퍼런스 조사 (선택)
- 웹 검색: 각 모델의 웹검색 도구를 씁니다 (`roles.*.web_search`). 추가 키가 필요 없지만 검색 비용이 듭니다.
- GitHub: 키 없이도 동작합니다 (시간당 10회 수준). https://github.com/settings/personal-access-tokens 에서 **권한 없는 읽기 전용 fine-grained 토큰**을 만들어 `GITHUB_TOKEN` 에 넣으면 한도가 늘어납니다.
- YouTube: Google Cloud Console → **YouTube Data API v3** 사용 설정 → 사용자 인증 정보 → API 키 → `YOUTUBE_API_KEY`. (키를 YouTube Data API 로만 제한하는 것을 권장)

---

## 5. Google Drive 연결

### 5-1. 폴더 준비
Drive 에 폴더 2~3개를 만듭니다. 폴더를 열었을 때 URL `https://drive.google.com/drive/folders/<ID>` 의 `<ID>` 를 복사합니다.

| 폴더 | 환경변수 | 용도 |
|---|---|---|
| 기획서 | `DRIVE_PLANNING_FOLDER_ID` | 내가 작성한 기획서를 올리는 곳 (봇은 읽기만) |
| 검토 결과 | `DRIVE_REVIEW_FOLDER_ID` | `/기획검토` 결과 저장 |
| 제작 기준 (선택) | `DRIVE_BASELINE_FOLDER_ID` | 확정 기록·확정본 저장 (비우면 검토 폴더 사용) |

### 5-2. Google Cloud 프로젝트
1. https://console.cloud.google.com → 새 프로젝트 생성
2. **API 및 서비스 → 라이브러리 → Google Drive API → 사용**

### 5-3-A. OAuth 로그인 방식 (개인 Gmail 권장, 기본값)
1. **API 및 서비스 → OAuth 동의 화면**: User Type **외부**, 앱 이름 입력, **테스트 사용자**에 내 Gmail 추가
2. **사용자 인증 정보 → 사용자 인증 정보 만들기 → OAuth 클라이언트 ID → 애플리케이션 유형: 데스크톱 앱**
3. JSON 다운로드 → `Tools/GameFactoryBot/secrets/google_oauth_client.json` 으로 저장 (`secrets/` 는 Git 제외)
4. `.env`: `GOOGLE_AUTH_MODE=oauth`
5. 최초 1회 로그인:
   ```bash
   python -m factory_bot drive-login
   ```
   브라우저에서 계정을 선택하고 권한을 허용하면 `secrets/google_token.json` 이 생깁니다.
   - "확인되지 않은 앱" 화면이 나오면 내가 만든 앱이므로 **고급 → (앱 이름)(으)로 이동**
   - 동의 화면이 "테스트" 상태면 토큰이 7일마다 만료될 수 있습니다. 만료되면 봇이 안내하고, 같은 명령으로 다시 로그인합니다.
   - 권한 범위는 `drive`(전체) 입니다. 기획 폴더 읽기와 결과 폴더 쓰기에 필요합니다. 봇 코드는 파일을 **삭제하거나 수정하지 않고** 새 파일 생성만 합니다.

### 5-3-B. 서비스 계정 방식 (Google Workspace + 공유 드라이브)
1. **IAM 및 관리자 → 서비스 계정 → 만들기** → 키 탭 → **JSON 키 추가** → `secrets/google_service_account.json`
2. 기획 폴더와 결과 폴더를 서비스 계정 이메일(`...@...iam.gserviceaccount.com`)에 공유 (결과 폴더는 편집자)
3. `.env`: `GOOGLE_AUTH_MODE=service_account`
4. ⚠️ 서비스 계정은 저장 용량이 없어 **개인 "내 드라이브"에는 결과 파일을 만들 수 없습니다.** 결과 폴더는 공유 드라이브에 두세요. 개인 Gmail 이라면 OAuth 방식을 쓰세요.

### 5-4. 지원 문서 형식
- Google 문서(Docs) — Markdown 으로 내보내 읽음 (실패 시 일반 텍스트)
- `.md`, `.txt` 파일
- Word(.docx)·PDF 는 읽지 않습니다 → Drive 에서 "Google 문서로 열기" 후 사용
- 결과는 `DRIVE_SAVE_AS_GOOGLE_DOC=true` 면 Google 문서로 변환 저장, `false` 면 `.md` 파일

---

## 6. 실행

```bash
cd Tools/GameFactoryBot
.venv\Scripts\activate
python -m factory_bot check
python -m factory_bot
```

- `check` 는 봇을 켜지 않고 설정·권한·Drive 폴더 접근을 점검합니다.
- 봇이 켜지면 `DISCORD_GUILD_ID` 서버에 명령이 즉시 등록됩니다. 지정된 채널에서 `/연동확인` 을 먼저 실행해 보세요.
- 로그: `data/bot.log`
- 종료: 터미널에서 `Ctrl+C`

## 7. 오류 메시지
모든 오류는 `[분류] 내용 > 해결 방법` 형식으로 Discord 에 표시됩니다.

| 분류 | 예 |
|---|---|
| 설정 필요 | 키·폴더 ID·로그인 누락 |
| 권한 오류 | 허용되지 않은 채널/사용자, 봇의 Discord 권한 부족 |
| Drive 오류 | 404(링크 오류/공유 안 됨), 403(권한 없음, 서비스 계정 용량), 토큰 만료 |
| AI API 오류 | 잘못된 키, 모델 이름 오류, 한도·잔액 부족, 시간 초과, 응답 거절, 출력 길이 초과 |
| 입력 확인 | 지원하지 않는 형식, 빈 문서, 너무 긴 문서(자동으로 자르지 않음), 이름이 겹치는 문서 |
| 진행 중 | 같은 문서에 검토/확정이 이미 진행 중 |

예상하지 못한 예외는 종류만 표시하고 상세 내용은 `data/bot.log` 에 남깁니다.

## 8. 보안 메모
- `.env`, `secrets/`, `data/`, 토큰/키 JSON 은 `Tools/GameFactoryBot/.gitignore` 로 Git 에서 제외됩니다. 커밋 전에 `git status` 로 확인하세요.
- 키가 유출되었다면 각 콘솔에서 즉시 폐기(Revoke) 후 재발급하세요.
- 기획 문서 내용은 검토 때 OpenAI / Anthropic API 로 전송됩니다. 외부로 보내면 안 되는 문서는 올리지 마세요.


## 비용 줄이기
- `/기획업데이트 ... 검토:False` — AI 검토 없이 Drive 에 올리기만 (0원)
- `/기획검토 ... 범위:변경분` (기본값) — 지난 검토 이후 바뀐 부분만 GPT·Claude 가 검토. 레퍼런스 조사·웹검색 생략. 바뀐 게 없으면 실행하지 않음. 지난 검토본이 없으면 자동으로 전체 검토
- `/기획수정 ... 재검토:True` — 수정한 부분만 검토
- 확정 직전에는 `범위:전체` 로 한 번 전체 검토를 권장
