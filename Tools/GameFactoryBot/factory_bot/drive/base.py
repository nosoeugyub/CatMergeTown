"""Drive 공통 인터페이스와 문서 데이터."""
from __future__ import annotations

import hashlib
import re
from dataclasses import dataclass
from typing import Protocol


@dataclass
class DriveDoc:
    id: str
    name: str
    mime_type: str
    link: str
    version: str          # Drive 가 올려주는 파일 버전 번호 (수정될 때마다 증가)
    modified_time: str
    content: str

    @property
    def sha256(self) -> str:
        return hashlib.sha256(self.content.encode("utf-8")).hexdigest()

    @property
    def short_hash(self) -> str:
        return self.sha256[:10]


@dataclass
class SavedFile:
    id: str
    name: str
    link: str


# 게임별 폴더 안의 하위 폴더 (키 → 폴더 이름)
GAME_SUBFOLDERS = {
    "planning": "01_기획서",
    "review": "02_검토",
    "baseline": "03_제작기준",
    "data": "04_데이터",
    "assets": "05_자료",
}
DATA_EXT = (".csv", ".tsv", ".xlsx", ".xls", ".json")


def safe_folder_name(name: str) -> str:
    name = re.sub(r"[\\/:*?\"<>|]+", "_", name).strip().strip(".")
    return name[:60] or "미분류"


class DriveService(Protocol):
    mode: str  # "google" | "local-mock"

    async def get_doc(self, ref: str) -> DriveDoc: ...
    async def save_text(self, folder_id: str, filename: str, text: str) -> SavedFile: ...
    async def upsert_doc(self, folder_id: str, title: str, text: str) -> DriveDoc:
        """폴더에 같은 제목의 문서가 있으면 내용을 새 버전으로 덮어쓰고, 없으면 새로 만든다."""
        ...
    async def update_doc(self, doc_id: str, text: str) -> DriveDoc:
        """기존 문서(ID)의 내용을 새 버전으로 덮어쓴다. 링크·이름은 유지."""
        ...
    async def upload_file(self, folder_id: str, filename: str, data: bytes, mime_type: str) -> SavedFile:
        """CSV 등 일반 파일을 변환 없이 올린다. 같은 이름이 있으면 새 버전으로 갱신."""
        ...
    async def game_folders(self, game: str) -> dict[str, str]:
        """<루트>/<게임>/ 과 하위 폴더를 (없으면 만들어) 키 → 폴더 ID 로 돌려준다. 키: root + GAME_SUBFOLDERS."""
        ...
    async def list_planning_docs(self, limit: int = 25) -> list[tuple[str, str]]: ...


_ID_IN_URL = re.compile(r"/(?:d|folders)/([A-Za-z0-9_-]{20,})")
_ID_QUERY = re.compile(r"[?&]id=([A-Za-z0-9_-]{20,})")
_BARE_ID = re.compile(r"^[A-Za-z0-9_-]{20,}$")


def extract_file_id(ref: str) -> str | None:
    """Drive/Docs URL 또는 파일 ID 문자열에서 ID 를 꺼낸다. 이름으로 보이면 None."""
    ref = ref.strip().strip("<>")
    for pat in (_ID_IN_URL, _ID_QUERY):
        m = pat.search(ref)
        if m:
            return m.group(1)
    if _BARE_ID.match(ref):
        return ref
    return None
