"""Discord 첨부 파일(.md / .txt / .docx)을 Markdown 텍스트로 바꾼다."""
from __future__ import annotations

import io
from pathlib import Path

from .errors import InputError

MAX_BYTES = 2_000_000
TEXT_EXT = (".md", ".markdown", ".txt")


def _docx_to_markdown(data: bytes) -> str:
    from docx import Document  # python-docx

    doc = Document(io.BytesIO(data))
    lines: list[str] = []
    body = doc.element.body
    # 문단과 표를 문서 순서대로 처리
    for child in body.iterchildren():
        tag = child.tag.rsplit("}", 1)[-1]
        if tag == "p":
            from docx.text.paragraph import Paragraph

            p = Paragraph(child, doc)
            text = p.text.strip()
            if not text:
                lines.append("")
                continue
            style = (p.style.name or "").lower() if p.style is not None else ""
            if style.startswith("heading") or style.startswith("제목"):
                level = "".join(ch for ch in style if ch.isdigit()) or "1"
                lines.append("#" * min(int(level), 6) + " " + text)
            elif "list" in style or "목록" in style:
                lines.append("- " + text)
            else:
                lines.append(text)
        elif tag == "tbl":
            from docx.table import Table

            table = Table(child, doc)
            for i, row in enumerate(table.rows):
                cells = [c.text.strip().replace("\n", " ").replace("|", "/") for c in row.cells]
                lines.append("| " + " | ".join(cells) + " |")
                if i == 0:
                    lines.append("|" + "---|" * len(cells))
            lines.append("")
    return "\n".join(lines).strip()


def attachment_to_text(filename: str, data: bytes) -> str:
    ext = Path(filename).suffix.lower()
    if len(data) > MAX_BYTES:
        raise InputError(f"`{filename}` 파일이 너무 큽니다 ({len(data) // 1024}KB).", "2MB 이하의 문서로 나눠서 올려 주세요.")
    if ext in TEXT_EXT:
        for enc in ("utf-8-sig", "cp949"):
            try:
                text = data.decode(enc)
                break
            except UnicodeDecodeError:
                continue
        else:
            raise InputError(f"`{filename}` 의 글자 인코딩을 읽지 못했습니다.", "메모장에서 '다른 이름으로 저장' → 인코딩 UTF-8 로 저장해 주세요.")
    elif ext == ".docx":
        try:
            text = _docx_to_markdown(data)
        except Exception as e:  # 손상된 docx 등
            raise InputError(f"`{filename}` Word 파일을 읽지 못했습니다 ({type(e).__name__}).", ".md 또는 .txt 로 저장해서 올려 주세요.") from e
    else:
        raise InputError(
            f"`{filename}` 은(는) 지원하지 않는 형식입니다.",
            ".md / .txt / .docx 파일로 올려 주세요. (템플릿 .md 파일을 메모장이나 VS Code 로 열어 작성하면 됩니다)",
        )
    if not text.strip():
        raise InputError(f"`{filename}` 에 내용이 없습니다.")
    return text
