"""테스트 모드용 가짜 AI. 네트워크/키 없이 파이프라인 전체를 확인할 수 있게 고정된 응답을 돌려준다."""
from __future__ import annotations

import json

from .base import AIResult, Source


class MockClient:
    provider = "mock"

    def __init__(self, stand_in_for: str) -> None:
        self.stand_in_for = stand_in_for
        self.model = f"mock({stand_in_for})"

    async def complete(
        self, *, role: str, system: str, user: str, web_search: bool, json_mode: bool
    ) -> AIResult:
        text = _RESPONSES.get(role, "## 요약\n(테스트 모드 응답)")
        if role == "editor":  # 원문 끝에 한 줄 덧붙인 수정본
            doc = user.split("<<<DOC\n", 1)[-1].rsplit("\nDOC>>>", 1)[0]
            text = (
                "<<<변경요약>>>\n- [테스트] 요청 반영 예시\n<<<확인질문>>>\n- 없음\n<<<수정본>>>\n"
                + doc + "\n\n- [테스트] 수정 요청 반영 줄\n"
            )
        sources = []
        if web_search:
            sources.append(Source(title="[테스트] 예시 출처", url="https://example.com/reference", via=f"{role}:mock"))
        return AIResult(text=text, provider=self.provider, model=self.model, sources=sources)


_RESPONSES = {
    "query_planner": json.dumps(
        {
            "web": ["idle rpg boss gauge design"],
            "github": ["unity idle game"],
            "youtube": ["방치형 RPG 기획"],
            "reason": "[테스트] 보스 게이지 수치 근거 조사",
        },
        ensure_ascii=False,
    ),
    "reviewer": """## 요약
[테스트 모드] 실제 모델 대신 고정된 응답입니다. 파이프라인과 Discord 게시 형식을 확인하는 용도입니다.

## 누락
- [심각도: 높음] 4. 게임 루프 — 1일 루프의 복귀 동기가 비어 있음 — 출석/방치 보상 상한을 정의하세요.

## 모순
- 없음

## 모호한 요구사항
- [심각도: 중간] 3. 타깃 — "짧은 세션" — 분 단위 목표치(예: 3~5분)로 바꾸세요.

## 레퍼런스 조사
- [테스트] 예시 조사 — https://example.com/reference

## 보완 제안 (검토본)
- 4. 게임 루프에 "방치 보상은 최대 8시간까지 누적" 문장 추가

## 확인 질문
- 보스 실패 시 자동 보스를 끌지?
""",
    "critic": """## 재검토 요약
[테스트 모드] 1차 검토와 일부 다른 판단을 보여주는 예시입니다.

## 동의
- 1일 루프 누락 지적 — 문서에 해당 내용이 없음

## 이견
- 항목: 세션 길이를 3~5분으로 고정하자는 제안
  - 1차 검토 의견: 분 단위 수치로 고정
  - 재검토 의견: 방치형은 세션 길이보다 접속 빈도 목표가 더 중요
  - 근거: 컨셉 문서 2. 핵심 경험이 "자주 짧게 확인"을 강조

## 추가 발견
- [심각도: 낮음] 9. 변경 이력 — 날짜 누락

## 출처 확인
- https://example.com/reference — 테스트 출처
""",
    "task_planner": json.dumps(
        {
            "tasks": [
                {
                    "key": "A1",
                    "title": "[테스트] 방치 보상 계산 로직",
                    "track": "개발",
                    "role": "클라이언트 개발",
                    "goal": "접속 종료 시간에 비례한 골드를 최대 8시간까지 지급",
                    "inputs": ["메커닉 문서 3. 수치/공식"],
                    "deliverables": ["IdleRewardCalculator 스크립트"],
                    "done_criteria": ["10시간 오프라인 후 접속 시 8시간분만 지급된다"],
                    "depends_on": [],
                },
                {
                    "key": "A2",
                    "title": "[테스트] 방치 보상 팝업 UI 아트",
                    "track": "아트",
                    "role": "UI 아트",
                    "goal": "보상 팝업 배경/버튼 리소스 제작",
                    "inputs": ["콘텐츠 문서 4. 아트 요구사항"],
                    "deliverables": ["팝업 9-slice PNG 1장, 버튼 PNG 2장"],
                    "done_criteria": ["1080x1920 화면에서 잘림 없이 표시된다"],
                    "depends_on": [],
                },
                {
                    "key": "A3",
                    "title": "[테스트] 방치 보상 팝업 연결",
                    "track": "개발",
                    "role": "UI 개발",
                    "goal": "계산 결과를 팝업에 표시",
                    "inputs": ["A1 결과물", "A2 결과물"],
                    "deliverables": ["IdleHud 팝업 연결"],
                    "done_criteria": ["접속 시 팝업에 보상 골드가 표시되고 수령 버튼으로 닫힌다"],
                    "depends_on": ["A1", "A2"],
                },
            ],
            "open_questions": ["[테스트] 보석도 방치 보상에 포함하는가?"],
        },
        ensure_ascii=False,
    ),
    "task_checker": """## 교차 검토 요약
[테스트 모드] 작업 목록 교차 검토 예시입니다.

## 이견
- A3 — 팝업 사운드가 빠짐 — 사운드 작업을 별도로 추가 제안

## 빠진 작업
- 없음
""",
}
