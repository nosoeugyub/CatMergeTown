"""T-070: UI 프레임을 규격표(Assets/CatMergeTown/Art/README_ResourceSpec.md)에 맞게 다시 그린다.

- 기존 파일 이름 그대로 덮어쓴다 (성엽님 결정 11-29: 이름 변경 금지).
- 기존 색(외곽선·나무·크림·분홍·민트)을 그대로 써서 화풍을 유지한다.
- 모든 9-slice 틀은 '늘어나는 가운데 줄'이 단색/단순 띠라서 크기를 키워도 모서리가 찌그러지지 않는다.
- 4배로 그린 뒤 줄여서 가장자리를 부드럽게 한다.

사용: python make_ui_frames.py <Art 폴더>   (예: Assets/CatMergeTown/Art)
"""
from __future__ import annotations

import sys
from pathlib import Path

from PIL import Image, ImageDraw

SS = 4  # 슈퍼샘플링 배율

OUT = "#a2867c"      # 외곽선
WOOD = "#e6b48d"     # 나무 테
WOOD_D = "#d39f78"   # 나무 그림자(두께)
CREAM = "#ffffeb"    # 패널 안쪽
SLOT_IN = "#fff0d7"  # 슬롯 안쪽
SLOT_SH = "#f3dcc0"  # 슬롯 안쪽 그림자
PINK = "#ffa0aa"
PINK_L = "#ffc4ca"
MINT = "#92e1c3"
MINT_L = "#bdeedb"
GRAY = "#d7d2d7"
GRAY_L = "#e9e6e9"
TRACK = "#efe2d3"
WHITE = "#fbfaf8"

# 이름: (크기, Border(L,B,R,T) — Unity spriteBorder 순서 x=L, y=B, z=R, w=T)
SPEC: dict[str, tuple[tuple[int, int], tuple[int, int, int, int] | None]] = {
    "ui_btn_primary": ((256, 128), (56, 56, 56, 48)),
    "ui_btn_secondary": ((256, 128), (56, 56, 56, 48)),
    "ui_btn_disabled": ((256, 128), (56, 56, 56, 48)),
    "ui_panel": ((256, 256), (64, 64, 64, 64)),
    "ui_popup": ((256, 256), (64, 64, 64, 96)),
    "ui_slot": ((160, 160), (48, 48, 48, 48)),
    "ui_order_card": ((256, 192), (56, 56, 56, 56)),
    "ui_hud_gold": ((320, 96), (104, 40, 48, 40)),
    "ui_hud_energy": ((320, 96), (104, 40, 48, 40)),
    "ui_hud_restore": ((320, 96), (104, 40, 48, 40)),
    "ui_btn_close": ((128, 128), None),
    "ui_badge_timer": ((128, 128), None),
}


def canvas(w: int, h: int) -> tuple[Image.Image, ImageDraw.ImageDraw]:
    im = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def rr(d: ImageDraw.ImageDraw, box, r, fill=None, outline=None, width=0):
    x0, y0, x1, y1 = (v * SS for v in box)
    d.rounded_rectangle((x0, y0, x1 - 1, y1 - 1), radius=r * SS, fill=fill, outline=outline, width=width * SS)


def done(im: Image.Image, w: int, h: int) -> Image.Image:
    return im.resize((w, h), Image.LANCZOS)


def button(face: str, light: str) -> Image.Image:
    w, h = 256, 128
    im, d = canvas(w, h)
    rr(d, (2, 2, w - 2, h - 2), 46, fill=OUT)            # 외곽선
    rr(d, (8, 8, w - 8, h - 8), 40, fill=WOOD_D)         # 두께(아래쪽에 보임)
    rr(d, (8, 8, w - 8, h - 22), 40, fill=face)          # 윗면
    rr(d, (22, 16, w - 22, 34), 9, fill=light)           # 윗면 하이라이트 (위 Border 48 안)
    return done(im, w, h)


