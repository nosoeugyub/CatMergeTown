"""Google Drive API v3 연결.

인증 방식
- oauth: 데스크톱 앱 OAuth 클라이언트로 내 계정에 로그인 (`python -m factory_bot drive-login`).
- service_account: 서비스 계정 키. 서비스 계정은 저장 용량이 없어 내 드라이브에 새 파일을 만들 수 없으므로
  결과 저장 폴더는 공유 드라이브(Workspace)에 두어야 한다.
"""
from __future__ import annotations

import asyncio
import io
import logging
from typing import Any

from google.auth.exceptions import GoogleAuthError, RefreshError
from google.auth.transport.requests import Request
from googleapiclient.discovery import build
from googleapiclient.errors import HttpError
from googleapiclient.http import MediaFileUpload, MediaInMemoryUpload, MediaIoBaseDownload

from ..errors import DriveError, InputError, NotConfiguredError
from ..settings import Settings
from .base import DriveDoc, SavedFile, extract_file_id

log = logging.getLogger(__name__)

SCOPES = ["https://www.googleapis.com/auth/drive"]
GOOGLE_DOC = "application/vnd.google-apps.document"
SHORTCUT = "application/vnd.google-apps.shortcut"
FOLDER = "application/vnd.google-apps.folder"
FIELDS = "id,name,mimeType,webViewLink,version,modifiedTime,trashed,shortcutDetails"
TEXT_LIKE = ("text/", "application/json")


def load_credentials(settings: Settings, *, interactive: bool = False) -> Any:
    if settings.google_auth_mode == "service_account":
        from google.oauth2 import service_account

        path = settings.google_service_account_file
        if not path.exists():
            raise NotConfiguredError(
                f"서비스 계정 키 파일이 없습니다: {path}", "README 의 'Google Drive 연결 — 서비스 계정' 단계를 따르세요."
            )
        return service_account.Credentials.from_service_account_file(str(path), scopes=SCOPES)

    from google.oauth2.credentials import Credentials

    token_path = settings.google_oauth_token_file
    creds = None
    if token_path.exists():
        creds = Credentials.from_authorized_user_file(str(token_path), SCOPES)
    if creds and creds.valid:
        return creds
    if creds and creds.expired and creds.refresh_token:
        try:
            creds.refresh(Request())
            token_path.write_text(creds.to_json(), encoding="utf-8")
            return creds
        except RefreshError as e:
            if not interactive:
                raise NotConfiguredError(
                    "Google 로그인 토큰이 만료되었거나 취소되었습니다.",
                    "`python -m factory_bot drive-login` 을 다시 실행해 로그인하세요.",
                ) from e
    if not interactive:
        raise NotConfiguredError(
            "Google Drive 에 아직 로그인하지 않았습니다.",
            "봇 폴더에서 `python -m factory_bot drive-login` 을 한 번 실행해 브라우저로 로그인하세요.",
        )

    from google_auth_oauthlib.flow import InstalledAppFlow

    client_path = settings.google_oauth_client_file
    if not client_path.exists():
        raise NotConfiguredError(
            f"OAuth 클라이언트 파일이 없습니다: {client_path}",
            "Google Cloud Console 에서 '데스크톱 앱' OAuth 클라이언트 JSON 을 내려받아 이 경로에 두세요.",
        )
    flow = InstalledAppFlow.from_client_secrets_file(str(client_path), SCOPES)
    creds = flow.run_local_server(port=0)
    token_path.parent.mkdir(parents=True, exist_ok=True)
    token_path.write_text(creds.to_json(), encoding="utf-8")
    return creds


