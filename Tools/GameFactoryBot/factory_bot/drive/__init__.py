from __future__ import annotations

from ..errors import NotConfiguredError
from ..settings import Settings
from .base import DriveDoc, DriveService, SavedFile, extract_file_id

__all__ = ["DriveDoc", "DriveService", "SavedFile", "extract_file_id", "create_drive"]


def create_drive(settings: Settings) -> DriveService:
    if settings.drive_ready:
        from .google_drive import GoogleDriveService

        return GoogleDriveService(settings)
    if settings.test_mode:
        from .local_drive import LocalDriveService

        return LocalDriveService(settings.mock_drive_dir, settings.data_dir / "mock_drive")
    raise NotConfiguredError(
        "Google Drive 연동이 설정되지 않았습니다.",
        ".env 에 DRIVE_PLANNING_FOLDER_ID / DRIVE_REVIEW_FOLDER_ID 와 Google 인증 파일을 설정하세요. "
        "로컬 폴더로 시험하려면 FACTORY_TEST_MODE=true.",
    )
