"""나는 갈매기 4장 (fx_gull_00~03, 256x256, 오른쪽을 본다): 12-13 위에서 본 마름모 몸 → 옆모습으로 다시 그림.
옆으로 날아가는데 늘 위를 보고 있던 것을 고친다. 앉은 갈매기(fx_gull_sit)와 같은 색.

    python Tools/Art/gull_fly_2d.py [저장 폴더]
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

K = 4  # 크게 그려 줄인다
LINE, BODY, SHADE = (104, 70, 42, 255), (250, 246, 234, 255), (226, 220, 206, 255)
WING, WING2, TIP, BEAK = (176, 190, 203, 255), (150, 165, 182, 255), (84, 76, 78, 255), (240, 166, 52, 255)


def curve(pts, n=14):
    """점들을 부드럽게 잇는 닫힌 곡선 (Catmull-Rom)."""
    p = np.array(pts, float)
    out = []
    for i in range(len(p)):
        a, b, c, d = p[i - 1], p[i], p[(i + 1) % len(p)], p[(i + 2) % len(p)]
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return [tuple(q * K) for q in out]


def shape(im, pts, fill, w=3.2):
    q = curve(pts)
    d = ImageDraw.Draw(im)
    d.polygon(q, fill=fill)
    d.line(q + q[:2], fill=LINE, width=round(w * K), joint='curve')


# 날개 끝·가운데 자리 (위 → 중간 → 아래 → 중간). 어깨는 (112~150, 118)
WINGS = [((82, 30), (124, 62)), ((52, 78), (98, 84)), ((76, 186), (108, 158)), ((46, 112), (90, 104))]


def wing(im, tip, mid, fill, dx=0, dy=0):
    t, m = np.array(tip) + (dx, dy), np.array(mid) + (dx, dy)
    s0, s1 = np.array((152, 122)) + (dx, dy), np.array((104, 126)) + (dx, dy)
    n = np.array((-(t - s0)[1], (t - s0)[0]), float)
    n /= np.linalg.norm(n)
    side = 1 if np.dot(s1 - s0, n) > 0 else -1
    back = m + n * side * 20
    shape(im, [s0, m - n * side * 10, t, (t + back) / 2 + n * side * 5, back, s1], fill)
    # 날개 끝 진한 깃
    mask = Image.new('L', im.size, 0)
    ImageDraw.Draw(mask).polygon(curve([s0, m - n * side * 10, t, (t + back) / 2 + n * side * 5, back, s1]), fill=255)
    cut = Image.new('L', im.size, 0)
    r = 24 * K
    ImageDraw.Draw(cut).ellipse([t[0] * K - r, t[1] * K - r, t[0] * K + r, t[1] * K + r], fill=255)
    m2 = Image.fromarray(np.minimum(np.array(mask.filter(ImageFilter.MinFilter(9))), np.array(cut)))
    im.paste(Image.new('RGBA', im.size, TIP), (0, 0), m2)


def frame(i):
    im = Image.new('RGBA', (256 * K, 256 * K), (0, 0, 0, 0))
    up = (0, 2, 5, 2)[i]  # 날개를 내리면 몸이 살짝 올라간다
    tip, mid = WINGS[i]
    wing(im, tip, mid, WING2, 16, -6 - up)  # 먼 쪽 날개
    shape(im, [(70, 132 - up), (30, 124 - up), (24, 134 - up), (32, 146 - up), (74, 144 - up)], TIP)  # 꼬리
    shape(im, [(212, 112 - up), (238, 118 - up), (212, 124 - up)], BEAK, 2.6)
    shape(im, [(62, 136 - up), (110, 114 - up), (160, 110 - up), (186, 96 - up), (208, 98 - up), (216, 114 - up), (206, 128 - up),
               (184, 136 - up), (150, 152 - up), (104, 154 - up)], BODY)
    d = ImageDraw.Draw(im)
    d.line([(x * K, (y - up) * K) for x, y in ((92, 147), (116, 149), (146, 146), (170, 137))], fill=SHADE, width=5 * K, joint='curve')
    d.ellipse([197 * K, (107 - up) * K, 203 * K, (114 - up) * K], fill=(60, 44, 36, 255))
    wing(im, tip, mid, WING, 0, -up)
    # 크레용 결 (4장 같은 씨앗 → 프레임마다 지글거리지 않는다)
    im = im.resize((256, 256), Image.LANCZOS)
    a = np.array(im).astype(float)
    g = np.random.default_rng(7).normal(0, 1, (256, 256))
    g = np.array(Image.fromarray((g * 40 + 128).clip(0, 255).astype('uint8')).filter(ImageFilter.GaussianBlur(0.8))).astype(float) - 128
    a[..., :3] = (a[..., :3] + g[..., None] * 0.35).clip(0, 255)
    return Image.fromarray(a.astype('uint8'))


if __name__ == '__main__':
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / 'Assets/CatMergeTown/Art/Effects'
    for i in range(4):
        frame(i).save(out / f'fx_gull_{i:02d}.png')
