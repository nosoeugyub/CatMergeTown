"""T-040: 증강 effect_type 아이콘 9종 + 갈래별 카드 틀 3종 (효율 초록 · 속도 파랑 · 수익 노랑)."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import art_lib as A  # noqa: E402
from art_lib import R, cone, cube, cyl, sparkle, sphere, torus  # noqa: E402

A.P.update({
    "g_eff": (0.56, 0.84, 0.56), "g_spd": (0.56, 0.76, 0.98), "g_inc": (1.0, 0.84, 0.40),
    "coin": (1.0, 0.80, 0.30), "bag": (0.86, 0.66, 0.42), "paper": (1.0, 0.99, 0.95), "clover": (0.50, 0.80, 0.46),
    "clock": (0.98, 0.98, 1.0), "ink": (0.40, 0.30, 0.28),
})


def arrow(key, loc, up=True, s=1.0):
    z = 1 if up else -1
    cube(key, (loc[0], loc[1], loc[2]), (0.22 * s, 0.22 * s, 0.6 * s), bevel=0.05 * s)
    cone(key, (loc[0], loc[1], loc[2] + z * 0.45 * s), 0.32 * s, 0, 0.4 * s, rot=(0 if up else 180, 0, 0), v=4)


def bonus_output():
    A.basket("wood_light")
    A.apple((0, 0, 0.5), 0.35)
    arrow("g_eff", (0.95, -0.2, 0.7))
    sparkle((-0.8, -0.3, 1.0))


def extra_recipe():
    A.apple((-0.75, 0, 0), 0.45)
    A.loaf((0.8, 0, -0.1), 0.42)
    cube("g_eff", (0, -0.1, 0), (0.5, 0.15, 0.14), bevel=0.04)
    cube("g_eff", (0, -0.1, 0), (0.14, 0.15, 0.5), bevel=0.04)


def merge_luck():
    for i in range(4):
        a = i * math.pi / 2 + math.pi / 4
        sphere("clover", (math.cos(a) * 0.38, 0, math.sin(a) * 0.38 + 0.2), 0.36, (1, 0.25, 1))
    cyl("stem", (0.15, 0, -0.45), 0.05, 0.8, rot=(0, 20, 0), v=10, bevel=0)
    sparkle((0.8, -0.2, 0.9))
    sparkle((-0.75, -0.2, -0.2), 0.09)


def order_discount():
    cube("paper", (0, 0, 0), (1.3, 0.08, 1.6), rot=(0, 0, 0), bevel=0.05)
    for z in (0.45, 0.2, -0.05):
        cube("ink", (-0.1, -0.05, z), (0.8, 0.02, 0.07), bevel=0)
    cyl("red", (0.45, -0.1, -0.5), 0.38, 0.1, rot=(90, 0, 0), v=32)
    cube("white", (0.45, -0.17, -0.5), (0.4, 0.04, 0.1), bevel=0)


def return_on_deliver():
    torus("mint", (0, 0, 0), 0.85, 0.11, rot=(90, 0, 0), scale=(1, 1, 1))
    cone("mint", (0.85, 0, 0.25), 0.25, 0, 0.4, rot=(0, 0, 0), v=4)
    cone("mint", (-0.85, 0, -0.25), 0.25, 0, 0.4, rot=(180, 0, 0), v=4)
    cube("wood", (0, 0, 0), (0.55, 0.55, 0.5), bevel=0.05)


def cooldown_down():
    cyl("clock", (0, 0, 0), 0.85, 0.25, rot=(90, 0, 0), v=48)
    torus("g_spd", (0, 0, 0), 0.85, 0.1, rot=(90, 0, 0))
    cube("ink", (0, -0.15, 0.22), (0.07, 0.04, 0.45), bevel=0)
    cube("ink", (0.15, -0.15, 0), (0.35, 0.04, 0.07), rot=(0, 30, 0), bevel=0)
    for i in range(4):
        a = i * math.pi / 2
        sphere("g_spd", (math.cos(a) * 0.62, -0.14, math.sin(a) * 0.62), 0.06)
    arrow("g_spd", (1.05, -0.2, -0.3), up=False, s=0.8)


def capacity_up():
    for i, (x, z) in enumerate(((-0.35, -0.3), (0.35, -0.3), (0, 0.32))):
        cube("wood_light", (x, 0, z), (0.6, 0.6, 0.6), bevel=0.05)
        cube("wood", (x, -0.31, z), (0.62, 0.02, 0.12), bevel=0)
    arrow("g_spd", (0.95, -0.2, 0.3))


def gold_up():
    for i in range(5):
        cyl("coin", (-0.25, 0, -0.5 + i * 0.16), 0.45, 0.14, v=40, bevel=0.03)
    for i in range(3):
        cyl("coin", (0.45, 0.2, -0.5 + i * 0.16), 0.45, 0.14, v=40, bevel=0.03)
    arrow("g_inc", (1.1, -0.2, 0.4))
    sparkle((-0.7, -0.3, 0.6))


def stage_gold_up():
    sphere("bag", (0, 0, 0), 0.85, (1, 1, 0.95))
    cone("bag", (0, 0, 0.85), 0.3, 0.45, 0.4)
    torus("red", (0, 0, 0.72), 0.32, 0.07)
    cyl("coin", (0, -0.86, 0.05), 0.3, 0.1, rot=(90, 0, 0), v=32)
    for x, z in ((-0.9, -0.6), (0.85, -0.65), (0.6, -0.5)):
        cyl("coin", (x, -0.3, z), 0.25, 0.08, rot=(20, 0, 0), v=32)
    sparkle((0.85, -0.3, 0.9))


def card(color):
    cube(color, (0, 0, 0), (1.5, 0.12, 2.1), bevel=0.18, seg=8)
    cube("paper", (0, -0.07, 0.2), (1.25, 0.06, 1.05), bevel=0.1, seg=6)
    cube("paper", (0, -0.07, -0.72), (1.25, 0.06, 0.45), bevel=0.08, seg=6)
    cyl(color, (0, -0.08, 0.98), 0.2, 0.08, rot=(90, 0, 0), v=32)
    sphere("white", (0, -0.13, 0.98), 0.09, (1, 0.4, 1))


ICONS = [
    ("aug_bonus_output", bonus_output), ("aug_extra_recipe", extra_recipe), ("aug_merge_luck", merge_luck),
    ("aug_order_discount", order_discount), ("aug_return_on_deliver", return_on_deliver), ("aug_cooldown_down", cooldown_down),
    ("aug_capacity_up", capacity_up), ("aug_gold_up", gold_up), ("aug_stage_gold_up", stage_gold_up),
]
CARDS = [("card_효율", "g_eff"), ("card_속도", "g_spd"), ("card_수익", "g_inc")]

for name, fn in ICONS:
    A.reset()
    fn()
    A.frame_and_render(name)
for name, col in CARDS:
    A.reset()
    card(col)
    A.frame_and_render(name, direction=(0, -1, 0), margin=1.12)
print("DONE")
