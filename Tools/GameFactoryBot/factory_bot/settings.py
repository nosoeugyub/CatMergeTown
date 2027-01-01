"""환경변수(.env)와 config/ai.yaml 을 읽어 하나의 Settings 객체로 만든다."""
from __future__ import annotations

import os
import re
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

import yaml
from dotenv import load_dotenv

from .errors import NotConfiguredError

BOT_ROOT = Path(__file__).resolve().parent.parent
CONFIG_DIR = BOT_ROOT / "config"

DOC_KINDS = ["컨셉", "볼륨", "메커닉", "레벨", "콘텐츠"]
TEMPLATE_DIR = BOT_ROOT / "templates"
TEMPLATE_FILES = {
    "컨셉": "01_컨셉_기획서.md",
    "볼륨": "02_볼륨_기획서.md",
    "메커닉": "03_메커닉_기획서.md",
    "레벨": "04_레벨_기획서.md",
    "콘텐츠": "05_콘텐츠_기획서.md",
    "작업요청": "00_작업요청_양식.md",
}


def _env(name: str, default: str = "") -> str:
    return os.getenv(name, default).strip()


def _env_bool(name: str, default: bool) -> bool:
    raw = _env(name)
    if not raw:
        return default
    return raw.lower() in ("1", "true", "yes", "y", "on")


def _env_ids(name: str) -> set[int]:
    ids: set[int] = set()
    for part in _env(name).replace(" ", "").split(","):
        if part:
            try:
                ids.add(int(part))
            except ValueError as exc:
                raise NotConfiguredError(
                    f"{name} 값 `{part}` 이(가) 숫자 ID 가 아닙니다.",
                    "Discord 개발자 모드를 켜고 우클릭 → 'ID 복사'로 얻은 숫자를 쉼표로 구분해 넣으세요.",
                ) from exc
    return ids


def _env_id(name: str) -> int | None:
    ids = _env_ids(name)
    return next(iter(ids)) if ids else None


def extract_folder_id(value: str) -> str:
    """폴더 URL 을 그대로 붙여 넣어도 ID 만 꺼낸다."""
    m = re.search(r"/folders/([A-Za-z0-9_-]+)", value)
    return m.group(1) if m else value


def _resolve(path: str) -> Path:
    p = Path(path)
    return p if p.is_absolute() else BOT_ROOT / p


@dataclass
class Settings:
    test_mode: bool
    data_dir: Path
    mock_drive_dir: Path
    log_level: str

    discord_token: str
    guild_id: int | None
    allowed_channel_ids: set[int]
    allowed_user_ids: set[int]
    allowed_role_ids: set[int]
    allow_admins: bool
    status_requires_permission: bool
    template_channel_id: int | None
    submit_channel_id: int | None
    review_channel_id: int | None
    task_channel_id: int | None

    openai_api_key: str
    anthropic_api_key: str

    google_auth_mode: str
    google_oauth_client_file: Path
    google_oauth_token_file: Path
    google_service_account_file: Path
    drive_root_folder_id: str
    drive_planning_folder_id: str
    drive_review_folder_id: str
    drive_baseline_folder_id: str
    drive_save_as_google_doc: bool

    github_token: str
    youtube_api_key: str

    ai: dict[str, Any] = field(default_factory=dict)

    # ── 연동 사용 가능 여부 ──
    @property
    def openai_ready(self) -> bool:
        return bool(self.openai_api_key)

    @property
    def claude_ready(self) -> bool:
        return bool(self.anthropic_api_key)

    @property
    def drive_ready(self) -> bool:
        if not (self.drive_root_folder_id or self.drive_planning_folder_id or self.drive_review_folder_id):
            return False
        if self.google_auth_mode == "service_account":
            return self.google_service_account_file.exists()
        return self.google_oauth_client_file.exists() or self.google_oauth_token_file.exists()

    def role(self, name: str) -> dict[str, Any]:
        roles = self.ai.get("roles", {})
        if name not in roles:
            raise NotConfiguredError(
                f"config/ai.yaml 에 역할 `{name}` 이 없습니다.",
                "roles 아래에 provider / prompt 를 지정하세요.",
            )
        return roles[name]

    def prompt_text(self, role_name: str) -> str:
        rel = self.role(role_name).get("prompt", "")
        path = CONFIG_DIR / rel
        if not path.exists():
            raise NotConfiguredError(f"역할 `{role_name}` 의 프롬프트 파일이 없습니다: {path}")
        return path.read_text(encoding="utf-8")


