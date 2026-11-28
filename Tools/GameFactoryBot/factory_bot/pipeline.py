"""기획 검토 / 작업 분해 파이프라인. Discord 와 무관하게 동작한다 (CLI 테스트에서도 사용)."""
from __future__ import annotations

import json
import logging
import re
from dataclasses import dataclass, field
from typing import Any, Awaitable, Callable

from .ai.base import AIResult, Source, parse_json_object
from .ai.router import AIRouter
from .drive import DriveDoc
from .errors import AIError, FactoryError, InputError
from .research import ResearchResult, run_research
from .settings import Settings
from .store import now_iso

log = logging.getLogger(__name__)

Progress = Callable[[str], Awaitable[None]]


async def _noop(_: str) -> None:
    return None


def extract_section(markdown: str, heading: str) -> str:
    """`## heading` 아래 내용을 다음 `## ` 전까지 꺼낸다."""
    pattern = re.compile(rf"^##\s*{re.escape(heading)}\s*$(.*?)(?=^##\s|\Z)", re.MULTILINE | re.DOTALL)
    m = pattern.search(markdown)
    return m.group(1).strip() if m else ""


def is_empty_section(text: str) -> bool:
    t = text.strip().strip("-").strip()
    return not t or t in ("없음", "없음.", "None", "N/A")


def dedupe_sources(sources: list[Source]) -> list[Source]:
    seen: dict[str, Source] = {}
    for s in sources:
        key = s.url.rstrip("/")
        if key in seen:
            if s.via not in seen[key].via:
                seen[key].via += f", {s.via}"
        else:
            seen[key] = Source(title=s.title, url=s.url, via=s.via)
    return list(seen.values())


def _check_doc_size(settings: Settings, doc: DriveDoc) -> None:
    limit = int(settings.ai.get("pipeline", {}).get("max_document_chars", 120000))
    if len(doc.content) > limit:
        raise InputError(
            f"문서가 너무 깁니다 ({len(doc.content):,}자 > {limit:,}자).",
            "문서를 여러 개로 나누거나 config/ai.yaml 의 pipeline.max_document_chars 를 늘리세요. (자동으로 잘라내지 않습니다)",
        )
    if not doc.content.strip():
        raise InputError(f"`{doc.name}` 문서가 비어 있습니다.", "Drive 에서 내용을 작성한 뒤 다시 실행하세요.")


def _doc_block(kind: str, doc: DriveDoc) -> str:
    return (
        f"[문서 정보]\n종류: {kind}\n제목: {doc.name}\nDrive 버전: {doc.version}\n수정 시각: {doc.modified_time}\n"
        f"링크: {doc.link}\n\n[기획 문서 원문]\n<<<DOC\n{doc.content}\nDOC>>>"
    )


# ────────────────────────── 기획 검토 ──────────────────────────
@dataclass
class ReviewOutcome:
    doc: DriveDoc
    kind: str
    reviewer: AIResult
    critic: AIResult
    research: ResearchResult
    research_reason: str
    sources: list[Source]
    summary: str
    critic_summary: str
    disagreements: str
    report_markdown: str
    at: str = field(default_factory=now_iso)
    delta: bool = False  # 변경분만 검토했는지

    @property
    def has_disagreement(self) -> bool:
        return not is_empty_section(self.disagreements)


DELTA_INSTRUCTION = """[변경분 검토 모드]
이번에는 지난 검토 이후 바뀐 부분만 검토한다. 함께 주는 [변경 내용(diff)]이 대상이다.
- 문서 전체는 바뀐 부분이 다른 절과 충돌하는지 확인하는 용도로만 읽는다.
- 바뀌지 않은 부분의 문제는 새로 지적하지 않는다. 단, 이번 변경 때문에 생긴 모순·누락은 반드시 지적한다.
- 웹 조사는 하지 않는다. 레퍼런스 조사 절에는 "변경분 검토 — 조사 생략" 한 줄만 쓴다.
- 출력 형식(제목)은 평소와 같게 유지하되, 해당 없는 절은 "없음" 한 줄로 쓰고 전체를 짧게 쓴다."""


def unified_diff(old: str, new: str, context: int = 2) -> str:
    import difflib

    return "\n".join(
        difflib.unified_diff(old.strip().splitlines(), new.strip().splitlines(), "지난 검토본", "현재", lineterm="", n=context)
    )


