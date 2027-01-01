"""기획 AI 역할(검토·재검토·작업 분해)에 붙이는 지식.

- 지식 문서: config/ai.yaml 의 roles.<역할>.knowledge 목록 (config 폴더 기준)
- 지금 게임 데이터: 저장소의 Data/Tables·Drafts·GameConfig 를 호출할 때마다 읽어 짧은 표로 만든다 → 표를 고치면 저절로 최신
- 지식은 knowledge.applies_to 낱말이 들어 있는 문서(CatMergeTown)에만 붙인다 → 다른 게임 검토에는 섞이지 않고 비용도 안 든다
"""
from __future__ import annotations

import csv
import logging
import re
from pathlib import Path

from . import games
from .settings import BOT_ROOT, CONFIG_DIR, Settings
from .usage import current_job

log = logging.getLogger(__name__)

_CONFIG_KEYS = (
    ("boardWidth", "보드 가로"), ("boardHeight", "보드 세로"), ("energyMax", "에너지 상한"), ("energyRegenSec", "에너지 1 회복(초)"),
    ("energyStartFirst", "첫 시작 에너지"), ("genCapacity", "생산기 충전"), ("genCooldownSec", "생산기 쿨타임(초)"),
    ("villageInventoryBase", "인벤토리 칸"), ("openOrdersMax", "동시 주문"), ("adDailyLimit", "하루 광고"),
)


def _rows(path: Path) -> list[dict[str, str]]:
    if not path.exists():
        return []
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def _data_dir(settings: Settings) -> Path:
    dev = settings.ai.get("dev", {})
    return (BOT_ROOT / dev.get("repo", "../..")).resolve() / dev.get("code_root", "Assets/CatMergeTown") / "Data"


def game_facts(data: Path) -> str:
    """지금 게임 데이터 요약. 표를 못 찾으면 빈 문자열."""
    tables = data / "Tables"
    villages = _rows(tables / "villages.csv")
    if not villages:
        return ""
    out = ["[지금 게임 데이터] 저장소 표에서 방금 읽은 값"]
    asset = data / "GameConfig.asset"
    if asset.exists():
        text = asset.read_text(encoding="utf-8")
        vals = [f"{ko} {m.group(1)}" for k, ko in _CONFIG_KEYS if (m := re.search(rf"^\s+{k}: (\S+)\s*$", text, re.M))]
        out.append("- 설정: " + " · ".join(vals))
    feats = [f"{r['village_id']} {r['name']}" for r in _rows(tables / "features.csv")]
    if feats:
        out.append("- 기능이 열리는 마을: " + " · ".join(feats))
    out += ["", "| 마을 | 이름 | 상태 | 건물 비용(합, 최소~최대) | 이야기 주문 (체인:단계x개수) | 랜덤 주문 단계 | 골드 크기(%) |", "|---|---|---|---|---|---|---|"]

    def add(v: dict[str, str], folder: Path, state: str) -> None:
        vid = v["village_id"]
        costs = [int(h["cost"]) for h in _rows(folder / "homes.csv") if h["village_id"] == vid and h["cost"].strip().isdigit()]
        orders = " / ".join(o["req"].replace(";", "+") for o in _rows(folder / "orders.csv") if o["village_id"] == vid)
        cost = f"{len(costs)}채 {sum(costs)}, {min(costs)}~{max(costs)}" if costs else "-"
        out.append(f"| {vid} | {v['name']} | {state} | {cost} | {orders or '-'} | {v.get('random_tiers', '')} | {v.get('gold_pct') or 100} |")

    seen = set()
    for v in villages:
        seen.add(v["village_id"])
        add(v, tables, "게임에 있음")
    drafts = data / "Drafts"
    for d in sorted(drafts.iterdir()) if drafts.exists() else []:
        for v in _rows(d / "villages.csv") if d.is_dir() else []:
            if v["village_id"] not in seen:
                add(v, d, "초안")

    chains: dict[str, list[str]] = {}
    for folder in [tables, *(sorted(p for p in drafts.iterdir() if p.is_dir()) if drafts.exists() else [])]:
        for r in _rows(folder / "generators.csv"):
            chains.setdefault(r["chain_id"], [r["name"], r["gen_id"]])
    if chains:
        out += ["", "- 체인과 생산기: " + " · ".join(f"{c}={n}({g})" for c, (n, g) in sorted(chains.items()))]
    return "\n".join(out)


def for_role(settings: Settings, role: str, user_text: str) -> str:
    """이 역할·문서에 붙일 지식 (없으면 빈 문자열). 파일 하나가 없어도 검토는 계속한다."""
    names = settings.role(role).get("knowledge") or []
    if not names:
        return ""
    # 문서 제목은 '<게임>_<종류>'. 기본 게임이 아니면 그 게임에 지정한 지식만 붙인다 (본문에 CatMergeTown 이 나와도 섞지 않음)
    game = games.find(settings.ai, current_job.get().get("doc", "").split("_")[0])
    if game and game != games.default(settings.ai):
        docs = games.config(settings.ai, game)["knowledge"].get("docs") or []
        return _wrap([(CONFIG_DIR / d).read_text(encoding="utf-8").strip() for d in docs if (CONFIG_DIR / d).exists()])
    cfg = settings.ai.get("knowledge") or {}
    low = user_text.lower()
    playbook = _new_game_playbook(cfg, low)
    words = [str(w).lower() for w in cfg.get("applies_to") or []]
    if words and not any(w in low for w in words):
        return _wrap([playbook]) if playbook else ""
    parts = [playbook] if playbook else []
    for n in names:
        p = CONFIG_DIR / n
        if p.exists():
            parts.append(p.read_text(encoding="utf-8").strip())
        else:
            log.warning("지식 문서 없음: %s", p)
    if cfg.get("game_facts", True):
        try:
            facts = game_facts(_data_dir(settings))
        except (OSError, KeyError, ValueError, csv.Error):
            log.exception("게임 데이터 요약 실패 — 지식 문서만 붙인다")
            facts = ""
        if facts:
            parts.append(facts)
    return _wrap(parts)


def _new_game_playbook(cfg: dict, low_text: str) -> str:
    """신작 참고서: knowledge.new_game.applies_to 낱말이 문서에 있을 때만 (없으면 빈 문자열)."""
    ng = cfg.get("new_game") or {}
    words = [str(w).lower() for w in ng.get("applies_to") or []]
    doc = ng.get("doc")
    if not doc or not words or not any(w in low_text for w in words):
        return ""
    p = CONFIG_DIR / doc
    if not p.exists():
        log.warning("신작 참고서 없음: %s", p)
        return ""
    return p.read_text(encoding="utf-8").strip()


def _wrap(parts: list[str]) -> str:
    if not parts:
        return ""
    return "[참고 지식 — 팀 내부 자료. 검토 대상 문서가 아니다]\n<<<KNOWLEDGE\n" + "\n\n".join(parts) + "\nKNOWLEDGE>>>"
