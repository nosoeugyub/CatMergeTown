"""사용자에게 보여줄 수 있는 오류 타입.

모든 연동 모듈은 외부 라이브러리 예외를 FactoryError 로 바꿔서 올린다.
Discord 계층은 FactoryError 만 사용자에게 그대로 보여주고, 그 외 예외는 로그에만 남긴다.
"""
from __future__ import annotations


class FactoryError(Exception):
    """사용자에게 보여줄 메시지(message)와 해결 방법(hint)을 가진 오류."""

    category = "오류"

    def __init__(self, message: str, hint: str = "") -> None:
        super().__init__(message)
        self.message = message
        self.hint = hint

    def to_discord(self) -> str:
        text = f"**[{self.category}]** {self.message}"
        if self.hint:
            text += f"\n> 해결 방법: {self.hint}"
        return text


class NotConfiguredError(FactoryError):
    category = "설정 필요"


class PermissionError_(FactoryError):
    category = "권한 오류"


class DriveError(FactoryError):
    category = "Drive 오류"


class AIError(FactoryError):
    category = "AI API 오류"


class InputError(FactoryError):
    category = "입력 확인"


class BusyError(FactoryError):
    category = "진행 중"