def _http_error(e: HttpError, what: str) -> DriveError:
    status = getattr(e.resp, "status", 0)
    if status == 401:
        return DriveError(f"{what}: Google 인증이 거부되었습니다.", "`python -m factory_bot drive-login` 으로 다시 로그인하세요.")
    if status == 403:
        text = str(e)
        if "storageQuotaExceeded" in text or "storage quota" in text.lower():
            return DriveError(
                f"{what}: 서비스 계정은 내 드라이브에 파일을 만들 수 없습니다.",
                "결과 저장 폴더를 공유 드라이브에 두거나 GOOGLE_AUTH_MODE=oauth 로 바꾸세요.",
            )
        if "rateLimitExceeded" in text or "userRateLimitExceeded" in text:
            return DriveError(f"{what}: Drive API 호출 한도를 넘었습니다.", "잠시 후 다시 시도하세요.")
        return DriveError(
            f"{what}: 이 파일/폴더에 접근할 권한이 없습니다.",
            "봇이 사용하는 Google 계정(또는 서비스 계정 이메일)에 해당 파일·폴더를 공유했는지 확인하세요.",
        )
    if status == 404:
        return DriveError(
            f"{what}: 파일을 찾을 수 없습니다.", "링크/ID 가 맞는지, 그리고 봇 계정에 공유되어 있는지 확인하세요."
        )
    if status == 429:
        return DriveError(f"{what}: Drive API 호출 한도를 넘었습니다.", "잠시 후 다시 시도하세요.")
    return DriveError(f"{what}: Drive API 오류 (HTTP {status}).", "잠시 후 다시 시도하세요.")


