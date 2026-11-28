"""T-037: 로비 지도 배경 + 마을 핀 (완료 / 현재 / 잠김).
콘텐츠 §2-3: 동료 나비가 지도를 펼치고, 카메라가 다음 마을로 이동. 펼친 종이 지도 느낌, 파스텔.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(__file__))
import art_lib as A  # noqa: E402
from art_lib import R, cone, cube, cyl, sphere, torus  # noqa: E402

A.P.update({
    "paper": (0.99, 0.93, 0.80), "paper_edge": (0.93, 0.82, 0.64), "sea_map": (0.66, 0.85, 0.96), "land": (0.76, 0.90, 0.62),
    "land2": (0.86, 0.93, 0.66), "path": (0.80, 0.55, 0.45), "pin_done": (0.56, 0.84, 0.56), "pin_now": (1.0, 0.80, 0.30),
    "pin_lock": (0.78, 0.76, 0.80), "trunk": (0.62, 0.45, 0.32), "canopy": (0.52, 0.80, 0.46), "mountain": (0.80, 0.74, 0.66), "snow": (1.0, 1.0, 1.0),
})
random.seed(7)

# 마을 위치 (지도 좌표): 챕터 1 항구 → 챕터 2 과수원 → 이후 잠긴 마을들
VILLAGES = [(-2.2, -1.1), (-0.6, 0.2), (0.9, -0.5), (2.1, 0.7), (1.0, 1.6)]


def paper_map():
    cube("paper", (0, 0, 0), (6.4, 4.4, 0.06), bevel=0.04)
    cube("paper_edge", (0, 0, -0.04), (6.6, 4.6, 0.05), bevel=0.04)  # 종이 테두리
    # 바다와 육지
    cube("sea_map", (-2.3, -1.35, 0.031), (1.5, 1.3, 0.01), bevel=0.3, seg=6)
    for (x, y, sx, sy, k) in ((-0.9, 0.3, 2.6, 2.0, "land"), (1.4, 0.2, 2.6, 2.6, "land2"), (0.5, -1.2, 1.8, 1.0, "land")):
        sphere(k, (x, y, 0.036), 1.0, (sx / 2, sy / 2, 0.012))
    # 산 (잠긴 지역)
    for (x, y, s) in ((2.3, 1.6, 0.5), (2.8, 1.2, 0.38), (1.8, 1.9, 0.32)):
        cone("mountain", (x, y, 0.03 + s * 0.5), s * 0.8, 0, s)
        cone("snow", (x, y, 0.03 + s * 0.85), s * 0.28, 0, s * 0.3)
    # 점선 길
    pts = VILLAGES
    for (x1, y1), (x2, y2) in zip(pts, pts[1:]):
        d = math.dist((x1, y1), (x2, y2))
        n = int(d / 0.22)
        for i in range(1, n):
            t = i / n
            cyl("path", (x1 + (x2 - x1) * t, y1 + (y2 - y1) * t, 0.045), 0.035, 0.01, v=10, bevel=0)
    # 나침반
    torus("path", (2.75, -1.65, 0.05), 0.3, 0.025)
    cone("red", (2.75, -1.45, 0.06), 0.08, 0, 0.3, rot=(-90, 0, 0), v=4)
    cone("white", (2.75, -1.85, 0.06), 0.08, 0, 0.3, rot=(90, 0, 0), v=4)
    # 작은 랜드마크
    A.loaf((-1.7, -1.35, 0.2), 0.22)
    A.apple((-0.05, 0.25, 0.22), 0.2)
    for (x, y) in ((-0.2, -0.75), (0.2, 1.0), (-1.6, 0.9)):  # 나무
        cyl("trunk", (x, y, 0.15), 0.04, 0.25, v=10, bevel=0)
        sphere("canopy", (x, y, 0.38), 0.18)


def pin(kind, loc=(0, 0, 0), s=1.0):
    key = {"done": "pin_done", "now": "pin_now", "lock": "pin_lock"}[kind]
    cone(key, (loc[0], loc[1], loc[2] + 0.35 * s), 0.18 * s, 0, 0.7 * s, rot=(180, 0, 0), v=24)
    sphere(key, (loc[0], loc[1], loc[2] + 0.8 * s), 0.32 * s)
    sphere("white", (loc[0], loc[1] - 0.22 * s, loc[2] + 0.82 * s), 0.14 * s, (1, 0.5, 1))
    if kind == "lock":
        torus("ink", (loc[0], loc[1] - 0.3 * s, loc[2] + 0.92 * s), 0.07 * s, 0.025 * s, rot=(90, 0, 0))
        cube("ink", (loc[0], loc[1] - 0.3 * s, loc[2] + 0.8 * s), (0.16 * s, 0.05 * s, 0.13 * s), bevel=0.01)
    if kind == "now":
        A.sparkle((loc[0] + 0.4 * s, loc[1] - 0.2, loc[2] + 1.15 * s), 0.12 * s)


A.P["ink"] = (0.40, 0.30, 0.28)

# 지도 배경 (핀 없이 — 핀은 UI 에서 상태에 맞게 올림)
A.reset()
paper_map()
A.frame_and_render("lobby_map", direction=(0, -1.0, 1.15), margin=1.02, res=1024)

# 지도 + 핀 예시 (챕터 1 완료, 챕터 2 현재, 나머지 잠김) — 미리보기용
A.reset()
paper_map()
for i, (x, y) in enumerate(VILLAGES):
    pin("done" if i == 0 else ("now" if i == 1 else "lock"), (x, y, 0.05), 0.8)
A.frame_and_render("lobby_map_example", direction=(0, -1.0, 1.15), margin=1.02, res=1024)

for kind in ("done", "now", "lock"):
    A.reset()
    pin(kind)
    A.frame_and_render(f"pin_{kind}", direction=(-0.2, -1.0, 0.45), margin=1.3, res=256)
print("DONE")
