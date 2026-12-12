# 12-12 A05: HUD 막대 3개(골드·에너지·다이아)에 입체감을 더한다 — 홈 안쪽 그림자 + 테두리 하이라이트 + 테두리 아래쪽 두께.
#   python -I Tools/ArtSpec/hud_bar_depth.py <원본 막대.png> <출력.png> <gold|energy>
#   다이아 막대는 골드와 틀이 같으므로 gold 로 준다.
# 같은 그림에 두 번 돌리면 효과가 겹친다 → 늘 납작한 원본(git show 7f84bf50:Assets/CatMergeTown/Art/UI/ui_hud_*.png)에서 만든다.
# 크기·바깥 모양(알파)·9-slice 테두리(104,40,48,40)는 그대로. 가운데(가로로 늘어나는 칸)에는 위아래 방향 효과만 생긴다.
# 색으로 테두리를 찾으면 붓결 때문에 톱니가 생긴다 → 그림에서 잰 좌표로 모양(원 + 알약)을 계산한다.
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from artdrop_1211_adjust import load_png, save_png  # noqa: E402

SHADE = (146, 92, 52)     # 홈 그림자 (따뜻한 갈색)
LIGHT = (255, 247, 226)   # 하이라이트
SIDE = (120, 66, 32)      # 테두리 아래쪽 두께

# circle: 중심 x, y, 안쪽 반지름 x, y, 바깥 반지름 x, y (테두리 띠) / bar: 중심 y, 안쪽·바깥 반지름, 오른쪽 둥근 끝 중심 x
SHAPE = {
    "gold": {"circle": (51.5, 47.5, 40.0, 37.8, 47.2, 44.2), "bar": (48.5, 26.0, 30.4, 284.5)},
    "energy": {"circle": (50.2, 47.8, 37.0, 35.2, 44.8, 42.2), "bar": (49.5, 23.0, 29.4, 284.5)},
}


def smooth(a, b, x):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def mix(px, i, col, t):
    if t <= 0:
        return
    for c in range(3):
        px[i + c] = int(round(px[i + c] * (1 - t) + col[c] * t))


def rim(px, i, u, ny):
    """테두리 띠. u = 안쪽 0 → 바깥 1, ny = 바깥 방향의 아래쪽 성분 (-1 위, 1 아래)."""
    if not 0 < u < 1:
        return
    mix(px, i, LIGHT, 0.60 * max(-ny, 0) ** 0.8 * math.exp(-((u - 0.62) / 0.22) ** 2))   # 윗면 광택 줄
    mix(px, i, SIDE, 0.45 * max(ny, 0) ** 0.8 * smooth(0.35, 1.0, u))                     # 아래로 갈수록 두께


def main(src, dst, kind):
    w, h, px = load_png(src)
    cx, cy, ix, iy, ox, oy = SHAPE[kind]["circle"]
    by, ri, ro, xr = SHAPE[kind]["bar"]
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            if px[i + 3] < 200:
                continue
            X, Y = x + 0.5, y + 0.5
            dx, dy = X - cx, Y - cy
            rin = math.hypot(dx / ix, dy / iy)
            rout = math.hypot(dx / ox, dy / oy)
            if rout < 1.07:  # 왼쪽 원 (막대 위에 얹혀 있다, 1.07 = 진한 바깥선까지)
                if rin < 1:
                    d = (1 - math.hypot(dx / ix, (dy - 3.0) / iy)) * iy   # 위에서 드리운 그림자
                    mix(px, i, SHADE, 0.30 * (1 - smooth(-3, 5, d)))
                elif rout < 1:
                    ang = math.hypot(dx, dy) or 1
                    rim(px, i, (rin - 1) / ((rin - 1) + (1 - rout)), dy / ang)
                continue
            if X < cx:  # 원 왼쪽 바깥 흰 선은 그대로
                continue
            ex = max(X - xr, 0.0)
            r = math.hypot(ex, Y - by)
            if r < ri:
                d = ri - math.hypot(ex, Y - 5.0 - by)                      # 홈: 5px 내려온 같은 모양 = 위쪽 안 그림자
                mix(px, i, SHADE, 0.50 * (1 - smooth(-5, 7, d)))
                mix(px, i, SHADE, 0.28 * (1 - smooth(1.07, 1.22, rout)))   # 원이 막대에 드리운 그림자
                g = ri - math.hypot(ex, Y + 3.0 - by)
                mix(px, i, LIGHT, 0.70 * (1 - smooth(-3, 2, g)))           # 홈 아래쪽 받은 빛
            elif r < ro:
                rim(px, i, (r - ri) / (ro - ri), (Y - by) / r)
    save_png(dst, w, h, px)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3])
