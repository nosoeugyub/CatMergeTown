"""테스트 모드용 Drive 대체.

실제 Drive 와 같은 구조를 data/mock_drive/ 아래 폴더로 만든다.
    data/mock_drive/<게임>/01_기획서, 02_검토, 03_제작기준, 04_데이터, 05_자료
폴더 ID 대신 절대 경로를 쓰고, 문서 ID 는 "local:<mock_drive 기준 상대 경로>" 이다.
"""
from __future__ import annotations

import asyncio
from datetime import datetime, timezone
from pathlib import Path

from ..errors import InputError
from .base import GAME_SUBFOLDERS, DriveDoc, SavedFile, safe_folder_name


class LocalDriveService:
    mode = "local-mock"

    def __init__(self, source_dir: Path, output_dir: Path) -> None:
        self.source_dir = source_dir   # sample_docs (예시 문서)
        self.output_dir = output_dir   # data/mock_drive

    # ── 경로 / ID ──
    def _folder(self, folder_id: str, default: str) -> Path:
        p = Path(folder_id) if folder_id else self.output_dir / default
        if not p.is_absolute():
            p = self.output_dir / p
        p.mkdir(parents=True, exist_ok=True)
        return p

    def _id(self, path: Path) -> str:
        for base in (self.output_dir, self.source_dir):
            try:
                return "local:" + path.resolve().relative_to(base.resolve()).as_posix()
            except ValueError:
                continue
        return "local:" + str(path)

    def _resolve(self, ref: str) -> Path:
        ref = ref.strip()
        if ref.startswith("local:"):
            rel = ref.removeprefix("local:")
            for base in (self.output_dir, self.source_dir):
                if (base / rel).is_file():
                    return base / rel
        p = Path(ref)
        if p.is_absolute() and p.is_file():
            return p
        candidates = [
            f
            for base in (self.output_dir, self.source_dir)
            if base.is_dir()
            for f in base.rglob("*.md")
            if f.name in (ref, f"{ref}.md") or ref in f.stem
        ]
        exact = [f for f in candidates if f.name in (ref, f"{ref}.md")]
        if len(exact) == 1:
            return exact[0]
        if len(candidates) == 1:
            return candidates[0]
        if candidates:
            names = ", ".join(f"`{self._id(f).removeprefix('local:')}`" for f in candidates[:6])
            raise InputError(f"[테스트 모드] `{ref}` 와 이름이 겹치는 문서가 여러 개입니다: {names}", "게임 이름까지 포함한 경로나 정확한 이름으로 다시 실행하세요.")
        raise InputError(f"[테스트 모드] `{ref}` 문서를 찾지 못했습니다.", "제출한 파일 이름(확장자 제외)을 입력하세요.")

    def _doc(self, path: Path, content: str | None = None) -> DriveDoc:
        stat = path.stat()
        return DriveDoc(
            id=self._id(path),
            name=path.name,
            mime_type="text/markdown",
            link=path.resolve().as_uri(),
            version=str(int(stat.st_mtime)),  # 로컬 파일은 수정 시각을 버전으로 사용
            modified_time=datetime.fromtimestamp(stat.st_mtime, timezone.utc).isoformat(),
            content=content if content is not None else path.read_text(encoding="utf-8-sig"),
        )

    # ── 동기 구현 ──
    def _game_folders_sync(self, game: str) -> dict[str, str]:
        root = self.output_dir / safe_folder_name(game)
        ids = {"root": str(root)}
        for k, name in GAME_SUBFOLDERS.items():
            (root / name).mkdir(parents=True, exist_ok=True)
            ids[k] = str(root / name)
        return ids

    def _save_sync(self, folder_id: str, filename: str, text: str) -> SavedFile:
        path = self._folder(folder_id, "reviews") / filename
        path.write_text(text, encoding="utf-8")
        return SavedFile(id=str(path), name=filename, link=path.resolve().as_uri())

    def _upsert_sync(self, folder_id: str, title: str, text: str) -> DriveDoc:
        path = self._folder(folder_id, "planning") / f"{title}.md"
        path.write_text(text, encoding="utf-8")
        return self._doc(path, text)

    def _upload_sync(self, folder_id: str, filename: str, data: bytes) -> SavedFile:
        path = self._folder(folder_id, "files") / filename
        path.write_bytes(data)
        return SavedFile(id=str(path), name=filename, link=path.resolve().as_uri())

    # ── 비동기 API ──
    async def get_doc(self, ref: str) -> DriveDoc:
        return await asyncio.to_thread(lambda: self._doc(self._resolve(ref)))

    async def save_text(self, folder_id: str, filename: str, text: str) -> SavedFile:
        return await asyncio.to_thread(self._save_sync, folder_id, filename, text)

    async def upsert_doc(self, folder_id: str, title: str, text: str) -> DriveDoc:
        return await asyncio.to_thread(self._upsert_sync, folder_id, title, text)

    def _update_sync(self, doc_id: str, text: str) -> DriveDoc:
        path = self._resolve(doc_id)
        path.write_text(text, encoding="utf-8")
        return self._doc(path, text)

    async def update_doc(self, doc_id: str, text: str) -> DriveDoc:
        return await asyncio.to_thread(self._update_sync, doc_id, text)

    async def upload_file(self, folder_id: str, filename: str, data: bytes, mime_type: str) -> SavedFile:
        return await asyncio.to_thread(self._upload_sync, folder_id, filename, data)

    async def game_folders(self, game: str) -> dict[str, str]:
        return await asyncio.to_thread(self._game_folders_sync, game)

    async def upload_path(self, parent_id: str, subpath: str, local_path: str, mime_type: str = "") -> SavedFile:
        import shutil

        def go() -> SavedFile:
            dest = Path(parent_id) / subpath
            dest.mkdir(parents=True, exist_ok=True)
            out = dest / Path(local_path).name
            shutil.copy2(local_path, out)
            return SavedFile(id=str(out), name=out.name, link=out.resolve().as_uri())
        return await asyncio.to_thread(go)

    async def list_planning_docs(self, limit: int = 25) -> list[tuple[str, str]]:
        files = [f for base in (self.output_dir, self.source_dir) if base.is_dir() for f in sorted(base.rglob("*.md"))]
        return [(self._id(f), f.name) for f in files[:limit]]
