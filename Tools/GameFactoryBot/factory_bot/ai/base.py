"""AI 공급자 공통 인터페이스."""
from __future__ import annotations

import json
import re
from dataclasses import dataclass, field
from typing import Any, Protocol

from ..errors import AIError


@dataclass
class Source:
    title: str
    url: str
    via: str = ""  # 어떤 단계/도구에서 나온 출처인지 (예: "reviewer:web_search", "github")


@dataclass
class AIResult:
    text: str
    provider: str
    model: str
    sources: list[Source] = field(default_factory=list)
    usage: dict[str, Any] = field(default_factory=dict)

    @property
    def label(self) -> str:
        return f"{self.provider}:{self.model}"


class AIClient(Protocol):
    provider: str
    model: str

    async def complete(
        self, *, role: str, system: str, user: str, web_search: bool, json_mode: bool
    ) -> AIResult: ...


_FENCE_RE = re.compile(r"```(?:json)?\s*(\{.*?\})\s*```", re.DOTALL)


def parse_json_object(text: str, who: str) -> dict[str, Any]:
    """모델 출력에서 JSON 객체 하나를 관대하게 꺼낸다 (코드 펜스 / 앞뒤 설명 허용)."""
    candidates: list[str] = []
    m = _FENCE_RE.search(text)
    if m:
        candidates.append(m.group(1))
    start, end = text.find("{"), text.rfind("}")
    if start != -1 and end > start:
        candidates.append(text[start : end + 1])
    for c in candidates:
        try:
            value = json.loads(c)
            if isinstance(value, dict):
                return value
        except json.JSONDecodeError:
            continue
    raise AIError(
        f"{who} 의 응답을 JSON 으로 해석하지 못했습니다.",
        "같은 명령을 다시 실행하거나 config/prompts 의 출력 형식 지시를 확인하세요.",
    )