async def run_review(
    settings: Settings, ai: AIRouter, doc: DriveDoc, kind: str, *, research: bool, progress: Progress = _noop,
    delta: str | None = None,
) -> ReviewOutcome:
    """delta 가 주어지면 변경분만 검토한다 (조사·웹검색 생략, 짧은 출력)."""
    _check_doc_size(settings, doc)
    doc_block = _doc_block(kind, doc)
    if delta is not None:
        doc_block += f"\n\n[변경 내용(diff) — 지난 검토 이후]\n<<<DIFF\n{delta}\nDIFF>>>"
        research = False
    extra = DELTA_INSTRUCTION if delta is not None else ""
    search = False if delta is not None else None
    research_cfg = settings.ai.get("pipeline", {}).get("research", {})

    # 1) 레퍼런스 조사
    research_result = ResearchResult()
    reason = ""
    if research and research_cfg.get("enabled", True):
        await progress("🔎 레퍼런스 조사용 검색어를 정리하는 중…")
        max_q = str(research_cfg.get("max_queries", 3))
        try:
            q = await ai.run("query_planner", doc_block, system_vars={"max_queries": max_q})
            plan = parse_json_object(q.text, "검색어 생성 모델")
        except FactoryError as e:
            plan = {}
            research_result.warnings.append(f"검색어 생성 실패: {e.message}")
        reason = str(plan.get("reason", ""))
        web_q = [str(x) for x in plan.get("web", [])]
        if web_q:
            research_result.notes.append("### 웹 검색 권장 키워드 (검토 모델이 웹검색 도구로 조사)\n- " + "\n- ".join(web_q))
        gh = [str(x) for x in plan.get("github", [])]
        yt = [str(x) for x in plan.get("youtube", [])]
        if gh or yt:
            await progress(f"🔎 GitHub {len(gh)}건 / YouTube {len(yt)}건 검색 중…")
            api_result = await run_research(settings, gh, yt)
            research_result.notes += api_result.notes
            research_result.sources += api_result.sources
            research_result.warnings += api_result.warnings

    research_md = research_result.as_markdown()

    # 2) 1차 검토
    reviewer_cfg = settings.role("reviewer")
    await progress(f"📝 1차 검토 중… ({reviewer_cfg.get('provider')})" + (" · 변경분만" if delta is not None else ""))
    reviewer = await ai.run(
        "reviewer",
        f"{doc_block}\n\n[사전 조사 자료 — 출처 URL 포함]\n{research_md}\n\n위 문서를 지침의 출력 형식대로 검토하라.",
        web_search=search, system_extra=extra,
    )

    # 3) 비판적 재검토
    critic_cfg = settings.role("critic")
    await progress(f"⚖️ 비판적 재검토 중… ({critic_cfg.get('provider')})")
    critic = await ai.run(
        "critic",
        f"{doc_block}\n\n[사전 조사 자료]\n{research_md}\n\n[1차 검토 결과 — 작성: {reviewer.label}]\n<<<REVIEW\n{reviewer.text}\nREVIEW>>>\n\n"
        "지침의 출력 형식대로 재검토하라.",
        web_search=search, system_extra=extra,
    )

    sources = dedupe_sources(research_result.sources + reviewer.sources + critic.sources)
    summary = extract_section(reviewer.text, "요약") or reviewer.text[:800]
    critic_summary = extract_section(critic.text, "재검토 요약")
    disagreements = extract_section(critic.text, "이견")
    if not disagreements:
        disagreements = "(재검토 결과에서 `## 이견` 섹션을 찾지 못했습니다. 아래 재검토 전문을 확인하세요.)"

    outcome = ReviewOutcome(
        doc=doc,
        kind=kind,
        reviewer=reviewer,
        critic=critic,
        research=research_result,
        research_reason=reason,
        sources=sources,
        summary=summary,
        critic_summary=critic_summary,
        disagreements=disagreements,
        report_markdown="",
    )
    outcome.delta = delta is not None
    outcome.report_markdown = build_review_report(outcome)
    return outcome


def _sources_md(sources: list[Source]) -> str:
    if not sources:
        return "- (기록된 출처 없음)"
    return "\n".join(f"- [{s.title}]({s.url}) — `{s.via}`" for s in sources)


def build_review_report(o: ReviewOutcome) -> str:
    warn = "\n".join(f"- ⚠️ {w}" for w in o.research.warnings) or "- 없음"
    return f"""# 기획 검토 결과 — [{o.kind}] {o.doc.name}

| 항목 | 값 |
|---|---|
| 원본 문서 | {o.doc.link} |
| 검토한 Drive 버전 | {o.doc.version} (수정 {o.doc.modified_time}) |
| 내용 해시 | `{o.doc.short_hash}` |
| 검토 시각 | {o.at} |
| 1차 검토 모델 | {o.reviewer.label} |
| 재검토 모델 | {o.critic.label} |

> 이 문서는 AI 검토 결과입니다. 원본 문서를 직접 수정한 뒤 `/기획업데이트` 로 제작 기준을 확정하세요.

## 1. 요약 (1차 검토)
{o.summary}

## 2. 재검토 요약
{o.critic_summary or '(없음)'}

## 3. ⚠️ 두 모델의 이견
{o.disagreements}

## 4. 1차 검토 전문 — {o.reviewer.label}
{o.reviewer.text}

## 5. 비판적 재검토 전문 — {o.critic.label}
{o.critic.text}

## 6. 레퍼런스 조사 기록
조사 이유: {o.research_reason or '(없음)'}

{o.research.as_markdown()}

조사 경고:
{warn}

## 7. 출처
{_sources_md(o.sources)}
"""


