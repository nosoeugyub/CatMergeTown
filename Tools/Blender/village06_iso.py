# 마을 6 반짝 광산 마을 — 복구 오브젝트 10개 (12-13). 마을 5(village05_iso.py)와 같은 방식.
# 설정: 배가 끊겨 멈춘 광산. 입구는 무너진 바위로 막히고 석탄 먼지·거미줄이 앉았다 (1 태풍, 2 산사태, 3 가뭄, 4 안개, 5 모래와 다르게).
# 자리: 섬 안쪽. 북쪽 강 앞에 바위 능선을 새로 세우고 그 앞에 승강기·광산 입구·수정 동굴·등불 갱도를 나란히 놓는다.
import math
import random
import zlib

import bpy
import village01_iso as vi
import village03_iso as v3
import village04_iso as v4
import village05_iso as v5
from mathutils import Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone = v3.box, v3.cyl, v3.ball, v3.cone
Ruin, Home = vi.Ruin, vi.Home
turned, names, tilt = v4.turned, v5.names, v5.tilt


def glow(r, x, y, z, rr):
    """등불 빛: 마을 5 것보다 옅고 가장자리가 부드럽다 (벽 앞에서 동그란 판처럼 보이지 않게)."""
    o = ball(r.nm("Mist"), (x, y, z), rr, "lamp_on", outline=0.0, sub=4)
    m = bpy.data.materials.get("M_mist_soft6")
    if m is None:
        m = v4.mist_mat("lamp_on").copy()
        m.name = "M_mist_soft6"
        ease = next(n for n in m.node_tree.nodes if n.type == "MAP_RANGE")
        ease.inputs["From Min"].default_value, ease.inputs["From Max"].default_value = 0.0, 0.8
        ease.inputs["To Min"].default_value = 0.3
    o.data.materials[0] = m
    for p in o.data.polygons:
        p.use_smooth = True



for _k, _v in {"amber_roof": (0.96, 0.72, 0.32), "amber_dk": (0.72, 0.52, 0.28), "slate_roof": (0.44, 0.47, 0.56), "slate_dk": (0.34, 0.36, 0.42),
               "pine_roof": (0.44, 0.64, 0.46), "pine_dk": (0.32, 0.46, 0.36), "ame_roof": (0.64, 0.50, 0.82), "ame_dk": (0.44, 0.36, 0.56),
               "mine_rock": (0.68, 0.64, 0.64), "mine_rock2": (0.60, 0.56, 0.58), "mine_side": (0.50, 0.46, 0.49), "coal": (0.25, 0.24, 0.27), "coal_dk": (0.17, 0.16, 0.19),
               "dust": (0.50, 0.47, 0.46), "soot_wall": (0.62, 0.58, 0.55), "web": (0.93, 0.93, 0.92), "cr_pink": (0.98, 0.62, 0.78), "cr_vio": (0.70, 0.56, 0.94),
               "cr_sky": (0.52, 0.80, 0.97), "cr_mint": (0.54, 0.90, 0.78), "cr_old": (0.56, 0.54, 0.62), "cave_in": (0.30, 0.22, 0.40), "iron": (0.46, 0.50, 0.56),
               "iron_dk": (0.31, 0.33, 0.39), "rust": (0.62, 0.42, 0.32), "cart_red": (0.88, 0.40, 0.34), "warm_in": (0.98, 0.76, 0.38), "track": (0.62, 0.52, 0.42)}.items():
    C.setdefault(_k, _v)

OBJECTS = ["mine", "rails", "stall", "workshop", "forge", "inn", "cave", "lift", "tunnel", "chief"]
# 광장 중심(SITES V06)에서 평면 거리: a = 화면 오른쪽, b = 화면 위쪽 땅
SPOT = {"lift": (-8.7, 9.4), "mine": (-1.2, 10.9), "cave": (4.8, 10.9), "tunnel": (10.5, 10.4), "workshop": (-6.0, 3.8), "rails": (0.2, 5.3),
        "forge": (7.2, 4.7), "chief": (13.4, 4.5), "stall": (-8.1, -2.6), "inn": (6.1, -1.6)}
SIZE = {"workshop": 1.4, "forge": 1.4, "inn": 1.45, "chief": 1.6}
CLEAR = {"lift": 2.5, "mine": 3.1, "cave": 3.0, "tunnel": 3.0, "workshop": 2.5, "rails": 3.0, "forge": 2.7, "chief": 2.9, "stall": 2.2, "inn": 2.7}
QUEST_Z = {"lift": 4.6, "mine": 4.0, "cave": 3.8, "tunnel": 3.6, "workshop": 3.4, "rails": 1.8, "forge": 3.4, "chief": 4.4, "stall": 2.7, "inn": 3.2}
RESIDENT = {"N42": ("mine", 2.6, -3.2), "N43": ("workshop", -0.9, -2.7), "N44": ("inn", -2.3, -1.6), "N45": ("chief", -1.2, -3.1), "N46": ("rails", -3.1, -1.1),
            "N47": ("stall", 2.1, -0.6), "N48": ("forge", -1.4, -2.7), "N49": ("cave", 1.6, -3.2)}
ROCKS = ("mine_rock", "mine_rock2", "cliff_rock")


# ───────── 공통 부품 (turned 안: x = 화면 오른쪽, -y = 보는 쪽) ─────────

def crag(r, x, y, rr, h, col="mine_rock", top=0.42, rot=0.0, verts=7):
    """각진 바위산: 위가 좁은 일곱모 기둥."""
    cone(r.nm("Crag"), (x, y, h / 2 - 0.04), rr, rr * top, h, col, verts=verts, rot=(0, 0, rot), outline=0.018)


def rock(r, x, y, z, rr, col="mine_rock2", sq=0.82):
    o = ball(r.nm("Rock"), (x, y, z), rr, col, scale=(1.15, 1.0, sq), outline=0.012, sub=1)
    o.rotation_euler = (0, 0, 2.4 * rr + x)


def crystal(r, x, y, z, s, col, lean=0.0, back=0.0):
    """수정 한 개: 여섯모 기둥 + 뾰족한 끝."""
    before = names()
    cone(r.nm("CrB"), (x, y, z + 0.3 * s), 0.13 * s, 0.19 * s, 0.6 * s, col, verts=6, outline=0.01)
    cone(r.nm("CrT"), (x, y, z + 0.76 * s), 0.19 * s, 0.0, 0.34 * s, col, verts=6, outline=0.01)
    box(r.nm("CrH"), (x - 0.05 * s, y - 0.165 * s, z + 0.42 * s), (0.04 * s, 0.02, 0.34 * s), "salt_w", outline=0.0)
    tilt(before, Vector((x, y, z)), (back, lean, 0))


def cluster(r, x, y, z, s, cols, n=5):
    for k in range(n):
        t = (k - (n - 1) / 2) / max(1, (n - 1) / 2)
        f = 1.0 - 0.42 * abs(t)
        crystal(r, x + 0.26 * s * t, y - 0.06 * s * (k % 2), z - 0.04, s * f, cols[k % len(cols)], lean=0.62 * t, back=0.12)


def gem(r, x, y, z, s, col):
    cone(r.nm("GemU"), (x, y, z + 0.05 * s), 0.12 * s, 0.07 * s, 0.08 * s, col, verts=8, outline=0.006)
    cone(r.nm("GemD"), (x, y, z - 0.07 * s), 0.02 * s, 0.12 * s, 0.16 * s, col, verts=8, outline=0.006)


def mine_lamp(r, x, y, z, s=1.0, lit=True):
    """광부 등: 놋쇠 두른 둥근 유리 등."""
    cyl(r.nm("MLb"), (x, y, z - 0.17 * s), 0.14 * s, 0.07 * s, "gold_trim" if lit else "rust", verts=10, outline=0.007)
    cyl(r.nm("MLg"), (x, y, z), 0.115 * s, 0.28 * s, "lamp_on" if lit else "soot_wall", verts=10, outline=0.008)
    cone(r.nm("MLc"), (x, y, z + 0.2 * s), 0.16 * s, 0.05 * s, 0.13 * s, "gold_trim" if lit else "rust", verts=10, outline=0.007)


def coal_heap(r, x, y, s=1.0, n=9):
    for k in range(n):
        t = 2.4 * k
        d = 0.16 * math.sqrt(k) * s
        rock(r, x + math.cos(t) * d * 1.3, y + math.sin(t) * d, 0.1 * s + 0.2 * s * max(0, 1 - k / 5), 0.17 * s, "coal" if k % 3 else "coal_dk")


def soot(r, x, y, spots):
    """바닥에 앉은 석탄 먼지."""
    for dx, dy, rr in spots:
        pts = [(x + dx + math.cos(t) * rr * 1.3 * (1 + 0.1 * math.sin(3 * t)), y + dy + math.sin(t) * rr * 0.85 * (1 + 0.1 * math.cos(4 * t))) for t in [math.tau * i / 24 for i in range(24)]]
        vi.poly(r.nm("Soot"), pts, 0.045, 0.03, "dust", outline=0.0)


def web(r, x, y, z, s=1.0, flip=1):
    """모서리에 친 거미줄 (앞에서 본 부채꼴)."""
    for k in range(4):
        t = math.radians(8 + 25 * k)
        box(r.nm("Web"), (x + flip * math.cos(t) * 0.32 * s, y, z - math.sin(t) * 0.32 * s), (0.64 * s, 0.015, 0.018), "web", rot=(0, t if flip > 0 else -t, 0), outline=0.0)
    for j in (0.28, 0.46, 0.62):
        for k in range(3):
            t = math.radians(20.5 + 25 * k)
            box(r.nm("Web"), (x + flip * math.cos(t) * j * s, y - 0.005, z - math.sin(t) * j * s), (0.42 * j * s, 0.015, 0.016), "web", rot=(0, (t + math.pi / 2) if flip > 0 else -(t + math.pi / 2), 0), outline=0.0)


