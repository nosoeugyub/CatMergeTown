"""🎨 아트 피드백 정리: #아트-피드백 채널에 올린 글·이미지를 모아 OpenAI 로
레퍼런스(구글·유튜브 등 웹검색)를 찾고 개선 방향을 정리한 뒤, 개선 이미지를 뽑는다.

- 수집: 명령한 사람이 마지막 정리 이후 #아트-피드백 에 올린 메시지 (첫 실행은 최근 N개)
  · 메시지 내용·첨부를 읽으려면 Discord 개발자 포털에서 Message Content Intent 를 켜고 .env 에 DISCORD_MESSAGE_CONTENT=true
- 분석: OpenAI Responses API (config/ai.yaml providers.openai 모델 + 웹검색, 이미지 입력)
- 개선 이미지: OpenAI Images API edit (원본 이미지를 바탕으로 수정), 원본이 없으면 generate
- 비용은 data/usage.jsonl 에 기록 (/사용량)
"""
from __future__ import annotations

import base64
import io
import json
import re
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

import openai

from . import usage
from .errors import AIError, InputError, NotConfiguredError

IMAGE_EXT = (".png", ".jpg", ".jpeg", ".webp", ".gif")

DEFAULTS: dict[str, Any] = {
    "channel_name": "아트-피드백",
    "first_run_messages": 20,      # 처음 정리할 때 가져올 최근 메시지 수
    "max_messages": 50,
    "max_images_in": 8,            # 분석에 넣을 이미지 수 (비용)
    "max_images_out": 3,           # 한 번에 뽑을 개선 이미지 수 (비용)
    "image_model": "gpt-image-2",
    "image_quality": "medium",     # low | medium | high
    "image_size": "1024x1024",
    "analysis_max_side": 1024,     # 분석용으로 줄일 긴 변(px)
    # 이미지 모델 단가 (1M 토큰당 달러) — OpenAI 가격표와 다르면 고치세요. /사용량 추정용
    "image_pricing": {"input_per_1m": 5.0, "image_input_per_1m": 10.0, "output_per_1m": 40.0},
}

DEFAULTS.update(
    game_desc="CatMergeTown (고양이 주인공이 머지로 마을을 복구하는 파스텔 툰 톤 세로 모바일 게임)",
    style="Keep the game's pastel toon style (CatMergeTown, cute cat merge town mobile game). No text.",
)

ANALYSIS_SYSTEM = """너는 모바일 캐주얼 게임 아트 디렉터다. 게임: {game_desc}.
사용자가 아트 피드백(글·이미지)을 올렸다. 해야 할 일:
1. 피드백을 항목별로 묶는다 (같은 대상이면 하나로).
2. 항목마다 웹검색으로 레퍼런스를 찾는다 — 잘 만든 모바일 머지·캐주얼 게임(예: 스토어 페이지, 아트 포트폴리오, 유튜브 플레이 영상·아트 리뷰, 디자인 가이드). 실제로 찾은 URL 만 쓴다.
3. 레퍼런스에서 배울 점과 구체적인 개선 방향(색·형태·명암·외곽선·가독성·크기·여백·9-slice 등)을 적는다.
4. 개선 이미지를 만들 프롬프트를 영어로 쓴다 (원본이 있으면 '원본을 이렇게 고쳐라' 식, 게임 톤 유지, 텍스트 넣지 말 것).
반드시 아래 JSON 하나로만 답한다:
{"summary": "전체 요약 (한국어 3~5줄)",
 "items": [{"title": "항목 이름", "feedback": "사용자 피드백 요약", "image_index": 원본 이미지 번호(없으면 null),
            "references": [{"title": "...", "url": "...", "why": "배울 점"}],
            "improvements": ["개선 방향 1", "..."], "image_prompt": "English prompt"}]}"""


@dataclass
class FeedbackMessage:
    id: int
    author: str
    text: str
    created: str
    images: list[tuple[str, bytes]] = field(default_factory=list)  # (파일 이름, 원본 바이트)


@dataclass
class FeedbackResult:
    summary: str
    items: list[dict[str, Any]]
    images: list[tuple[str, bytes]]   # 개선 이미지 (파일 이름, png)
    sources: list[str]
    usd: float


def cfg_of(ai_cfg: dict[str, Any]) -> dict[str, Any]:
    c = dict(DEFAULTS)
    c.update(ai_cfg.get("art_feedback") or {})
    return c