# ────────────────────────── 작업 분해 ──────────────────────────
@dataclass
class PlanOutcome:
    tasks: list[dict[str, Any]]
    open_questions: list[str]
    planner: AIResult
    checker: AIResult | None
    checker_disagreements: str
    warnings: list[str]


def _validate_tasks(tasks: list[dict[str, Any]]) -> list[str]:
    warnings: list[str] = []
    keys = [str(t.get("key", "")) for t in tasks]
    if len(set(keys)) != len(keys):
        warnings.append("작업 key 가 중복되어 일부 의존성이 잘못 연결될 수 있습니다.")
    keyset = set(keys)
    for t in tasks:
        if t.get("track") not in ("개발", "아트"):
            warnings.append(f"{t.get('key')}: track 이 '개발/아트'가 아님 ({t.get('track')})")
        for dep in t.get("depends_on", []):
            if str(dep) not in keyset:
                warnings.append(f"{t.get('key')}: 존재하지 않는 의존 작업 {dep}")
        for f in ("title", "role", "goal", "done_criteria"):
            if not t.get(f):
                warnings.append(f"{t.get('key')}: `{f}` 비어 있음")
    # 순환 의존 검사
    graph = {str(t.get("key")): [str(d) for d in t.get("depends_on", [])] for t in tasks}
    visiting, done = set(), set()

    def visit(n: str) -> bool:
        if n in done:
            return False
        if n in visiting:
            return True
        visiting.add(n)
        cyc = any(visit(m) for m in graph.get(n, []) if m in graph)
        visiting.discard(n)
        done.add(n)
        return cyc

    if any(visit(k) for k in graph):
        warnings.append("작업 의존성에 순환이 있습니다. 작업 목록을 확인하세요.")
    return warnings


async def run_task_planning(
    settings: Settings, ai: AIRouter, doc: DriveDoc, kind: str, baseline_no: int, *, progress: Progress = _noop
) -> PlanOutcome:
    _check_doc_size(settings, doc)
    doc_block = _doc_block(kind, doc) + f"\n\n[확정 버전] 제작 기준 v{baseline_no}"
    await progress(f"🧩 개발·아트 작업으로 나누는 중… ({settings.role('task_planner').get('provider')})")
    planner = await ai.run("task_planner", doc_block)
    data = parse_json_object(planner.text, "작업 분해 모델")
    tasks = [t for t in data.get("tasks", []) if isinstance(t, dict)]
    if not tasks:
        raise AIError("작업 분해 결과에 작업이 하나도 없습니다.", "문서에 구현 범위가 충분히 적혀 있는지 확인하세요.")
    for i, t in enumerate(tasks, 1):
        t.setdefault("key", f"K{i}")
        for f in ("inputs", "deliverables", "done_criteria", "depends_on"):
            if not isinstance(t.get(f), list):
                t[f] = [t[f]] if t.get(f) else []
    warnings = _validate_tasks(tasks)

    checker = None
    checker_disagreements = ""
    if settings.ai.get("pipeline", {}).get("planning", {}).get("run_task_checker", True):
        await progress(f"⚖️ 작업 목록 교차 검토 중… ({settings.role('task_checker').get('provider')})")

        try:
            checker = await ai.run(
                "task_checker",
                f"{doc_block}\n\n[작업 목록 — 작성: {planner.label}]\n```json\n{json.dumps(data, ensure_ascii=False, indent=2)}\n```",
            )
            checker_disagreements = extract_section(checker.text, "이견")
        except FactoryError as e:
            warnings.append(f"교차 검토 실패 (작업 목록은 생성됨): {e.message}")

    return PlanOutcome(
        tasks=tasks,
        open_questions=[str(q) for q in data.get("open_questions", [])],
        planner=planner,
        checker=checker,
        checker_disagreements=checker_disagreements,
        warnings=warnings,
    )


