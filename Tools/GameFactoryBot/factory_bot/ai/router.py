"""역할(role) 이름 → 설정된 AI 공급자 클라이언트로 연결한다."""
from __future__ import annotations

import logging

from .. import knowledge
from ..errors import NotConfiguredError
from ..settings import Settings
from .base import AIClient, AIResult
from .mock_client import MockClient

log = logging.getLogger(__name__)


class AIRouter:
    def __init__(self, settings: Settings) -> None:
        self.settings = settings
        self._clients: dict[str, AIClient] = {}

    def provider_status(self) -> dict[str, str]:
        s = self.settings
        def st(ready: bool) -> str:
            if ready:
                return "연결됨 (키 설정됨)"
            return "미설정 → 테스트 모드에서 mock 사용" if s.test_mode else "미설정"
        return {"openai": st(s.openai_ready), "claude": st(s.claude_ready)}

    def client_for(self, provider: str) -> AIClient:
        if provider in self._clients:
            return self._clients[provider]
        s = self.settings
        providers = s.ai.get("providers", {})
        client: AIClient
        if provider == "openai" and s.openai_ready:
            from .openai_client import OpenAIClient
            client = OpenAIClient(s.openai_api_key, providers.get("openai", {}))
        elif provider == "claude" and s.claude_ready:
            from .claude_client import ClaudeClient
            client = ClaudeClient(s.anthropic_api_key, providers.get("claude", {}))
        elif provider == "mock" or (s.test_mode and provider in ("openai", "claude")):
            client = MockClient(provider)
        elif provider == "openai":
            raise NotConfiguredError(
                "OpenAI API 키가 설정되지 않았습니다.",
                ".env 에 OPENAI_API_KEY 를 넣거나, config/ai.yaml 에서 이 역할의 provider 를 claude 로 바꾸세요. "
                "키 없이 흐름만 확인하려면 FACTORY_TEST_MODE=true.",
            )
        elif provider == "claude":
            raise NotConfiguredError(
                "Claude API 키가 설정되지 않았습니다.",
                ".env 에 ANTHROPIC_API_KEY 를 넣거나, config/ai.yaml 에서 이 역할의 provider 를 openai 로 바꾸세요. "
                "키 없이 흐름만 확인하려면 FACTORY_TEST_MODE=true.",
            )
        else:
            raise NotConfiguredError(f"알 수 없는 provider `{provider}`", "openai / claude / mock 중 하나로 설정하세요.")
        self._clients[provider] = client
        return client

    async def run(
        self, role: str, user: str, *, system_vars: dict[str, str] | None = None,
        web_search: bool | None = None, system_extra: str = "",
    ) -> AIResult:
        """web_search / system_extra 로 역할 설정을 이번 호출에만 덮어쓸 수 있다 (예: 변경분 검토)."""
        cfg = self.settings.role(role)
        system = self.settings.prompt_text(role) + (f"\n\n{system_extra}" if system_extra else "")
        for k, v in (system_vars or {}).items():
            system = system.replace("{" + k + "}", v)
        extra_knowledge = knowledge.for_role(self.settings, role, user)  # 기획 지식 (ai.yaml roles.<역할>.knowledge)
        if extra_knowledge:
            system += "\n\n" + extra_knowledge
        client = self.client_for(cfg.get("provider", ""))
        log.info("AI 호출 role=%s provider=%s model=%s", role, client.provider, client.model)
        result = await client.complete(
            role=role,
            system=system,
            user=user,
            web_search=bool(web_search if web_search is not None else cfg.get("web_search", False)),
            json_mode=bool(cfg.get("json", False)),
        )
        from .. import usage

        usage.record(
            self.settings.data_dir, role=role, provider=result.provider, model=result.model,
            usage=result.usage, provider_cfg=self.settings.ai.get("providers", {}).get(result.provider, {}),
        )
        return result
