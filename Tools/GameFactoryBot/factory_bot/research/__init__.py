"""레퍼런스 조사: GitHub 저장소 검색, YouTube 영상 검색.

웹 검색은 각 AI 모델의 웹검색 도구(config/ai.yaml 의 web_search)로 처리하고,
여기서는 API 로 직접 조회할 수 있는 GitHub / YouTube 만 다룬다.
조회 실패는 검토 전체를 멈추지 않고 notes 에 경고로 남긴다.
"""
from __future__ import annotations

from dataclasses import dataclass, field

import httpx

from ..ai.base import Source
from ..settings import Settings


@dataclass
class ResearchResult:
    notes: list[str] = field(default_factory=list)   # 모델에게 넘길 조사 내용 (Markdown 줄)
    sources: list[Source] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)

    def as_markdown(self) -> str:
        if not self.notes:
            return "(API 조사 결과 없음)"
        return "\n".join(self.notes)


async def search_github(client: httpx.AsyncClient, token: str, query: str, limit: int, out: ResearchResult) -> None:
    headers = {"Accept": "application/vnd.github+json", "X-GitHub-Api-Version": "2022-11-28"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    try:
        r = await client.get(
            "https://api.github.com/search/repositories",
            params={"q": query, "sort": "stars", "per_page": limit},
            headers=headers,
        )
    except httpx.HTTPError as e:
        out.warnings.append(f"GitHub 검색 실패 ({query}): 네트워크 오류 {type(e).__name__}")
        return
    if r.status_code in (403, 429):
        out.warnings.append("GitHub 검색 한도 초과 — .env 에 GITHUB_TOKEN 을 설정하면 한도가 늘어납니다.")
        return
    if r.status_code == 401:
        out.warnings.append("GitHub 토큰이 올바르지 않습니다 (GITHUB_TOKEN 확인).")
        return
    if r.status_code != 200:
        out.warnings.append(f"GitHub 검색 실패 ({query}): HTTP {r.status_code}")
        return
    out.notes.append(f"### GitHub: `{query}`")
    for item in r.json().get("items", [])[:limit]:
        desc = (item.get("description") or "").replace("\n", " ")[:160]
        url = item["html_url"]
        out.notes.append(f"- {item['full_name']} ★{item.get('stargazers_count', 0)} — {desc} — {url}")
        out.sources.append(Source(title=f"GitHub: {item['full_name']}", url=url, via="research:github"))


async def search_youtube(client: httpx.AsyncClient, key: str, query: str, limit: int, out: ResearchResult) -> None:
    try:
        r = await client.get(
            "https://www.googleapis.com/youtube/v3/search",
            params={"part": "snippet", "q": query, "type": "video", "maxResults": limit, "key": key},
        )
    except httpx.HTTPError as e:
        out.warnings.append(f"YouTube 검색 실패 ({query}): 네트워크 오류 {type(e).__name__}")
        return
    if r.status_code == 403:
        out.warnings.append("YouTube API 권한/할당량 오류 — YOUTUBE_API_KEY 와 YouTube Data API v3 사용 설정을 확인하세요.")
        return
    if r.status_code == 400:
        out.warnings.append("YouTube API 키가 올바르지 않습니다 (YOUTUBE_API_KEY 확인).")
        return
    if r.status_code != 200:
        out.warnings.append(f"YouTube 검색 실패 ({query}): HTTP {r.status_code}")
        return
    out.notes.append(f"### YouTube: `{query}`")
    for item in r.json().get("items", [])[:limit]:
        vid = item.get("id", {}).get("videoId")
        if not vid:
            continue
        sn = item.get("snippet", {})
        url = f"https://www.youtube.com/watch?v={vid}"
        out.notes.append(f"- {sn.get('title', '')} ({sn.get('channelTitle', '')}) — {url}")
        out.sources.append(Source(title=f"YouTube: {sn.get('title', vid)}", url=url, via="research:youtube"))


async def run_research(settings: Settings, github_queries: list[str], youtube_queries: list[str]) -> ResearchResult:
    cfg = settings.ai.get("pipeline", {}).get("research", {})
    max_q = int(cfg.get("max_queries", 3))
    out = ResearchResult()
    if settings.test_mode and not settings.github_token and not settings.youtube_api_key:
        # 테스트 모드에서는 외부 호출 없이 형식만 확인
        out.notes.append("### [테스트] GitHub/YouTube 조사 생략 (테스트 모드)")
        return out
    async with httpx.AsyncClient(timeout=20) as client:
        for q in github_queries[:max_q]:
            await search_github(client, settings.github_token, q, int(cfg.get("github_max_results", 4)), out)
        if youtube_queries:
            if settings.youtube_api_key:
                for q in youtube_queries[:max_q]:
                    await search_youtube(client, settings.youtube_api_key, q, int(cfg.get("youtube_max_results", 4)), out)
            else:
                out.warnings.append("YOUTUBE_API_KEY 가 없어 YouTube 조사를 건너뛰었습니다.")
    return out