def rail_line(r, x0, x1, y, st, rng, z=0.06, skip=()):
    """가로로 누운 선로 (침목 + 쇠 두 줄)."""
    n = max(2, int(abs(x1 - x0) / 0.42))
    for k in range(n):
        if k in skip:
            continue
        box(r.nm("Tie"), (x0 + (x1 - x0) * (k + 0.5) / n, y, z), (0.19, 1.06, 0.09), "wood" if st else "gray_wood", rot=(0, 0, 0 if st else rng.uniform(-0.3, 0.3)), outline=0.009)
    if st:
        for sg in (-1, 1):
            box(r.nm("Rail"), ((x0 + x1) / 2, y + sg * 0.36, z + 0.09), (abs(x1 - x0), 0.09, 0.1), "iron", outline=0.009)


def rail_out(r, x, y0, y1, st, rng):
    """동굴에서 앞(-y)으로 나오는 선로."""
    n = max(2, int((y0 - y1) / 0.42))
    for k in range(n):
        if not st and k % 3 == 1:
            continue
        box(r.nm("Tie"), (x, y0 - (y0 - y1) * (k + 0.5) / n, 0.06), (1.06, 0.19, 0.09), "wood" if st else "gray_wood", rot=(0, 0, 0 if st else rng.uniform(-0.3, 0.3)), outline=0.009)
    for sg in (-1, 1):
        box(r.nm("Rail"), (x + sg * 0.36, (y0 + y1) / 2, 0.15), (0.09, y0 - y1, 0.1), "iron" if st else "rust", rot=(0, 0, 0 if st else 0.1 * sg), outline=0.009)