def _state_path(data_dir: Path) -> Path:
    return data_dir / "art_feedback.json"


def last_seen(data_dir: Path, user_id: int) -> int:
    p = _state_path(data_dir)
    if not p.exists():
        return 0
    return int(json.loads(p.read_text(encoding="utf-8")).get(str(user_id), 0))


def set_last_seen(data_dir: Path, user_id: int, msg_id: int) -> None:
    p = _state_path(data_dir)
    cur = json.loads(p.read_text(encoding="utf-8")) if p.exists() else {}
    cur[str(user_id)] = msg_id
    p.write_text(json.dumps(cur, indent=2), encoding="utf-8")


def shrink(data: bytes, max_side: int) -> bytes:
    """분석용으로 이미지를 줄여 PNG 로 (토큰 절약)."""
    from PIL import Image

    im = Image.open(io.BytesIO(data))
    im = im.convert("RGBA") if im.mode in ("P", "LA", "RGBA") else im.convert("RGB")
    im.thumbnail((max_side, max_side))
    out = io.BytesIO()
    im.save(out, format="PNG", optimize=True)
    return out.getvalue()


def _client(api_key: str) -> openai.AsyncOpenAI:
    if not api_key:
        raise NotConfiguredError("OpenAI API 키가 없습니다.", "Windows 환경 변수 OPENAI_API_KEY 를 확인하세요.")
    return openai.AsyncOpenAI(api_key=api_key, timeout=600, max_retries=2)


def _parse_json(text: str) -> dict[str, Any]:
    m = re.search(r"\{.*\}", text, re.S)
    if not m:
        raise AIError("아트 피드백 분석 결과를 읽지 못했습니다 (JSON 없음).")
    return json.loads(m.group(0))


async def analyze(api_key: str, openai_cfg: dict[str, Any], c: dict[str, Any], data_dir: Path,
                  msgs: list[FeedbackMessage]) -> tuple[dict[str, Any], list[tuple[str, bytes]], list[str]]:
    """피드백 → (분석 JSON, 번호 붙인 원본 이미지 목록, 출처 URL)."""
    if not msgs:
        raise InputError("정리할 피드백이 없습니다.", "`#아트-피드백` 에 글이나 이미지를 올린 뒤 다시 실행하세요.")
    originals: list[tuple[str, bytes]] = []
    content: list[dict[str, Any]] = []
    lines = []
    for m in msgs:
        refs = []
        for name, data in m.images:
            if len(originals) >= int(c["max_images_in"]):
                break
            originals.append((name, data))
            refs.append(f"[이미지 {len(originals) - 1}: {name}]")
        lines.append(f"- ({m.created}) {m.text or '(글 없음)'} {' '.join(refs)}")
    content.append({"type": "input_text", "text": "아트 피드백 목록 (이미지 번호는 image_index 로 써라):\n" + "\n".join(lines)})
    for i, (name, data) in enumerate(originals):
        b64 = base64.b64encode(shrink(data, int(c["analysis_max_side"]))).decode()
        content.append({"type": "input_text", "text": f"이미지 {i}: {name}"})
        content.append({"type": "input_image", "image_url": f"data:image/png;base64,{b64}"})

    client = _client(api_key)
    kwargs: dict[str, Any] = {
        "model": openai_cfg.get("model", ""),
        "instructions": ANALYSIS_SYSTEM.replace("{game_desc}", c["game_desc"]),
        "input": [{"role": "user", "content": content}],
        "tools": [{"type": openai_cfg.get("web_search_tool_type", "web_search")}],
        "max_output_tokens": int(openai_cfg.get("max_output_tokens", 16000)),
    }
    if openai_cfg.get("reasoning_effort"):
        kwargs["reasoning"] = {"effort": openai_cfg["reasoning_effort"]}
    try:
        resp = await client.responses.create(**kwargs)
    except openai.APIError as e:
        raise AIError(f"OpenAI 분석 요청 실패: {getattr(e, 'message', e)}") from e
    u = getattr(resp, "usage", None)
    cached = int(getattr(getattr(u, "input_tokens_details", None), "cached_tokens", 0) or 0)
    use = {"input_tokens": int(getattr(u, "input_tokens", 0) or 0) - cached, "output_tokens": int(getattr(u, "output_tokens", 0) or 0),
           "cache_read_tokens": cached,
           "web_searches": sum(1 for it in resp.output or [] if getattr(it, "type", "") == "web_search_call")}
    usage.record(data_dir, role="art_feedback", provider="openai", model=kwargs["model"], usage=use, provider_cfg=openai_cfg)
    sources = []
    for it in resp.output or []:
        for part in getattr(it, "content", None) or []:
            for ann in getattr(part, "annotations", None) or []:
                if getattr(ann, "type", "") == "url_citation" and ann.url not in sources:
                    sources.append(ann.url)
    return _parse_json(resp.output_text or ""), originals, sources