def load_settings() -> Settings:
    load_dotenv(BOT_ROOT / ".env")
    # 로그인 정보는 작업 폴더 밖에 둔다 (폴더를 정리해도 지워지지 않게). 위 .env 가 있으면 그 값이 우선
    load_dotenv(Path(_env("FACTORY_HOME", "D:/GameFactory")) / ".env")

    ai_path = CONFIG_DIR / "ai.yaml"
    if not ai_path.exists():
        raise NotConfiguredError(f"AI 설정 파일이 없습니다: {ai_path}")
    ai = yaml.safe_load(ai_path.read_text(encoding="utf-8")) or {}
    games_path = CONFIG_DIR / "games.yaml"
    if games_path.exists():
        ai["games"] = yaml.safe_load(games_path.read_text(encoding="utf-8")) or {}

    guild = _env("DISCORD_GUILD_ID")
    auth_mode = _env("GOOGLE_AUTH_MODE", "oauth").lower()
    if auth_mode not in ("oauth", "service_account"):
        raise NotConfiguredError(
            f"GOOGLE_AUTH_MODE 값 `{auth_mode}` 을(를) 알 수 없습니다.", "oauth 또는 service_account 로 설정하세요."
        )

    review_folder = _env("DRIVE_REVIEW_FOLDER_ID")
    channel_ids = {
        "template_channel_id": _env_id("DISCORD_TEMPLATE_CHANNEL_ID"),
        "submit_channel_id": _env_id("DISCORD_SUBMIT_CHANNEL_ID"),
        "review_channel_id": _env_id("DISCORD_REVIEW_CHANNEL_ID"),
        "task_channel_id": _env_id("DISCORD_TASK_CHANNEL_ID"),
    }
    # 역할 채널은 자동으로 허용 채널에 포함
    allowed_channels = _env_ids("DISCORD_ALLOWED_CHANNEL_IDS") | {c for c in channel_ids.values() if c}
    return Settings(
        test_mode=_env_bool("FACTORY_TEST_MODE", False),
        data_dir=_resolve(_env("FACTORY_DATA_DIR", "data")),
        mock_drive_dir=_resolve(_env("FACTORY_MOCK_DRIVE_DIR", "sample_docs")),
        log_level=_env("LOG_LEVEL", "INFO").upper(),
        discord_token=_env("DISCORD_BOT_TOKEN"),
        guild_id=int(guild) if guild.isdigit() else None,
        allowed_channel_ids=allowed_channels,
        **channel_ids,
        allowed_user_ids=_env_ids("DISCORD_ALLOWED_USER_IDS"),
        allowed_role_ids=_env_ids("DISCORD_ALLOWED_ROLE_IDS"),
        allow_admins=_env_bool("DISCORD_ALLOW_ADMINS", True),
        status_requires_permission=_env_bool("DISCORD_STATUS_REQUIRES_PERMISSION", False),
        openai_api_key=_env("OPENAI_API_KEY"),
        anthropic_api_key=_env("ANTHROPIC_API_KEY"),
        google_auth_mode=auth_mode,
        google_oauth_client_file=_resolve(_env("GOOGLE_OAUTH_CLIENT_FILE", "secrets/google_oauth_client.json")),
        google_oauth_token_file=_resolve(_env("GOOGLE_OAUTH_TOKEN_FILE", "secrets/google_token.json")),
        google_service_account_file=_resolve(
            _env("GOOGLE_SERVICE_ACCOUNT_FILE", "secrets/google_service_account.json")
        ),
        drive_root_folder_id=extract_folder_id(_env("DRIVE_ROOT_FOLDER_ID")),
        drive_planning_folder_id=_env("DRIVE_PLANNING_FOLDER_ID"),
        drive_review_folder_id=review_folder,
        drive_baseline_folder_id=_env("DRIVE_BASELINE_FOLDER_ID") or review_folder,
        drive_save_as_google_doc=_env_bool("DRIVE_SAVE_AS_GOOGLE_DOC", True),
        github_token=_env("GITHUB_TOKEN"),
        youtube_api_key=_env("YOUTUBE_API_KEY"),
        ai=ai,
    )
