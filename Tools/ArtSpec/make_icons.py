"""T-071: 아이템·생산기·증강 아이콘을 규격표 크기·패딩으로 다시 내보낸다. 증강 카드 틀은 여백만 잘라 7:10 으로 맞춘다.

- 아이콘: 512x512 정사각 캔버스, 그림의 긴 변 416px(사방 패딩 48), 가운데 정렬.
- 카드 틀(card_*): 336x480, 바깥 투명 여백 제거 (Simple + Preserve Aspect 로 쓴다).
- 기존 파일 이름 그대로 덮어쓴다. 두 번 돌려도 결과가 같다(이미 규격이면 그대로).

사용: python make_icons.py <Art 폴더>
"""
from __future__ import annotations

import sys
from pathlib import Path

from PIL import Image

CANVAS = 512
CONTENT = 416
CARD = (336, 480)


def normalize_icon(p: Path) -> str:
    im = Image.open(p).convert("RGBA")
    bb = im.getchannel("A").getbbox()
    if bb is None:
        return "빈 이미지 — 건너뜀"
    c = im.crop(bb)
    k = CONTENT / max(c.size)
    if abs(max(c.size) - CONTENT) <= 1 and im.size == (CANVAS, CANVAS):
        nw, nh = c.size
    else:
        nw, nh = max(1, round(c.width * k)), max(1, round(c.height * k))
        c = c.resize((nw, nh), Image.LANCZOS)
    out = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    out.alpha_composite(c, ((CANVAS - nw) // 2, (CANVAS - nh) // 2))
    out.save(p, optimize=True)
    return f"{bb[2]-bb[0]}x{bb[3]-bb[1]} → {nw}x{nh}"


def normalize_card(p: Path) -> str:
    im = Image.open(p).convert("RGBA")
    if im.size == CARD:
        return "이미 규격"
    bb = im.getchannel("A").getbbox()
    cx, cy = (bb[0] + bb[2]) / 2, (bb[1] + bb[3]) / 2
    x0, y0 = round(cx - CARD[0] / 2), round(cy - CARD[1] / 2)
    im.crop((x0, y0, x0 + CARD[0], y0 + CARD[1])).save(p, optimize=True)
    return f"{im.size} → {CARD}"


def main(art: Path) -> None:
    for p in sorted((art / "Items").glob("*.png")) + sorted((art / "Augments").glob("aug_*.png")):
        print("아이콘", p.name, normalize_icon(p))
    for p in sorted((art / "Augments").glob("card_*.png")):
        print("카드", p.name, normalize_card(p))


if __name__ == "__main__":
    main(Path(sys.argv[1]))