def frame(w: int, h: int, r: int, inner: str, thick: int, header: str | None = None, header_h: int = 0) -> Image.Image:
    im, d = canvas(w, h)
    rr(d, (2, 2, w - 2, h - 2), r, fill=OUT)
    rr(d, (7, 7, w - 7, h - 7), r - 5, fill=WOOD_D)    # 아래 두께 (바깥 모양 그대로)
    rr(d, (7, 7, w - 7, h - 15), r - 5, fill=WOOD)
    ir = max(r - thick, 8)
    rr(d, (thick, thick, w - thick, h - thick - 6), ir, fill=OUT)
    rr(d, (thick + 4, thick + 4, w - thick - 4, h - thick - 10), ir - 4, fill=inner)
    if header:
        # 머리띠: 위 Border 안에 가로로만 늘어나는 띠
        rr(d, (thick + 4, thick + 4, w - thick - 4, thick + 4 + header_h), ir - 4, fill=header)
        d.rectangle(((thick + 4) * SS, (thick + 4 + header_h - 10) * SS, (w - thick - 4) * SS - 1, (thick + 4 + header_h) * SS - 1), fill=header)
        d.rectangle(((thick + 4) * SS, (thick + 4 + header_h) * SS, (w - thick - 4) * SS - 1, (thick + 4 + header_h + 4) * SS - 1), fill=OUT)
    return done(im, w, h)


def slot() -> Image.Image:
    w = h = 160
    im, d = canvas(w, h)
    rr(d, (2, 2, w - 2, h - 2), 34, fill=OUT)
    rr(d, (7, 7, w - 7, h - 7), 29, fill=WOOD)
    rr(d, (20, 20, w - 20, h - 20), 18, fill=OUT)
    rr(d, (24, 24, w - 24, h - 24), 14, fill=SLOT_SH)
    rr(d, (24, 30, w - 24, h - 24), 14, fill=SLOT_IN)    # 위쪽 안 그림자
    return done(im, w, h)


def hud(src: Path) -> Image.Image:
    """기존 HUD 바에서 왼쪽 원형 아이콘만 잘라 오고, 막대는 빈 트랙으로 다시 그린다 (값은 글자로 표시)."""
    w, h = 320, 96
    im, d = canvas(w, h)
    rr(d, (40, 14, w - 2, h - 14), 34, fill=OUT)
    rr(d, (45, 19, w - 7, h - 19), 29, fill=TRACK)
    old = Image.open(src).convert("RGBA")
    # 기존 512 캔버스에서 원형 아이콘 자리 (x 9~153, y 184~328)
    icon = old.crop((9, 184, 153, 328)).resize((96 * SS, 96 * SS), Image.LANCZOS)
    mask = Image.new("L", icon.size, 0)
    ImageDraw.Draw(mask).ellipse((0, 0, icon.width - 1, icon.height - 1), fill=255)  # 원 밖(옛 막대 조각) 제거
    a = icon.getchannel("A")
    icon.putalpha(Image.composite(a, Image.new("L", icon.size, 0), mask))
    im.alpha_composite(icon, (0, 0))
    return done(im, w, h)


def circle_icon(src: Path) -> Image.Image:
    """원형 단독 아이콘(닫기·타이머): 투명 여백을 줄이고 128 정사각, 패딩 4."""
    old = Image.open(src).convert("RGBA")
    bb = old.getchannel("A").getbbox()
    c = old.crop(bb)
    side = max(c.size)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq.alpha_composite(c, ((side - c.width) // 2, (side - c.height) // 2))
    out = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    out.alpha_composite(sq.resize((120, 120), Image.LANCZOS), (4, 4))
    return out


def main(art: Path) -> None:
    ui = art / "UI"
    made = {
        "ui_btn_primary": button(PINK, PINK_L),
        "ui_btn_secondary": button(MINT, MINT_L),
        "ui_btn_disabled": button(GRAY, GRAY_L),
        "ui_panel": frame(256, 256, 44, CREAM, 26),
        "ui_popup": frame(256, 256, 44, CREAM, 26, header=PINK, header_h=50),
        "ui_slot": slot(),
        "ui_order_card": frame(256, 192, 40, CREAM, 24),
        "ui_hud_gold": hud(ui / "ui_hud_gold.png"),
        "ui_hud_energy": hud(ui / "ui_hud_energy.png"),
        "ui_hud_restore": hud(ui / "ui_hud_restore.png"),
        "ui_btn_close": circle_icon(ui / "ui_btn_close.png"),
        "ui_badge_timer": circle_icon(ui / "ui_badge_timer.png"),
    }
    for name, im in made.items():
        size, _ = SPEC[name]
        assert im.size == size, (name, im.size)
        im.save(ui / f"{name}.png", optimize=True)
        print("저장", name, im.size, "border", SPEC[name][1])


if __name__ == "__main__":
    main(Path(sys.argv[1]))
