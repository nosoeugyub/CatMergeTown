"""Discord 메시지 길이 제한(2000자) 대응 도우미."""
from __future__ import annotations

import io

import discord

MSG_LIMIT = 1900          # 2000 제한에 여유를 둠
MAX_INLINE_MESSAGES = 4   # 이보다 길면 앞부분만 메시지로, 전체는 파일로 첨부


def split_text(text: str, limit: int = MSG_LIMIT) -> list[str]:
    """줄 단위로 나누고, 한 줄이 limit 를 넘으면 강제로 자른다. 코드 블록이 끊기면 닫고 다시 연다."""
    chunks: list[str] = []
    cur = ""
    in_code = False
    for line in text.splitlines(keepends=True):
        while len(line) > limit:
            if cur:
                chunks.append(cur)
                cur = ""
            chunks.append(line[:limit])
            line = line[limit:]
        if len(cur) + len(line) > limit:
            if in_code:
                cur += "```\n"
            chunks.append(cur)
            cur = "```\n" if in_code else ""
        cur += line
        if line.strip().startswith("```"):
            in_code = not in_code
    if cur.strip():
        chunks.append(cur)
    return chunks


def as_file(text: str, filename: str) -> discord.File:
    return discord.File(io.BytesIO(text.encode("utf-8")), filename=filename)


async def send_long(
    channel: discord.abc.Messageable,
    text: str,
    *,
    filename: str | None = None,
    always_attach: bool = False,
    **send_kwargs: object,
) -> None:
    """긴 텍스트를 여러 메시지로 나눠 보낸다. 너무 길거나 always_attach 면 전체를 .md 파일로 첨부한다.

    send_kwargs 는 channel.send 에 그대로 전달된다 (예: interaction.followup 에 ephemeral=True).
    """
    chunks = split_text(text)
    attach = always_attach or len(chunks) > MAX_INLINE_MESSAGES
    if attach and len(chunks) > MAX_INLINE_MESSAGES:
        chunks = chunks[:MAX_INLINE_MESSAGES]
        chunks[-1] += "\n…(이하 생략 — 첨부 파일에서 전체 내용을 확인하세요)"
    for i, chunk in enumerate(chunks):
        is_last = i == len(chunks) - 1
        if is_last and attach and filename:
            await channel.send(chunk, file=as_file(text, filename), suppress_embeds=True, **send_kwargs)
        else:
            await channel.send(chunk, suppress_embeds=True, **send_kwargs)


def clip(text: str, limit: int) -> str:
    return text if len(text) <= limit else text[: limit - 1] + "…"