class GoogleDriveService:
    mode = "google"

    def __init__(self, settings: Settings) -> None:
        self.settings = settings
        self._svc: Any = None
        self._folder_cache: dict[str, dict[str, str]] = {}

    def _service(self) -> Any:
        if self._svc is None:
            try:
                creds = load_credentials(self.settings)
            except GoogleAuthError as e:
                raise NotConfiguredError(f"Google 인증 정보를 읽지 못했습니다: {e}", "README 의 Drive 연결 단계를 확인하세요.") from e
            self._svc = build("drive", "v3", credentials=creds, cache_discovery=False)
        return self._svc

    # ── 동기 구현 (스레드에서 실행) ──
    def _get_meta(self, file_id: str) -> dict[str, Any]:
        return self._service().files().get(fileId=file_id, fields=FIELDS, supportsAllDrives=True).execute()

    @staticmethod
    def _q(value: str) -> str:
        return value.replace("\\", "\\\\").replace("'", "\\'")

    def _find_child(self, parent_id: str, name: str, *, folder: bool) -> str | None:
        cond = f"mimeType {'=' if folder else '!='} '{FOLDER}'"
        res = (
            self._service()
            .files()
            .list(
                q=f"'{parent_id}' in parents and trashed = false and name = '{self._q(name)}' and {cond}",
                fields="files(id)",
                pageSize=2,
                supportsAllDrives=True,
                includeItemsFromAllDrives=True,
            )
            .execute()
        )
        found = res.get("files", [])
        return found[0]["id"] if found else None

    def _ensure_folder(self, parent_id: str, name: str) -> str:
        fid = self._find_child(parent_id, name, folder=True)
        if fid:
            return fid
        body = {"name": name, "mimeType": FOLDER, "parents": [parent_id]}
        return self._service().files().create(body=body, fields="id", supportsAllDrives=True).execute()["id"]

    def _game_folders_sync(self, game: str) -> dict[str, str]:
        from .base import GAME_SUBFOLDERS, safe_folder_name

        root = self.settings.drive_root_folder_id
        if not root:
            raise NotConfiguredError("게임 폴더를 만들 Drive 루트 폴더가 없습니다.", ".env 에 DRIVE_ROOT_FOLDER_ID 를 설정하세요.")
        key = safe_folder_name(game)
        if key in self._folder_cache:
            return self._folder_cache[key]
        try:
            game_id = self._ensure_folder(root, key)
            ids = {"root": game_id}
            for k, folder_name in GAME_SUBFOLDERS.items():
                ids[k] = self._ensure_folder(game_id, folder_name)
        except HttpError as e:
            raise _http_error(e, f"게임 폴더 `{key}` 준비") from e
        self._folder_cache[key] = ids
        return ids

    def _upload_sync(self, folder_id: str, filename: str, data: bytes, mime_type: str) -> SavedFile:
        media = MediaInMemoryUpload(data, mimetype=mime_type or "application/octet-stream", resumable=False)
        files = self._service().files()
        try:
            existing = self._find_child(folder_id, filename, folder=False)
            if existing:
                f = files.update(fileId=existing, media_body=media, fields="id,name,webViewLink", supportsAllDrives=True).execute()
            else:
                body = {"name": filename, "parents": [folder_id]}
                f = files.create(body=body, media_body=media, fields="id,name,webViewLink", supportsAllDrives=True).execute()
        except HttpError as e:
            raise _http_error(e, "파일 업로드") from e
        return SavedFile(id=f["id"], name=f["name"], link=f.get("webViewLink", ""))

    def _find_by_name(self, name: str) -> str:
        folder = self.settings.drive_planning_folder_id
        safe = self._q(name)
        # 기획 폴더가 지정돼 있으면 그 안에서, 아니면 봇 계정이 볼 수 있는 전체 Drive 에서 찾는다
        scope = f"'{folder}' in parents and " if folder else ""
        q = f"{scope}trashed = false and name contains '{safe}' and mimeType != '{FOLDER}'"
        res = (
            self._service()
            .files()
            .list(q=q, fields="files(id,name)", pageSize=10, supportsAllDrives=True, includeItemsFromAllDrives=True)
            .execute()
        )
        files = res.get("files", [])
        if not files:
            raise InputError(f"기획 폴더에서 이름에 `{name}` 이 들어간 문서를 찾지 못했습니다.", "문서 링크를 직접 붙여 넣어 보세요.")
        exact = [f for f in files if f["name"] == name]
        if len(exact) == 1:
            return exact[0]["id"]
        if len(files) > 1:
            names = ", ".join(f"`{f['name']}`" for f in files[:5])
            raise InputError(f"이름이 겹치는 문서가 여러 개입니다: {names}", "정확한 이름이나 문서 링크로 다시 실행하세요.")
        return files[0]["id"]

    def _download(self, meta: dict[str, Any]) -> str:
        files = self._service().files()
        mime = meta["mimeType"]
        if mime == GOOGLE_DOC:
            try:
                data = files.export(fileId=meta["id"], mimeType="text/markdown").execute()
            except HttpError:
                data = files.export(fileId=meta["id"], mimeType="text/plain").execute()
        elif mime.startswith(TEXT_LIKE) or meta["name"].lower().endswith((".md", ".txt")):
            buf = io.BytesIO()
            downloader = MediaIoBaseDownload(buf, files.get_media(fileId=meta["id"], supportsAllDrives=True))
            done = False
            while not done:
                _, done = downloader.next_chunk()
            data = buf.getvalue()
        else:
            raise InputError(
                f"`{meta['name']}` 은(는) 읽을 수 없는 형식입니다 ({mime}).",
                "Google 문서(Docs) 또는 .md/.txt 파일로 올려 주세요. Word 파일은 Drive 에서 'Google 문서로 열기' 후 저장하세요.",
            )
        return data.decode("utf-8-sig", errors="replace") if isinstance(data, bytes) else str(data)

    def _get_doc_sync(self, ref: str) -> DriveDoc:
        file_id = extract_file_id(ref)
        try:
            if not file_id:
                file_id = self._find_by_name(ref)
            meta = self._get_meta(file_id)
            if meta.get("mimeType") == SHORTCUT:
                meta = self._get_meta(meta["shortcutDetails"]["targetId"])
            if meta.get("trashed"):
                raise InputError(f"`{meta['name']}` 은(는) 휴지통에 있는 문서입니다.", "Drive 에서 복원한 뒤 다시 실행하세요.")
            if meta.get("mimeType") == FOLDER:
                raise InputError("폴더가 아니라 문서 링크를 입력하세요.")
            content = self._download(meta)
        except HttpError as e:
            raise _http_error(e, "문서 읽기") from e
        return DriveDoc(
            id=meta["id"],
            name=meta["name"],
            mime_type=meta["mimeType"],
            link=meta.get("webViewLink", f"https://drive.google.com/file/d/{meta['id']}"),
            version=str(meta.get("version", "")),
            modified_time=meta.get("modifiedTime", ""),
            content=content,
        )

    def _save_sync(self, folder_id: str, filename: str, text: str) -> SavedFile:
        if not folder_id:
            raise NotConfiguredError(
                "결과를 저장할 Drive 폴더가 설정되지 않았습니다.", ".env 에 DRIVE_REVIEW_FOLDER_ID 를 설정하세요."
            )
        body: dict[str, Any] = {"name": filename, "parents": [folder_id]}
        if self.settings.drive_save_as_google_doc:
            body["mimeType"] = GOOGLE_DOC
            body["name"] = filename.removesuffix(".md")
        media = MediaInMemoryUpload(text.encode("utf-8"), mimetype="text/markdown", resumable=False)
        try:
            f = (
                self._service()
                .files()
                .create(body=body, media_body=media, fields="id,name,webViewLink", supportsAllDrives=True)
                .execute()
            )
        except HttpError as e:
            raise _http_error(e, "결과 저장") from e
        return SavedFile(id=f["id"], name=f["name"], link=f.get("webViewLink", ""))

    def _upsert_sync(self, folder_id: str, title: str, text: str) -> DriveDoc:
        if not folder_id:
            raise NotConfiguredError(
                "기획서를 올릴 Drive 폴더가 설정되지 않았습니다.", ".env 에 DRIVE_PLANNING_FOLDER_ID 를 설정하세요."
            )
        name = title if self.settings.drive_save_as_google_doc else f"{title}.md"
        media = MediaInMemoryUpload(text.encode("utf-8"), mimetype="text/markdown", resumable=False)
        files = self._service().files()
        try:
            existing = self._find_child(folder_id, name, folder=False)
            if existing:
                # 같은 파일을 갱신 → Drive 버전 번호가 올라가고 링크는 유지된다
                files.update(fileId=existing, media_body=media, supportsAllDrives=True).execute()
                file_id = existing
            else:
                body: dict[str, Any] = {"name": name, "parents": [folder_id]}
                if self.settings.drive_save_as_google_doc:
                    body["mimeType"] = GOOGLE_DOC
                file_id = files.create(body=body, media_body=media, fields="id", supportsAllDrives=True).execute()["id"]
            meta = self._get_meta(file_id)
        except HttpError as e:
            raise _http_error(e, "기획서 업로드") from e
        return DriveDoc(
            id=meta["id"],
            name=meta["name"],
            mime_type=meta["mimeType"],
            link=meta.get("webViewLink", ""),
            version=str(meta.get("version", "")),
            modified_time=meta.get("modifiedTime", ""),
            content=text,
        )

    def _list_sync(self, limit: int) -> list[tuple[str, str]]:
        folder = self.settings.drive_planning_folder_id
        if not folder:
            return []
        try:
            res = (
                self._service()
                .files()
                .list(
                    q=f"'{folder}' in parents and trashed = false and mimeType != '{FOLDER}'",
                    fields="files(id,name)",
                    orderBy="modifiedTime desc",
                    pageSize=limit,
                    supportsAllDrives=True,
                    includeItemsFromAllDrives=True,
                )
                .execute()
            )
        except HttpError as e:
            raise _http_error(e, "기획 폴더 조회") from e
        return [(f["id"], f["name"]) for f in res.get("files", [])]

    # ── 비동기 API ──
    async def get_doc(self, ref: str) -> DriveDoc:
        return await asyncio.to_thread(self._get_doc_sync, ref)

    async def save_text(self, folder_id: str, filename: str, text: str) -> SavedFile:
        return await asyncio.to_thread(self._save_sync, folder_id, filename, text)

    async def upsert_doc(self, folder_id: str, title: str, text: str) -> DriveDoc:
        return await asyncio.to_thread(self._upsert_sync, folder_id, title, text)

    def _update_sync(self, doc_id: str, text: str) -> DriveDoc:
        media = MediaInMemoryUpload(text.encode("utf-8"), mimetype="text/markdown", resumable=False)
        try:
            self._service().files().update(fileId=doc_id, media_body=media, supportsAllDrives=True).execute()
            meta = self._get_meta(doc_id)
        except HttpError as e:
            raise _http_error(e, "기획서 수정 반영") from e
        return DriveDoc(
            id=meta["id"], name=meta["name"], mime_type=meta["mimeType"], link=meta.get("webViewLink", ""),
            version=str(meta.get("version", "")), modified_time=meta.get("modifiedTime", ""), content=text,
        )

    async def update_doc(self, doc_id: str, text: str) -> DriveDoc:
        return await asyncio.to_thread(self._update_sync, doc_id, text)

    async def upload_file(self, folder_id: str, filename: str, data: bytes, mime_type: str) -> SavedFile:
        return await asyncio.to_thread(self._upload_sync, folder_id, filename, data, mime_type)

    async def game_folders(self, game: str) -> dict[str, str]:
        return await asyncio.to_thread(self._game_folders_sync, game)

    # ── 큰 파일(빌드 APK 등) 업로드: 폴더 경로를 만들고 나눠 올리기 ──
    def _upload_path_sync(self, parent_id: str, subpath: str, local_path: str, mime_type: str) -> SavedFile:
        import os

        try:
            folder = parent_id
            for name in [x for x in subpath.replace("\\", "/").split("/") if x]:
                folder = self._ensure_folder(folder, name)
            media = MediaFileUpload(local_path, mimetype=mime_type or "application/octet-stream", resumable=True,
                                    chunksize=16 * 1024 * 1024)
            body = {"name": os.path.basename(local_path), "parents": [folder]}
            req = self._service().files().create(body=body, media_body=media, fields="id,name,webViewLink", supportsAllDrives=True)
            f = None
            while f is None:
                _, f = req.next_chunk()
        except HttpError as e:
            raise _http_error(e, "빌드 파일 업로드") from e
        return SavedFile(id=f["id"], name=f["name"], link=f.get("webViewLink", ""))

    async def upload_path(self, parent_id: str, subpath: str, local_path: str, mime_type: str = "") -> SavedFile:
        """parent_id 아래 subpath(예: '빌드/AOS') 폴더를 (없으면 만들어) local_path 파일을 올린다."""
        return await asyncio.to_thread(self._upload_path_sync, parent_id, subpath, local_path, mime_type)

    # ── 폴더 목록 / 파일 내려받기 (아트 총괄용) ──
    def _list_children_sync(self, folder_id: str, folders_only: bool = False) -> list[dict[str, Any]]:
        q = f"'{folder_id}' in parents and trashed=false"
        if folders_only:
            q += " and mimeType='application/vnd.google-apps.folder'"
        out, token = [], None
        try:
            while True:
                res = self._service().files().list(
                    q=q, fields="nextPageToken, files(id, name, mimeType, size)", pageSize=200, pageToken=token,
                    supportsAllDrives=True, includeItemsFromAllDrives=True,
                ).execute()
                out += res.get("files", [])
                token = res.get("nextPageToken")
                if not token:
                    return out
        except HttpError as e:
            raise _http_error(e, "폴더 목록 조회") from e

    def _download_bytes_sync(self, file_id: str) -> bytes:
        buf = io.BytesIO()
        try:
            dl = MediaIoBaseDownload(buf, self._service().files().get_media(fileId=file_id, supportsAllDrives=True))
            done = False
            while not done:
                _, done = dl.next_chunk()
        except HttpError as e:
            raise _http_error(e, "파일 내려받기") from e
        return buf.getvalue()

    async def list_children(self, folder_id: str, folders_only: bool = False) -> list[dict[str, Any]]:
        return await asyncio.to_thread(self._list_children_sync, folder_id, folders_only)

    async def download_bytes(self, file_id: str) -> bytes:
        return await asyncio.to_thread(self._download_bytes_sync, file_id)

    async def list_planning_docs(self, limit: int = 25) -> list[tuple[str, str]]:
        return await asyncio.to_thread(self._list_sync, limit)
