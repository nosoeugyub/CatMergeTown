# 12-11 아트 폴리싱 2차 (A06·A07·A18·A20): 배지 4장을 우리 배지 화풍으로 그린다.
#   python -I Tools/ArtSpec/make_ui_badges_1211.py <Art/UI 폴더>
# 기준: ui_badge_hammer.png 를 잰 값 — 256 정사각, 바깥 반지름 120.5 (8~248), 갈색 테두리 (139,90,43) 두께 17,
#       안쪽 크림 (255,246,226), 아래 6px 그림자 알파 56, 그림 외곽선 진갈색 (92,56,24) 약 3px.
# 만드는 것: ui_badge_gear(설정) · ui_badge_plus(에너지 +, 초록 안쪽) · ui_badge_check(완료, 초록 안쪽) · ui_badge_blank(레벨 숫자용 빈 배지)
# PIL 없이 표준 라이브러리만 (거리 함수 + 1px 안티에일리어싱).
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from artdrop_1211_adjust import save_png  # noqa: E402

N = 256
C = 127.5
R_OUT, R_IN = 120.5, 102.5
RING = (139, 90, 43)
RING_EDGE = (189, 157, 122)
CREAM = (255, 246, 226)
GREEN = (120, 196, 92)
GREEN_DARK = (84, 156, 64)
LINE = (92, 56, 24)
WHITE = (255, 255, 255)
OUTLINE = 4.0


def circle(px, py, cx, cy, r):
    return math.hypot(px - cx, py - cy) - r


def box(px, py, cx, cy, hx, hy, ang=0.0, rad=0.0):
    ca, sa = math.cos(ang), math.sin(ang)
    dx, dy = px - cx, py - cy
    x, y = ca * dx + sa * dy, -sa * dx + ca * dy
    qx, qy = abs(x) - hx + rad, abs(y) - hy + rad
    return math.hypot(max(qx, 0), max(qy, 0)) + min(max(qx, qy), 0) - rad


def capsule(px, py, ax, ay, bx, by, r):
    vx, vy = bx - ax, by - ay
    t = max(0.0, min(1.0, ((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy)))
    return math.hypot(px - ax - vx * t, py - ay - vy * t) - r


def cover(d):
    return max(0.0, min(1.0, 0.5 - d))


def over(dst, col, a):
    if a <= 0:
        return dst
    r, g, b, da = dst
    oa = a + da * (1 - a)
    if oa <= 0:
        return (0, 0, 0, 0)
    mix = [(col[i] * a + (r, g, b)[i] * da * (1 - a)) / oa for i in range(3)]
    return (mix[0], mix[1], mix[2], oa)


def gear(px, py):
    d = circle(px, py, C, C, 50)
    for k in range(8):
        a = k * math.pi / 4
        d = min(d, box(px, py, C + math.cos(a) * 58, C + math.sin(a) * 58, 14, 13, a, 4))
    return max(d, -circle(px, py, C, C, 20))


def plus(px, py):
    return min(box(px, py, C, C, 56, 15, 0, 7), box(px, py, C, C, 15, 56, 0, 7))


def check(px, py):
    return min(capsule(px, py, 76, 132, 112, 168, 15), capsule(px, py, 112, 168, 182, 90, 15))


def render(inner, icon=None, fill=None, shade=None):
    px = []
    for y in range(N):
        for x in range(N):
            p = (x + 0.5, y + 0.5)
            col = (0, 0, 0, 0)
            col = over(col, (0, 0, 0), cover(circle(p[0], p[1] - 6, C, C, R_OUT)) * 56 / 255)
            col = over(col, RING, cover(circle(*p, C, C, R_OUT)))
            col = over(col, RING_EDGE, cover(circle(*p, C, C, R_IN + 1)))
            # 안쪽: 위는 밝게 아래는 조금 어둡게 (배지 하이라이트)
            t = (y - (C - R_IN)) / (2 * R_IN)
            base = inner if shade is None else tuple(inner[i] * (1 - t) + shade[i] * t for i in range(3))
            col = over(col, base, cover(circle(*p, C, C, R_IN)))
            if icon is not None:
                d = icon(*p)
                col = over(col, LINE, cover(d - OUTLINE))
                col = over(col, fill, cover(d))
            px.extend([int(round(col[0])), int(round(col[1])), int(round(col[2])), int(round(col[3] * 255))])
    return px


GEAR_FILL = (150, 158, 168)


def main(out_dir):
    items = {
        'ui_badge_gear': render(CREAM, gear, GEAR_FILL),
        'ui_badge_plus': render(GREEN, plus, WHITE, GREEN_DARK),
        'ui_badge_check': render(GREEN, check, WHITE, GREEN_DARK),
        'ui_badge_blank': render(CREAM),
    }
    for name, px in items.items():
        path = os.path.join(out_dir, name + '.png')
        save_png(path, N, N, bytearray(px))
        print(path)


if __name__ == '__main__':
    main(sys.argv[1])
