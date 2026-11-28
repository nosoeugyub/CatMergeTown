"""Claude 공식 API (Anthropic Messages API) 연결."""
from __future__ import annotations

from typing import Any

import anthropic

from ..errors import AIError
from .base import AIResult, Source

_FALLBACK_BETA = "server-side-fallback-2026-07-01"
_MAX_PAUSE_CONTINUATIONS = 4


class ClaudeClient:
    provider = "claude"

    def __init__(self, api_key: str, cfg: dict[str, Any]) -> None:
        self.cfg = cfg
        self.model = cfg.get("model", "")
        self.client = anthropic.AsyncAnthropic(
            api_key=api_key,
            timeout=float(cfg.get("timeout_seconds", 600)),
            max_retries=int(cfg.get("max_retries", 2)),
        )

    def _request_kwargs(self, system: str, messages: list[dict[str, Any]], web_search: bool) -> dict[str, Any]:
        # output_config / fallbacks 는 extra_body 로 보내 SDK 버전 차이에 영향받지 않게 한다.
        extra_body: dict[str, Any] = {}
        extra_headers: dict[str, str] = {}
        if self.cfg.get("effort"):
            extra_body["output_config"] = {"effort": self.cfg["effort"]}
        if self.cfg.get("refusal_fallback", False):
            extra_body["fallbacks"] = "default"
            extra_headers["anthropic-beta"] = _FALLBACK_BETA

        kwargs: dict[str, Any] = {
            "model": self.model,
            "max_tokens": int(self.cfg.get("max_tokens", 16000)),
            "system": system,
            "messages": messages,
        }
        if self.cfg.get("thinking"):
            kwargs["thinking"] = {"type": self.cfg["thinking"]}
        if web_search:
            kwargs["tools"] = [
                {
                    "type": self.cfg.get("web_search_tool_type", "web_search_20260209"),
                    "name": "web_search",
                    "max_uses": int(self.cfg.get("web_search_max_uses", 5)),
                }
            ]
        if extra_body:
            kwargs["extra_body"] = extra_body
        if extra_headers:
            kwargs["extra_headers"] = extra_headers
        return kwargs

    async def _call(self, kwargs: dict[str, Any]) -> Any:
        try:
            async with self.client.messages.stream(**kwargs) as stream:
                return await stream.get_final_message()
        except anthropic.AuthenticationError as e:
            raise AIError("Claude API 키가 올바르지 않습니다.", ".env 의 ANTHROPIC_API_KEY 를 확인하세요.") from e
        except anthropic.PermissionDeniedError as e:
            raise AIError(
                f"Claude API 키가 모델 `{self.model}` 또는 요청한 기능을 쓸 권한이 없습니다.",
                "console.anthropic.com 에서 워크스페이스 권한/결제 상태를 확인하세요.",
            ) from e
        except anthropic.NotFoundError as e:
            raise AIError(
                f"Claude 모델 `{self.model}` 을(를) 찾을 수 없습니다.",
                "config/ai.yaml 의 providers.claude.model 을 확인하세요.",
            ) from e
        except anthropic.RateLimitError as e:
            raise AIError("Claude API 사용량 한도에 걸렸습니다.", "잠시 후 다시 시도하거나 한도를 확인하세요.") from e
        except anthropic.BadRequestError as e:
            raise AIError(
                f"Claude API 가 요청을 거부했습니다: {getattr(e, 'message', e)}",
                "config/ai.yaml 의 effort / web_search_tool_type / refusal_fallback 값을 확인하세요. "
                "잔액 부족도 이 오류로 올 수 있습니다.",
            ) from e
        except anthropic.APITimeoutError as e:
            raise AIError("Claude 응답 시간이 초과되었습니다.", "timeout_seconds 를 늘리거나 다시 시도하세요.") from e
        except anthropic.APIConnectionError as e:
            raise AIError("Claude API 서버에 연결하지 못했습니다.", "네트워크 연결을 확인하세요.") from e
        except anthropic.APIStatusError as e:
            if e.status_code == 529:
                raise AIError("Claude API 가 일시적으로 과부하 상태입니다.", "잠시 후 다시 시도하세요.") from e
            raise AIError(f"Claude API 오류 (HTTP {e.status_code}).", "잠시 후 다시 시도하세요.") from e

    async def complete(
        self, *, role: str, system: str, user: str, web_search: bool, json_mode: bool
    ) -> AIResult:
        if json_mode:
            system = system + "\n\n응답은 JSON 객체 하나만 출력한다."
        messages: list[dict[str, Any]] = [{"role": "user", "content": user}]
        msg = await self._call(self._request_kwargs(system, messages, web_search))
        total = _usage(msg)

        # 서버 도구(web_search)가 길어지면 pause_turn 으로 끊겨 온다 → 이어서 요청. (요청마다 과금되므로 사용량을 합산)
        for _ in range(_MAX_PAUSE_CONTINUATIONS):
            if msg.stop_reason != "pause_turn":
                break
            messages.append({"role": "assistant", "content": msg.content})
            msg = await self._call(self._request_kwargs(system, messages, web_search))
            for k, v in _usage(msg).items():
                total[k] = total.get(k, 0) + v

        if msg.stop_reason == "refusal":
            details = getattr(msg, "stop_details", None)
            category = getattr(details, "category", None) if details else None
            raise AIError(
                f"Claude 가 이 요청에 대한 응답을 거절했습니다 (분류: {category or '미상'}).",
                "문서 내용을 확인하거나 config/ai.yaml 에서 이 역할의 provider 를 바꿔 보세요.",
            )
        if msg.stop_reason == "max_tokens":
            raise AIError(
                "Claude 응답이 max_tokens 에 걸려 중간에 끊겼습니다.",
                "config/ai.yaml 의 providers.claude.max_tokens 를 늘리세요.",
            )

        texts: list[str] = []
        sources: list[Source] = []
        # 출처는 모델이 실제로 인용한 것(citations)만 기록한다. 검색만 되고 인용되지 않은 결과는 제외.
        for block in msg.content:
            if getattr(block, "type", "") != "text":
                continue
            texts.append(block.text)
            for c in getattr(block, "citations", None) or []:
                url = getattr(c, "url", None)
                if url:
                    sources.append(Source(title=getattr(c, "title", "") or url, url=url, via=f"{role}:web_search"))

        return AIResult(
            text="".join(texts).strip(),
            provider=self.provider,
            model=getattr(msg, "model", self.model) or self.model,
            sources=sources,
            usage=total,
        )


def _usage(msg: Any) -> dict[str, int]:
    u = getattr(msg, "usage", None)
    stu = getattr(u, "server_tool_use", None)
    return {
        "input_tokens": int(getattr(u, "input_tokens", 0) or 0),
        "output_tokens": int(getattr(u, "output_tokens", 0) or 0),
        "cache_read_tokens": int(getattr(u, "cache_read_input_tokens", 0) or 0),
        "cache_write_tokens": int(getattr(u, "cache_creation_input_tokens", 0) or 0),
        "web_searches": int(getattr(stu, "web_search_requests", 0) or 0),
    }