def cart(r, x, y, z, col, fill=None, s=1.0):
    """광차."""
    cone(r.nm("Cart"), (x, y, z + 0.52 * s), 0.52 * s, 0.72 * s, 0.56 * s, col, verts=4, rot=(0, 0, math.radians(45)), outline=0.016)
    cone(r.nm("CartR"), (x, y, z + 0.8 * s), 0.74 * s, 0.76 * s, 0.07 * s, "iron_dk", verts=4, rot=(0, 0, math.radians(45)), outline=0.01)
    box(r.nm("CartB"), (x, y - 0.46 * s, z + 0.5 * s), (0.08 * s, 0.05 * s, 0.5 * s), "iron_dk", rot=(0.22, 0, 0), outline=0.0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cyl(r.nm("Wheel"), (x + sx * 0.34 * s, y + sy * 0.4 * s, z + 0.17 * s), 0.17 * s, 0.09 * s, "iron_dk", verts=14, rot=(math.radians(90), 0, 0), outline=0.009)
            cyl(r.nm("WheelC"), (x + sx * 0.34 * s, y + sy * 0.4 * s - 0.05 * s, z + 0.17 * s), 0.06 * s, 0.05 * s, "gold_trim", verts=8, rot=(math.radians(90), 0, 0), outline=0.0)
    if fill:
        for k in range(9):
            t = 2.4 * k
            d = 0.12 * math.sqrt(k) * s
            if fill == "coal":
                rock(r, x + math.cos(t) * d, y + math.sin(t) * d, z + 0.88 * s, 0.17 * s, "coal")
            else:
                crystal(r, x + math.cos(t) * d, y + math.sin(t) * d, z + 0.74 * s, 0.52 * s, fill[k % len(fill)], lean=0.5 * math.cos(t), back=-0.3 * math.sin(t))


def timber_frame(r, x, y, w, h, st, rng, thick=0.24):
    """갱도 나무 문틀."""
    col = "wood" if st else "gray_wood"
    for sg in (-1, 1):
        box(r.nm("TFp"), (x + sg * w / 2, y, h / 2), (thick, thick, h), col, rot=(0, 0 if st else 0.1 * sg, 0), outline=0.015)
        if st:
            box(r.nm("TFk"), (x + sg * (w / 2 - 0.22), y - 0.02, h - 0.26), (0.12, 0.14, 0.56), "wood_light", rot=(0, sg * 0.78, 0), outline=0.01)
    box(r.nm("TFl"), (x, y - 0.04, h + 0.08 - (0 if st else 0.14)), (w + 0.66, thick + 0.1, thick + 0.04), col, rot=(0, 0 if st else 0.2, 0), outline=0.016)


def hole(r, x, y, w, h, col="hollow"):
    """앞에서 본 둥근 천장 굴."""
    box(r.nm("HoleB"), (x, y, (h - w / 2) / 2), (w, 0.16, h - w / 2), col, outline=0.0)
    cyl(r.nm("HoleT"), (x, y, h - w / 2), w / 2, 0.16, col, verts=26, rot=(math.radians(90), 0, 0), outline=0.0)


def grass_cap(r, x, y, z, rr):
    ball(r.nm("CapLeaf"), (x, y, z), rr, "leaf_mid", scale=(1.25, 1.0, 0.42), outline=0.011)


# ───────── 바위 오브젝트 ─────────

def obj_mine(loc, st, rng):
    """광산 입구: 큰 바위산에 난 나무 문틀 굴, 별 달린 간판, 곡괭이, 선로."""
    x, y = loc
    r = Ruin("Mine%d" % st, loc, 1.0, rng)
    for dx, dy, rr, h, c, t in ((0.0, 0.5, 2.1, 3.5, 0, 0.3), (-1.75, 0.3, 1.35, 2.3, 1, 0.9), (1.8, 0.35, 1.4, 2.5, 1, 0.1), (-0.95, 1.2, 1.2, 2.9, 2, 0.5), (1.0, 1.2, 1.2, 3.0, 0, 0.7)):
        crag(r, x + dx, y + dy, rr, h, ROCKS[c], rot=t)
    for dx, rr in ((-2.5, 0.46), (-1.75, 0.5), (1.85, 0.52), (2.55, 0.44)):
        rock(r, x + dx, y - 1.0, 0.22, rr)
    fy = y - 1.5
    if st:
        box(r.nm("Porch"), (x, fy + 0.36, 1.06), (2.1, 0.7, 2.06), "mine_side", outline=0.012)
        hole(r, x, fy - 0.02, 1.5, 1.9)
        cyl(r.nm("GlowIn"), (x, fy - 0.11, 0.9), 0.36, 0.02, "warm_in", verts=20, rot=(math.radians(90), 0, 0), outline=0.0)
        timber_frame(r, x, fy - 0.16, 1.9, 2.04, 1, rng, 0.27)
        box(r.nm("Sign"), (x, fy - 0.36, 2.56), (1.5, 0.1, 0.56), "wood_light", outline=0.015)
        for sx in (-0.5, 0.5):
            box(r.nm("SignC"), (x + sx, fy - 0.3, 2.28), (0.05, 0.04, 0.16), "iron_dk", outline=0.0)
        for k in range(5):  # 간판 별
            t = math.radians(90 + 72 * k)
            cone(r.nm("Star"), (x + math.cos(t) * 0.1, fy - 0.43, 2.56 + math.sin(t) * 0.1), 0.085, 0.0, 0.2, "gold_trim", verts=4, rot=(0, math.radians(90) - t, 0), outline=0.004)
        ball(r.nm("StarC"), (x, fy - 0.43, 2.56), 0.1, "gold_trim", scale=(1, 0.4, 1), outline=0.0, sub=2)
        for sg in (-1, 1):
            gem(r, x + sg * 0.5, fy - 0.44, 2.58, 1.2, "cr_pink" if sg < 0 else "cr_sky")
            mine_lamp(r, x + sg * 1.2, fy - 0.36, 1.66, 1.35)
        glow(r, x, fy - 0.2, 1.5, 0.42)
        rail_out(r, x, fy - 0.2, fy - 1.5, 1, rng)
        cluster(r, x - 1.85, fy - 0.15, 0.1, 1.15, ("cr_vio", "cr_pink", "cr_sky"))
        cluster(r, x + 1.95, fy - 0.1, 0.1, 1.0, ("cr_mint", "cr_sky", "cr_vio"))
        for sg in (-1, 1):  # 기대 놓은 곡괭이
            before = names()
            px = x + 1.42 + 0.12 * sg
            cyl(r.nm("PkH"), (px, fy - 0.5, 0.52), 0.04, 1.0, "wood_light", verts=8, outline=0.008)
            box(r.nm("PkM"), (px, fy - 0.5, 1.0), (0.62, 0.08, 0.1), "iron", outline=0.009)
            tilt(before, Vector((px, fy - 0.5, 0.0)), (0.1, 0.34 * sg, 0))
        for dx, dy, z, rr in ((-1.75, 0.1, 2.3, 0.62), (1.8, 0.2, 2.5, 0.6), (0.1, 0.5, 3.48, 0.72)):
            grass_cap(r, x + dx, y + dy, z, rr)
        return
    hole(r, x, fy + 0.04, 1.6, 1.8)
    timber_frame(r, x, fy - 0.1, 1.8, 1.9, 0, rng, 0.25)
    for k, (dx, z, rr) in enumerate(((-0.6, 0.3, 0.5), (0.1, 0.34, 0.6), (0.72, 0.26, 0.46), (-0.3, 0.82, 0.44), (0.36, 0.86, 0.42), (0.02, 1.24, 0.34), (-0.95, 0.2, 0.36), (1.1, 0.2, 0.4))):
        rock(r, x + dx, fy - 0.34 - 0.1 * (k % 2), z, rr, ROCKS[k % 2])
    box(r.nm("BoardX"), (x, fy - 0.72, 1.16), (1.9, 0.07, 0.2), "gray_wood", rot=(0, 0.42, 0), outline=0.012)
    box(r.nm("BoardX"), (x, fy - 0.76, 1.1), (1.9, 0.07, 0.2), "old_wood", rot=(0, -0.36, 0), outline=0.012)
    box(r.nm("Sign"), (x - 1.5, fy - 0.8, 0.2), (1.3, 0.1, 0.5), "gray_wood", rot=(-1.1, 0.16, 0.2), outline=0.014)
    web(r, x + 0.86, fy - 0.3, 1.72, 1.1, flip=-1)
    rail_out(r, x + 0.1, fy - 0.8, fy - 1.7, 0, rng)
    coal_heap(r, x + 1.9, fy - 0.5, 1.15)
    soot(r, x, fy - 1.0, ((-0.7, 0, 0.9), (1.3, -0.1, 0.8)))
    for dx, z in ((-1.4, 1.4), (1.5, 1.6)):
        for j in range(3):
            box(r.nm("Crack"), (x + dx + 0.08 * (j % 2), y - 0.94 + 0.16 * j, z - 0.34 * j + 0.34), (0.05, 0.06, 0.38), "hollow", rot=(0, 0.5 * (1 if j % 2 else -1), 0), outline=0.0)


def obj_cave(loc, st, rng):
    """수정 동굴: 자연 굴 속과 바위 위로 수정이 자랐다. 파손은 빛을 잃고 바위에 묻혔다."""
    x, y = loc
    r = Ruin("Cave%d" % st, loc, 1.0, rng)
    for dx, dy, rr, h, c, t in ((-1.2, 0.5, 1.75, 3.0, 1, 0.2), (1.3, 0.6, 1.7, 2.6, 0, 0.6), (0.1, 1.1, 1.6, 3.3, 2, 0.4), (-2.35, 0.1, 0.95, 1.5, 0, 0.1), (2.45, 0.1, 0.95, 1.4, 1, 0.8)):
        crag(r, x + dx, y + dy, rr, h, ROCKS[c], rot=t)
    fy = y - 1.2
    box(r.nm("Mouth"), (x, fy + 0.32, 0.95), (2.1, 0.7, 1.9), "mine_rock", outline=0.0)
    cols = ("cr_vio", "cr_pink", "cr_sky", "cr_mint") if st else ("cr_old", "soot_wall", "cr_old")
    hole(r, x, fy - 0.06, 1.9, 1.84, "cave_in" if st else "hollow")
    for k in range(11):  # 굴 테두리 바위
        t = math.radians(-12 + 20.4 * k)
        rock(r, x + math.cos(t) * 1.14, fy - 0.12, 0.9 + math.sin(t) * 1.08, 0.3 + 0.05 * (k % 3), ROCKS[k % 2], sq=0.95)
    if st:
        ball(r.nm("CaveHi"), (x, fy - 0.1, 0.8), 0.62, "ame_roof", scale=(1, 0.08, 1), outline=0.0, sub=3)
        ball(r.nm("CaveHi"), (x, fy - 0.14, 0.7), 0.36, "cr_vio", scale=(1, 0.08, 1), outline=0.0, sub=3)
        cluster(r, x - 0.55, fy - 0.3, 0.06, 1.15, ("cr_pink", "cr_vio", "cr_sky"))
        cluster(r, x + 0.6, fy - 0.3, 0.06, 1.0, ("cr_mint", "cr_sky", "cr_vio"))
        for k in range(3):  # 천장 수정
            cone(r.nm("CrDn"), (x - 0.42 + 0.42 * k, fy - 0.16, 1.5 + 0.1 * (k % 2)), 0.0, 0.12, 0.42, cols[k], verts=6, outline=0.008)
        cluster(r, x - 2.0, fy - 0.5, 0.06, 1.7, ("cr_vio", "cr_sky", "cr_pink"))
        cluster(r, x + 2.05, fy - 0.45, 0.06, 1.5, ("cr_pink", "cr_vio", "cr_mint"))
        cluster(r, x - 1.15, y - 0.2, 2.6, 1.35, ("cr_sky", "cr_mint", "cr_vio"), 3)
        cluster(r, x + 1.35, y - 0.1, 2.2, 1.2, ("cr_pink", "cr_sky", "cr_vio"), 3)
        cluster(r, x + 0.15, y + 0.7, 3.1, 1.3, ("cr_vio", "cr_pink", "cr_sky"), 3)
        glow_c = ball(r.nm("Mist"), (x, fy - 0.2, 0.9), 1.0, "lamp_on", outline=0.0, sub=4)
        glow_c.data.materials[0] = v4.mist_mat("cr_vio")
        for k in range(6):  # 디딤돌
            cyl(r.nm("StepS"), (x - 0.12 + 0.2 * (k % 2), fy - 0.65 - 0.32 * k * 0.8, 0.05), 0.22, 0.07, "stone", verts=10, outline=0.008)
        for dx, dy, z, rr in ((-2.3, 0.0, 1.5, 0.5), (2.5, 0.1, 1.4, 0.48)):
            grass_cap(r, x + dx, y + dy, z, rr)
        return
    for k, (dx, z, rr) in enumerate(((-0.55, 0.26, 0.5), (0.2, 0.3, 0.56), (0.72, 0.22, 0.4), (-0.15, 0.78, 0.38))):
        rock(r, x + dx, fy - 0.42, z, rr, ROCKS[(k + 1) % 2])
    cluster(r, x - 1.9, fy - 0.45, 0.0, 1.0, cols, 4)
    cluster(r, x + 2.0, fy - 0.4, 0.0, 0.9, cols, 3)
    crystal(r, x + 1.2, fy - 1.0, 0.16, 0.9, "cr_old", lean=1.35)
    crystal(r, x - 0.7, fy - 1.15, 0.14, 0.7, "cr_old", lean=-1.3)
    web(r, x - 0.86, fy - 0.5, 1.6, 1.15)
    web(r, x + 0.9, fy - 0.5, 1.5, 0.8, flip=-1)
    soot(r, x, fy - 0.9, ((0.3, 0, 0.9), (-1.5, 0.1, 0.7)))


def obj_tunnel(loc, st, rng):
    """등불 갱도: 벽돌 아치 굴. 안이 환하고 앞길 양옆에 등이 늘어섰다."""
    x, y = loc
    r = Ruin("Tunnel%d" % st, loc, 1.0, rng)
    for dx, dy, rr, h, c, t in ((0.0, 0.9, 2.2, 3.0, 2, 0.5), (-1.8, 0.6, 1.3, 2.1, 0, 0.2), (1.9, 0.6, 1.35, 2.3, 1, 0.9), (0.9, 1.4, 1.3, 2.9, 0, 0.1)):
        crag(r, x + dx, y + dy, rr, h, ROCKS[c], rot=t)
    fy = y - 1.2
    wall = "brick" if st else "soot_wall"
    box(r.nm("Face"), (x, fy + 0.35, 1.14), (3.1, 0.7, 2.28), wall, outline=0.018)
    box(r.nm("FaceT"), (x - (0 if st else 0.3), fy + 0.33, 2.36), (3.4 if st else 2.6, 0.86, 0.2), "stone" if st else "boulder", rot=(0, 0 if st else 0.05, 0), outline=0.014)
    hole(r, x, fy - 0.03, 1.8, 1.9, "warm_in" if st else "hollow")
    for k in range(9):  # 아치 돌
        if not st and k in (3, 6):
            continue
        t = math.radians(4 + 21.5 * k)
        box(r.nm("Arch"), (x + math.cos(t) * 1.04, fy - 0.1, 1.0 + math.sin(t) * 1.04), (0.3, 0.2, 0.36), "stone" if k % 2 else "shell_w" if st else "boulder", rot=(0, -t, 0), outline=0.01)
    for sg in (-1, 1):
        for k in range(3):
            box(r.nm("Jamb"), (x + sg * 1.04, fy - 0.1, 0.16 + 0.3 * k), (0.32, 0.2, 0.27), "stone" if k % 2 else "shell_w" if st else "boulder", outline=0.01)
        for k in range(3):  # 벽돌 결
            box(r.nm("BrL"), (x + sg * 1.34, fy - 0.01, 0.5 + 0.5 * k), (0.3, 0.03, 0.05), "stone" if st else "dust", outline=0.0)
    if st:
        for k, (w, col) in enumerate(((1.36, "lamp_on"), (0.86, "salt_w"))):  # 안쪽으로 갈수록 밝게
            hole(r, x, fy - 0.06 - 0.03 * k, w, 0.75 * w + 0.5, col)
        for k in range(3):  # 굴 안 갱목
            s = 1.0 - 0.24 * k
            for sg in (-1, 1):
                box(r.nm("In"), (x + sg * 0.74 * s, fy - 0.16, 0.62 * s), (0.09 * s, 0.05, 1.24 * s), "wood", outline=0.006)
            box(r.nm("In"), (x, fy - 0.17, 1.3 * s), (1.6 * s, 0.05, 0.11 * s), "wood", outline=0.006)
        glow(r, x, fy - 0.1, 0.95, 1.3)
        mine_lamp(r, x, fy - 0.36, 2.02, 1.5)
        for sg in (-1, 1):
            for k in range(3):
                px, py = x + sg * (1.42 + 0.16 * k), fy - 0.3 - 0.66 * k
                cyl(r.nm("LPo"), (px, py, 0.62), 0.05, 1.2, "wood_dark", verts=8, outline=0.009)
                box(r.nm("LAr"), (px - sg * 0.1, py, 1.2), (0.34, 0.06, 0.06), "wood_dark", outline=0.007)
                mine_lamp(r, px - sg * 0.2, py - 0.02, 0.98, 1.15)
                glow(r, px - sg * 0.2, py + 0.1, 0.96, 0.36)
        rail_out(r, x, fy - 0.25, fy - 1.9, 1, rng)
        for dx, dy, z, rr in ((-1.8, 0.4, 2.1, 0.6), (1.95, 0.4, 2.3, 0.62), (0.1, 0.7, 3.0, 0.8)):
            grass_cap(r, x + dx, y + dy, z, rr)
        for dx, c in ((-0.9, "flower_yellow"), (0.0, "flower_white"), (0.9, "flower_yellow")):  # 처마 위 꽃
            ball(r.nm("FtLeaf"), (x + dx, fy + 0.2, 2.52), 0.2, "leaf", outline=0.008)
            ball(r.nm("FtFl"), (x + dx, fy + 0.02, 2.62), 0.08, c, outline=0.005, sub=1)
        return
    for k, (dx, z, rr) in enumerate(((-0.5, 0.26, 0.48), (0.2, 0.28, 0.52), (0.66, 0.6, 0.34), (-0.1, 0.72, 0.34))):
        rock(r, x + dx, fy - 0.36, z, rr, ROCKS[k % 2])
    for k in range(8):
        box(r.nm("FBrick"), (x + rng.uniform(-1.9, 1.9), fy - rng.uniform(0.5, 1.5), 0.12), (0.32, 0.2, 0.18), "soot_wall" if k % 2 else "boulder", rot=(rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), rng.uniform(0, 3)), outline=0.01)
    for sg, k, l1 in ((-1, 0, 0.3), (1, 0, 0.0), (1, 2, -0.5)):
        px, py = x + sg * (1.5 + 0.16 * k), fy - 0.3 - 0.6 * k
        cyl(r.nm("LPo"), (px, py, 0.5), 0.05, 1.0, "gray_wood", verts=8, rot=(0.1, l1, 0), outline=0.009)
        mine_lamp(r, px + l1, py - 0.3, 0.22, 1.1, lit=False)
    web(r, x - 0.8, fy - 0.2, 1.62, 1.2)
    rail_out(r, x, fy - 0.7, fy - 1.8, 0, rng)
    coal_heap(r, x - 1.5, fy - 1.1, 0.9)
    soot(r, x, fy - 1.1, ((0.6, 0, 1.0), (-1.0, 0.2, 0.7)))


