"""T-038·039 UI 요소 + T-041 이펙트 텍스처. 정면 평면, 파스텔, UI 는 9-slice 로 늘려 쓰기 쉬운 단순 형태."""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(__file__))
import art_lib as A  # noqa: E402
from art_lib import cone, cube, cyl, sphere, torus  # noqa: E402

A.P.update({
    "btn_pink": (0.98, 0.58, 0.62), "btn_mint": (0.52, 0.84, 0.72), "btn_gray": (0.80, 0.78, 0.80), "panel": (1.0, 0.96, 0.88),
    "panel_edge": (0.86, 0.66, 0.50), "bar_bg": (0.90, 0.84, 0.78), "energy": (0.56, 0.84, 0.56), "restore": (0.98, 0.70, 0.45),
    "slot": (0.97, 0.90, 0.80), "ink": (0.40, 0.30, 0.28), "coin": (1.0, 0.80, 0.30), "paper": (0.99, 0.93, 0.80),
    "white_hi": (1.0, 1.0, 1.0), "fx_yellow": (1.0, 0.92, 0.55), "fx_pink": (1.0, 0.72, 0.80),
})
FRONT = (0, -1, 0)


def plate(key, w, h, d=0.12, loc=(0, 0, 0), r=0.25):
    """둥근 사각형 판 (정면용). 앞면이 loc[1] 에 오도록 두께를 r 보다 크게 잡아 모서리 둥글기가 잘리지 않게 한다."""
    r = min(r, w / 2 - 0.01, h / 2 - 0.01)
    d = 2 * r + 0.06
    return cube(key, (loc[0], loc[1] + d / 2, loc[2]), (w, d, h), bevel=r, seg=10)


def hilite(w, h, loc=(0, 0, 0)):
    cube("white_hi", (loc[0], loc[1] - 0.07, loc[2] + h * 0.22), (w * 0.82, 0.02, h * 0.18), bevel=min(w, h) * 0.08, seg=6)


def bolt(loc, s=1.0):
    cube("fx_yellow", (loc[0] - 0.04 * s, loc[1], loc[2] + 0.1 * s), (0.12 * s, 0.05, 0.3 * s), rot=(0, -25, 0), bevel=0)
    cube("fx_yellow", (loc[0] + 0.04 * s, loc[1], loc[2] - 0.1 * s), (0.12 * s, 0.05, 0.3 * s), rot=(0, -25, 0), bevel=0)


# ───────── UI ─────────
def btn(color):
    def f():
        plate("panel_edge", 2.2, 0.8, loc=(0, 0.04, -0.06), r=0.36)
        plate(color, 2.1, 0.72, r=0.34)
        hilite(2.1, 0.72)
    return f


def panel():
    plate("panel_edge", 3.0, 3.6, r=0.3)
    plate("panel", 2.8, 3.4, loc=(0, -0.05, 0), r=0.26)


def popup():
    panel()
    plate("btn_pink", 2.0, 0.5, loc=(0, -0.12, 1.75), r=0.22)
    hilite(2.0, 0.5, (0, -0.06, 1.75))


def hud_bar(fill_key, icon):
    def f():
        plate("panel_edge", 2.6, 0.5, loc=(0.2, 0.02, 0), r=0.24)
        plate("bar_bg", 2.45, 0.38, loc=(0.2, -0.04, 0), r=0.18)
        plate(fill_key, 1.6, 0.32, loc=(-0.2, -0.08, 0), r=0.15)
        cyl("panel", (-1.1, -0.14, 0), 0.38, 0.14, rot=(90, 0, 0), v=40)
        torus("panel_edge", (-1.1, -0.2, 0), 0.38, 0.04, rot=(90, 0, 0))
        icon()
    return f


def icon_energy():
    bolt((-1.1, -0.26, 0), 1.0)


def icon_gold():
    cyl("coin", (-1.1, -0.26, 0), 0.22, 0.06, rot=(90, 0, 0), v=32)
    torus("panel_edge", (-1.1, -0.29, 0), 0.15, 0.02, rot=(90, 0, 0))


def icon_restore():
    cube("roof", (-1.1, -0.26, 0.08), (0.36, 0.05, 0.12), bevel=0.02)
    cube("wall", (-1.1, -0.26, -0.08), (0.28, 0.05, 0.22), bevel=0.02)


def slot():
    plate("panel_edge", 1.0, 1.0, r=0.2)
    plate("slot", 0.88, 0.88, loc=(0, -0.05, 0), r=0.17)


def order_card():
    plate("panel_edge", 2.6, 1.4, r=0.25)
    plate("panel", 2.45, 1.26, loc=(0, -0.05, 0), r=0.22)
    cyl("btn_mint", (-0.82, -0.13, 0.1), 0.42, 0.06, rot=(90, 0, 0), v=40)  # 주민 얼굴 자리
    for x in (0.25, 0.95):
        plate("slot", 0.6, 0.6, loc=(x, -0.13, 0.12), r=0.12)
    plate("btn_pink", 1.3, 0.32, loc=(0.6, -0.13, -0.42), r=0.14)


