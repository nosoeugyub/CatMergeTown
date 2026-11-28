"""T-032~034: 주인공 모카(표정 4) + 주민 8명 + 로비 동료 나비(표정 2). 2등신 툰, 파스텔. 콘텐츠 §2-1·2-2."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import art_lib as A  # noqa: E402
from art_lib import R, cone, cube, cyl, sphere, torus  # noqa: E402

A.P.update({
    "eye": (0.22, 0.16, 0.16), "eyehl": (1.0, 1.0, 1.0), "blush": (1.0, 0.66, 0.70), "nose": (0.95, 0.55, 0.60),
    "cat_mocha": (0.86, 0.66, 0.48), "cat_light": (1.0, 0.92, 0.80), "cat_navy": (0.70, 0.72, 0.80),
    "bear": (0.78, 0.58, 0.44), "gull": (0.98, 0.98, 0.98), "beak": (1.0, 0.76, 0.35), "beaver": (0.72, 0.52, 0.38),
    "turtle": (0.66, 0.84, 0.58), "shell": (0.62, 0.50, 0.36), "hedgehog": (0.92, 0.80, 0.66), "spike": (0.62, 0.48, 0.40),
    "rabbit": (1.0, 0.97, 0.96), "squirrel": (0.92, 0.62, 0.40), "goat": (0.97, 0.95, 0.90), "horn": (0.86, 0.80, 0.66),
    "scarf": (0.96, 0.52, 0.52), "bag": (0.74, 0.54, 0.36), "hat_white": (1.0, 1.0, 1.0), "navy": (0.40, 0.48, 0.70),
    "vest": (0.62, 0.72, 0.92), "glasses": (0.45, 0.35, 0.30), "kerchief": (0.98, 0.72, 0.55), "tooth": (1.0, 1.0, 0.98),
})

SPECIES = {  # 머리색, 몸색, 배색
    "cat": ("cat_mocha", "cat_mocha", "cat_light"), "cat2": ("cat_navy", "cat_navy", "cat_light"),
    "bear": ("bear", "bear", "cat_light"), "gull": ("gull", "gull", "gull"), "beaver": ("beaver", "beaver", "cat_light"),
    "turtle": ("turtle", "turtle", "yellow"), "hedgehog": ("hedgehog", "hedgehog", "cat_light"), "rabbit": ("rabbit", "rabbit", "pink"),
    "squirrel": ("squirrel", "squirrel", "cat_light"), "goat": ("goat", "goat", "goat"),
}
HZ = 1.55  # 머리 중심 높이


def face(expr, sp):
    y = -0.83
    # 눈
    for x in (-0.3, 0.3):
        if expr == "웃음":
            for s in (-1, 1):
                cube("eye", (x + s * 0.06, y, HZ + 0.02 + 0.04), (0.14, 0.04, 0.045), rot=(0, s * 35, 0), bevel=0.01)
        elif expr == "놀람":
            sphere("eye", (x, y, HZ + 0.05), 0.13, (1, 0.4, 1.15))
            sphere("eyehl", (x - 0.04, y - 0.05, HZ + 0.11), 0.045, (1, 0.4, 1))
        else:
            sphere("eye", (x, y, HZ + 0.02), 0.1, (1, 0.4, 1.3))
            sphere("eyehl", (x - 0.03, y - 0.04, HZ + 0.08), 0.035, (1, 0.4, 1))
        if expr == "곤란":
            cube("eye", (x, y - 0.02, HZ + 0.24), (0.18, 0.03, 0.035), rot=(0, -20 if x < 0 else 20, 0), bevel=0)
    # 볼
    for x in (-0.48, 0.48):
        sphere("blush", (x, y + 0.08, HZ - 0.14), 0.1, (1, 0.3, 0.6))
    # 코·입
    if sp == "gull":
        cone("beak", (0, y - 0.1, HZ - 0.12), 0.12, 0, 0.3, rot=(90, 0, 0), v=16)
    else:
        sphere("nose", (0, y - 0.03, HZ - 0.09), 0.05, (1.3, 0.6, 0.9))
    my = HZ - 0.24
    if expr == "웃음":
        for i in range(5):
            a = math.pi * (0.15 + 0.7 * i / 4)
            sphere("eye", (math.cos(a) * 0.12, y + 0.02, my + 0.03 - math.sin(a) * 0.08), 0.022)
    elif expr == "놀람":
        sphere("eye", (0, y + 0.02, my - 0.03), 0.06, (1, 0.4, 1.3))
    elif expr == "곤란":
        for i in range(4):
            sphere("eye", (-0.09 + i * 0.06, y + 0.02, my + (0.015 if i % 2 else -0.015)), 0.018)
    else:
        for s in (-1, 1):  # ω 입
            sphere("eye", (s * 0.05, y + 0.02, my), 0.02)
            sphere("eye", (s * 0.025, y + 0.02, my - 0.02), 0.018)
    if sp == "beaver":
        cube("tooth", (0, y - 0.01, my - 0.08), (0.12, 0.03, 0.1), bevel=0.01)


def ears(sp, head):
    if sp in ("cat", "cat2"):
        for s in (-1, 1):
            cone(head, (s * 0.5, 0, HZ + 0.72), 0.25, 0, 0.42, rot=(0, s * 22, 0), v=4)
            cone("pink", (s * 0.5, -0.06, HZ + 0.7), 0.13, 0, 0.26, rot=(0, s * 22, 0), v=4)
    elif sp in ("bear", "beaver"):
        for s in (-1, 1):
            sphere(head, (s * 0.58, 0, HZ + 0.62), 0.22, (1, 0.6, 1))
    elif sp == "rabbit":
        for s in (-1, 1):
            sphere(head, (s * 0.28, 0, HZ + 1.15), 0.2, (0.8, 0.5, 2.4), rot=(0, s * 10, 0))
            sphere("pink", (s * 0.28, -0.07, HZ + 1.12), 0.1, (0.8, 0.3, 2.0), rot=(0, s * 10, 0))
    elif sp == "squirrel":
        for s in (-1, 1):
            cone(head, (s * 0.45, 0, HZ + 0.7), 0.18, 0, 0.36, rot=(0, s * 15, 0), v=16)
    elif sp == "goat":
        for s in (-1, 1):
            cone("horn", (s * 0.35, 0.05, HZ + 0.7), 0.1, 0, 0.45, rot=(-20, s * 25, 0), v=12)
            sphere(head, (s * 0.72, 0, HZ + 0.15), 0.2, (1.4, 0.5, 0.6), rot=(0, s * -25, 0))
    elif sp == "hedgehog":
        for i in range(9):
            a = R(-80 + i * 20)
            cone("spike", (math.sin(a) * 0.75, 0.2, HZ + math.cos(a) * 0.72), 0.14, 0, 0.4, rot=(-20, math.degrees(a), 0), v=6)
    elif sp == "turtle":
        pass


def body(sp):
    head, bodyc, belly = SPECIES[sp]
    sphere(bodyc, (0, 0, 0.55), 0.55, (1, 0.9, 0.95))
    sphere(belly, (0, -0.32, 0.5), 0.36, (1, 0.5, 1))
    for s in (-1, 1):  # 팔·다리
        sphere(bodyc, (s * 0.52, -0.1, 0.62), 0.16, (0.9, 0.9, 1.3), rot=(0, s * -25, 0))
        sphere(bodyc, (s * 0.25, -0.12, 0.08), 0.18, (1, 1.2, 0.7))
    if sp in ("cat", "cat2"):
        torus(bodyc, (0.45, 0.45, 0.5), 0.3, 0.07, rot=(70, 0, 30))
    if sp == "squirrel":
        sphere(bodyc, (0.2, 0.6, 1.1), 0.45, (0.8, 0.6, 1.6), rot=(-25, 0, 0))
    if sp == "beaver":
        sphere("shell", (0, 0.55, 0.15), 0.35, (0.8, 1.2, 0.25), rot=(-30, 0, 0))
    if sp == "turtle":
        sphere("shell", (0, 0.25, 0.65), 0.6, (1.05, 0.8, 1.0))
    if sp == "gull":
        for s in (-1, 1):
            sphere("cat_navy", (s * 0.6, 0.05, 0.65), 0.2, (0.6, 0.9, 1.4), rot=(0, s * -30, 0))
    sphere(head, (0, 0, HZ), 0.82, (1.1, 0.95, 0.92))
    if sp != "gull":
        sphere(belly, (0, -0.5, HZ - 0.18), 0.4, (1.1, 0.5, 0.7))
    ears(sp, head)


def outfit(who):
    if who == "모카":
        torus("scarf", (0, -0.05, 1.0), 0.45, 0.1)
        cube("scarf", (0.2, -0.45, 0.8), (0.18, 0.08, 0.35), rot=(0, 10, 0), bevel=0.04)
        cube("bag", (-0.5, -0.25, 0.4), (0.4, 0.2, 0.35), rot=(0, 0, 20), bevel=0.06)
        cyl("bag", (0, 0, 0.75), 0.04, 1.4, rot=(0, -50, 0), v=8, bevel=0)
        cyl("gold", (-0.5, -0.36, 0.48), 0.07, 0.03, rot=(90, 0, 0), v=16)
    elif who == "보리":
        cyl("hat_white", (0, 0, HZ + 0.78), 0.42, 0.4, v=32, bevel=0.04)
        sphere("hat_white", (0, 0, HZ + 1.05), 0.48, (1, 1, 0.6))
        cube("hat_white", (0, -0.38, 0.5), (0.6, 0.06, 0.6), bevel=0.05)
    elif who == "갈매 선장":
        cyl("navy", (0, 0, HZ + 0.7), 0.55, 0.22, v=32, bevel=0.04)
        cyl("navy", (0, -0.25, HZ + 0.6), 0.6, 0.06, v=32, bevel=0.02)
        sphere("gold", (0, -0.55, HZ + 0.72), 0.08, (1, 0.4, 1))
    elif who == "톱니":
        sphere("yellow", (0, 0, HZ + 0.55), 0.6, (1.1, 1, 0.55))
        cube("wood_dark", (0, -0.1, 0.32), (1.05, 0.9, 0.12), bevel=0.04)
    elif who == "느림보 이장":
        for s in (-1, 1):
            torus("glasses", (s * 0.3, -0.86, HZ + 0.02), 0.13, 0.025, rot=(90, 0, 0))
        cyl("wood_dark", (0.7, -0.2, 0.5), 0.04, 1.2, v=8, bevel=0)
    elif who == "사과 할멈":
        sphere("kerchief", (0, 0.05, HZ + 0.35), 0.75, (1.15, 1, 0.6))
        cube("kerchief", (0, -0.5, HZ - 0.55), (0.25, 0.08, 0.12), bevel=0.03)
        A.apple((0.55, -0.35, 0.55), 0.18)
    elif who == "바늘":
        torus("yellow", (0, -0.05, 1.0), 0.42, 0.05)
        cube("yellow", (-0.15, -0.45, 0.75), (0.08, 0.04, 0.4), bevel=0)
    elif who == "쪽지":
        cyl("navy", (0, 0, HZ + 0.62), 0.42, 0.25, v=32, bevel=0.05)
        cube("bag", (0.5, -0.25, 0.45), (0.4, 0.15, 0.3), rot=(0, 0, -20), bevel=0.05)
        cube("paper", (0.5, -0.35, 0.62), (0.3, 0.05, 0.18), rot=(0, 0, -20), bevel=0.01)
    elif who == "언덕 촌장":
        for s in (-1, 1):
            cube("vest", (s * 0.28, -0.35, 0.6), (0.3, 0.12, 0.6), bevel=0.05)
        sphere("goat", (0, -0.7, HZ - 0.65), 0.15, (0.8, 0.6, 1.6))
    elif who == "나비":
        torus("mint", (0, -0.05, 1.0), 0.45, 0.09)
        cyl("paper", (0.55, -0.3, 0.6), 0.1, 0.7, rot=(0, 20, 0), v=16, bevel=0.02)


A.P.update({"paper": (0.99, 0.93, 0.80)})
CAST = [
    ("PC01_모카", "모카", "cat", ("기본", "웃음", "놀람", "곤란")),
    ("N01_보리", "보리", "bear", ("기본", "웃음")), ("N02_갈매선장", "갈매 선장", "gull", ("기본", "웃음")),
    ("N03_톱니", "톱니", "beaver", ("기본", "웃음")), ("N04_느림보이장", "느림보 이장", "turtle", ("기본", "웃음")),
    ("N05_사과할멈", "사과 할멈", "hedgehog", ("기본", "웃음")), ("N06_바늘", "바늘", "rabbit", ("기본", "웃음")),
    ("N07_쪽지", "쪽지", "squirrel", ("기본", "웃음")), ("N08_언덕촌장", "언덕 촌장", "goat", ("기본", "웃음")),
    ("N09_나비", "나비", "cat2", ("기본", "웃음")),
]
ONLY = os.environ.get("ICON_ONLY", "")
for fname, who, sp, exprs in (CAST if __name__ == "__main__" else []):
    if ONLY and ONLY not in fname:
        continue
    for e in exprs:
        A.reset()
        body(sp)
        face(e, sp)
        outfit(who)
        A.frame_and_render(f"{fname}_{e}", direction=(0.18, -1.0, 0.22), margin=1.1, res=512)
if __name__ == "__main__":
    print("DONE")