def obj_lift(loc, st, rng):
    """승강기: 나무 탑 꼭대기에 큰 도르래, 등 달린 승강 칸, 옆에 감는 기계."""
    x, y = loc
    r = Ruin("Lift%d" % st, loc, 1.0, rng)
    cyl(r.nm("Pad"), (x, y, 0.07), 1.75, 0.14, "stone" if st else "boulder", verts=10, outline=0.014)
    box(r.nm("Shaft"), (x, y, 0.16), (1.5, 1.2, 0.06), "hollow", outline=0.0)
    wood, dark = ("wood_light", "wood") if st else ("gray_wood", "old_wood")
    H = 3.9 if st else 2.1

    def leg(sx, sy, h, a):
        o = box(r.nm("Leg"), (x + sx * (0.98 - 0.1 * h), y + sy * (0.82 - 0.08 * h), h / 2 + 0.1), (0.19, 0.19, h), wood, rot=(a * sy, -a * sx, 0), outline=0.014)
        return o
    for sx in (-1, 1):
        for sy in (-1, 1):
            leg(sx, sy, H if st else (2.3, 1.2, 1.7, 0.8)[(sx + 1) + (sy + 1) // 2], 0.1)
    if st:
        for zz, w in ((1.3, 1.66), (2.55, 1.4)):
            for sy in (-1, 1):
                box(r.nm("Cross"), (x, y + sy * (0.8 - 0.08 * zz), zz), (w, 0.12, 0.14), dark, outline=0.011)
        for k, (zz, sg) in enumerate(((1.92, 1), (1.92, -1), (3.2, 1), (3.2, -1))):
            box(r.nm("Brace"), (x, y - 0.66 + 0.1 * (zz - 1.9), zz), (1.75 - 0.2 * (k // 2), 0.07, 0.1), dark, rot=(0, 0.72 * sg, 0), outline=0.009)
        box(r.nm("Top"), (x, y, H + 0.16), (1.5, 1.3, 0.16), dark, outline=0.014)
        for sx in (-1, 1):
            box(r.nm("WhP"), (x + sx * 0.0, y + sx * 0.2, H + 0.66), (0.16, 0.1, 0.9), wood, outline=0.01)
        cyl(r.nm("Pul"), (x, y, H + 1.0), 0.62, 0.15, "cart_red", verts=28, rot=(math.radians(90), 0, 0), outline=0.016)
        cyl(r.nm("PulIn"), (x, y - 0.06, H + 1.0), 0.46, 0.12, "shell_w", verts=28, rot=(math.radians(90), 0, 0), outline=0.008)
        for k in range(3):
            box(r.nm("Spoke"), (x, y - 0.14, H + 1.0), (0.9, 0.05, 0.08), "cart_red", rot=(0, math.radians(60 * k), 0), outline=0.006)
        cyl(r.nm("Hub"), (x, y - 0.18, H + 1.0), 0.12, 0.12, "gold_trim", verts=12, rot=(math.radians(90), 0, 0), outline=0.008)
        cyl(r.nm("Rope"), (x, y - 0.1, 2.9), 0.035, 2.2, "rope", verts=8, outline=0.006)
        box(r.nm("Cage"), (x, y - 0.1, 0.36), (1.1, 0.86, 0.12), dark, outline=0.012)  # 승강 칸
        for sx in (-1, 1):
            for sy in (-1, 1):
                cyl(r.nm("CagP"), (x + sx * 0.48, y - 0.1 + sy * 0.36, 1.0), 0.045, 1.3, "iron", verts=8, outline=0.008)
        box(r.nm("CagR"), (x, y - 0.5, 0.82), (0.98, 0.05, 0.07), "iron", outline=0.006)
        cone(r.nm("CagT"), (x, y - 0.1, 1.84), 0.84, 0.16, 0.4, "pine_roof", verts=4, rot=(0, 0, math.radians(45)), outline=0.014)
        mine_lamp(r, x, y - 0.5, 1.34, 1.15)
        glow(r, x, y - 0.4, 1.3, 0.5)
        for k in range(4):  # 칸 안 유리·수정 상자
            crystal(r, x - 0.3 + 0.2 * k, y - 0.2, 0.42, 0.5, ("cr_pink", "cr_sky", "cr_vio", "cr_mint")[k], lean=0.2 * (k - 1.5))
        wx, wy = x + 1.75, y - 0.7  # 감는 기계
        box(r.nm("WinB"), (wx, wy, 0.16), (1.0, 0.8, 0.2), dark, outline=0.011)
        for sx in (-1, 1):
            box(r.nm("WinP"), (wx + sx * 0.38, wy, 0.5), (0.1, 0.5, 0.6), wood, outline=0.01)
        cyl(r.nm("WinD"), (wx, wy, 0.62), 0.25, 0.64, "rope", verts=16, rot=(0, math.radians(90), 0), outline=0.012)
        cyl(r.nm("WinH"), (wx + 0.5, wy, 0.62), 0.26, 0.06, "iron", verts=16, rot=(0, math.radians(90), 0), outline=0.009)
        for k in range(5):
            t = k / 4
            cone(r.nm("Pen"), (x - 0.66 + 1.32 * t, y - 0.76, H - 0.02 - 0.12 * math.sin(math.pi * t)), 0.1, 0.0, 0.2, ("gl_amber", "cr_pink", "cr_sky")[k % 3], verts=3, rot=(math.radians(180), 0, 0), outline=0.006)
        return
    box(r.nm("Cross"), (x - 0.3, y - 0.7, 1.16), (1.5, 0.12, 0.14), dark, rot=(0, 0.28, 0), outline=0.011)
    box(r.nm("Brace"), (x + 0.2, y - 0.74, 0.7), (1.5, 0.08, 0.1), dark, rot=(0, -0.6, 0), outline=0.009)
    before = names()  # 떨어진 도르래
    px, py = x + 1.5, y - 1.15
    cyl(r.nm("Pul"), (px, py, 0.5), 0.62, 0.15, "rust", verts=28, rot=(math.radians(90), 0, 0), outline=0.016)
    cyl(r.nm("PulIn"), (px, py - 0.06, 0.5), 0.46, 0.12, "soot_wall", verts=28, rot=(math.radians(90), 0, 0), outline=0.008)
    for k in range(2):
        box(r.nm("Spoke"), (px, py - 0.14, 0.5), (0.9, 0.05, 0.08), "rust", rot=(0, math.radians(70 * k + 10), 0), outline=0.006)
    tilt(before, Vector((px, py, 0.1)), (-0.75, 0.2, 0.3))
    before = names()
    box(r.nm("Cage"), (x - 0.1, y - 0.2, 0.36), (1.1, 0.86, 0.1), dark, outline=0.012)
    for sx, sy in ((-1, -1), (1, -1), (-1, 1)):
        cyl(r.nm("CagP"), (x - 0.1 + sx * 0.48, y - 0.2 + sy * 0.36, 0.86), 0.045, 1.0, "rust", verts=8, outline=0.008)
    cone(r.nm("CagT"), (x - 0.1, y - 0.2, 1.48), 0.84, 0.16, 0.36, "pine_dk", verts=4, rot=(0.2, 0.2, math.radians(45)), outline=0.014)
    tilt(before, Vector((x, y, 0.2)), (0.1, -0.3, 0.12))
    for k, (dx, dy, t) in enumerate(((-1.5, -1.1, 0.5), (0.2, -1.55, -0.2), (-1.9, 0.1, 1.2))):
        box(r.nm("FBeam"), (x + dx, y + dy, 0.12), (1.5, 0.18, 0.17), wood, rot=(0.1, 0.06, t), outline=0.013)
    for k in range(9):  # 풀린 밧줄
        t = 0.7 * k
        ball(r.nm("RopeO"), (x + 0.4 + 0.1 * k, y - 1.5 + 0.12 * math.sin(t * 1.6), 0.07), 0.055, "rope", scale=(1.6, 1, 0.8), outline=0.005, sub=1)
    web(r, x - 0.66, y - 0.82, 1.1, 0.9)
    coal_heap(r, x - 1.5, y + 0.5, 0.9)
    soot(r, x, y - 1.2, ((0.0, 0, 1.2),))


def obj_rails(loc, st, rng):
    """광차 선로: 가로 선로 위 수정 실은 빨간 광차, 신호등과 갈림 손잡이."""
    x, y = loc
    r = Ruin("Rails%d" % st, loc, 1.0, rng)
    pts = [(x + math.cos(t) * 3.2 * (1 + 0.03 * math.sin(5 * t)), y + math.sin(t) * 0.98 * (1 + 0.05 * math.cos(6 * t))) for t in [math.tau * i / 44 for i in range(44)]]
    vi.poly(r.nm("Bed"), pts, 0.035, 0.03, "track" if st else "dust", outline=0.008)
    for k in range(20):
        t = rng.uniform(0, math.tau)
        ball(r.nm("Grv"), (x + math.cos(t) * 2.9, y + math.sin(t) * 0.82, 0.05), rng.uniform(0.05, 0.09), "stone" if k % 2 else "mine_rock2", scale=(1.2, 1, 0.6), outline=0.005, sub=1)
    if st:
        rail_line(r, x - 2.8, x + 2.8, y, 1, rng)
        for sg in (-1, 1):  # 멈춤틀
            box(r.nm("Bump"), (x + sg * 2.86, y, 0.4), (0.14, 1.0, 0.2), "cart_red", outline=0.012)
            for sy in (-1, 1):
                box(r.nm("BumpP"), (x + sg * 2.86, y + sy * 0.36, 0.22), (0.12, 0.12, 0.4), "wood_dark", outline=0.009)
        cart(r, x - 0.55, y, 0.14, "cart_red", ("cr_pink", "cr_sky", "cr_vio", "cr_mint"), 1.12)
        cart(r, x + 1.05, y, 0.14, "cr_sky", ("gl_amber", "cr_mint", "cr_pink"), 0.95)
        box(r.nm("Link"), (x + 0.28, y, 0.44), (0.4, 0.07, 0.07), "iron_dk", outline=0.006)
        cyl(r.nm("SgP"), (x - 2.2, y + 0.82, 0.95), 0.055, 1.8, "iron_dk", verts=8, outline=0.009)  # 신호등
        box(r.nm("SgB"), (x - 2.2, y + 0.78, 1.76), (0.36, 0.2, 0.7), "iron_dk", outline=0.013)
        ball(r.nm("SgG"), (x - 2.2, y + 0.66, 1.6), 0.12, "cr_mint", outline=0.006, sub=2)
        ball(r.nm("SgR"), (x - 2.2, y + 0.66, 1.92), 0.12, "cart_red", outline=0.006, sub=2)
        box(r.nm("LvB"), (x + 2.2, y - 0.86, 0.12), (0.4, 0.3, 0.2), "iron_dk", outline=0.01)  # 손잡이
        cyl(r.nm("LvP"), (x + 2.28, y - 0.86, 0.48), 0.04, 0.7, "iron", verts=8, rot=(0, 0.3, 0), outline=0.007)
        ball(r.nm("LvK"), (x + 2.39, y - 0.86, 0.84), 0.1, "cart_red", outline=0.008, sub=2)
        for dx, dy, c in ((-1.6, -0.95, "flower_white"), (0.6, -1.0, "flower_yellow"), (1.4, 0.98, "flower_pink")):
            ball(r.nm("RLeaf"), (x + dx, y + dy, 0.12), 0.18, "leaf", scale=(1.3, 1, 0.7), outline=0.008)
            for k in range(3):
                ball(r.nm("RFl"), (x + dx - 0.12 + 0.12 * k, y + dy - 0.1, 0.24), 0.07, c, outline=0.005, sub=1)
        return
    rail_line(r, x - 2.8, x + 2.8, y, 0, rng, skip=(3, 4, 8, 11))
    for dx, dy, L, t, up in ((-1.7, 0.36, 2.0, 0.05, 0.0), (-1.8, -0.36, 1.7, -0.1, 0.05), (1.5, 0.4, 2.0, 0.16, -0.22), (1.7, -0.34, 1.5, -0.06, 0.1), (0.1, -0.95, 1.4, 0.5, 0.0)):  # 휜 레일
        box(r.nm("Rail"), (x + dx, y + dy, 0.17), (L, 0.09, 0.1), "rust", rot=(0, up, t), outline=0.009)
    before = names()
    cart(r, x + 0.3, y + 0.05, 0.0, "rust", None, 1.1)
    tilt(before, Vector((x + 0.3, y, 0.3)), (0.0, 1.25, 0.25))
    coal_heap(r, x + 1.5, y - 0.35, 1.25, 12)
    cyl(r.nm("SgP"), (x - 2.0, y + 0.8, 0.5), 0.055, 1.1, "iron_dk", verts=8, rot=(0.1, -0.5, 0), outline=0.009)
    box(r.nm("SgB"), (x - 2.42, y + 0.74, 1.06), (0.36, 0.2, 0.7), "iron_dk", rot=(0, -0.5, 0), outline=0.013)
    for zz in (-0.14, 0.14):
        ball(r.nm("SgO"), (x - 2.42 - zz * 0.5, y + 0.62, 1.06 + zz), 0.11, "hollow", outline=0.0, sub=2)
    for dx, dy, rr in ((-0.9, -0.2, 0.36), (2.5, 0.5, 0.3), (-2.6, -0.5, 0.26)):
        rock(r, x + dx, y + dy, 0.2, rr)


def obj_stall(loc, st, rng):
    """유리알 가게: 분홍·노랑 줄무늬 천막 수레, 큰 유리알 병과 구슬 발."""
    x, y = loc
    r = Ruin("Beads%d" % st, loc, 1.0, rng)
    cyl(r.nm("Mat"), (x, y, 0.04), 1.7, 0.05, "track" if st else "dust", verts=26, outline=0.01)
    gl = ("cr_pink", "cr_sky", "gl_amber", "cr_mint", "cr_vio")
    if st:
        box(r.nm("Wagon"), (x, y, 0.66), (2.1, 0.92, 0.56), "ame_roof", outline=0.016)
        box(r.nm("WagT"), (x, y - 0.04, 0.98), (2.3, 1.1, 0.09), "wood_light", outline=0.012)
        box(r.nm("WagL"), (x, y - 0.48, 0.46), (2.14, 0.04, 0.08), "gold_trim", outline=0.0)
        for k in range(5):
            ball(r.nm("WagD"), (x - 0.8 + 0.4 * k, y - 0.48, 0.7), 0.1, gl[k], outline=0.006, sub=2)
        for sx in (-1, 1):  # 바퀴
            cyl(r.nm("WW"), (x + sx * 0.72, y - 0.56, 0.34), 0.35, 0.09, "wood", verts=20, rot=(math.radians(90), 0, 0), outline=0.013)
            cyl(r.nm("WWi"), (x + sx * 0.72, y - 0.59, 0.34), 0.24, 0.08, "wood_light", verts=20, rot=(math.radians(90), 0, 0), outline=0.0)
            for k in range(2):
                box(r.nm("WWs"), (x + sx * 0.72, y - 0.64, 0.34), (0.5, 0.03, 0.06), "wood", rot=(0, math.radians(45 + 90 * k), 0), outline=0.0)
            cyl(r.nm("WWh"), (x + sx * 0.72, y - 0.66, 0.34), 0.08, 0.07, "gold_trim", verts=10, rot=(math.radians(90), 0, 0), outline=0.005)
            for sy in (-0.44, 0.44):
                cyl(r.nm("SP"), (x + sx * 1.02, y + sy, 1.56), 0.05, 1.2, "shell_w", verts=8, outline=0.009)
        for k in range(7):  # 천막
            cxx = x - 1.14 + 0.38 * k
            col = "cr_pink" if k % 2 == 0 else "shell_w"
            box(r.nm("Aw"), (cxx, y, 2.28), (0.385, 1.4, 0.07), col, rot=(0.34, 0, 0), outline=0.011)
            ball(r.nm("AwF"), (cxx, y - 0.67, 2.01), 0.19, col, scale=(1, 0.3, 0.9), outline=0.009, sub=2)
        for sx in (-1, 1):  # 구슬 발
            for j in range(3):
                for k in range(4):
                    ball(r.nm("Bead"), (x + sx * (0.94 - 0.13 * j), y - 0.62, 1.78 - 0.13 * k), 0.052, gl[(k + j) % 5], outline=0.004, sub=2)
        ball(r.nm("Jar"), (x, y - 0.2, 1.38), 0.36, "glass", outline=0.013, sub=3)  # 큰 유리알 병
        cyl(r.nm("JarL"), (x, y - 0.2, 1.75), 0.2, 0.09, "gold_trim", verts=14, outline=0.009)
        for k in range(12):
            t = math.radians(205 + 130 * (k % 6) / 5)
            rr = 0.24 if k < 6 else 0.12
            ball(r.nm("JarB"), (x + math.cos(t) * rr, y - 0.54 + 0.02 * (k // 6), 1.36 + math.sin(t) * rr * 0.9 + 0.05 * (k // 6)), 0.075, gl[k % 5], outline=0.004, sub=2)
        for k, dx in enumerate((-0.72, 0.62)):  # 낱알 접시
            cone(r.nm("Dish"), (x + dx, y - 0.26, 1.08), 0.14, 0.24, 0.12, "shell_w", verts=14, outline=0.008)
            for j in range(5):
                t = math.tau * j / 5
                ball(r.nm("DishB"), (x + dx + math.cos(t) * 0.11, y - 0.28 + math.sin(t) * 0.08, 1.18), 0.085, gl[(j + k) % 5], outline=0.004, sub=2)
        ball(r.nm("TopB"), (x, y + 0.3, 2.82), 0.28, "cr_sky", outline=0.012, sub=3)
        ball(r.nm("TopH"), (x - 0.08, y + 0.06, 2.92), 0.07, "salt_w", scale=(1, 0.5, 1), outline=0.0, sub=2)
        return
    before = names()
    box(r.nm("Wagon"), (x, y, 0.5), (2.0, 0.9, 0.5), "ame_dk", outline=0.016)
    box(r.nm("WagT"), (x + 0.1, y - 0.04, 0.8), (1.8, 1.0, 0.08), "gray_wood", outline=0.012)
    for sx in (-1, 1):
        cyl(r.nm("SP"), (x + sx * 0.95, y + 0.4, 1.16), 0.05, 0.9 if sx < 0 else 0.5, "gray_wood", verts=8, outline=0.009)
    tilt(before, Vector((x - 0.8, y, 0.2)), (0.04, 0.24, 0.1))
    cyl(r.nm("WW"), (x - 0.72, y - 0.6, 0.34), 0.35, 0.09, "gray_wood", verts=20, rot=(math.radians(90), 0, 0), outline=0.013)
    cyl(r.nm("WWh"), (x - 0.72, y - 0.66, 0.34), 0.08, 0.07, "rust", verts=10, rot=(math.radians(90), 0, 0), outline=0.005)
    cyl(r.nm("WW"), (x + 1.3, y - 0.95, 0.1), 0.35, 0.09, "gray_wood", verts=20, rot=(0.2, 0.1, 0), outline=0.013)
    for k in range(5):  # 내려앉은 천막
        box(r.nm("Aw"), (x - 0.7 + 0.37 * k, y + 0.22, 1.24 - 0.2 * k), (0.385, 1.15, 0.06), "cart_red" if k % 2 == 0 else "soot_wall", rot=(0.36, 0.48, 0.06), outline=0.011)
    for k in range(13):  # 쏟아진 유리알
        ball(r.nm("Spill"), (x + rng.uniform(-1.3, 1.1), y - rng.uniform(0.8, 1.45), 0.11), 0.085, gl[k % 5] if k % 3 == 0 else "cr_old", outline=0.005, sub=2)
    web(r, x - 0.95, y - 0.5, 1.5, 0.7)
    coal_heap(r, x + 1.1, y + 0.7, 0.8)
    soot(r, x, y, ((0.2, -1.0, 0.8),))


# ───────── 집 4채 ─────────

def ruin_dust(r, spots):
    for lx, ly, s in spots:
        p = r.q(lx, ly, 0)
        coal_heap(r, p[0], p[1], s)


def obj_workshop(loc, st, rng):
    """등불 공방: 호박색 지붕 위 커다란 등, 오른쪽에 등을 건 걸이와 작업대."""
    s = SIZE["workshop"]
    if st:
        h = Home("WorkNew", loc, s, "wall_cream", "amber_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        p = q(-0.22, -0.36, h.top + 0.36)
        cyl(r.nm("BLb"), (p[0], p[1], p[2] + 0.08), 0.42, 0.2, "iron_dk", verts=8, outline=0.013)
        cyl(r.nm("BLg"), (p[0], p[1], p[2] + 0.52), 0.34, 0.7, "lamp_on", verts=8, outline=0.013)
        for k in range(8):
            t = math.tau * (k + 0.5) / 8
            cyl(r.nm("BLp"), (p[0] + math.cos(t) * 0.35, p[1] + math.sin(t) * 0.35, p[2] + 0.52), 0.028, 0.72, "iron_dk", verts=6, outline=0.004)
        cone(r.nm("BLc"), (p[0], p[1], p[2] + 1.04), 0.48, 0.09, 0.36, "iron_dk", verts=8, outline=0.013)
        ball(r.nm("BLt"), (p[0], p[1], p[2] + 1.28), 0.1, "gold_trim", outline=0.008, sub=2)
        glow(r, p[0] - 0.5, p[1] + 0.5, p[2] + 0.4, 0.95)
        for sy in (-0.5, 0.45):  # 등 걸이
            b("RkP", 0.86, sy, 0.42, (0.07, 0.07, 1.0), "wood_dark", outline=0.009)
        b("RkT", 0.86, -0.02, 0.92, (0.08, 1.2, 0.08), "wood", outline=0.009)
        for k in range(4):
            p = q(0.88, -0.4 + 0.25 * k, 0.62)
            mine_lamp(r, p[0], p[1], p[2], 1.1)
        for k in range(3):
            p = q(0.98, -0.42 + 0.36 * k, 0.0)
            gem(r, p[0], p[1], 0.26, 1.5, ("cr_pink", "cr_sky", "cr_vio")[k])
        b("Bench", 0.42, -0.86, 0.14, (0.6, 0.3, 0.06), "wood_light", outline=0.01)
        for sx in (0.26, 0.58):
            b("BenL", sx, -0.86, 0.02, (0.05, 0.24, 0.22), "wood_dark", outline=0.006)
        p = q(0.42, -0.88, 0.27)
        mine_lamp(r, p[0], p[1], p[2] + 0.06, 1.1)
        h.pots(("flower_yellow", "flower_white", "flower_yellow"))
        return
    r = Ruin("WorkOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.9), (-0.2, 1.06), (0.1, 0.7), (0.5, 1.0)], color="soot_wall")
    r.wall("left", [(-0.5, 0.3), (0.0, 0.66), (0.5, 0.9)], color="soot_wall")
    r.wall("right", [(-0.5, 0.4), (0.0, 0.5), (0.5, 1.0)], color="soot_wall")
    r.wall("front", [(0.16, 0.4), (0.5, 0.5)], color="soot_wall")
    r.hole_back(0.0, 0.52)
    r.b("RoofSlab", -0.1, 0.24, 1.0, (0.9, 0.6, 0.07), "amber_dk", rot=(0.46, -0.2, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.2, 0.12, (0.6, 0.5, 0.06), "amber_dk", rot=(0.14, 0.5, 0.2), outline=0.016)
    p = r.q(-0.62, -0.9, 0)  # 굴러떨어진 큰 등
    before = names()
    cyl(r.nm("BLb"), (p[0], p[1], 0.2), 0.42, 0.2, "iron_dk", verts=8, outline=0.013)
    cyl(r.nm("BLg"), (p[0], p[1], 0.62), 0.34, 0.66, "soot_wall", verts=8, outline=0.013)
    cone(r.nm("BLc"), (p[0], p[1], 1.1), 0.48, 0.09, 0.34, "iron_dk", verts=8, outline=0.013)
    tilt(before, Vector((p[0], p[1], 0.3)), (1.1, 0.5, 0.2))
    for lx, ly in ((0.34, -0.98), (0.6, -0.84)):
        p = r.q(lx, ly, 0)
        mine_lamp(r, p[0], p[1], 0.24, 1.1, lit=False)
    r.beam((-0.46, 0.3, 0.8), (0.3, -0.4, 0.14), thick=0.08, color="gray_wood")
    r.rubble(7, 5, 4)
    r.weeds(4, 1)
    ruin_dust(r, ((0.1, -0.2, 1.0), (0.78, 0.3, 0.8), (-0.3, 0.2, 0.7)))


def obj_forge(loc, st, rng):
    """대장간: 벽돌 벽에 검은 지붕, 굵은 화덕 굴뚝, 앞마당에 모루와 물통."""
    s = SIZE["forge"]
    if st:
        h = Home("ForgeNew", loc, s, "wall_brick", "slate_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("boulder")
        b("BigChim", 0.28, -0.1, h.top + 0.6, (0.42, 0.4, 0.9), "boulder", outline=0.014)
        b("BigChimCap", 0.28, -0.1, h.top + 1.07, (0.52, 0.5, 0.1), "iron_dk", outline=0.012)
        for k, (dx, dz, rr) in enumerate(((0.0, 1.22, 0.09), (0.06, 1.34, 0.11), (0.14, 1.44, 0.14), (0.25, 1.52, 0.1))):
            ball(r.nm("Smoke"), q(0.28 + dx, -0.1, h.top + dz), rr * s, "smoke", scale=(1.1, 1, 0.85), outline=0.01)
        for k in range(5):  # 문 위 차양
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "cart_red" if k % 2 == 0 else "shell_w", rot=(math.radians(-25), 0, 0), outline=0.01)
        p = q(0.86, -0.1, 0)  # 바깥 화덕
        box(r.nm("Hth"), (p[0], p[1], 0.44), (0.86, 0.96, 0.84), "boulder", outline=0.015)
        box(r.nm("HthT"), (p[0], p[1], 0.9), (0.98, 1.08, 0.12), "stone", outline=0.012)
        box(r.nm("HthI"), (p[0], p[1] - 0.46, 0.42), (0.5, 0.08, 0.5), "hollow", outline=0.008)
        for k in range(3):
            cone(r.nm("Fire"), (p[0] - 0.14 + 0.14 * k, p[1] - 0.52, 0.36 + 0.05 * (k % 2)), 0.1, 0.0, 0.34 + 0.1 * (k % 2), "fire" if k % 2 else "lamp_on", verts=8, outline=0.0)
        for k in range(5):
            ball(r.nm("Ember"), (p[0] - 0.24 + 0.12 * k, p[1] - 0.1, 1.0), 0.1, "fire" if k % 2 else "coal", outline=0.005, sub=1)
        p = q(0.5, -1.02, 0)  # 모루
        cyl(r.nm("AnvS"), (p[0], p[1], 0.22), 0.27, 0.42, "wood", verts=14, outline=0.012)
        box(r.nm("AnvB"), (p[0], p[1], 0.5), (0.28, 0.2, 0.14), "iron_dk", outline=0.009)
        box(r.nm("AnvT"), (p[0], p[1], 0.64), (0.58, 0.28, 0.16), "iron", outline=0.011)
        cone(r.nm("AnvH"), (p[0] + 0.38, p[1], 0.65), 0.11, 0.01, 0.26, "iron", verts=10, rot=(0, math.radians(90), 0), outline=0.008)
        box(r.nm("HamH"), (p[0] - 0.05, p[1], 0.78), (0.22, 0.14, 0.13), "iron_dk", outline=0.008)
        cyl(r.nm("HamP"), (p[0] - 0.26, p[1] - 0.16, 0.78), 0.028, 0.5, "wood_light", verts=8, rot=(math.radians(90), 0, math.radians(-50)), outline=0.005)
        p = q(-0.62, -0.84, 0)  # 물통과 곡괭이
        cyl(r.nm("Brl"), (p[0], p[1], 0.3), 0.25, 0.56, "wood", verts=14, outline=0.012)
        cyl(r.nm("BrlW"), (p[0], p[1], 0.58), 0.2, 0.03, "brine", verts=14, outline=0.0)
        for zz in (0.16, 0.44):
            cyl(r.nm("BrlR"), (p[0], p[1], zz), 0.262, 0.05, "iron_dk", verts=14, outline=0.0)
        return
    r = Ruin("ForgeOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.6), (-0.1, 0.9), (0.2, 0.8), (0.5, 1.1)], color="soot_wall")
    r.wall("left", [(-0.5, 0.5), (0.1, 0.4), (0.5, 0.6)], color="soot_wall")
    r.wall("right", [(-0.5, 0.2), (0.0, 0.5), (0.5, 1.0)], color="soot_wall")
    r.wall("front", [(0.2, 0.5), (0.5, 0.3)], color="soot_wall")
    r.hole_back(0.2, 0.5)
    r.b("RoofSlab", -0.34, 0.16, 0.82, (0.86, 0.6, 0.07), "slate_dk", rot=(0.4, 0.36, 0.08), outline=0.018)
    r.b("RoofSlab", -0.2, -0.82, 0.04, (0.66, 0.44, 0.06), "slate_dk", rot=(0.18, -0.1, 0.4), outline=0.016)
    r.b("Chim", 0.3, 0.2, 0.6, (0.4, 0.38, 1.1), "boulder", rot=(0.05, 0.1, 0), outline=0.014)
    for k in range(6):
        p = r.q(0.4 + 0.1 * k, -0.5 - 0.1 * (k % 3), 0)
        box(r.nm("FBrick"), (p[0], p[1], 0.14), (0.32, 0.24, 0.2), "boulder" if k % 2 else "soot_wall", rot=(rng.uniform(-0.3, 0.3), 0.2, k), outline=0.01)
    p = r.q(0.4, -1.0, 0)  # 넘어진 모루
    before = names()
    box(r.nm("AnvB"), (p[0], p[1], 0.3), (0.28, 0.2, 0.14), "rust", outline=0.009)
    box(r.nm("AnvT"), (p[0], p[1], 0.44), (0.58, 0.28, 0.16), "rust", outline=0.011)
    tilt(before, Vector((p[0], p[1], 0.2)), (0.9, 0.4, 0.4))
    r.beam((-0.3, -0.46, 0.1), (0.4, 0.1, 0.66), thick=0.08, color="gray_wood")
    r.rubble(6, 6, 4)
    r.weeds(4, 1)
    ruin_dust(r, ((0.86, 0.0, 1.5), (-0.2, 0.0, 0.8), (-0.6, -0.8, 0.7)))


def obj_inn(loc, st, rng):
    """광부 여관: 솔잎색 지붕에 다락창, 달 간판, 바깥 식탁과 김 나는 잔."""
    s = SIZE["inn"]
    if st:
        h = Home("InnNew", loc, s, "wall_butter", "pine_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("boulder")
        h.dormer(-0.2, "wall_butter", 0.42)
        p = q(-0.58, -0.72, 0)  # 달 간판
        cyl(r.nm("SgP"), (p[0] - 0.1, p[1], 0.95), 0.05, 1.8, "wood_dark", verts=8, outline=0.009)
        cyl(r.nm("SgD"), (p[0] - 0.1, p[1] - 0.07, 1.86), 0.36, 0.08, "navy_roof", verts=24, rot=(math.radians(90), 0, math.radians(45)), outline=0.013)
        for k in range(9):
            t = math.radians(70 + 27 * k)
            u = math.cos(t) * 0.2
            ball(r.nm("Moon"), (p[0] - 0.1 + u * 0.707 + 0.05, p[1] - 0.14 + u * 0.707 - 0.05, 1.86 + math.sin(t) * 0.2), 0.055 + 0.03 * math.sin(math.pi * k / 8), "gold_trim", outline=0.0, sub=2)
        p = q(0.96, -0.3, 0)  # 바깥 식탁
        cyl(r.nm("TbL"), (p[0], p[1], 0.26), 0.1, 0.5, "wood_dark", verts=10, outline=0.009)
        cyl(r.nm("TbT"), (p[0], p[1], 0.54), 0.5, 0.08, "wood_light", verts=22, outline=0.013)
        for k in range(3):
            t = 0.5 + 2.1 * k
            cyl(r.nm("Stl"), (p[0] + math.cos(t) * 0.78, p[1] + math.sin(t) * 0.78, 0.18), 0.17, 0.34, "cart_red", verts=12, outline=0.011)
            u = t + 0.5
            cyl(r.nm("Mug"), (p[0] + math.cos(u) * 0.26, p[1] + math.sin(u) * 0.26, 0.68), 0.09, 0.19, "shell_w" if k else "cr_sky", verts=12, outline=0.008)
            ball(r.nm("MugF"), (p[0] + math.cos(u) * 0.26, p[1] + math.sin(u) * 0.26, 0.8), 0.085, "salt_w", scale=(1, 1, 0.6), outline=0.004, sub=2)
        for k in range(3):  # 벽에 걸린 안전모
            p = q(0.58, -0.3 + 0.3 * k, 0.72)
            ball(r.nm("Helm"), (p[0], p[1], p[2]), 0.14, ("gl_amber", "cart_red", "cr_sky")[k], scale=(0.7, 1, 0.8), outline=0.008)
        p = q(0.3, -0.8, 0.6)
        mine_lamp(r, p[0], p[1], p[2], 1.3)
        h.pots(("flower_pink", "flower_white", "flower_yellow"))
        return
    r = Ruin("InnOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 1.0), (-0.2, 0.7), (0.1, 1.0), (0.5, 0.8)], color="soot_wall")
    r.wall("left", [(-0.5, 0.5), (0.0, 0.8), (0.5, 1.0)], color="soot_wall")
    r.wall("right", [(-0.5, 0.3), (0.1, 0.6), (0.5, 0.8)], color="soot_wall")
    r.wall("front", [(0.16, 0.56), (0.5, 0.3)], color="soot_wall")
    r.hole_back(-0.1, 0.5)
    r.b("RoofSlab", 0.16, 0.22, 0.98, (0.9, 0.62, 0.07), "pine_dk", rot=(0.46, 0.16, 0.05), outline=0.018)
    r.b("RoofSlab", -0.82, 0.0, 0.12, (0.6, 0.5, 0.06), "pine_dk", rot=(0.1, -0.55, 0.2), outline=0.016)
    p = r.q(0.92, -0.5, 0)  # 뒤집힌 식탁
    before = names()
    cyl(r.nm("TbT"), (p[0], p[1], 0.14), 0.5, 0.08, "gray_wood", verts=22, outline=0.013)
    cyl(r.nm("TbL"), (p[0], p[1], 0.44), 0.1, 0.5, "old_wood", verts=10, outline=0.009)
    tilt(before, Vector((p[0], p[1], 0.1)), (0.16, -0.2, 0))
    p = r.q(-0.3, -0.98, 0)
    cyl(r.nm("SgD"), (p[0], p[1], 0.16), 0.36, 0.08, "slate_dk", verts=24, rot=(0.25, 0.1, 0), outline=0.013)
    r.beam((-0.4, -0.4, 0.14), (0.4, 0.2, 0.7), thick=0.08, color="gray_wood")
    r.post(-0.46, -0.46, 0.8, 0.14)
    r.rubble(6, 5, 4)
    r.weeds(4, 1)
    ruin_dust(r, ((0.1, 0.0, 0.9), (0.6, 0.4, 0.8), (-0.7, -0.6, 0.6)))


def obj_chief(loc, st, rng):
    """광산 촌장 집: 자수정빛 지붕 위 수정 탑, 보석 깃발 줄 (마을에서 가장 크다)."""
    s = SIZE["chief"]
    if st:
        h = Home("ChiefNew", loc, s, "wall_hall", "ame_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("stone")
        tx, ty = 0.02, -0.14
        b("Tower", tx, ty, h.top + 0.46, (0.5, 0.5, 0.92), "wall_hall", outline=0.018)
        for lx, ly, rot in ((tx, ty - 0.24, 0), (tx + 0.2, ty, math.radians(90))):
            b("TwWin", lx, ly, h.top + 0.6, (0.24, 0.05, 0.36), "lantern_lt", rot=(0, 0, rot), outline=0.011)
        b("TwTrim", tx, ty, h.top + 0.94, (0.62, 0.62, 0.09), "gold_trim", outline=0.012)
        p = q(tx, ty, h.top + 0.98)
        for k, (dx, dy, f, c) in enumerate(((0, 0, 2.1, "cr_vio"), (-0.24, -0.1, 1.3, "cr_pink"), (0.26, 0.1, 1.35, "cr_sky"), (0.1, -0.26, 1.0, "cr_mint"))):
            crystal(r, p[0] + dx, p[1] + dy, p[2] - 0.05, f, c, lean=(0, -0.36, 0.34, 0.16)[k], back=(0, 0.1, -0.1, 0.3)[k])
        glow(r, p[0] - 0.4, p[1] + 0.4, p[2] + 0.7, 1.15)
        for k in range(2):  # 넓은 계단
            b("Stair", -0.09, -0.68 - k * 0.12, -0.03 - k * 0.05, (0.84 + k * 0.14, 0.16, 0.09), "stone", outline=0.01)
        h.bunting(("cr_pink", "gl_amber", "cr_sky", "cr_mint"))
        for lx, c in ((0.44, ("cr_vio", "cr_pink", "cr_sky")), (-0.6, ("cr_mint", "cr_sky", "cr_vio"))):
            p = q(lx, -0.92, 0)
            cyl(r.nm("Plt"), (p[0], p[1], 0.16), 0.32, 0.3, "stone", verts=10, outline=0.012)
            before = names()
            cluster(r, p[0], p[1], 0.28, 0.95, c)
        p = q(0.3, -0.72, 0.58)
        mine_lamp(r, p[0], p[1], p[2], 1.3)
        h.side_flowers()
        return
    r = Ruin("ChiefOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.8), (-0.24, 1.1), (0.0, 0.9), (0.24, 1.16), (0.5, 0.9)], color="soot_wall")
    r.wall("left", [(-0.5, 0.5), (-0.1, 0.7), (0.5, 0.94)], color="soot_wall")
    r.wall("right", [(-0.5, 0.4), (0.1, 0.72), (0.5, 1.0)], color="soot_wall")
    r.wall("front", [(0.16, 0.6), (0.34, 0.4), (0.5, 0.52)], color="soot_wall")
    r.hole_back(0.06, 0.56)
    r.b("RoofSlab", -0.2, 0.2, 1.06, (0.9, 0.62, 0.07), "ame_dk", rot=(0.46, -0.14, 0.05), outline=0.018)
    r.b("RoofSlab", 0.84, -0.1, 0.14, (0.64, 0.54, 0.06), "ame_dk", rot=(0.14, 0.52, 0.2), outline=0.016)
    r.b("Tower", -0.62, -0.9, 0.06, (0.46, 0.5, 0.46), "soot_wall", rot=(0.2, 0.5, 0.4), outline=0.018)  # 떨어진 탑
    p = r.q(0.3, -1.0, 0)
    crystal(r, p[0], p[1], 0.16, 1.5, "cr_old", lean=1.3)
    crystal(r, p[0] + 0.5, p[1] + 0.3, 0.12, 0.9, "cr_old", lean=-1.2)
    r.beam((-0.46, 0.3, 0.86), (0.34, -0.4, 0.14), thick=0.09, color="gray_wood")
    r.post(0.46, -0.46, 0.8, 0.14)
    r.rubble(8, 6, 5)
    r.weeds(5, 1)
    ruin_dust(r, ((0.1, -0.1, 1.0), (0.7, 0.4, 0.9), (-0.3, 0.3, 0.7)))


OBJ_FUNCS = {"mine": turned(obj_mine), "cave": turned(obj_cave), "tunnel": turned(obj_tunnel), "lift": turned(obj_lift), "rails": turned(obj_rails), "stall": turned(obj_stall),
             "workshop": obj_workshop, "forge": obj_forge, "inn": obj_inn, "chief": obj_chief}


# ───────── 마을 자리 갈아 끼우기 ─────────

def plan(iso, center):
    s = v3.Site()
    s.c = center
    s.at = {k: (center[0] + a, center[1] + b) for k, (a, b) in SPOT.items()}
    return s


def quest_point(s, key, P2V):
    return P2V(*s.at[key], QUEST_Z[key])


def resident_points(s, P2V):
    return {rid: P2V(s.at[k][0] + da, s.at[k][1] + db) for rid, (k, da, db) in RESIDENT.items()}


def camera_points(s, P2V):
    a, b = s.c
    return [P2V(a + da, b + db, z) for da in (-11.0, 15.8) for db, z in ((-6.6, 0.0), (15.2, 2.6))]


def rebuild(iso, center):
    """섬에서 마을 6 자리만 새로 짓는다 (v5.rebuild 와 같은 흐름)."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = names()
    rng = random.Random(606)
    s = plan(iso, center)
    ca, cb = center

    def mine(a, b):
        """마을 6 땅: 마을 4·5 그림이 덮는 네모와 북쪽 강 건너를 뺀다."""
        da, db = a - ca, b - cb
        if not (-11.6 < da < 15.8 and -5.6 < db < 16.5):
            return False
        return b < min(iso.RIVERS[1], key=lambda q: abs(q[0] - a))[1] - 1.2

    bpy.context.view_layer.update()
    fields = []
    for o in list(bpy.data.objects):
        if o.name.startswith("V06Field") and o.type == "MESH":
            pts = [W2P(*(o.matrix_world @ Vector(v)).xy) for v in o.bound_box]
            fields.append((min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts)))
    ponds = set()
    for o in list(bpy.data.objects):  # 바위 능선 자리의 연못 둘
        if o.name.startswith("Pond") and o.name.endswith("Bank"):
            c = o.matrix_world @ (sum((Vector(v) for v in o.bound_box), Vector()) / 8)
            a, b = W2P(c.x, c.y)
            if -11 < a - ca < 14 and 2 < b - cb < 14:
                ponds.add(o.name[:-4])
                print("V06 연못 걷음", o.name, round(a - ca, 2), round(b - cb, 2), flush=True)
    for o in list(bpy.data.objects):
        if (o.name.startswith("V06") and not o.name.startswith(("V06Plaza", "V06Stone"))) or any(o.name.startswith(p) and not o.name[len(p):len(p) + 1].isdigit() for p in ponds):
            bpy.data.objects.remove(o)
    bpy.context.view_layer.update()

    ridge = []  # 능선 (평면 거리, 반지름, 높이)
    for k in range(15):
        da = -10.6 + 1.78 * k
        rv = min(iso.RIVERS[1], key=lambda q: abs(q[0] - (ca + da)))[1] - cb
        ridge.append((da, min(13.6, rv - 2.7) + 0.35 * math.sin(2.1 * k), rng.uniform(1.15, 1.6), rng.uniform(1.4, 2.5)))

    def blocked(a, b, kind, pad=0.0):
        tall = kind.startswith(("tree", "pine"))
        for k, (x, y) in s.at.items():
            rr = CLEAR[k] + pad
            if math.hypot(a - x, (b - y) * 0.8) < rr + (0.5 if tall else 0.0):
                return True
            if tall and abs(a - x) < rr + 0.9 and 0 < y - b < rr + 3.4:  # 건물 앞을 가리는 나무
                return True
        return any(math.hypot(a - ca - x, b - cb - y) < rr + 0.5 for x, y, rr, _ in ridge)

    walks = []
    for key in ("workshop", "forge", "inn", "chief"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        if key == "chief":
            edge = (door[0] - 1.2, cb + 2.1)  # 동쪽 길로
            walks.append((key, [door, ((door[0] + edge[0]) / 2, (door[1] + edge[1]) / 2), edge], 0.85))
            continue
        edge = (ca + (door[0] - ca) * 0.36, cb + (door[1] - cb) * 0.2 + (1.0 if door[1] > cb else -1.0))
        walks.append((key, [door, ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2), edge], 0.85))
    ma, mb = s.at["mine"]
    ra, rb = s.at["rails"]
    walks.append(("mine", [(ma + 0.1, mb - 2.9), (ra - 0.4, rb + 1.0), (ra, rb - 1.0), (ca + 0.1, cb + 1.6)], 1.0))
    ga, gb = s.at["cave"]
    ta, tb = s.at["tunnel"]
    la, lb = s.at["lift"]
    walks.append(("ridge", [(la + 0.6, lb - 2.0), (la + 3.2, lb - 3.0), (ma, mb - 3.4), (ga, gb - 3.2), (ta - 2.6, tb - 2.8), (ta, tb - 3.0)], 0.85))
    sa, sb = s.at["stall"]
    walks.append(("stall", [(sa + 0.4, sb + 0.2), (sa + 2.4, sb + 1.3), (ca - 1.8, cb - 0.6)], 0.8))

    def on_walk(a, b, d):
        return any(iso.dist_to_polyline((a, b), p) < d for _, p, _ in walks)

    old_props = ("debris", "tape", "weeds", "barrel", "crates", "planter", "lamp", "cart", "logs", "stump", "haystack", "bench")
    for o in list(bpy.data.objects):
        if not o.name.startswith("I_"):
            continue
        a, b = W2P(o.location.x, o.location.y)
        if not mine(a, b):
            continue
        kind = o.name[2:].split(".")[0]
        near = math.hypot(a - ca, (b - cb) * 0.8)
        tall = kind.startswith(("tree", "pine"))
        in_field = any(x0 - 0.5 < a < x1 + 0.5 and y0 - 0.5 < b < y1 + 0.5 for x0, x1, y0, y1 in fields)
        thin = tall and rng.random() < 0.4  # 숲을 성기게
        if (kind in old_props and near < 13) or blocked(a, b, kind) or near < 3.6 or in_field or thin or on_walk(a, b, 1.2 if tall else 0.9):
            bpy.data.objects.remove(o)

    iso.use_collection("BG")
    for name, pts, w in walks:
        iso.ribbon_plan(f"W6Walk{name}", iso.smooth(pts, 5), w, 0.034, "track" if name in ("mine", "ridge") else "cobble")

    r = Ruin("W6Mid", P2W(ca, cb), 1.0, rng)
    for k, (da, db, rr, h) in enumerate(ridge):  # 바위 능선 (배경)
        x, y = P2W(ca + da, cb + db)
        crag(r, x, y, rr, h, ROCKS[k % 3], rot=rng.uniform(0, 1))
        rock(r, *P2W(ca + da + 0.9, cb + db - 1.1), 0.2, rng.uniform(0.36, 0.56), ROCKS[(k + 1) % 2])
        if k % 2 == 0:
            grass_cap(r, x, y, h, rr * 0.5)
    # 광장 가운데: 수정 돌상
    cx, cy = P2W(ca, cb)

    def statue(loc, st, g):
        x, y = loc
        for rad, z, col in ((0.95, 0.16, "stone"), (0.62, 0.42, "boulder")):
            cyl(r.nm("Ring"), (x, y, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014)
        for dx, dy, f, c, l1 in ((0.0, 0.0, 2.0, "cr_vio", 0.0), (-0.28, -0.08, 1.35, "cr_pink", -0.4), (0.3, -0.06, 1.45, "cr_sky", 0.38), (0.06, -0.3, 0.95, "cr_mint", 0.12)):
            crystal(r, x + dx, y + dy, 0.36, f, c, lean=l1, back=0.1 if dy < -0.2 else 0.0)
    v3.facing(statue)((cx, cy), 1, rng)
    for t in (0.95, 2.5, 5.3):
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)
    inst("bench", ca - 1.3, cb - 2.9, rotz=math.pi / 4)

    placed = []
    for o in list(bpy.data.objects):  # 산기슭답게 소나무로
        if o.name.startswith(("I_tree", "I_pine")):
            a, b = W2P(o.location.x, o.location.y)
            if mine(a, b):
                placed.append((a, b))
                if rng.random() < 0.62:
                    o.instance_collection = iso.PROTO["pine"]
    for _ in range(1500):
        a, b = ca + rng.uniform(-11.4, 15.6), cb + rng.uniform(-5.4, 15.5)
        if not mine(a, b) or iso.near_road(a, b, 1.15) or iso.near_river(a, b, 2.0) or blocked(a, b, "fl", 0.1) or on_walk(a, b, 0.9) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(math.dist((a, b), q) < 1.4 for q in placed):
            continue
        placed.append((a, b))
        u = rng.random()
        if u < 0.1 and not blocked(a, b, "pine") and not iso.near_road(a, b, 1.8) and math.hypot(a - ca, b - cb) > 7.0:
            inst("pine", a, b, rotz=rng.uniform(0, 6), s=rng.uniform(0.85, 1.1))
        elif u < 0.46:
            inst(rng.choice(["fl_white", "fl_pink", "fl_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.8, 1.15))
        elif u < 0.68:
            inst(rng.choice(["bush", "bush_white", "bush_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.7, 0.95))
        elif u < 0.84:
            inst(rng.choice(["rock0", "rock1"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.7, 1.2))
        else:  # 땅에서 솟은 작은 수정
            x, y = P2W(a, b)
            c = rng.choice([("cr_vio", "cr_pink"), ("cr_sky", "cr_mint"), ("cr_pink", "cr_sky")])
            v3.facing(lambda loc, st, g, c=c, f=rng.uniform(0.5, 0.75): cluster(r, loc[0], loc[1], 0.02, f, c, 3))((x, y), 1, rng)

    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ6_{key}_{st}")
            OBJ_FUNCS[key](P2W(*s.at[key]), st, random.Random(zlib.crc32(("V06" + key).encode())))
    iso.use_collection("BG")

    frng = random.Random(61)
    for name in sorted(names() - before):
        o = bpy.data.objects[name]
        if o.type != "MESH":
            continue
        if "Leaf" in name:
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
        elif any(t in name for t in ("Jar", "Mist", "CaveHi", "TopB")):
            for p in o.data.polygons:
                p.use_smooth = True
    return s
