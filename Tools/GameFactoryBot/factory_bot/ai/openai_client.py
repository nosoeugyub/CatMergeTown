"""OpenAI 공식 API (Responses API) 연결."""
from __future__ import annotations

from typing import Any

import openai

from ..errors import AIError
from .base import AIResult, Source


class OpenAIClient:
    provider = "openai"

    def __init__(self, api_key: str, cfg: dict[str, Any]) -> None:
        self.cfg = cfg
        self.model = cfg.get("model", "")
        self.client = openai.AsyncOpenAI(
            api_key=api_key,
            timeout=float(cfg.get("timeout_seconds", 300)),
            max_retries=int(cfg.get("max_retries", 2)),
        )

    async def complete(
        self, *, role: str, system: str, user: str, web_search: bool, json_mode: bool
    ) -> AIResult:
        kwargs: dict[str, Any] = {
            "model": self.model,
            "instructions": system,
            "input": user,
            "max_output_tokens": int(self.cfg.get("max_output_tokens", 16000)),
        }
        effort = self.cfg.get("reasoning_effort")
        if effort:
            kwargs["reasoning"] = {"effort": effort}
        if web_search:
            kwargs["tools"] = [{"type": self.cfg.get("web_search_tool_type", "web_search")}]
        elif json_mode:
            # json_object 모드는 instructions 가 아닌 input 에 'json' 이라는 단어가 있어야 한다 (없으면 400)
            kwargs["text"] = {"format": {"type": "json_object"}}
            kwargs["input"] = user + "\n\nRespond with a single JSON object."

        try:
            resp = await self.client.responses.create(**kwargs)
        except openai.AuthenticationError as e:
            raise AIError("OpenAI API 키가 올바르지 않습니다.", ".env 의 OPENAI_API_KEY 를 확인하세요.") from e
        except openai.PermissionDeniedError as e:
            raise AIError(
                f"OpenAI 계정이 모델 `{self.model}` 또는 요청한 기능을 쓸 권한이 없습니다.",
                "platform.openai.com 에서 결제/조직 인증 상태를 확인하거나 config/ai.yaml 의 모델을 바꾸세요.",
            ) from e
        except openai.NotFoundError as e:
            raise AIError(
                f"OpenAI 모델 `{self.model}` 을(를) 찾을 수 없습니다.",
                "config/ai.yaml 의 providers.openai.model 을 사용 가능한 모델 이름으로 바꾸세요.",
            ) from e
        except openai.RateLimitError as e:
            if getattr(e, "code", None) == "insufficient_quota" or "credits" in str(e).lower():
                raise AIError(
                    "OpenAI 계정에 API 크레딧이 없습니다.",
                    "platform.openai.com → Settings → Billing 에서 크레딧을 충전하세요 (ChatGPT 구독과 별개).",
                ) from e
            raise AIError(
                "OpenAI 사용량 한도 또는 잔액이 부족합니다.", "잠시 후 다시 시도하거나 결제/한도 설정을 확인하세요."
            ) from e
        except openai.BadRequestError as e:
            raise AIError(
                f"OpenAI 가 요청을 거부했습니다: {getattr(e, 'message', e)}",
                "모델이 웹검색/추론 옵션을 지원하는지 확인하세요 (config/ai.yaml 의 reasoning_effort, web_search).",
            ) from e
        except openai.APITimeoutError as e:
            raise AIError("OpenAI 응답 시간이 초과되었습니다.", "timeout_seconds 를 늘리거나 다시 시도하세요.") from e
        except openai.APIConnectionError as e:
            raise AIError("OpenAI 서버에 연결하지 못했습니다.", "네트워크 연결을 확인하세요.") from e
        except openai.APIStatusError as e:
            raise AIError(f"OpenAI API 오류 (HTTP {e.status_code}).", "잠시 후 다시 시도하세요.") from e

        if getattr(resp, "status", "") == "incomplete":
            reason = getattr(getattr(resp, "incomplete_details", None), "reason", "")
            raise AIError(
                f"OpenAI 응답이 중간에 끊겼습니다 ({reason}).",
                "config/ai.yaml 의 max_output_tokens 를 늘리거나 문서를 나눠서 검토하세요.",
            )

        sources: list[Source] = []
        for item in getattr(resp, "output", None) or []:
            if getattr(item, "type", "") != "message":
                continue
            for part in getattr(item, "content", None) or []:
                for ann in getattr(part, "annotations", None) or []:
                    if getattr(ann, "type", "") == "url_citation":
                        sources.append(
                            Source(title=getattr(ann, "title", "") or ann.url, url=ann.url, via=f"{role}:web_search")
                        )

        usage = getattr(resp, "usage", None)
        cached = int(getattr(getattr(usage, "input_tokens_details", None), "cached_tokens", 0) or 0)
        searches = sum(1 for item in getattr(resp, "output", None) or [] if getattr(item, "type", "") == "web_search_call")
        return AIResult(
            text=resp.output_text or "",
            provider=self.provider,
            model=self.model,
            sources=sources,
            usage={
                # OpenAI 의 input_tokens 는 캐시 적중분을 포함하므로 나눠서 기록
                "input_tokens": int(getattr(usage, "input_tokens", 0) or 0) - cached,
                "output_tokens": int(getattr(usage, "output_tokens", 0) or 0),
                "cache_read_tokens": cached,
                "web_searches": searches,
            },
        )