async def make_images(api_key: str, c: dict[str, Any], data_dir: Path, plan: dict[str, Any],
                      originals: list[tuple[str, bytes]]) -> list[tuple[str, bytes]]:
    """항목별 개선 이미지 (최대 max_images_out 장)."""
    client = _client(api_key)
    out: list[tuple[str, bytes]] = []
    price = {"pricing": c.get("image_pricing", {})}
    for n, item in enumerate(plan.get("items", [])[: int(c["max_images_out"])], 1):
        prompt = (item.get("image_prompt") or "").strip()
        if not prompt:
            continue
        prompt += " " + c["style"]
        idx = item.get("image_index")
        try:
            if isinstance(idx, int) and 0 <= idx < len(originals):
                name, data = originals[idx]
                resp = await client.images.edit(model=c["image_model"], image=(Path(name).stem + ".png", shrink(data, 1536), "image/png"),
                                                prompt=prompt, quality=c["image_quality"], size=c["image_size"])
            else:
                resp = await client.images.generate(model=c["image_model"], prompt=prompt, quality=c["image_quality"], size=c["image_size"])
        except openai.APIError as e:
            raise AIError(f"개선 이미지 생성 실패 ({item.get('title', n)}): {getattr(e, 'message', e)}",
                          "config/ai.yaml 의 art_feedback.image_model 이 내 계정에서 쓸 수 있는 모델인지 확인하세요.") from e
        u = getattr(resp, "usage", None)
        det = getattr(u, "input_tokens_details", None)
        img_in = int(getattr(det, "image_tokens", 0) or 0)
        txt_in = int(getattr(det, "text_tokens", 0) or 0) or max(0, int(getattr(u, "input_tokens", 0) or 0) - img_in)
        use = {"input_tokens": txt_in, "output_tokens": int(getattr(u, "output_tokens", 0) or 0)}
        usage.record(data_dir, role="art_feedback_image", provider="openai", model=c["image_model"], usage=use, provider_cfg=price)
        if img_in:  # 이미지 입력 토큰은 단가가 달라 따로 기록
            usage.record(data_dir, role="art_feedback_image_in", provider="openai", model=c["image_model"],
                         usage={"input_tokens": img_in},
                         provider_cfg={"pricing": {"input_per_1m": c.get("image_pricing", {}).get("image_input_per_1m", 0)}})
        b64 = resp.data[0].b64_json if resp.data else None
        if b64:
            safe = re.sub(r"[^0-9A-Za-z_-]+", "_", str(item.get("title", "")))[:30] or "item"
            out.append((f"improve_{n}_{safe}.png", base64.b64decode(b64)))
    return out


def report(plan: dict[str, Any], sources: list[str], usd: float, krw: float) -> str:
    lines = [f"🎨 **아트 피드백 정리** — 예상 비용 약 ${usd:.2f} (≈{usd * krw:,.0f}원)", plan.get("summary", "").strip(), ""]
    for i, it in enumerate(plan.get("items", []), 1):
        lines.append(f"### {i}. {it.get('title', '')}")
        if it.get("feedback"):
            lines.append(f"> {it['feedback']}")
        for imp in it.get("improvements", [])[:6]:
            lines.append(f"- {imp}")
        refs = [r for r in it.get("references", []) if r.get("url")]
        if refs:
            lines.append("레퍼런스: " + " · ".join(f"[{r.get('title') or 'link'}](<{r['url']}>)" for r in refs[:4]))
        lines.append("")
    extra = [s for s in sources if all(s not in str(it.get("references")) for it in plan.get("items", []))]
    if extra:
        lines.append("검색 출처: " + " · ".join(f"<{s}>" for s in extra[:6]))
    return "\n".join(lines)
