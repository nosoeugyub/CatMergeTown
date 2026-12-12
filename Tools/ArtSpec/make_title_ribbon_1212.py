# 12-12 A30: 창 제목 리본 ui_ribbon_title (384x112, 9-slice 왼·오 96) — 끝이 접힌 산호색 리본.
#   python -I Tools/ArtSpec/make_title_ribbon_1212.py <출력 폴더>
# 화풍: 얇은 진갈색 외곽선 + 크림 스티커 선, 위 하이라이트·아래 두께, 크레용 결. 가운데는 가로로 늘어나므로 세로 방향 효과만 쓴다.
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from artdrop_1211_adjust import save_png  # noqa: E402
from make_ui_badges_1211 import box, cover, over  # noqa: E402

W, H = 384, 112
LINE = (110, 62, 32)
STICKER = (255, 247, 226)
TOP, BOTTOM = (236, 112, 88), (206, 78, 60)
TAIL, TAIL_DARK = (190, 70, 54), (168, 58, 46)
FOLD = (122, 40, 32)
BODY = (192, 45, 146, 37)  # 가운데 x, y, 반너비, 반높이 → x 46~338, y 8~82
TAIL_PTS = [(8, 27), (82, 27), (82, 103), (8, 103), (29, 65)]
FOLD_PTS = [(46, 80), (82, 80), (82, 103)]


def poly(px, py, pts):
    """다각형까지의 거리 (안쪽 음수)."""
    d, inside, n = 1e9, False, len(pts)
    for k in range(n):
        ax, ay = pts[k]
        bx, by = pts[(k + 1) % n]
        ex, ey, wx, wy = bx - ax, by - ay, px - ax, py - ay
        t = max(0.0, min(1.0, (wx * ex + wy * ey) / (ex * ex + ey * ey)))
        d = min(d, math.hypot(wx - ex * t, wy - ey * t))
        if (ay > py) != (by > py) and px < (bx - ax) * (py - ay) / (by - ay) + ax:
            inside = not inside
    return -d if inside else d


def lerp(a, b, t):
    return tuple(a[i] * (1 - t) + b[i] * t for i in range(3))


def grain(x, y):
    """가로로 늘어나도 티 안 나는 옅은 결 (세로 줄무늬가 안 생기게 y 위주)."""
    return 1 + 0.018 * math.sin(y * 1.9 + 0.6 * math.sin(x * 0.05)) + 0.012 * math.sin(y * 0.7 + 2)


def pixel(x, y):
    mx = min(x, W - x)  # 좌우 대칭
    tail, fold = poly(mx, y, TAIL_PTS), poly(mx, y, FOLD_PTS)
    body = box(x, y, *BODY, 0, 7)
    c = (0, 0, 0, 0)
    c = over(c, STICKER, cover(min(tail, body) - 4.5))
    c = over(c, LINE, cover(tail - 2))
    c = over(c, lerp(TAIL, TAIL_DARK, min(1, max(0, (y - 27) / 76))), cover(tail + 1.5))
    c = over(c, LINE, cover(max(fold, -1e9) - 1))
    c = over(c, FOLD, cover(fold + 1))
    c = over(c, LINE, cover(body - 2))
    t = min(1, max(0, (y - 10) / 70))
    col = lerp(TOP, BOTTOM, t * t * (3 - 2 * t))
    g = grain(x, y)
    c = over(c, tuple(min(255, v * g) for v in col), cover(body + 1.5))
    inner = -body
    if inner > 2:
        if y < 45:
            c = over(c, (255, 196, 172), 0.55 * math.exp(-((y - 13.5) / 2.2) ** 2))   # 위 광택
        else:
            c = over(c, (150, 46, 36), 0.45 * max(0.0, (y - 70) / 12))                   # 아래 두께
        seam = min(abs(y - 20.5), abs(y - 70))
        c = over(c, (255, 214, 190), 0.45 * max(0.0, 1.2 - seam) * min(1, max(0, (inner - 6) / 3)))  # 바느질 선 자리 얇은 줄
    return c


def main(out):
    px = bytearray()
    for y in range(H):
        for x in range(W):
            r, g, b, a = pixel(x + 0.5, y + 0.5)
            px.extend((int(round(r)), int(round(g)), int(round(b)), int(round(a * 255))))
    save_png(os.path.join(out, 'ui_ribbon_title.png'), W, H, px)


if __name__ == '__main__':
    main(sys.argv[1])
