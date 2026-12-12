# 12-12 A30·A31: 창 틀에 겹을 더하고, 시계·닫기 배지를 갈색 테두리 배지로 맞춘다. (PIL 없이 표준 라이브러리만)
#   python -I Tools/ArtSpec/ui_frames_depth_1212.py <원본 폴더> <출력 폴더>
# - ui_panel·ui_popup·ui_order_card: 안쪽 위 그림자 + 안쪽 얇은 테두리선. ui_popup 은 제목 띠에 광택·두께·아래 그림자.
#   크기·바깥 모양·9-slice 테두리는 그대로. 원본은 커밋 7f84bf50 의 그림 (두 번 돌리면 효과가 겹친다).
# - ui_badge_timer·ui_btn_close: make_ui_badges_1211.py 배지 틀(갈색 테두리 하나, 뜻은 안쪽 색)로 새로 그려 128 로 줄인다.
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_ui_badges_1211 as bd  # noqa: E402
from artdrop_1211_adjust import load_png, save_png  # noqa: E402

SHADE = (150, 98, 54)
LINE = (206, 160, 104)
LIGHT = (255, 250, 232)
BAND_DARK = (190, 72, 52)
# 안쪽 크림 칸 (왼, 위, 오른, 아래, 모서리 반지름) — 그림에서 잰 값
INNER = {"ui_panel": (30, 30, 226, 226, 17), "ui_popup": (27, 25, 229, 229, 17), "ui_order_card": (26, 27, 230, 164, 13)}
BAND = (25, 71, 74)  # ui_popup 제목 띠: 위, 아래, 띠 밑 선이 끝나는 줄


def smooth(a, b, x):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def mix(px, i, col, t):
    if t > 0:
        for c in range(3):
            px[i + c] = int(round(px[i + c] * (1 - t) + col[c] * t))


def frame(name, src, dst):
    w, h, px = load_png(src)
    x0, y0, x1, y1, r = INNER[name]
    top = BAND[2] if name == "ui_popup" else y0
    for y in range(h):
        for x in range(w):
            X, Y, i = x + 0.5, y + 0.5, (y * w + x) * 4
            cx, cy, hx, hy = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
            d = -bd.box(X, Y, cx, cy, hx, hy, 0, r)  # 안쪽으로 들어온 거리
            if d <= 0:
                continue
            if name == "ui_popup" and y < top:
                if y < BAND[1]:  # 제목 띠: 위 광택 줄, 아래로 갈수록 진하게 = 리본 두께
                    mix(px, i, LIGHT, 0.42 * smooth(1.5, 3.5, d) * (1 - smooth(BAND[0] + 5, BAND[0] + 9, Y)))
                    mix(px, i, BAND_DARK, 0.50 * smooth(BAND[1] - 14, BAND[1], Y))
                continue
            if name == "ui_popup":
                mix(px, i, SHADE, 0.42 * (1 - smooth(0, 13, Y - top)))      # 띠가 종이에 드리운 그림자
                ln = -bd.box(X, Y, cx, (top + y1) / 2, hx, (y1 - top) / 2, 0, r * 0.6)
            else:
                s = -bd.box(X, Y - 5, cx, cy, hx, hy, 0, r)                    # 5px 내려온 같은 모양 = 위쪽 안 그림자
                mix(px, i, SHADE, 0.36 * (1 - smooth(-5, 7, s)))
                ln = d
            edge = min(1.0, max(0.0, 1.6 - abs(ln - 8.0)))                     # 안쪽 8px 자리에 약 2px 선
            mix(px, i, LINE, 0.42 * edge)
    save_png(dst, w, h, px)


def half(px256):
    """256 → 128 (알파를 곱한 2x2 평균)."""
    n, out = 128, bytearray(128 * 128 * 4)
    for y in range(n):
        for x in range(n):
            acc = [0.0] * 4
            for j in ((2 * y) * 256 + 2 * x, (2 * y) * 256 + 2 * x + 1, (2 * y + 1) * 256 + 2 * x, (2 * y + 1) * 256 + 2 * x + 1):
                a = px256[j * 4 + 3]
                for c in range(3):
                    acc[c] += px256[j * 4 + c] * a
                acc[3] += a
            o = (y * n + x) * 4
            if acc[3] > 0:
                for c in range(3):
                    out[o + c] = int(round(acc[c] / acc[3]))
                out[o + 3] = int(round(acc[3] / 4))
    return out


def clock(px, py):
    return min(bd.capsule(px, py, 127.5, 132, 127.5, 72, 9), bd.capsule(px, py, 127.5, 132, 168, 132, 9))


def cross(px, py):
    return min(bd.capsule(px, py, 88, 88, 167, 167, 15), bd.capsule(px, py, 167, 88, 88, 167, 15))


def main(src, dst):
    for n in INNER:
        frame(n, f"{src}/{n}.png", f"{dst}/{n}.png")
    save_png(f"{dst}/ui_badge_timer.png", 128, 128, half(bd.render(bd.CREAM, clock, (139, 90, 43))))
    save_png(f"{dst}/ui_btn_close.png", 128, 128, half(bd.render((246, 116, 100), cross, bd.WHITE, (214, 72, 62))))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
