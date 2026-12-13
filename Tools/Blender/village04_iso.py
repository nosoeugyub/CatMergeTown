# 마을 4 안개 찻잎 마을 — 복구 오브젝트 10개 (12-13). 마을 3(village03_iso.py)과 같은 방식.
# 설정: 걷히지 않는 짙은 안개. 나무가 눅눅하게 썩고 이끼가 끼었으며 찻잎이 시들었다 (마을 1 태풍, 2 산사태, 3 가뭄과 다르게).
# 자리: 마을 1·2 그림(지도 네모)을 건드리지 않도록 광장 위쪽과 마을 1·2 사이 남쪽 숲에 놓는다.
import math
import random
import zlib

import bpy
import village01_iso as vi
import village03_iso as v3
from mathutils import Matrix, Vector

ic, C = vi.ic, vi.C
box, cyl, ball, cone = v3.box, v3.cyl, v3.ball, v3.cone
Ruin, Home = vi.Ruin, vi.Home
facing, nearest_on_roads = v3.facing, v3.nearest_on_roads

for _k, _v in {"jade_roof": (0.42, 0.68, 0.56), "jade_dk": (0.28, 0.50, 0.42), "plum_roof": (0.62, 0.46, 0.68), "plum_dk": (0.46, 0.32, 0.52),
               "celadon": (0.66, 0.84, 0.76), "tea_green": (0.58, 0.76, 0.30), "tea_dk": (0.36, 0.52, 0.18), "tea_dead": (0.56, 0.50, 0.34),
               "fog": (0.88, 0.92, 0.92), "fog_dk": (0.78, 0.84, 0.86), "lantern": (0.97, 0.50, 0.38), "lantern_lt": (1.0, 0.88, 0.60),
               "damp_wall": (0.64, 0.66, 0.58), "damp_roof": (0.40, 0.46, 0.42), "damp_wood": (0.42, 0.37, 0.30), "bamboo": (0.66, 0.74, 0.34),
               "bamboo_lf": (0.56, 0.72, 0.30), "cloud_w": (0.98, 0.98, 0.98), "sky_roof": (0.52, 0.72, 0.90), "lotus": (0.98, 0.70, 0.80),
               "lotus_lt": (0.99, 0.88, 0.92), "pad": (0.40, 0.64, 0.36), "pad_dead": (0.52, 0.48, 0.30), "murky": (0.46, 0.56, 0.48),
               "fire": (1.0, 0.66, 0.24), "tea_gold": (0.90, 0.68, 0.30)}.items():
    C.setdefault(_k, _v)

OBJECTS = ["tea", "steps", "field", "kiln", "mill", "post", "pond", "bridge", "pavilion", "chief"]
# 광장 중심(SITES V04)에서 평면 거리: a = 화면 오른쪽, b = 화면 위쪽 땅
SPOT = {"tea": (-5.0, 3.4), "chief": (5.4, 9.2), "kiln": (6.6, 2.6), "field": (13.0, 5.8), "mill": (-6.0, 9.6),
        "post": (-1.9, -7.8), "pond": (-0.1, -13.5), "pavilion": (-2.9, -19.6), "steps": (0.0, 5.3), "bridge": (0.0, 13.0)}
SIZE = {"tea": 1.4, "chief": 1.6, "post": 1.4}
CLEAR = {"tea": 2.5, "chief": 2.9, "kiln": 2.3, "field": 3.9, "mill": 2.9, "post": 2.7, "pond": 2.5, "pavilion": 2.1, "steps": 1.9, "bridge": 2.0}
QUEST_Z = {"tea": 3.0, "chief": 4.0, "kiln": 2.6, "field": 1.5, "mill": 2.8, "post": 3.4, "pond": 1.0, "pavilion": 3.0, "steps": 2.2, "bridge": 1.6}
RESIDENT = {"N26": ("tea", -0.9, -2.6), "N27": ("kiln", -1.6, -1.9), "N28": ("field", -2.8, -3.0), "N29": ("chief", -1.0, -3.2), "N30": ("steps", 1.8, -1.6),
            "N31": ("mill", 0.6, -2.8), "N32": ("post", -0.9, -2.6), "N33": ("pond", 2.2, -1.0)}


# ───────── 공통 부품 ─────────