def close_btn():
    cyl("panel_edge", (0, 0.03, 0), 0.62, 0.1, rot=(90, 0, 0), v=48)
    cyl("btn_pink", (0, 0, 0), 0.55, 0.12, rot=(90, 0, 0), v=48)
    for r in (45, -45):
        cube("white_hi", (0, -0.08, 0), (0.6, 0.04, 0.14), rot=(0, r, 0), bevel=0.04)


def badge_timer():
    cyl("panel", (0, 0, 0), 0.6, 0.12, rot=(90, 0, 0), v=48)
    torus("btn_mint", (0, -0.06, 0), 0.6, 0.06, rot=(90, 0, 0))
    cube("ink", (0, -0.08, 0.15), (0.06, 0.02, 0.32), bevel=0)
    cube("ink", (0.1, -0.08, 0), (0.24, 0.02, 0.06), bevel=0)


A.P.update({"roof": (0.94, 0.52, 0.50), "wall": (1.0, 0.94, 0.84)})
UI = [
    ("ui_btn_primary", btn("btn_pink")), ("ui_btn_secondary", btn("btn_mint")), ("ui_btn_disabled", btn("btn_gray")),
    ("ui_panel", panel), ("ui_popup", popup), ("ui_hud_energy", hud_bar("energy", icon_energy)),
    ("ui_hud_gold", hud_bar("coin", icon_gold)), ("ui_hud_restore", hud_bar("restore", icon_restore)),
    ("ui_slot", slot), ("ui_order_card", order_card), ("ui_btn_close", close_btn), ("ui_badge_timer", badge_timer),
]


# ───────── 이펙트 텍스처 (외곽선 없음) ─────────
def star4(key, s=1.0):
    for rot in (0, 90):
        cone(key, (0, 0, 0), 0.22 * s, 0, 2.0 * s, rot=(0, rot, 0), v=4)
        cone(key, (0, 0, 0), 0.22 * s, 0, 2.0 * s, rot=(0, rot + 180, 0), v=4)


def fx_sparkle():
    for rot in (0, 90):
        sphere("fx_yellow", (0, 0, 0), 1.0, (0.16, 0.05, 1.0), rot=(0, rot, 0))
    for rot in (45, -45):
        sphere("fx_yellow", (0, 0.01, 0), 0.5, (0.1, 0.05, 1.0), rot=(0, rot, 0))
    sphere("white_hi", (0, -0.2, 0), 0.25, (1, 0.3, 1))


def fx_star5():
    for i in range(5):
        a = i * 72
        cone("fx_yellow", (math.sin(math.radians(a)) * 0.45, 0, math.cos(math.radians(a)) * 0.45), 0.35, 0, 0.9, rot=(0, a, 0), v=4)
    cyl("fx_yellow", (0, 0, 0), 0.5, 0.1, rot=(90, 0, 0), v=5)


def fx_glow():
    for i, (r, k) in enumerate(((1.0, "fx_yellow"), (0.7, "panel"), (0.4, "white_hi"))):
        cyl(k, (0, -i * 0.02, 0), r, 0.02, rot=(90, 0, 0), v=64, bevel=0)


def fx_poof():
    for (x, z, r) in ((0, 0, 0.6), (-0.6, -0.15, 0.45), (0.6, -0.15, 0.45), (-0.3, 0.35, 0.4), (0.35, 0.35, 0.42)):
        sphere("white_hi", (x, 0, z), r, (1, 0.5, 1))


def fx_heart():
    for s in (-1, 1):
        sphere("fx_pink", (s * 0.3, 0, 0.2), 0.4, (1, 0.4, 1))
    cone("fx_pink", (0, 0, -0.25), 0.6, 0, 0.8, rot=(180, 0, 0), v=4)


def fx_ring():
    torus("fx_yellow", (0, 0, 0), 0.9, 0.06, rot=(90, 0, 0))


def fx_leaf():
    sphere("leaf", (0, 0, 0), 0.5, (0.5, 0.15, 1.0), rot=(0, 30, 0))


FX = [("fx_sparkle", fx_sparkle), ("fx_star", fx_star5), ("fx_glow", fx_glow), ("fx_poof", fx_poof),
      ("fx_heart", fx_heart), ("fx_ring", fx_ring), ("fx_leaf", fx_leaf)]

OUT_UI = os.path.join(A.OUT, "UI")
OUT_FX = os.path.join(A.OUT, "이펙트")
os.makedirs(OUT_UI, exist_ok=True)
os.makedirs(OUT_FX, exist_ok=True)
base = A.OUT
for name, fn in UI:
    A.OUT = OUT_UI
    A.reset()
    fn()
    A.frame_and_render(name, direction=FRONT, margin=1.06, res=512)
for name, fn in FX:
    A.OUT = OUT_FX
    A.reset()
    bpy.context.scene.render.use_freestyle = False
    fn()
    A.frame_and_render(name, direction=FRONT, margin=1.1, res=256)
print("DONE")