def format_task(t: dict[str, Any]) -> str:
    def bullets(items: list[str]) -> str:
        return "\n".join(f"  - {x}" for x in items) if items else "  - (없음)"

    deps = ", ".join(t.get("depends_on", [])) or "없음"
    key = f" ({t['key']})" if t.get("key") else ""
    return (
        f"### {t['id']}{key} · [{t['track']}] {t['title']}\n"
        f"- 담당 역할: {t['role']}\n"
        f"- 상태: {t['status']}\n"
        f"- 목표: {t['goal']}\n"
        f"- 필요한 입력:\n{bullets(t['inputs'])}\n"
        f"- 결과물:\n{bullets(t['deliverables'])}\n"
        f"- 완료 조건:\n" + "\n".join(f"  - [ ] {x}" for x in t["done_criteria"]) + "\n"
        f"- 의존성: {deps}\n"
    )


def build_baseline_report(
    doc: DriveDoc, kind: str, baseline: dict[str, Any], created: list[dict[str, Any]], plan: PlanOutcome
) -> str:
    warn = "\n".join(f"- ⚠️ {w}" for w in plan.warnings) or "- 없음"
    questions = "\n".join(f"- {q}" for q in plan.open_questions) or "- 없음"
    checker_label = plan.checker.label if plan.checker else "(실행 안 함)"
    checker_text = plan.checker.text if plan.checker else "(교차 검토를 실행하지 않았습니다)"
    tasks_md = "\n".join(format_task(t) for t in created)
    return f"""# 제작 기준 확정 — [{kind}] {doc.name} · v{baseline['baseline_no']}

| 항목 | 값 |
|---|---|
| 기준 문서 | {doc.link} |
| Drive 버전 | {doc.version} (수정 {doc.modified_time}) |
| 내용 해시 | `{doc.short_hash}` |
| 확정 시각 | {baseline['at']} |
| 확정한 사람 | {baseline.get('approved_by', '')} |
| 작업 분해 모델 | {plan.planner.label} |
| 교차 검토 모델 | {checker_label} |

> Git 커밋·푸시·병합·배포는 봇이 하지 않습니다. 각 담당자가 사람의 승인을 받은 뒤 직접 수행합니다.

## 작업 목록 ({len(created)}건)
{tasks_md}

## ⚠️ 교차 검토 이견
{plan.checker_disagreements or '없음'}

## 결정이 필요한 질문
{questions}

## 자동 검사 경고
{warn}

## 교차 검토 전문 — {checker_label}
{checker_text}
"""


# ────────────────────────── 채팅 요청으로 기획서 수정 ──────────────────────────
@dataclass
class EditOutcome:
    summary: str
    questions: str
    new_text: str
    diff: str
    result: AIResult
    added: int = 0
    removed: int = 0


def _marker_section(text: str, name: str) -> str:
    m = re.search(rf"<<<{name}>>>[ \t]*\n(.*?)(?=\n<<<[^>\n]+>>>|\Z)", text, re.S)
    return m.group(1).strip() if m else ""


async def run_edit(settings: Settings, ai: AIRouter, doc: DriveDoc, kind: str, request: str) -> EditOutcome:
    import difflib

    _check_doc_size(settings, doc)
    user = f"[오늘 날짜] {now_iso()[:10]}\n\n[수정 요청]\n{request}\n\n" + _doc_block(kind, doc)
    res = await ai.run("editor", user)
    new_text = _marker_section(res.text, "수정본")
    if not new_text:
        raise AIError("수정 모델이 정해진 형식으로 답하지 않았습니다.", "요청을 조금 더 구체적으로 적어 다시 실행하세요.")
    # 모델이 원문 표시(<<<DOC ... DOC>>>)까지 따라 쓴 경우 제거
    new_text = re.sub(r"^<<<DOC[ \t]*\n|\nDOC>>>\s*$", "", new_text).strip() + "\n"
    if len(new_text) < len(doc.content) * 0.6:
        raise AIError(
            f"수정본이 원문보다 너무 짧습니다 ({len(new_text):,}자 / 원문 {len(doc.content):,}자). "
            "내용이 잘렸을 수 있어 반영하지 않았습니다.",
            "다시 실행하거나, 요청을 나눠서 실행하세요.",
        )
    old_lines = doc.content.strip().splitlines()
    new_lines = new_text.strip().splitlines()
    diff_lines = list(difflib.unified_diff(old_lines, new_lines, "현재", "수정본", lineterm="", n=1))
    return EditOutcome(
        summary=_marker_section(res.text, "변경요약") or "(요약 없음)",
        questions=_marker_section(res.text, "확인질문"),
        new_text=new_text,
        diff="\n".join(diff_lines),
        result=res,
        added=sum(1 for x in diff_lines if x.startswith("+") and not x.startswith("+++")),
        removed=sum(1 for x in diff_lines if x.startswith("-") and not x.startswith("---")),
    )
