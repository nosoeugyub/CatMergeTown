"""공장이 만드는 게임 목록 (config/games.yaml).

공장은 하나다. 명령·작업·문서에 붙은 게임 이름으로 그 게임의 설정을 골라 ai.yaml 위에 덮어쓴다.
기본 게임은 ai.yaml 값 그대로이고, 다른 게임은 저장소·빌드 위치가 빠지면 기본 게임 것을 쓰지 않고 멈춘다.
"""
from __future__ import annotations

from typing import Any

from .errors import InputError, NotConfiguredError
from .store import Store

FALLBACK = "CatMergeTown"
# 게임마다 달라야 하는 값. 기본 게임에서 물려받지 않는다.
OWN = {
    "dev": ("repo", "worktree_root", "github_url", "code_root", "intro", "rules", "tests_dir"),
    "build": ("job", "git_url", "git_credentials", "copy_to", "exclude_paths", "name_prefix", "build_method", "drive_game", "drive_folder"),
    "qa": ("save_dir", "prefs_key", "player"),
    "knowledge": ("docs", "applies_to", "game_facts"),
    "art_feedback": ("game_desc", "style"),
}
NEED = {
    "dev": ("repo", "worktree_root", "github_url", "code_root", "rules"),
    "build": ("job", "git_url", "name_prefix", "build_method", "drive_game"),
    "qa": ("player",),
}


def _key(name: str) -> str:
    return "".join(str(name).split()).casefold()


def _list(ai: dict[str, Any]) -> dict[str, dict[str, Any]]:
    return (ai.get("games") or {}).get("list") or {default(ai): {}}


def default(ai: dict[str, Any]) -> str:
    return (ai.get("games") or {}).get("default") or FALLBACK


def names(ai: dict[str, Any]) -> list[str]:
    return list(_list(ai))


def find(ai: dict[str, Any], name: str | None) -> str | None:
    """등록된 게임 이름. 비우면 기본 게임, 등록되지 않았으면 None."""
    if not name:
        return default(ai)
    return next((g for g, c in _list(ai).items() if _key(name) in {_key(g), *map(_key, (c or {}).get("aliases") or [])}), None)


def canonical(ai: dict[str, Any], name: str | None) -> str:
    """같은 게임이 '주식 용병단'·'주식용병단' 두 폴더로 갈라지지 않게 등록 이름으로 바꾼다."""
    return find(ai, name) or str(name)


def config(ai: dict[str, Any], name: str | None, need: str = "") -> dict[str, Any]:
    """이 게임의 설정을 덮어쓴 ai 설정. need(dev/build/qa)에 필요한 값이 비어 있으면 멈춘다."""
    game = find(ai, name)
    if game is None:
        raise InputError(f"`{name}` 은(는) 공장에 등록되지 않은 게임입니다.",
                         f"config/games.yaml 에 추가하세요. 등록된 게임: {', '.join(names(ai))}")
    own = _list(ai)[game] or {}
    out = {**ai, "game": game, "hold": own.get("hold") or {}}
    for sec, keys in OWN.items():
        base = dict(ai.get(sec) or {})
        if game != default(ai):
            base.update({k: "" for k in keys})
        out[sec] = {**base, **(own.get(sec) or {})}
    if need and game != default(ai):
        empty = [k for k in NEED[need] if not out[need].get(k)]
        if empty:
            raise NotConfiguredError(f"`{game}` 의 {need} 설정이 비어 있습니다: {', '.join(empty)}",
                                     f"config/games.yaml 의 {game} → {need} 에 적으세요. 다른 게임 설정으로 대신하지 않습니다.")
    return out


def ready(ai: dict[str, Any], name: str | None, need: str) -> bool:
    try:
        config(ai, name, need)
        return True
    except (InputError, NotConfiguredError):
        return False


def of_task(ai: dict[str, Any], store: Store, t: dict[str, Any]) -> str:
    return canonical(ai, (store.doc(t["doc_id"]) or {}).get("game"))


class GameView:
    """한 게임의 작업과 일정만 보이는 Store. 일정 AI·보고가 다른 게임 작업을 섞지 않게 한다."""

    def __init__(self, ai: dict[str, Any], store: Store, name: str | None) -> None:
        self._ai, self._store = ai, store
        self.game = canonical(ai, name)

    def __getattr__(self, k: str) -> Any:
        return getattr(self._store, k)

    @property
    def state(self) -> dict[str, Any]:
        s = self._store.state
        return {**s, "tasks": {k: t for k, t in s["tasks"].items() if of_task(self._ai, self._store, t) == self.game}}

    def _schedule_key(self) -> str:
        return "" if self.game == default(self._ai) else self.game

    def schedule(self) -> dict[str, Any]:
        return self._store.schedule(self._schedule_key())

    async def set_schedule(self, schedule: dict[str, Any]) -> None:
        await self._store.set_schedule(schedule, self._schedule_key())
