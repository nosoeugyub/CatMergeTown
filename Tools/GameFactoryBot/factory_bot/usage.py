"""AI 호출 사용량(토큰) 기록과 예상 비용 계산.

모든 AI 호출을 data/usage.jsonl 에 한 줄씩 남긴다. 비용은 config/ai.yaml 의 providers.<공급자>.pricing 단가로
계산한 **추정치**이며, 실제 청구액은 각 공급자의 결제 페이지가 기준이다.
"""
from __future__ import annotations

import json
import logging
from contextvars import ContextVar
from datetime import datetime
from pathlib import Path
from typing import Any

from .store import now_iso

log = logging.getLogger(__name__)

# 지금 실행 중인 작업 (명령 이름, 문서 이름). 비동기 작업마다 따로 유지된다.
current_job: ContextVar[dict[str, str]] = ContextVar("current_job", default={})

ROLE_LABELS = {
    "query_planner": "검색어 생성",
    "reviewer": "1차 검토",
    "critic": "재검토",
    "editor": "기획 수정",
    "task_planner": "작업 분해",
    "task_checker": "작업 교차검토",
}


def set_job(command: str, doc: str = "") -> None:
    current_job.set({"command": command, "doc": doc})


def estimate_usd(provider_cfg: dict[str, Any], usage: dict[str, Any]) -> float:
    p = provider_cfg.get("pricing", {}) or {}
    per_m = lambda key: float(p.get(key, 0) or 0) / 1_000_000  # noqa: E731
    return (
        int(usage.get("input_tokens", 0) or 0) * per_m("input_per_1m")
        + int(usage.get("output_tokens", 0) or 0) * per_m("output_per_1m")
        + int(usage.get("cache_read_tokens", 0) or 0) * per_m("cache_read_per_1m")
        + int(usage.get("cache_write_tokens", 0) or 0) * per_m("cache_write_per_1m")
        + int(usage.get("web_searches", 0) or 0) * float(p.get("web_search_per_1k", 0) or 0) / 1000
    )


def record(data_dir: Path, *, role: str, provider: str, model: str, usage: dict[str, Any], provider_cfg: dict[str, Any]) -> None:
    if provider == "mock":
        return
    job = current_job.get()
    row = {
        "at": now_iso(),
        "role": role,
        "provider": provider,
        "model": model,
        "command": job.get("command", ""),
        "doc": job.get("doc", ""),
        **{k: int(v or 0) for k, v in usage.items()},
        "usd": round(estimate_usd(provider_cfg, usage), 6),
    }
    try:
        with (data_dir / "usage.jsonl").open("a", encoding="utf-8") as f:
            f.write(json.dumps(row, ensure_ascii=False) + "\n")
    except OSError:
        log.exception("사용량 기록 실패")


def load(data_dir: Path) -> list[dict[str, Any]]:
    path = data_dir / "usage.jsonl"
    if not path.exists():
        return []
    rows = []
    for line in path.read_text(encoding="utf-8").splitlines():
        try:
            rows.append(json.loads(line))
        except json.JSONDecodeError:
            continue
    return rows


def _won(usd: float, rate: float) -> str:
    return f"${usd:.2f} (약 {usd * rate:,.0f}원)"


def report(rows: list[dict[str, Any]], usd_krw: float, *, doc: str | None = None) -> str:
    if doc:
        rows = [r for r in rows if doc in r.get("doc", "")]
    if not rows:
        return "기록된 사용량이 없습니다. (사용량 기록은 이 기능을 넣은 뒤부터 쌓입니다)"
    now = datetime.now().astimezone()
    today, month = now.strftime("%Y-%m-%d"), now.strftime("%Y-%m")

    def total(rs: list[dict[str, Any]], provider: str | None = None) -> float:
        return sum(r.get("usd", 0) for r in rs if provider is None or r["provider"] == provider)

    periods = [
        ("오늘", [r for r in rows if r["at"].startswith(today)]),
        ("이번 달", [r for r in rows if r["at"].startswith(month)]),
        ("전체", rows),
    ]
    lines = ["## 💰 AI 사용량 (예상 비용)" + (f" — `{doc}`" if doc else ""), "| 기간 | OpenAI | Claude | 합계 | 호출 |", "|---|---|---|---|---|"]
    for name, rs in periods:
        lines.append(
            f"| {name} | ${total(rs, 'openai'):.2f} | ${total(rs, 'claude'):.2f} | **{_won(total(rs), usd_krw)}** | {len(rs)}회 |"
        )

    by_role: dict[str, list[float]] = {}
    for r in rows:
        by_role.setdefault(r["role"], []).append(r.get("usd", 0))
    lines += ["", "### 작업 종류별 (전체)"]
    for role, costs in sorted(by_role.items(), key=lambda kv: -sum(kv[1])):
        lines.append(f"- {ROLE_LABELS.get(role, role)}: ${sum(costs):.2f} · {len(costs)}회 · 1회 평균 ${sum(costs) / len(costs):.3f}")

    if not doc:
        by_doc: dict[str, float] = {}
        for r in rows:
            by_doc[r.get("doc") or "(문서 없음)"] = by_doc.get(r.get("doc") or "(문서 없음)", 0) + r.get("usd", 0)
        lines += ["", "### 문서별 (전체, 상위 5개)"]
        for name, cost in sorted(by_doc.items(), key=lambda kv: -kv[1])[:5]:
            lines.append(f"- {name}: {_won(cost, usd_krw)}")

    lines += [
        "",
        f"> 토큰 수 × config/ai.yaml 단가로 계산한 추정치입니다 (환율 1달러={usd_krw:,.0f}원). "
        "중간에 실패한 호출은 빠질 수 있습니다. 실제 청구액은 platform.openai.com/usage · console.anthropic.com 의 Usage 에서 확인하세요.",
    ]
    return "\n".join(lines)