def mist_mat(name):
    """가장자리로 갈수록 사라지는 반투명 안개 (외곽선 없음)."""
    key = "M_mist_" + name
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    m.surface_render_method = "BLENDED"
    nt = m.node_tree
    nt.nodes.clear()
    out, mix, clear, em, lw, inv = (nt.nodes.new("ShaderNode" + k) for k in ("OutputMaterial", "MixShader", "BsdfTransparent", "Emission", "LayerWeight", "MapRange"))
    em.inputs["Color"].default_value = (*(c ** 2.2 for c in C[name]), 1.0)
    lw.inputs["Blend"].default_value = 0.5
    inv.interpolation_type = "SMOOTHSTEP"
    inv.inputs["From Min"].default_value, inv.inputs["From Max"].default_value = 0.12, 0.85
    inv.inputs["To Min"].default_value, inv.inputs["To Max"].default_value = 0.62, 0.0
    nt.links.new(lw.outputs["Facing"], inv.inputs["Value"])
    nt.links.new(inv.outputs["Result"], mix.inputs["Fac"])
    nt.links.new(clear.outputs[0], mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    return m


FRONT = [False]  # facing() 안에서 만드는 중이면 x 가 이미 화면 오른쪽이다


def turned(fn):
    def f(loc, st, rng):
        FRONT[0] = True
        fn(loc, st, rng)
        FRONT[0] = False
    return facing(f)


def fog(r, x, y, spots):
    """땅에 깔려 흐르는 반투명 안개: 화면 가로로 긴 덩이를 겹친다 (월드 좌표)."""
    right, back = (Vector((1, 0, 0)), Vector((0, 1, 0))) if FRONT[0] else (Vector((0.7071, 0.7071, 0)), Vector((-0.7071, 0.7071, 0)))
    rot = (0, 0, 0 if FRONT[0] else math.radians(45))
    for dx, dy, rr in spots:
        rr *= 1.75
        for k, (ox, oy, oz, ln) in enumerate(((0.0, -0.2, 0.3, 1.7), (0.9, 0.0, 0.42, 1.2), (-0.8, 0.1, 0.5, 1.1), (0.2, 0.3, 0.78, 0.95), (-1.35, -0.2, 0.22, 1.0), (1.5, -0.1, 0.22, 0.9))):
            c = Vector((x + dx, y + dy, 0)) + right * ox * rr + back * oy * rr + Vector((0, 0, oz * rr))
            o = ball(r.nm("Mist"), (0, 0, 0), rr * 0.62, "fog", scale=(ln, 0.45, 0.42), outline=0.0, sub=4)
            o.location, o.rotation_euler = c, rot
            o.data.materials[0] = mist_mat("fog" if k % 2 == 0 else "fog_dk")
            for p in o.data.polygons:
                p.use_smooth = True


def lantern(r, x, y, z, s=1.0, lit=True):
    """둥근 종이 등 (줄에 매단 것)."""
    ball(r.nm("Lant"), (x, y, z), 0.15 * s, "lantern" if lit else "damp_wall", scale=(1, 1, 1.12), outline=0.01)
    for dz in (-0.16, 0.16):
        cyl(r.nm("LantCap"), (x, y, z + dz * s), 0.075 * s, 0.05 * s, "gold_trim" if lit else "damp_wood", verts=10, outline=0.005)
    box(r.nm("LantTas"), (x, y, z - 0.26 * s), (0.03, 0.03, 0.14 * s), "gold_trim" if lit else "damp_wood", outline=0.0)


def stone_lantern(r, x, y, s=1.0, lit=True, lean=0.0):
    """돌등."""
    col = "stone" if lit else "boulder"
    cyl(r.nm("SLBase"), (x, y, 0.08 * s), 0.24 * s, 0.16 * s, col, verts=8, outline=0.01)
    cyl(r.nm("SLPole"), (x + lean * 0.2, y, 0.38 * s), 0.1 * s, 0.5 * s, col, verts=8, rot=(0, lean, 0), outline=0.01)
    box(r.nm("SLHead"), (x + lean * 0.5, y, 0.74 * s), (0.32 * s, 0.32 * s, 0.28 * s), "lantern_lt" if lit else "hollow", rot=(0, lean, 0.785), outline=0.01)
    cone(r.nm("SLCap"), (x + lean * 0.6, y, 0.98 * s), 0.36 * s, 0.05 * s, 0.24 * s, col if lit else "moss", verts=6, rot=(0, lean, 0), outline=0.012)


def flared_roof(r, x, y, z, w, h, col, trim, verts=4, rot=math.radians(45)):
    """처마가 넓게 퍼진 정자 지붕: 넓고 낮은 판 + 높은 원뿔 + 금 구슬."""
    cone(r.nm("RoofLow"), (x, y, z + h * 0.16), w, w * 0.56, h * 0.36, col, verts=verts, rot=(0, 0, rot), outline=0.018)
    cone(r.nm("RoofUp"), (x, y, z + h * 0.62), w * 0.58, 0.04, h * 0.6, col, verts=verts, rot=(0, 0, rot), outline=0.016)
    cyl(r.nm("RoofTrim"), (x, y, z - 0.01), w * 0.99, 0.06, trim, verts=verts, rot=(0, 0, rot), outline=0.01)
    ball(r.nm("RoofTop"), (x, y, z + h * 0.95), 0.085, "gold_trim", outline=0.008)


def teacup(r, x, y, z, s=1.0, steam=True, col="celadon"):
    cone(r.nm("Cup"), (x, y, z + 0.13 * s), 0.12 * s, 0.2 * s, 0.26 * s, col, verts=16, outline=0.01)
    cyl(r.nm("CupTea"), (x, y, z + 0.255 * s), 0.17 * s, 0.02 * s, "tea_gold", verts=16, outline=0.0)
    if steam:
        for k in range(2):
            ball(r.nm("Steam"), (x + 0.05 * s * (1 if k else -1), y, z + (0.4 + 0.16 * k) * s), (0.07 - 0.015 * k) * s, "cloud_w", outline=0.005, sub=2)


def teapot(r, x, y, z, s=1.0, col="jade_roof"):
    ball(r.nm("Pot"), (x, y, z + 0.2 * s), 0.24 * s, col, scale=(1.1, 1.1, 0.85), outline=0.012)
    cyl(r.nm("PotLid"), (x, y, z + 0.39 * s), 0.12 * s, 0.05 * s, col, verts=14, outline=0.008)
    ball(r.nm("PotKnob"), (x, y, z + 0.45 * s), 0.05 * s, "gold_trim", outline=0.005, sub=2)
    for k in range(6):  # 주둥이: 왼쪽 위로 휘며 가늘어진다
        t = k / 5
        ball(r.nm("PotSpout"), (x - (0.2 + 0.24 * t) * s, y, z + (0.16 + 0.22 * t * t) * s), (0.085 - 0.035 * t) * s, col, outline=0.005, sub=2)
    for k in range(11):
        t = math.radians(-80 + 16 * k)
        ball(r.nm("PotHandle"), (x + 0.2 * s + math.cos(t) * 0.16 * s, y, z + 0.22 * s + math.sin(t) * 0.15 * s), 0.04 * s, col, outline=0.004, sub=2)


def moss_on(r, spots):
    for lx, ly, z, rr in spots:
        ball(r.nm("Moss"), r.q(lx, ly, z), rr * r.s, "moss", scale=(1.3, 1.1, 0.45), outline=0.007, sub=2)


def moss_at(r, x, y, spots, rr=0.18):
    for dx, dy, z in spots:
        ball(r.nm("Moss"), (x + dx, y + dy, z), rr, "moss", scale=(1.4, 1, 0.5), outline=0.007, sub=2)


# ───────── 집 3채 ─────────

def obj_tea(loc, st, rng):
    """찻잎 창고: 옥색 지붕·크림 벽, 지붕 위 큰 찻잔, 찻잎 채반과 나무 통."""
    s = SIZE["tea"]
    x, y = loc
    if st:
        h = Home("TeaNew", loc, s, "wall_cream", "jade_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        p = q(-0.26, -0.42, h.top + 0.36)
        cyl(r.nm("Saucer"), (p[0], p[1], p[2] + 0.02), 0.46, 0.06, "flower_white", verts=22, outline=0.012)
        teacup(r, p[0], p[1], p[2] + 0.05, 2.0)
        for k in range(5):  # 문 위 천막
            b("Awn", -0.42 + k * 0.17, -0.72, 0.74, (0.22, 0.34, 0.04), "jade_dk" if k % 2 == 0 else "wall_cream", rot=(math.radians(-25), 0, 0), outline=0.01)
        for k in range(3):  # 찻잎 말리는 채반 (오른쪽)
            b("Rack", 0.94, -0.06, 0.0 + k * 0.24, (0.5, 0.86, 0.04), "wood_light", outline=0.01)
            for j in range(12):
                ball(r.nm("TeaDry"), q(0.94 + (j % 3 - 1) * 0.12, -0.38 + (j // 3) * 0.2, 0.05 + k * 0.24), 0.065 * s, ("tea_green", "tea_dk", "leaf")[(j + k) % 3], scale=(1.1, 1, 0.5), outline=0.004, sub=1)
        for sx in (-1, 1):
            for sy in (-1, 1):
                b("RackLeg", 0.94 + sx * 0.18, -0.06 + sy * 0.38, 0.2, (0.05, 0.05, 0.72), "wood_dark", outline=0.006)
        for lx, ly, hh, col in ((0.3, -0.84, 0.34, "tea_gold"), (0.48, -0.9, 0.26, "lantern"), (0.62, -0.8, 0.38, "jade_roof")):  # 찻잎 통
            cyl(r.nm("Tin"), q(lx, ly, hh / 2 - 0.1), 0.12 * s, hh * s, col, verts=16, outline=0.011)
            cyl(r.nm("TinLid"), q(lx, ly, hh - 0.08), 0.13 * s, 0.06 * s, "flower_white", verts=16, outline=0.008)
            ball(r.nm("TinMark"), q(lx, ly - 0.1, hh / 2 - 0.08), 0.05 * s, "tea_green", scale=(1, 0.4, 1.3), outline=0.003, sub=1)
        h.pots(("flower_white", "flower_yellow", "flower_white"))
        p = q(-0.5, -0.72, 0.62)
        lantern(r, p[0], p[1], p[2], 1.0)
        return
    r = Ruin("TeaOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.9), (-0.2, 1.08), (0.1, 0.8), (0.3, 0.96), (0.5, 0.6)], color="damp_wall")
    r.wall("left", [(-0.5, 0.5), (-0.1, 0.8), (0.5, 0.9)], color="damp_wall")
    r.wall("right", [(-0.5, 0.3), (0.0, 0.46), (0.2, 0.7), (0.5, 0.6)], color="damp_wall")
    r.wall("front", [(0.14, 0.3), (0.3, 0.52), (0.5, 0.4)], color="damp_wall")
    r.hole_back(-0.22, 0.5)
    r.b("RoofSlab", 0.12, 0.2, 0.94, (0.9, 0.62, 0.07), "damp_roof", rot=(0.46, 0.14, 0.05), outline=0.018)
    r.b("RoofSlab", -0.82, -0.3, 0.1, (0.66, 0.5, 0.06), "damp_roof", rot=(0.1, -0.5, 0.2), outline=0.016)
    p = r.q(-0.3, -1.06, -0.12)  # 떨어진 찻잔 간판
    cyl(r.nm("Saucer"), (p[0] + 0.5, p[1] + 0.1, 0.1), 0.44, 0.06, "flower_white", verts=22, rot=(0.2, 0.15, 0), outline=0.012)
    cone(r.nm("Cup"), (p[0] - 0.1, p[1], 0.3), 0.22, 0.38, 0.5, "celadon", verts=18, rot=(1.25, 0.2, -0.5), outline=0.014)
    for lx, ly in ((0.4, -0.86), (0.64, -0.7)):
        cyl(r.nm("Tin"), r.q(lx, ly, -0.02), 0.12 * s, 0.34 * s, "tea_dead", verts=16, rot=(1.5, 0, lx * 4), outline=0.011)
    for k in range(14):  # 젖어 뭉친 찻잎
        ball(r.nm("TeaWet"), r.q(0.5 + rng.uniform(-0.2, 0.3), -0.94 + rng.uniform(-0.16, 0.1), -0.13), 0.05 * s, rng.choice(["tea_dead", "moss", "damp_wood"]), scale=(1.2, 1, 0.5), outline=0.0, sub=1)
    r.beam((-0.46, -0.46, 0.6), (0.2, -0.3, 0.1), thick=0.08, color="damp_wood")
    moss_on(r, ((0.1, 0.1, 1.08, 0.14), (0.3, 0.16, 1.02, 0.1), (-0.48, -0.1, 0.8, 0.1), (0.36, -0.5, 0.52, 0.1)))
    r.rubble(8, 5, 4)
    r.weeds(10, 3)
    fog(r, x, y, ((1.3, 0.1, 0.5), (-1.25, -0.9, 0.42)))


def obj_post(loc, st, rng):
    """구름 우체국: 하늘색 지붕 위 뭉게구름과 편지봉투, 옆에 편지 나르는 작은 풍선."""
    s = SIZE["post"]
    x, y = loc
    if st:
        h = Home("CPostNew", loc, s, "wall_sky", "sky_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        for lx, dz, rr in ((-0.42, 0.5, 0.22), (-0.2, 0.62, 0.3), (0.06, 0.54, 0.25), (-0.3, 0.46, 0.24)):  # 지붕 위 구름
            ball(r.nm("Cloud"), q(lx, -0.36, h.top + dz), rr * s, "cloud_w", outline=0.014)
        b("Envelope", -0.18, -0.66, h.top + 0.56, (0.44, 0.05, 0.28), "letter", outline=0.016)
        r.beam((-0.35, -0.7, h.top + 0.69), (-0.18, -0.7, h.top + 0.55), thick=0.024, color="wood_dark")
        r.beam((-0.01, -0.7, h.top + 0.69), (-0.18, -0.7, h.top + 0.55), thick=0.024, color="wood_dark")
        ball(r.nm("Seal"), q(-0.18, -0.71, h.top + 0.55), 0.045 * s, "lantern", outline=0.006, sub=1)
        cyl(r.nm("Mail"), q(0.42, -0.88, 0.12), 0.14 * s, 0.46 * s, "lantern", verts=18, outline=0.014)
        ball(r.nm("MailTop"), q(0.42, -0.88, 0.35), 0.145 * s, "lantern", scale=(1, 1, 0.6), outline=0.012)
        b("MailSlot", 0.42, -1.01, 0.26, (0.15, 0.03, 0.035), "hollow", outline=0.0)
        p = Vector(q(1.12, -0.1, 0))  # 편지 풍선
        ball(r.nm("Balloon"), (p.x, p.y, 2.5), 0.62, "letter", scale=(1, 1, 1.12), outline=0.018)
        for zz, col in ((2.2, "lantern"), (2.5, "tea_gold"), (2.8, "lantern")):  # 풍선 색 띠
            rr = 0.62 * math.sqrt(max(0.02, 1 - ((zz - 2.5) / 0.694) ** 2)) + 0.012
            cyl(r.nm("BalBand"), (p.x, p.y, zz), rr, 0.13, col, verts=28, outline=0.0)
        cyl(r.nm("BalRing"), (p.x, p.y, 1.86), 0.22, 0.07, "gold_trim", verts=16, outline=0.008)
        for k in range(4):
            t = math.tau * k / 4 + 0.785
            box(r.nm("Rope"), (p.x + math.cos(t) * 0.2, p.y + math.sin(t) * 0.2, 1.48), (0.025, 0.025, 0.7), "rope", outline=0.0)
        box(r.nm("Basket"), (p.x, p.y, 0.98), (0.46, 0.46, 0.4), "wood", outline=0.014)
        box(r.nm("BasketRim"), (p.x, p.y, 1.18), (0.52, 0.52, 0.07), "wood_light", outline=0.01)
        for k in range(3):
            box(r.nm("Letter"), (p.x - 0.1 + k * 0.1, p.y - 0.06 + 0.07 * k, 1.27), (0.2, 0.03, 0.16), "letter", rot=(0.1, 0.2 - 0.2 * k, 0.2), outline=0.006)
        box(r.nm("Tether"), (p.x, p.y, 0.42), (0.03, 0.03, 0.8), "rope", outline=0.0)
        cyl(r.nm("Peg"), (p.x, p.y, 0.06), 0.1, 0.12, "stone", verts=8, outline=0.008)
        h.bunting(("letter", "sky_roof", "lantern"))
        h.pots(("flower_white", "petal_sky", "flower_white"))
        return
    r = Ruin("CPostOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 0.6), (-0.3, 0.9), (0.0, 1.14), (0.26, 0.9), (0.5, 1.1)], color="damp_wall")
    r.wall("left", [(-0.5, 0.7), (0.0, 0.44), (0.5, 0.6)], color="damp_wall")
    r.wall("right", [(-0.5, 0.8), (-0.3, 0.6), (0.1, 0.9), (0.5, 1.0)], color="damp_wall")
    r.hole_back(0.16, 0.5)
    r.b("RoofSlab", -0.5, -0.1, 0.66, (0.8, 0.56, 0.07), "tarp", rot=(0.3, 0.55, 0.1), outline=0.018)
    r.b("Counter", 0.08, 0.1, 0.2, (0.6, 0.22, 0.34), "wood", rot=(0.05, 0.1, 0.12), outline=0.012)
    for k in range(13):  # 젖은 편지 더미
        r.b("Letter", rng.uniform(-0.5, 0.6), -0.62 - rng.uniform(0.0, 0.42), -0.14 + 0.02 * (k % 4), (0.2, 0.14, 0.025), "letter" if k % 3 else "damp_wall", rot=(rng.uniform(-0.15, 0.15), 0.1, rng.uniform(0, 3)), outline=0.007)
    cyl(r.nm("Mail"), r.q(0.5, -0.94, 0.02), 0.14 * s, 0.46 * s, "post_red", verts=18, rot=(1.35, 0, 0.8), outline=0.014)
    p = Vector(r.q(1.12, -0.1, 0))  # 바람 빠진 풍선
    ball(r.nm("Deflate"), (p.x, p.y, 0.2), 0.6, "damp_wall", scale=(1.25, 0.9, 0.34), outline=0.016)
    ball(r.nm("Deflate"), (p.x + 0.35, p.y - 0.25, 0.16), 0.42, "tarp", scale=(1.2, 0.9, 0.34), outline=0.014)
    box(r.nm("Basket"), (p.x - 0.1, p.y - 0.85, 0.22), (0.44, 0.44, 0.38), "damp_wood", rot=(0.3, 0.9, 0.4), outline=0.014)
    r.post(0.46, -0.46, 0.9, 0.12)
    moss_on(r, ((-0.5, -0.2, 0.86, 0.12), (0.0, 0.5, 1.16, 0.1), (0.5, 0.3, 0.98, 0.1)))
    r.rubble(7, 6, 3)
    r.weeds(10, 3)
    fog(r, x, y, ((-1.5, -0.2, 0.5), (0.9, 1.1, 0.48)))


def obj_chief(loc, st, rng):
    """안개 촌장 집: 자두색 지붕 위에 처마가 퍼진 망루, 붉은 종이 등, 구리 종."""
    s = SIZE["chief"]
    x, y = loc
    if st:
        h = Home("FChiefNew", loc, s, "wall_stone", "plum_roof", rng)
        b, q, r = h.r.b, h.r.q, h.r
        h.brick_base("boulder")
        b("Loft", 0.0, -0.1, h.top + 0.54, (0.62, 0.56, 0.7), "wall_cream", outline=0.018)  # 망루
        for sx in (-1, 1):
            for sy in (-1, 1):
                b("LoftPost", sx * 0.24, -0.1 + sy * 0.26, h.top + 0.54, (0.07, 0.07, 0.7), "wood_dark", outline=0.008)
        cyl(r.nm("LoftWin"), q(0.0, -0.37, h.top + 0.58), 0.15 * s, 0.05 * s, "lantern_lt", verts=18, rot=(math.radians(90), 0, 0), outline=0.012)
        b("WinBar", 0.0, -0.41, h.top + 0.58, (0.3, 0.02, 0.025), "wood_dark", outline=0.0)
        b("WinBar", 0.0, -0.41, h.top + 0.58, (0.025, 0.02, 0.3), "wood_dark", outline=0.0)
        p = q(0.0, -0.1, h.top + 0.9)
        flared_roof(r, p[0], p[1], p[2], 0.66 * s, 0.72 * s, "plum_roof", "plum_dk")
        for sx in (-1, 1):  # 망루 처마 끝 등
            p = q(-0.36 if sx < 0 else 0.5, -0.46, h.top + 0.72)
            lantern(r, p[0], p[1], p[2], 0.85)
        for lx in (-0.5, 0.28):  # 현관 큰 등
            p = q(lx, -0.76, 0.56)
            lantern(r, p[0], p[1], p[2], 1.25)
        for k in range(2):
            b("Stair", -0.1, -0.74 - 0.12 * k, -0.08 - 0.06 * k, (0.56 + 0.1 * k, 0.2, 0.1), "stone", outline=0.01)
        for sx in (-1, 1):  # 안개 종 틀 (오른쪽)
            b("BellPost", 0.98, -0.2 + sx * 0.24, 0.3, (0.08, 0.08, 0.95), "lantern", outline=0.01)
        b("BellTop", 0.98, -0.2, 0.8, (0.14, 0.78, 0.09), "plum_dk", outline=0.01)
        cone(r.nm("Bell"), q(0.98, -0.2, 0.5), 0.19 * s, 0.11 * s, 0.34 * s, "gold_trim", verts=18, outline=0.012)
        h.pots(("lotus", "flower_white", "lotus"))
        return
    r = Ruin("FChiefOld", loc, s, rng)
    r.floor()
    r.wall("back", [(-0.5, 1.0), (-0.3, 1.3), (0.0, 1.06), (0.24, 1.34), (0.5, 1.1)], color="damp_wall")
    r.wall("left", [(-0.5, 0.8), (-0.1, 1.0), (0.5, 1.1)], color="damp_wall")
    r.wall("right", [(-0.5, 0.5), (-0.2, 0.8), (0.2, 0.6), (0.5, 1.0)], color="damp_wall")
    r.wall("front", [(0.14, 0.4), (0.34, 0.66), (0.5, 0.5)], color="damp_wall")
    r.hole_back(-0.2, 0.66)
    r.b("RoofSlab", 0.2, 0.2, 1.2, (0.96, 0.64, 0.07), "plum_dk", rot=(0.48, 0.16, 0.04), outline=0.018)
    p = r.q(-0.74, -0.86, 0)  # 떨어진 망루 지붕
    cone(r.nm("CapLow"), (p[0], p[1], 0.3), 0.92, 0.5, 0.34, "plum_dk", verts=4, rot=(0.28, -0.3, 0.9), outline=0.018)
    cone(r.nm("CapUp"), (p[0] - 0.1, p[1] - 0.1, 0.62), 0.52, 0.05, 0.5, "plum_dk", verts=4, rot=(0.28, -0.3, 0.9), outline=0.016)
    p = r.q(0.98, -0.3, 0)  # 쓰러진 종
    r.beam((0.8, -0.5, -0.1), (1.1, 0.2, 0.4), thick=0.08, color="damp_wood")
    cone(r.nm("Bell"), (p[0] + 0.1, p[1] - 0.2, 0.3), 0.3, 0.17, 0.54, "jade_dk", verts=18, rot=(1.2, 0.3, 0.6), outline=0.014)
    for lx, ly in ((0.24, -0.92), (0.46, -1.0)):
        p = r.q(lx, ly, -0.06)
        lantern(r, p[0], p[1], 0.22, 1.1, lit=False)
    r.beam((-0.46, -0.46, 1.0), (0.46, 0.0, 0.5), thick=0.09, color="damp_wood")
    r.post(-0.48, -0.48, 1.0, 0.08)
    moss_on(r, ((0.16, 0.06, 1.36, 0.15), (0.4, 0.2, 1.26, 0.12), (-0.5, 0.0, 1.06, 0.1), (0.34, -0.5, 0.68, 0.1)))
    r.rubble(8, 10, 3)
    r.weeds(12, 4)
    fog(r, x, y, ((1.7, 0.6, 0.55), (-1.7, 0.1, 0.5), (0.3, -2.0, 0.42)))


# ───────── 그 밖의 과제 (facing: x = 화면 오른쪽, -y = 보는 쪽) ─────────

def shelf_pots(r, x, y):
    for k in range(2):
        box(r.nm("Shelf"), (x, y, 0.3 + k * 0.5), (1.05, 0.4, 0.06), "wood_light", outline=0.01)
    for sx in (-1, 1):
        box(r.nm("ShelfLeg"), (x + sx * 0.48, y, 0.45), (0.07, 0.36, 0.9), "wood_dark", outline=0.01)
    for k in range(6):
        px, pz = x - 0.32 + (k % 3) * 0.32, 0.33 + (k // 3) * 0.5
        col = ("celadon", "lantern", "flower_white", "tea_gold", "jade_roof", "lotus")[k]
        cone(r.nm("Ware"), (px, y - 0.03, pz + 0.13), 0.08, 0.13, 0.26, col, verts=14, outline=0.009)
        if k % 2 == 0:
            cyl(r.nm("WareRim"), (px, y - 0.03, pz + 0.27), 0.09, 0.05, col, verts=14, outline=0.006)


def obj_kiln(loc, st, rng):
    """도자기 가마: 벽돌 돔 가마 + 굴뚝 + 도자기 선반 + 물레."""
    x, y = loc
    r = Ruin("Kiln%d" % st, loc, 1.0, rng)
    cyl(r.nm("Pad"), (x, y, 0.06), 1.75, 0.1, "cobble" if st else "soil", verts=28, outline=0.012)
    kx = x - 0.45
    cyl(r.nm("KilnBase"), (kx, y + 0.1, 0.24), 1.02, 0.34, "boulder", verts=24, outline=0.016)
    if st:
        ball(r.nm("KilnDome"), (kx, y + 0.1, 0.42), 0.96, "brick", scale=(1, 1, 1.05), outline=0.02)
        for zz in (0.66, 0.96, 1.2):  # 벽돌 띠
            rr = 0.96 * math.sqrt(max(0.02, 1 - ((zz - 0.42) / 1.01) ** 2)) + 0.01
            cyl(r.nm("KilnBand"), (kx, y + 0.1, zz), rr, 0.05, "wall_brick", verts=24, outline=0.0)
        cyl(r.nm("KilnStack"), (kx + 0.1, y + 0.35, 1.75), 0.24, 0.9, "brick", verts=12, outline=0.016)
        cyl(r.nm("StackRim"), (kx + 0.1, y + 0.35, 2.2), 0.3, 0.12, "stone", verts=12, outline=0.012)
        cyl(r.nm("StackHole"), (kx + 0.1, y + 0.35, 2.27), 0.19, 0.03, "hollow", verts=12, outline=0.0)
        cyl(r.nm("MouthRim"), (kx, y - 0.84, 0.56), 0.44, 0.2, "stone", verts=18, rot=(math.radians(90), 0, 0), outline=0.014)  # 아궁이
        cyl(r.nm("Mouth"), (kx, y - 0.92, 0.56), 0.33, 0.1, "hollow", verts=18, rot=(math.radians(90), 0, 0), outline=0.0)
        for dx, rr, col in ((0.0, 0.2, "lantern"), (-0.13, 0.13, "lantern"), (0.13, 0.13, "lantern"), (0.0, 0.11, "fire")):
            ball(r.nm("Flame"), (kx + dx, y - 1.0 - (0.06 if col == "fire" else 0), 0.46), rr, col, scale=(0.8, 0.5, 1.3), outline=0.0, sub=2)
        shelf_pots(r, x + 1.15, y + 0.15)
        for k in range(5):  # 장작
            cyl(r.nm("Log"), (x - 1.55 + 0.02 * k, y - 0.5 + 0.2 * (k % 3), 0.2 + 0.17 * (k // 3)), 0.095, 0.55, "wood", verts=10, rot=(math.radians(90), 0, 1.57), outline=0.01)
        cyl(r.nm("Wheel"), (x + 0.75, y - 0.95, 0.3), 0.3, 0.1, "wood_light", verts=20, outline=0.012)  # 물레
        cyl(r.nm("WheelLeg"), (x + 0.75, y - 0.95, 0.17), 0.1, 0.22, "wood_dark", verts=10, outline=0.008)
        cone(r.nm("Clay"), (x + 0.75, y - 0.95, 0.5), 0.1, 0.17, 0.3, "wall_brick", verts=16, outline=0.01)
        return
    for k in range(13):  # 무너진 돔: 들쭉날쭉한 벽돌 고리
        t = math.tau * k / 13
        if k in (9, 10):
            continue
        hz = (0.6, 0.9, 1.05, 0.95, 0.7, 0.5, 0.36, 0.24, 0.2, 0, 0, 0.24, 0.4)[k]
        box(r.nm("KilnWall"), (kx + math.cos(t) * 0.82, y + 0.1 + math.sin(t) * 0.82, 0.4 + hz / 2), (0.2, 0.44, hz), "brick", rot=(0, -0.12, t), outline=0.013)
    cyl(r.nm("Ash"), (kx, y + 0.1, 0.43), 0.7, 0.03, "hollow", verts=20, outline=0.0)
    cyl(r.nm("StackOld"), (x + 0.75, y - 1.0, 0.28), 0.24, 1.0, "brick", verts=12, rot=(math.radians(88), 0, 1.0), outline=0.016)
    for k in range(13):
        box(r.nm("Brick"), (x + rng.uniform(-1.4, 1.2), y + rng.uniform(-1.6, -0.6), 0.13), (0.24, 0.14, 0.12), "brick" if k % 3 else "stone", rot=(rng.uniform(-0.3, 0.3), 0, rng.uniform(0, 3)), outline=0.009)
    box(r.nm("ShelfOld"), (x + 1.15, y + 0.25, 0.46), (1.05, 0.4, 0.06), "damp_wood", rot=(0.1, 0.5, 0.1), outline=0.012)
    box(r.nm("ShelfLeg"), (x + 1.55, y + 0.3, 0.4), (0.07, 0.36, 0.8), "damp_wood", rot=(0, 0.2, 0), outline=0.01)
    for k, (dx, dy) in enumerate(((1.0, -0.35), (1.35, -0.5), (0.35, -1.45), (1.6, -0.2))):  # 깨진 그릇
        cone(r.nm("Shard"), (x + dx, y + dy, 0.18), 0.07, 0.15, 0.2, ("celadon", "flower_white", "tea_gold", "lantern")[k], verts=7, rot=(1.2 + 0.2 * k, 0.4, k), outline=0.009)
    moss_at(r, x, y, ((-1.2, 0.2, 1.1), (-0.5, 0.9, 1.4), (0.1, 0.7, 1.2)))
    fog(r, x, y, ((-1.5, -0.9, 0.46), (1.5, 1.0, 0.42)))


def obj_mill(loc, st, rng):
    """물레방아: 꿀색 지붕 방앗간 + 왼쪽 개울에 담긴 큰 물레."""
    x, y = loc
    r = Ruin("WMill%d" % st, loc, 1.0, rng)
    wall, roof, wd = ("wall_cream", "honey_roof", "wood_dark") if st else ("damp_wall", "damp_roof", "damp_wood")
    W_, D_, H_ = 1.9, 1.5, 1.3
    box(r.nm("Found"), (x, y, 0.18), (W_ + 0.2, D_ + 0.2, 0.3), "boulder", outline=0.014)
    wx, wy = x - 1.62, y - 0.35  # 물레 중심
    if st:
        box(r.nm("MWall"), (x, y, 0.3 + H_ / 2), (W_, D_, H_), wall, outline=0.02)
        pts = [(-D_ / 2, 0.3 + H_), (D_ / 2, 0.3 + H_), (0, 0.3 + H_ + 0.62)]
        ic._prism(r.nm("Gable"), pts, W_, wall, (x, y, 0), 0.0, outline=0.014)
        for sx in (-1, 0, 1):
            box(r.nm("MPost"), (x + sx * W_ / 2 * 0.97, y - D_ / 2 - 0.02, 0.3 + H_ / 2), (0.12, 0.08, H_), wd, outline=0.01)
        box(r.nm("MBeam"), (x, y - D_ / 2 - 0.03, 0.3 + H_ - 0.05), (W_ + 0.1, 0.09, 0.12), wd, outline=0.01)
        for sg in (-1, 1):  # 앞뒤로 흐르는 지붕
            box(r.nm("MRoof"), (x, y + sg * 0.47, 0.3 + H_ + 0.34), (W_ + 0.5, 1.22, 0.1), roof, rot=(sg * -0.69, 0, 0), outline=0.018)
        for k in range(3):
            box(r.nm("RoofLine"), (x, y - 0.3 - 0.24 * k, 0.3 + H_ + 0.58 - 0.198 * k), (W_ + 0.5, 0.05, 0.05), "tea_gold", rot=(0.69, 0, 0), outline=0.006)
        box(r.nm("Ridge"), (x, y, 0.3 + H_ + 0.74), (W_ + 0.56, 0.16, 0.12), wd, outline=0.012)
        box(r.nm("MDoor"), (x + 0.42, y - D_ / 2 - 0.05, 0.72), (0.5, 0.08, 0.86), "wood", outline=0.012)
        ball(r.nm("Knob"), (x + 0.58, y - D_ / 2 - 0.12, 0.72), 0.04, "gold_trim", outline=0.004, sub=1)
        box(r.nm("MWin"), (x - 0.46, y - D_ / 2 - 0.05, 1.0), (0.44, 0.07, 0.42), "glass", outline=0.014)
        box(r.nm("MSill"), (x - 0.46, y - D_ / 2 - 0.12, 0.76), (0.56, 0.16, 0.06), "wood_light", outline=0.008)
        for k in range(3):
            ball(r.nm("SillFl"), (x - 0.62 + 0.16 * k, y - D_ / 2 - 0.14, 0.86), 0.075, ("flower_white", "lantern", "flower_yellow")[k], outline=0.006, sub=1)
        for k, dx in enumerate((0.95, 1.25)):  # 찻잎 자루
            ball(r.nm("Sack"), (x + dx, y - 1.0 + 0.16 * k, 0.28), 0.25, "sack", scale=(1, 0.9, 1.15), outline=0.012)
            ball(r.nm("SackTop"), (x + dx, y - 1.0 + 0.16 * k, 0.55), 0.13, "tea_green", scale=(1, 1, 0.6), outline=0.006, sub=2)
    else:
        for sx, hh in ((-1, 1.1), (1, 0.7)):
            box(r.nm("MWallS"), (x + sx * (W_ / 2 - 0.05), y, 0.3 + hh / 2), (0.12, D_, hh), wall, rot=(0, 0.04 * sx, 0), outline=0.016)
        box(r.nm("MWallB"), (x, y + D_ / 2 - 0.05, 0.3 + 0.55), (W_, 0.12, 1.1), wall, outline=0.016)
        box(r.nm("MWallF"), (x - 0.62, y - D_ / 2, 0.3 + 0.36), (0.62, 0.12, 0.72), wall, outline=0.016)
        box(r.nm("MRoof"), (x - 0.1, y + 0.3, 1.42), (W_ + 0.4, 1.1, 0.1), roof, rot=(0.5, -0.16, 0.06), outline=0.018)  # 주저앉은 지붕
        box(r.nm("MRoof"), (x + 0.95, y - 1.05, 0.24), (1.1, 0.8, 0.08), roof, rot=(0.1, 0.2, 0.6), outline=0.016)
        r.beam((-0.1, -0.5, 0.0), (0.5, 0.3, 1.0), thick=0.11, color="damp_wood")
        box(r.nm("MDoor"), (x + 0.2, y - 1.15, 0.12), (0.5, 0.86, 0.07), "damp_wood", rot=(0.06, 0, 0.5), outline=0.012)
        moss_at(r, x, y, ((-0.4, -0.02, 1.56), (0.3, 0.05, 1.4), (0.9, -0.2, 1.05), (-0.62, -0.74, 1.04)))
    R_ = 0.98
    cz = 0.95 if st else 0.62
    skew = 0.0 if st else 0.3  # 파손: 옆으로 기운 물레
    sq = 1.0 if st else 0.82
    box(r.nm("Axle"), (x - 1.1, wy, 0.95 if st else 0.7), (0.9, 0.12, 0.12), wd, outline=0.008)
    for k in range(12):  # 물레 테 (보는 쪽 = -y)
        if not st and k in (0, 1, 5):
            continue
        t = math.tau * k / 12
        px, pz = math.cos(t) * R_ + math.sin(t) * R_ * skew, max(0.06, cz + math.sin(t) * R_ * sq)
        for dy in (-0.2, 0.2):
            box(r.nm("Rim"), (wx + px, wy + dy, pz), (0.1, 0.07, 0.54), "wood" if st else "damp_wood", rot=(0, -t, 0), outline=0.01)
        box(r.nm("Paddle"), (wx + px * 1.03, wy, pz), (0.34, 0.44, 0.06), "wood_light" if st else "damp_wood", rot=(0, -t, 0), outline=0.01)
        if k % 2 == 0 and (st or k in (2, 4, 8)):
            box(r.nm("Spoke"), (wx + px / 2, wy - 0.2, max(0.06, cz + math.sin(t) * R_ / 2)), (R_, 0.06, 0.08), wd, rot=(0, -t, 0), outline=0.008)
    cyl(r.nm("Hub"), (wx, wy - 0.24, cz), 0.17, 0.2, wd, verts=12, rot=(math.radians(90), 0, 0), outline=0.01)
    if st:
        for k in range(7):  # 물보라
            ball(r.nm("Splash"), (wx - 0.8 + 0.27 * k, wy - 0.42, 0.14 + 0.05 * (k % 2)), 0.13, "cloud_w" if k % 2 else "sea_light", scale=(1.2, 0.8, 0.7), outline=0.005, sub=2)
        return
    r.weeds(6, 0)
    fog(r, x, y, ((1.5, 0.4, 0.46), (-0.9, -1.3, 0.4)))


def obj_pavilion(loc, st, rng):
    """다도 정자: 육각 마루, 처마 퍼진 옥색 지붕, 가운데 찻상과 방석."""
    x, y = loc
    r = Ruin("Pav%d" % st, loc, 1.0, rng)
    R_ = 1.3
    cyl(r.nm("PBase"), (x, y, 0.14), R_ + 0.22, 0.26, "stone" if st else "boulder", verts=6, outline=0.016)
    cyl(r.nm("PFloor"), (x, y, 0.32), R_ + 0.05, 0.1, "wood_light" if st else "damp_wood", verts=6, outline=0.014)
    pts = [(x + math.cos(math.tau * k / 6) * R_ * 0.92, y + math.sin(math.tau * k / 6) * R_ * 0.92) for k in range(6)]
    if st:
        for k, (px, py) in enumerate(pts):
            cyl(r.nm("PPost"), (px, py, 1.16), 0.075, 1.62, "lantern", verts=10, outline=0.011)
            if k in (0, 1, 2):  # 뒤쪽 난간
                qx, qy = pts[k + 1]
                ang = math.atan2(qy - py, qx - px)
                box(r.nm("PRail"), ((px + qx) / 2, (py + qy) / 2, 0.74), (R_ * 0.9, 0.07, 0.07), "wood_dark", rot=(0, 0, ang), outline=0.008)
                box(r.nm("PRail"), ((px + qx) / 2, (py + qy) / 2, 0.54), (R_ * 0.9, 0.05, 0.05), "wood_dark", rot=(0, 0, ang), outline=0.006)
        flared_roof(r, x, y, 2.02, R_ + 0.4, 1.2, "jade_roof", "jade_dk", verts=6, rot=math.radians(30))
        for k in (3, 4, 5, 0):
            t = math.tau * k / 6
            lantern(r, x + math.cos(t) * (R_ + 0.2), y + math.sin(t) * (R_ + 0.2), 1.74, 0.95)
        cyl(r.nm("Table"), (x, y - 0.2, 0.58), 0.46, 0.08, "wood", verts=20, outline=0.012)
        cyl(r.nm("TableLeg"), (x, y - 0.2, 0.46), 0.16, 0.2, "wood_dark", verts=12, outline=0.008)
        teapot(r, x + 0.02, y - 0.16, 0.62, 0.85)
        teacup(r, x - 0.3, y - 0.36, 0.62, 0.62, steam=False)
        teacup(r, x + 0.3, y - 0.38, 0.62, 0.62, steam=False)
        for dx, dy, col in ((-0.76, -0.3, "lotus"), (0.76, -0.3, "tea_gold"), (-0.1, -0.86, "celadon")):
            ball(r.nm("Cush"), (x + dx, y + dy, 0.42), 0.23, col, scale=(1.1, 1, 0.42), outline=0.01)
        box(r.nm("PStep"), (x, y - R_ - 0.22, 0.1), (0.8, 0.3, 0.14), "stone", outline=0.012)
        return
    for k, (px, py) in enumerate(pts):
        hz = (1.5, 1.6, 1.3, 0.5, 0.36, 0.9)[k]
        cyl(r.nm("PPost"), (px, py, 0.36 + hz / 2), 0.075, hz, "damp_wood", verts=10, rot=(0.06 * (k % 3 - 1), 0.08 * (k % 2), 0), outline=0.011)
    cone(r.nm("PRoofOld"), (x + 0.1, y + 0.2, 1.36), R_ + 0.36, 0.72, 0.5, "damp_roof", verts=6, rot=(0.34, -0.34, 0.1), outline=0.02)  # 한쪽으로 주저앉은 지붕
    cone(r.nm("PRoofOld2"), (x - 0.06, y + 0.02, 1.76), 0.76, 0.1, 0.62, "damp_roof", verts=6, rot=(0.34, -0.34, 0.1), outline=0.016)
    for k in range(5):
        box(r.nm("PlankOld"), (x + rng.uniform(-0.9, 1.0), y - rng.uniform(0.5, 1.5), 0.42 if k < 2 else 0.1), (rng.uniform(0.5, 0.9), 0.14, 0.05), "damp_wood", rot=(0.05, 0.1, rng.uniform(0, 3)), outline=0.01)
    cyl(r.nm("TableOld"), (x + 0.5, y - 1.0, 0.5), 0.44, 0.08, "wood", verts=20, rot=(1.0, 0.3, 0), outline=0.012)
    cone(r.nm("CupOld"), (x - 0.6, y - 1.25, 0.14), 0.08, 0.14, 0.18, "celadon", verts=12, rot=(1.4, 0, 0.6), outline=0.009)
    moss_at(r, x, y, ((-0.5, -0.5, 1.2), (0.2, -0.7, 1.16), (0.7, -0.2, 1.62)), 0.2)
    fog(r, x, y, ((-1.5, -0.4, 0.46), (1.5, 0.2, 0.5)))


def obj_pond(loc, st, rng):
    """연꽃 연못: 둥근 못 + 큰 연잎과 연꽃, 부들과 돌등."""
    x, y = loc
    r = Ruin("Lotus%d" % st, loc, 1.0, rng)
    rx, ry = 1.95, 1.75

    def ring(f, w=0.05):
        return [(x + math.cos(t) * rx * f * (1 + w * math.sin(3 * t)), y + math.sin(t) * ry * f * (1 + w * math.cos(2 * t))) for t in [math.tau * i / 40 for i in range(40)]]

    vi.poly(r.nm("LBank"), ring(1.14), 0.06, 0.04, "beach" if st else "mud", outline=0.012)
    vi.poly(r.nm("LWater"), ring(1.0), 0.075, 0.03, "water" if st else "murky", outline=0.01)
    for k in range(15):  # 둘레 돌
        t = math.tau * k / 15
        if not st and k % 4 == 1:
            continue
        ball(r.nm("Rim"), (x + math.cos(t) * rx * 1.1, y + math.sin(t) * ry * 1.1, 0.1), rng.uniform(0.15, 0.22), "boulder" if k % 2 else "stone", scale=(1.2, 1, 0.7), outline=0.01, sub=2)
    spots = ((-1.0, 0.5, 0.44), (-0.2, 0.95, 0.4), (0.8, 0.75, 0.46), (1.1, -0.2, 0.36), (-0.9, -0.5, 0.42), (0.1, -0.1, 0.48), (0.6, -0.95, 0.4), (-0.35, -1.15, 0.34))
    if st:
        for k, (dx, dy, rr) in enumerate(spots):
            cyl(r.nm("LPad"), (x + dx, y + dy, 0.1), rr, 0.035, "pad" if k % 2 else "bamboo_lf", verts=18, outline=0.01)
            box(r.nm("PadCut"), (x + dx + rr * 0.6, y + dy - rr * 0.2, 0.121), (rr * 0.7, 0.05, 0.008), "water", rot=(0, 0, -0.3), outline=0.0)
        for dx, dy, f in ((-1.0, 0.5, 1.0), (0.8, 0.75, 1.1), (0.1, -0.1, 1.35), (0.6, -0.95, 1.0), (-0.9, -0.5, 0.8)):  # 연꽃: 겹꽃잎
            for j, (n, rr, z, col) in enumerate(((7, 0.2, 0.17, "lotus"), (5, 0.1, 0.25, "lotus_lt"))):
                for k in range(n):
                    t = math.tau * k / n + j * 0.4
                    ball(r.nm("LPetal"), (x + dx + math.cos(t) * rr * f, y + dy + math.sin(t) * rr * f, z * f + 0.02), 0.12 * f, col, scale=(0.95, 0.95, 1.15), outline=0.007, sub=2)
            ball(r.nm("LCore"), (x + dx, y + dy, 0.34 * f), 0.07 * f, "flower_yellow", outline=0.005, sub=1)
        for k in range(6):  # 부들
            px, py = x - 1.75 + 0.14 * k, y + 1.35 + 0.1 * (k % 2)
            box(r.nm("Reed"), (px, py, 0.5), (0.03, 0.03, 1.0 - 0.1 * (k % 3)), "leaf_dark", rot=(0, 0.1 * (k % 3 - 1), 0), outline=0.0)
            cyl(r.nm("ReedTop"), (px + 0.05 * (k % 3 - 1), py, 1.0 - 0.06 * (k % 3)), 0.05, 0.2, "wood", verts=8, outline=0.006)
        stone_lantern(r, x + 2.0, y - 1.1, 0.95)
        return
    for k, (dx, dy, rr) in enumerate(spots[:6]):
        cyl(r.nm("LPad"), (x + dx, y + dy, 0.1), rr * 0.85, 0.03, "pad_dead", verts=9, rot=(rng.uniform(-0.1, 0.1), rng.uniform(-0.1, 0.1), k), outline=0.01)
    for dx, dy in ((-0.6, 0.2), (0.4, 0.4), (0.9, -0.6)):  # 꺾인 연 줄기
        box(r.nm("Stalk"), (x + dx, y + dy, 0.28), (0.035, 0.035, 0.5), "tea_dead", rot=(0.3, 0.3, 0), outline=0.004)
        ball(r.nm("DeadBud"), (x + dx + 0.12, y + dy - 0.12, 0.46), 0.09, "pad_dead", scale=(1, 1, 0.8), outline=0.007, sub=2)
    for k in range(4):
        ball(r.nm("Scum"), (x + rng.uniform(-1.0, 1.0), y + rng.uniform(-1.0, 0.6), 0.085), rng.uniform(0.2, 0.36), "moss", scale=(1.4, 1, 0.12), outline=0.0, sub=2)
    r.beam((-1.2, -0.7, 0.05), (0.2, -1.2, 0.2), thick=0.16, color="damp_wood")
    stone_lantern(r, x + 2.0, y - 1.1, 0.95, lit=False, lean=0.5)
    fog(r, x, y, ((-0.5, 0.6, 0.6), (1.0, 0.2, 0.46), (-1.8, -0.9, 0.42)))


def obj_field(loc, st, rng):
    """찻잎 밭: 3단 언덕을 따라 둥글게 깎은 차나무 줄, 찻잎 바구니와 종이 우산."""
    x, y = loc
    r = Ruin("TeaF%d" % st, loc, 1.0, rng)
    for w, d, z, off in ((3.3, 3.1, 0.14, 0.0), (2.8, 2.2, 0.62, 1.0), (2.1, 1.3, 1.1, 2.0)):  # 계단 언덕 (뒤로 갈수록 높다)
        vi.poly(r.nm("Terrace"), [(x + math.cos(t) * w, y + off + math.sin(t) * d) for t in [math.tau * i / 36 for i in range(36)]], z, 0.5, "soil" if st else "mud", outline=0.016, side="boulder")
    rows = ((-2.5, 0.14, 1.5), (-1.95, 0.14, 2.1), (-0.72, 0.62, 1.65), (-0.2, 0.62, 2.1), (1.1, 1.1, 1.35), (1.7, 1.1, 1.75), (2.3, 1.1, 1.5))
    for j, (b, z, half) in enumerate(rows):
        n = max(3, int(half * 2 / 0.36))
        for k in range(n + 1):
            px = x - half + 2 * half * k / n
            if st:
                ball(r.nm("TeaLeaf"), (px, y + b, z + 0.17), 0.27, "tea_green" if (j + k) % 3 else "leaf", scale=(1.05, 0.92, 0.88), outline=0.01)
                if (k + j) % 2 == 0:
                    ball(r.nm("TeaBud"), (px + 0.06, y + b - 0.12, z + 0.38), 0.075, "bamboo_lf", scale=(0.8, 0.8, 1.2), outline=0.004, sub=1)
            elif rng.random() < 0.62:
                ball(r.nm("TeaOld"), (px, y + b, z + 0.1), rng.uniform(0.15, 0.22), "tea_dead" if k % 2 else "damp_wood", scale=(1, 1, 0.8), outline=0.01, sub=1)
                box(r.nm("Twig"), (px + 0.04, y + b, z + 0.28), (0.025, 0.025, 0.26), "damp_wood", rot=(rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), 0), outline=0.0)
    if st:
        for dx, dy in ((-2.5, -1.5), (2.45, -1.55)):  # 찻잎 바구니
            cone(r.nm("TBask"), (x + dx, y + dy, 0.3), 0.2, 0.3, 0.36, "wood_light", verts=16, outline=0.012)
            ball(r.nm("TBaskFill"), (x + dx, y + dy, 0.48), 0.26, "tea_green", scale=(1, 1, 0.5), outline=0.008, sub=2)
        px, py = x + 2.35, y - 0.9  # 종이 우산
        box(r.nm("UmbP"), (px, py, 1.1), (0.07, 0.07, 1.9), "wood_dark", outline=0.008)
        cone(r.nm("Umb"), (px, py, 2.1), 0.8, 0.05, 0.42, "lantern", verts=12, outline=0.016)
        ball(r.nm("UmbTop"), (px, py, 2.33), 0.07, "gold_trim", outline=0.006, sub=2)
        return
    for k in range(6):
        ball(r.nm("Moss"), (x + rng.uniform(-2.4, 2.4), y - rng.uniform(0.6, 2.4), 0.16), 0.24, "moss", scale=(1.4, 1, 0.35), outline=0.006, sub=2)
    cone(r.nm("TBask"), (x - 2.0, y - 2.2, 0.24), 0.2, 0.3, 0.36, "damp_wood", verts=16, rot=(1.3, 0, 0.5), outline=0.012)
    cone(r.nm("UmbOld"), (x + 2.1, y - 1.9, 0.34), 0.75, 0.05, 0.4, "curtain_old", verts=12, rot=(2.3, 0.3, 0.4), outline=0.016)
    fog(r, x, y, ((-1.5, -1.0, 0.6), (1.6, -1.2, 0.6), (-3.2, 1.0, 0.55)))


def axis_frame(ang):
    return Vector((math.cos(ang), math.sin(ang), 0)), Vector((-math.sin(ang), math.cos(ang), 0))


def obj_steps(loc, st, rng, ang):
    """안개 돌계단: 뒤로 오르는 넓은 돌계단 + 기와 문 + 돌등. ang = 길 방향(화면 위쪽으로 가는 쪽)."""
    x, y = loc
    r = Ruin("Step%d" % st, loc, 1.0, rng)
    c, (d, n_) = Vector((x, y, 0)), axis_frame(ang)
    for k in range(7):
        if not st and k in (2, 5):
            continue
        p = c + d * (k - 3) * 0.46
        hz = 0.1 + 0.09 * k
        wob = 0 if st else rng.uniform(-0.12, 0.12)
        box(r.nm("StepS"), (p.x, p.y, hz / 2 if st else hz / 2 - 0.02), (0.48, 1.7, hz), ("stone", "rock")[k % 2] if st else "boulder", rot=(wob, wob * 0.7, ang + wob), outline=0.013)
        if not st and k % 2 == 0:
            q = p + n_ * rng.uniform(-0.6, 0.6)
            ball(r.nm("Moss"), (q.x, q.y, hz), 0.2, "moss", scale=(1.3, 1, 0.35), outline=0.006, sub=2)
    top = c + d * 1.1
    if st:
        for sg in (-1, 1):  # 기와를 얹은 나무 문 (붉은 기둥에 가로대만 얹으면 신사 문처럼 보여서 쓰지 않는다)
            p = top + n_ * sg * 0.98
            cyl(r.nm("GateP"), (p.x, p.y, 1.1), 0.12, 2.1, "wood", verts=12, outline=0.013)
            cyl(r.nm("GateF"), (p.x, p.y, 0.14), 0.19, 0.28, "stone", verts=12, outline=0.01)
        box(r.nm("GateB"), (top.x, top.y, 2.08), (0.2, 2.2, 0.16), "wood_dark", rot=(0, 0, ang), outline=0.012)
        for sg in (-1, 1):  # 앞뒤로 흐르는 기와지붕
            p = top + d * sg * 0.27
            box(r.nm("GateR"), (p.x, p.y, 2.4), (0.72, 2.75, 0.1), "jade_roof", rot=(0, sg * 0.62, ang), outline=0.016)
            for k in range(8):
                q = top + d * sg * 0.29 + n_ * (k - 3.5) * 0.34
                box(r.nm("GateTile"), (q.x, q.y, 2.45), (0.7, 0.09, 0.07), "jade_dk", rot=(0, sg * 0.62, ang), outline=0.0)
        box(r.nm("GateRidge"), (top.x, top.y, 2.66), (0.17, 2.85, 0.15), "jade_dk", rot=(0, 0, ang), outline=0.013)
        for sg in (-1, 0, 1):
            p = top + n_ * sg * 0.5 - d * 0.08
            lantern(r, p.x, p.y, 1.72, 0.85)
        for sg in (-1, 1):
            p = c - d * 1.55 + n_ * sg * 1.15
            stone_lantern(r, p.x, p.y, 1.0)
            for k in range(4):  # 양옆 고사리와 흰 꽃
                q = Vector((x, y, 0.14)) + d * (k - 1.2) * 0.62 + n_ * sg * 1.15
                ball(r.nm("SideLeaf"), tuple(q), 0.2, "leaf" if k % 2 else "bamboo_lf", outline=0.009)
                ball(r.nm("SideFl"), (q.x + 0.04, q.y - 0.08, 0.34), 0.075, "flower_white" if k % 2 else "lotus", outline=0.005, sub=1)
        return
    p = top + n_ * 0.98
    cyl(r.nm("GateP"), (p.x, p.y, 0.75), 0.1, 1.4, "damp_wood", verts=12, rot=(0.12, 0.1, 0), outline=0.013)
    p = c + d * 0.3
    box(r.nm("GateB"), (p.x, p.y, 0.62), (0.14, 2.6, 0.13), "damp_wood", rot=(0.28, 0, ang + 0.5), outline=0.013)
    p = c - d * 0.9
    box(r.nm("GateT"), (p.x, p.y, 0.3), (0.3, 2.2, 0.12), "damp_roof", rot=(0.1, 0, ang - 0.7), outline=0.014)
    for sg, ln in ((-1, 0.5), (1, 0.0)):
        p = c - d * 1.55 + n_ * sg * 1.15
        stone_lantern(r, p.x, p.y, 1.0, lit=False, lean=ln)
    for k in range(6):
        p = Vector((x, y, 0.1)) + d * rng.uniform(-2.0, 1.0) + n_ * rng.choice((-1, 1)) * rng.uniform(0.9, 1.4)
        box(r.nm("StoneF"), tuple(p), (0.34, 0.26, 0.18), "boulder", rot=(0.2, 0.1, rng.uniform(0, 3)), outline=0.01)
    a_, b_ = c + n_ * 1.35 + d * 0.4, c - n_ * 1.4 - d * 0.6
    fog(r, 0, 0, [(a_.x, a_.y, 0.48), (b_.x, b_.y, 0.46)])


def obj_bridge(loc, st, rng, ang):
    """흔들 다리: 강을 건너는 밧줄 다리. 늘어진 널판, 네 기둥, 깃발. ang = 길 방향."""
    x, y = loc
    r = Ruin("Rope%d" % st, loc, 1.0, rng)
    c, (d, n_) = Vector((x, y, 0)), axis_frame(ang)
    L, N, M = 2.35, 15, 10

    def deck(t):  # t = -1~1, 가운데가 처진다
        return 0.62 - 0.34 * (1 - t * t)

    for sx in (-1, 1):  # 기둥과 받침돌
        for sg in (-1, 1):
            p = c + d * sx * L + n_ * sg * 0.8
            if st or (sx, sg) != (1, -1):
                box(r.nm("RPost"), (p.x, p.y, 0.8), (0.17, 0.17, 1.55), "lantern" if st else "damp_wood", rot=(0 if st else 0.12 * sg, 0 if st else 0.1 * sx, ang), outline=0.013)
                ball(r.nm("RCap"), (p.x, p.y, 1.62), 0.13, "gold_trim" if st else "moss", outline=0.008, sub=2)
            ball(r.nm("RStone"), (p.x, p.y, 0.14), 0.27, "boulder", scale=(1.2, 1.1, 0.7), outline=0.012, sub=2)
        p = Vector((x, y, 0.3)) + d * sx * (L + 0.2)
        box(r.nm("Ramp"), tuple(p), (0.7, 1.5, 0.12), "stone", rot=(0, sx * 0.5, ang), outline=0.012)
    for k in range(N):
        t = -1 + 2 * (k + 0.5) / N
        if not st and 4 < k < 11:
            continue
        p = Vector((x, y, deck(t) if st else deck(t) - 0.16 * (1 - abs(t)))) + d * t * L
        box(r.nm("RPlank"), tuple(p), (0.26, 1.36, 0.07), ("wood_light" if k % 2 else "wood") if st else "damp_wood",
            rot=(0 if st else rng.uniform(-0.25, 0.25), -math.atan(0.68 * t / L) if st else rng.uniform(-0.3, 0.3), ang + (0 if st else rng.uniform(-0.15, 0.15))), outline=0.01)
    for sg in (-1, 1):  # 밧줄 난간
        prev = None
        for k in range(M + 1):
            t = -1 + 2 * k / M
            if not st and 3 < k < 8:
                prev = None
                continue
            p = Vector((x, y, 1.46 - 0.52 * (1 - t * t))) + d * t * L + n_ * sg * 0.78
            if prev is not None:
                v = p - prev
                o = box(r.nm("Rope"), tuple((p + prev) / 2), (v.length + 0.03, 0.07, 0.07), "rope", outline=0.007)
                o.rotation_euler = v.to_track_quat("X", "Z").to_euler()
            if 0 < k < M:
                z = deck(t)
                box(r.nm("RopeV"), (p.x, p.y, (p.z + z) / 2), (0.035, 0.035, p.z - z), "rope", outline=0.004)
                if st:
                    cone(r.nm("RFlag"), (p.x, p.y - 0.04, p.z - 0.15), 0.12, 0.0, 0.24, ("lantern", "flower_white", "jade_roof", "tea_gold")[k % 4], verts=3, rot=(math.radians(180), 0, ang), outline=0.006)
            prev = p
    if st:
        for sx in (-1, 1):
            p = Vector((x, y, 1.28)) + d * sx * L - n_ * 0.98
            lantern(r, p.x, p.y, p.z, 1.0)
        return
    for k in range(3):  # 물에 늘어진 널
        p = Vector((x, y, 0.12)) + d * rng.uniform(-0.9, 0.9) + n_ * rng.uniform(-0.9, 0.9)
        box(r.nm("RFall"), tuple(p), (0.26, 1.1, 0.07), "damp_wood", rot=(0.1, 0.1, rng.uniform(0, 3)), outline=0.01)
    a_, b_ = c + d * 1.9 - n_ * 1.5, c - d * 2.2 + n_ * 1.5
    fog(r, 0, 0, [(a_.x, a_.y, 0.46), (b_.x, b_.y, 0.5)])


OBJ_FUNCS = {"tea": obj_tea, "post": obj_post, "chief": obj_chief, "kiln": turned(obj_kiln), "mill": turned(obj_mill), "pavilion": turned(obj_pavilion),
             "pond": turned(obj_pond), "field": turned(obj_field), "steps": obj_steps, "bridge": obj_bridge}


# ───────── 마을 자리 갈아 끼우기 ─────────

def plan(iso, center):
    s = v3.Site()
    s.c = center
    s.at = {k: (center[0] + a, center[1] + b) for k, (a, b) in SPOT.items()}
    s.ang = {}
    near = [l for l in iso.ROADS if min(math.dist(p, center) for p in l) < 4]
    _, s.at["steps"], s.ang["steps"] = nearest_on_roads(near, s.at["steps"])
    river = [q for q in iso.RIVERS[0] if abs(q[0] - center[0]) < 6]
    _, s.at["bridge"], s.ang["bridge"] = min((nearest_on_roads(near, q) for q in river), key=lambda v: v[0])
    for k in ("steps", "bridge"):  # 화면 위쪽으로 가는 방향
        if s.ang[k][1] < 0:
            s.ang[k] = (-s.ang[k][0], -s.ang[k][1])
    return s


def quest_point(s, key, P2V):
    return P2V(*s.at[key], QUEST_Z[key])


def resident_points(s, P2V):
    return {rid: P2V(s.at[k][0] + da, s.at[k][1] + db) for rid, (k, da, db) in RESIDENT.items()}


def camera_points(s, P2V):
    a, b = s.c
    return [P2V(a + da, b + db, z) for da in (-11.0, 17.6) for db, z in ((-22.0, 0.0), (16.4, 1.0))]


def bamboo():
    """대나무 한 무더기."""
    rng = random.Random(44)
    for k, (dx, dy, hh) in enumerate(((0, 0, 2.5), (0.24, 0.12, 2.1), (-0.22, 0.14, 2.3), (0.1, -0.22, 1.8), (-0.2, -0.16, 1.6))):
        for j in range(5):
            cyl(f"Bam{k}_{j}", (dx + 0.03 * j * (k % 3 - 1), dy, hh * (j + 0.5) / 5), 0.055, hh / 5 * 0.94, "bamboo", verts=8, outline=0.008)
        for j in range(4):
            t = rng.uniform(0, math.tau)
            ball(f"SL4b{k}_{j}", (dx + math.cos(t) * 0.22, dy + math.sin(t) * 0.22, hh * (0.62 + 0.13 * j)), 0.27 - 0.03 * j, "bamboo_lf" if (k + j) % 2 else "leaf", scale=(1.25, 1.1, 0.62), outline=0.013)


def rebuild(iso, center):
    """섬에서 마을 4 자리만 새로 짓는다 (v3.rebuild 와 같은 흐름)."""
    P2W, W2P, inst = iso.P2W, iso.W2P, iso.inst
    before = set(o.name for o in bpy.data.objects)
    rng = random.Random(404)
    s = plan(iso, center)
    ca, cb = center

    def mine(a, b):
        """마을 4 땅: 마을 1·2 그림이 덮는 네모를 뺀다 (평면 거리로 어림)."""
        da, db = a - ca, b - cb
        if not (-12.5 < da < 18.5 and -24 < db < 17):
            return False
        if db < 5.6 and da < -5.2:   # 마을 2 네모
            return False
        if -11 < da < -3.7 and -10.6 < db < -4.4:  # 마을 2 과수원 밭
            return False
        if abs(da) > 2.5 and b > min(iso.RIVERS[0], key=lambda q: abs(q[0] - a))[1]:  # 강 건너 (다리 앞만 빼고)
            return False
        return not (db < -1.6 and da > 4.2)   # 마을 1 네모

    for o in list(bpy.data.objects):
        if o.name.startswith("V04") and not o.name.startswith(("V04Plaza", "V04Stone")):
            bpy.data.objects.remove(o)
    bpy.context.view_layer.update()
    bx, by = P2W(*s.at["bridge"])
    for o in list(bpy.data.objects):  # 부서진 옛 다리 (자리가 메시에 구워져 있을 수 있어 상자 중심으로 잰다)
        if o.name.startswith("Bridge0_"):
            c = o.matrix_world @ (sum((Vector(v) for v in o.bound_box), Vector()) / 8)
            if math.hypot(c.x - bx, c.y - by) < 4.5:
                bpy.data.objects.remove(o)

    ponds = []
    for o in bpy.data.objects:
        if o.name.startswith("Pond") and o.name.endswith("Bank"):
            pts = [W2P(v.co.x, v.co.y) for v in o.data.vertices]
            xs, ys = [q[0] for q in pts], [q[1] for q in pts]
            ponds.append(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, (max(xs) - min(xs)) / 2 + 0.5, (max(ys) - min(ys)) / 2 + 0.5))
    # 물레방아 개울: 강 → 가까운 연못
    ma, mb = s.at["mill"]
    rv = min(iso.RIVERS[0], key=lambda q: abs(q[0] - (ma - 3.0)))
    pd = min(ponds, key=lambda p: math.dist(p[:2], (ma - 3, mb)))
    print("V04 river", [round(v - c, 2) for v, c in zip(rv, center)], "pond", [round(v, 2) for v in (pd[0] - ca, pd[1] - cb, pd[2], pd[3])], "bridge", [round(v - c, 2) for v, c in zip(s.at["bridge"], center)], flush=True)
    brook = iso.smooth([rv, (ma - 1.9, mb + 1.6), (ma - 1.75, mb - 0.5), (ma - 2.6, mb - 2.0), (pd[0] + pd[2] * 0.4, pd[1])], 7)

    def blocked(a, b, kind, pad=0.0):
        tall = kind.startswith(("tree", "pine", "bamboo"))
        for k, (x, y) in s.at.items():
            rr = CLEAR[k] + pad
            if math.hypot(a - x, (b - y) * 0.8) < rr + (0.5 if tall else 0.0):
                return True
            if tall and abs(a - x) < rr and 0 < y - b < rr + 3.4:
                return True
        return iso.dist_to_polyline((a, b), brook) < (1.5 if tall else 1.0)

    old_props = ("debris", "tape", "weeds", "barrel", "crates", "planter", "lamp", "cart", "logs", "stump")
    for o in list(bpy.data.objects):
        if not o.name.startswith("I_"):
            continue
        a, b = W2P(o.location.x, o.location.y)
        if not mine(a, b):
            continue
        kind = o.name[2:].split(".")[0]
        near = math.hypot(a - ca, (b - cb) * 0.8)
        if (kind in old_props and near < 12) or blocked(a, b, kind) or near < 3.6:
            bpy.data.objects.remove(o)

    iso.use_collection("BG")
    iso.ribbon_plan("W4Bank", brook[1:], 2.0, 0.036, "beach")
    iso.ribbon_plan("W4Brook", brook, 1.3, 0.046, "water")

    def walk(name, pts, w=0.85):
        iso.ribbon_plan(name, iso.smooth(pts, 5), w, 0.034, "cobble")

    for key in ("tea", "chief", "post"):
        x, y = P2W(*s.at[key])
        door = W2P(x - 0.12 * SIZE[key], y - 1.15 * SIZE[key])
        edge = (ca + (door[0] - ca) * 0.36, cb + (door[1] - cb) * 0.2 + (1.0 if door[1] > cb else -1.0))  # 광장 안까지 잇는다
        walk(f"W4Walk{key}", [door, ((door[0] + edge[0]) / 2 + 0.3, (door[1] + edge[1]) / 2), edge])
    ka, kb = s.at["kiln"]
    fa, fb = s.at["field"]
    pa, pb = s.at["post"]
    (qa, qb), (va, vb) = s.at["pond"], s.at["pavilion"]
    walk("W4Walkkiln", [(ka - 1.0, kb - 0.6), ((ka + ca) / 2 + 1.0, cb + 1.0), (ca + 2.2, cb + 0.4)])
    walk("W4Walkfield", [(ka + 1.4, kb + 0.2), ((ka + fa) / 2, kb + 0.5), (fa - 2.6, fb - 1.6)], 0.8)
    walk("W4Walkpond", [(pa + 0.6, pb - 3.0), (qa - 2.4, qb + 1.6), (qa - 2.9, qb - 1.4), (va + 0.2, vb + 1.2)], 0.7)
    # 광장 가운데: 큰 찻주전자 돌상
    r = Ruin("W4Mid", P2W(ca, cb), 1.0, rng)
    cx, cy = P2W(ca, cb)
    for rad, z, col in ((0.95, 0.16, "stone"), (0.62, 0.42, "boulder")):
        cyl(r.nm("Ring"), (cx, cy, z / 2 + 0.02), rad, z, col, verts=22, outline=0.014)
    facing(lambda loc, st, g: teapot(r, loc[0], loc[1], 0.44, 2.1, "celadon"))((cx, cy), 1, rng)
    for t in (0.35, 2.7, 5.2):
        inst("lamp", ca + math.cos(t) * 3.1, cb + math.sin(t) * 3.0)
    inst("bench", ca + 1.3, cb - 2.9, rotz=math.pi / 4)

    iso.proto("bamboo", bamboo)
    iso.use_collection("BG")
    placed = []
    for o in list(bpy.data.objects):  # 마을 안 나무 일부를 대나무로
        if o.name.startswith(("I_tree", "I_pine")):
            a, b = W2P(o.location.x, o.location.y)
            if mine(a, b):
                placed.append((a, b))
                if rng.random() < 0.4:
                    o.instance_collection = iso.PROTO["bamboo"]
    for _ in range(1500):
        a, b = ca + rng.uniform(-12, 18), cb + rng.uniform(-22, 15.5)
        if not mine(a, b) or not iso.inside_island(a, b, 2.4) or iso.near_road(a, b, 1.15) or iso.near_river(a, b, 2.2) or blocked(a, b, "fl", 0.1) or math.hypot(a - ca, (b - cb) * 0.8) < 3.8:
            continue
        if any(((a - x) / rx) ** 2 + ((b - y) / ry) ** 2 < 1 for x, y, rx, ry in ponds) or any(math.dist((a, b), q) < 1.45 for q in placed):
            continue
        placed.append((a, b))
        u = rng.random()
        if u < 0.12 and not blocked(a, b, "bamboo") and not iso.near_road(a, b, 1.8):
            inst("bamboo", a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.85, 1.1))
        elif u < 0.62:
            inst(rng.choice(["fl_white", "fl_white", "fl_pink", "fl_yellow"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.8, 1.15))
        elif u < 0.9:
            inst(rng.choice(["bush", "bush_white"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.7, 0.95))
        else:
            inst(rng.choice(["rock0", "rock1", "mushroom"]), a, b, rotz=rng.uniform(0, 3), s=rng.uniform(0.6, 0.9))

    for key in OBJECTS:
        for st in (0, 1):
            iso.use_collection(f"OBJ4_{key}_{st}")
            org = random.Random(zlib.crc32(("V04" + key).encode()))
            loc = P2W(*s.at[key])
            if key in s.ang:
                wx, wy = P2W(*s.ang[key])
                OBJ_FUNCS[key](loc, st, org, math.atan2(wy, wx))
            else:
                OBJ_FUNCS[key](loc, st, org)
    iso.use_collection("BG")

    frng = random.Random(41)
    for name in sorted(set(o.name for o in bpy.data.objects) - before):
        o = bpy.data.objects[name]
        if o.type == "MESH" and (name.startswith("SL4") or "Leaf" in name):
            if len(o.data.vertices) >= 42:
                ic.fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
    bpy.context.scene.collection.children.unlink(iso.PROTO["bamboo"])
    return s
