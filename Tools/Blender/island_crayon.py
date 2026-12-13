# CatMergeTown 로비 섬 — 2D 크레용 느낌 렌더 (12-02 피드백: 마을이 캐릭터 손그림 퀄리티를 못 따라감)
# island_b.py 와 같은 섬·마을·카메라(핀 좌표 그대로)를 만들고, 재질만 손그림처럼 바꾼다:
#   - 단색 PBR → 3단 셀 음영(Shader to RGB) + 크레용 결(늘린 노이즈) + 종이 얼룩
#   - 갈색 외곽선(inverted hull) 두껍게, 바다·강엔 물결 결
# 실행:
#   blender --background --factory-startup --python Tools/Blender/island_crayon.py -- <out_dir> [test]
#   test: V01 주변만 잘라 빠르게 렌더 (crop_test.png)
# 결과: <out_dir>/tile_<열>_<행>.png 16장 (이어 붙이면 8192 lobby_world, 핀은 island_b.py 의 lobby_pins.txt 와 같다)
# V01·V02 자리는 비워 두고 게임(LobbyLayout.villageArts)이 손그림 디오라마를 얹는다.
import bpy
import math
import os
import random
import sys
import zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("island_crayon_render")
TEST = len(ARGV) > 1 and ARGV[1] == "test"
sys.argv = sys.argv[:sys.argv.index("--") + 1] + [OUT_DIR] if "--" in sys.argv else sys.argv
import island_b as ib  # noqa: E402
from mathutils import Vector  # noqa: E402

OUTLINE_SCALE = 2.6   # 외곽선 두께 배율 (손그림처럼 굵게)
OUTLINE_COL = (0.45, 0.29, 0.16)
STRONG = {"grass", "beach", "sand", "dirt", "path", "field_green", "locked_grass", "hill", "wheat_field"}
WATER = {"sea", "sea_light", "water", "water_deep"}
MEADOW = {"grass", "hill", "field_green", "locked_grass"}  # 풀밭: 얼룩 + 꽃 점
# 손그림 디오라마(Art/Restore)·NPC 팔레트에서 뽑은 색 (12-02 2차 피드백: 쉼터는 좋은데 전체 배경이 NPC 와 톤이 안 맞음)
# 디오라마 풀 ≈ (196,179,37)/(172,173,42) 노란 올리브, 흙 (243,190,105), 물 (88,187,214), 절벽 (212,140,63)
TINT = {
    "sea": (0.40, 0.72, 0.84),
    "sea_light": (0.72, 0.89, 0.92),
    "water": (0.38, 0.73, 0.84),
    "water_deep": (0.30, 0.62, 0.78),
    "grass": (0.66, 0.71, 0.27),
    "grass_dark": (0.50, 0.58, 0.20),
    "hill": (0.62, 0.68, 0.25),
    "field_green": (0.70, 0.72, 0.30),
    "locked_grass": (0.64, 0.66, 0.36),
    "leaf": (0.53, 0.64, 0.20),
    "leaf_dark": (0.40, 0.52, 0.16),
    "leaf_mid": (0.47, 0.585, 0.18),  # 앞쪽 그늘 뭉치 (A16: leaf_dark 는 얼룩처럼 보였다)
    "pine": (0.36, 0.50, 0.22),
    "trunk": (0.55, 0.36, 0.20),
    "beach": (0.95, 0.82, 0.55),
    "sand": (0.95, 0.82, 0.55),
    "path": (0.93, 0.75, 0.45),
    "dirt": (0.90, 0.70, 0.40),
    "cliff": (0.80, 0.55, 0.28),
    "cliff_dark": (0.62, 0.40, 0.20),
    "stone": (0.80, 0.76, 0.66),
    "rock": (0.74, 0.70, 0.62),
    "ruin_wall": (0.90, 0.82, 0.66),
    "ruin_roof": (0.72, 0.50, 0.38),
    "wall": (0.97, 0.91, 0.76),
    "roof": (0.93, 0.45, 0.36),
    "barn": (0.88, 0.45, 0.34),
    "blue_roof": (0.45, 0.58, 0.80),
}


def lin(c):
    return tuple(x ** 2.2 for x in c)


def node(nt, t, x, y, **inputs):
    n = nt.nodes.new(t)
    n.location = (x, y)
    for k, v in inputs.items():
        n.inputs[k].default_value = v
    return n


def stroke_noise(nt, x, y, scale, stretch, angle, detail=3.0):
    """세계 좌표 기준, 한 방향으로 늘린 노이즈 = 크레용 결."""
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    geo.location = (x - 600, y)
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.location = (x - 400, y)
    mp.inputs["Rotation"].default_value = (0, 0, math.radians(angle))
    mp.inputs["Scale"].default_value = (scale, scale * stretch, scale)
    nt.links.new(geo.outputs["Position"], mp.inputs["Vector"])
    nz = node(nt, "ShaderNodeTexNoise", x - 200, y, Detail=detail, Roughness=0.6)
    nz.inputs["Scale"].default_value = 1.0
    nt.links.new(mp.outputs[0], nz.inputs["Vector"])
    return nz


def ramp(nt, x, y, stops, interp="LINEAR"):
    r = nt.nodes.new("ShaderNodeValToRGB")
    r.location = (x, y)
    r.color_ramp.interpolation = interp
    els = r.color_ramp.elements
    while len(els) > len(stops):
        els.remove(els[-1])
    while len(els) < len(stops):
        els.new(0.5)
    for e, (p, v) in zip(els, stops):
        e.position = p
        e.color = (v, v, v, 1) if isinstance(v, float) else (*v, 1)
    return r


def mul(nt, x, y, a, b):
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = "MULTIPLY"
    m.location = (x, y)
    m.inputs["Factor"].default_value = 1.0
    nt.links.new(a, m.inputs[6])
    nt.links.new(b, m.inputs[7])
    return m.outputs[2]


def crayon(m, color_srgb, water=False, outline=False, strong=False, meadow=False, leafy=False):
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = node(nt, "ShaderNodeOutputMaterial", 1400, 0)
    base = node(nt, "ShaderNodeRGB", 0, 300)
    base.outputs[0].default_value = (*lin(color_srgb), 1)

    if outline:
        g = stroke_noise(nt, 600, -200, 9.0, 0.25, 30)
        gr = ramp(nt, 800, -200, [(0.35, 0.75), (0.65, 1.15)])
        nt.links.new(g.outputs["Fac"], gr.inputs[0])
        col = mul(nt, 1000, 0, base.outputs[0], gr.outputs[0])
        em = node(nt, "ShaderNodeEmission", 1200, 0, Strength=1.0)
        nt.links.new(col, em.inputs["Color"])
        nt.links.new(em.outputs[0], out.inputs[0])
        return

    # 셀 음영: 빛 받는 양 → 3단 (그늘은 따뜻한 보라빛 갈색으로)
    dif = node(nt, "ShaderNodeBsdfDiffuse", 0, 0)
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    s2r.location = (200, 0)
    nt.links.new(dif.outputs[0], s2r.inputs[0])
    bw = nt.nodes.new("ShaderNodeRGBToBW")
    bw.location = (380, 0)
    nt.links.new(s2r.outputs["Color"], bw.inputs[0])
    # 손그림처럼 부드러운 음영 (그늘은 따뜻한 갈색빛, 밝은 쪽은 살짝 노랗게)
    shade = ramp(nt, 540, 0, [(0.05, (0.72, 0.62, 0.58)), (0.30, (0.90, 0.84, 0.80)), (0.50, (1.0, 1.0, 1.0)), (0.9, (1.06, 1.04, 0.96))], "EASE")
    nt.links.new(bw.outputs[0], shade.inputs[0])
    if meadow:
        # 풀밭 얼룩: 큰 노이즈로 밝은 올리브 ↔ 진한 풀색이 번갈아 (디오라마 풀밭처럼)
        pz = stroke_noise(nt, 300, 500, 0.35, 1.0, 0, 3.0)
        pzr = ramp(nt, 450, 500, [(0.38, (0.80, 0.86, 0.78)), (0.5, (1.0, 1.0, 1.0)), (0.62, (1.10, 1.06, 0.86))], "EASE")
        nt.links.new(pz.outputs["Fac"], pzr.inputs[0])
        base_out = mul(nt, 600, 400, base.outputs[0], pzr.outputs[0])
    else:
        base_out = base.outputs[0]
    col = mul(nt, 800, 200, base_out, shade.outputs[0])

    if meadow:
        # 꽃·잔풀 점: 보로노이 칸마다 작은 점, 큰 노이즈가 높은 곳에만 (무리지어 핀 꽃)
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        geo.location = (300, 800)
        vo = nt.nodes.new("ShaderNodeTexVoronoi")
        vo.location = (500, 800)
        vo.inputs["Scale"].default_value = 2.0  # 칸 ≈ 0.5 (8192 지도에서 약 23px), 꽃 점 반지름 ≈ 2~3px
        nt.links.new(geo.outputs["Position"], vo.inputs["Vector"])
        dot = ramp(nt, 700, 800, [(0.08, 1.0), (0.13, 0.0)], "LINEAR")
        nt.links.new(vo.outputs["Distance"], dot.inputs[0])
        cl = stroke_noise(nt, 700, 1000, 0.6, 1.0, 0, 2.0)
        clr = ramp(nt, 850, 1000, [(0.52, 0.0), (0.60, 1.0)], "LINEAR")
        nt.links.new(cl.outputs["Fac"], clr.inputs[0])
        mask = nt.nodes.new("ShaderNodeMath")
        mask.operation = "MULTIPLY"
        mask.location = (900, 850)
        nt.links.new(dot.outputs[0], mask.inputs[0])
        nt.links.new(clr.outputs[0], mask.inputs[1])
        # 칸 색(무작위)으로 흰·노랑·분홍 꽃
        hue = nt.nodes.new("ShaderNodeSeparateColor")
        hue.location = (700, 650)
        nt.links.new(vo.outputs["Color"], hue.inputs[0])
        fl = ramp(nt, 850, 650, [(0.0, lin((0.98, 0.96, 0.88))), (0.4, lin((0.99, 0.84, 0.35))), (0.7, lin((0.96, 0.62, 0.70)))], "CONSTANT")
        nt.links.new(hue.outputs[0], fl.inputs[0])
        mx = nt.nodes.new("ShaderNodeMix")
        mx.data_type = "RGBA"
        mx.location = (1050, 300)
        nt.links.new(mask.outputs[0], mx.inputs["Factor"])
        nt.links.new(col, mx.inputs[6])
        nt.links.new(fl.outputs[0], mx.inputs[7])
        col = mx.outputs[2]

    if leafy:
        # 잎 붓자국 (A16): 칸마다 작은 얼룩, 일부만 밝게·일부만 어둡게 → 잎이 겹친 느낌
        lg = nt.nodes.new("ShaderNodeNewGeometry")
        lmap = nt.nodes.new("ShaderNodeMapping")
        lmap.inputs["Rotation"].default_value = (0, 0, math.radians(35))
        lmap.inputs["Scale"].default_value = (LEAF_DAB_SCALE, LEAF_DAB_SCALE * 0.45, LEAF_DAB_SCALE * 0.8)
        nt.links.new(lg.outputs["Position"], lmap.inputs["Vector"])
        lv = nt.nodes.new("ShaderNodeTexVoronoi")
        lv.inputs["Scale"].default_value = 1.0
        nt.links.new(lmap.outputs[0], lv.inputs["Vector"])
        lh = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(lv.outputs["Color"], lh.inputs[0])
        tone = ramp(nt, 850, 1300, [(0.0, (0.88, 0.92, 0.88)), (0.30, (1.0, 1.0, 1.0)), (0.62, (1.14, 1.10, 1.0))], "CONSTANT")
        nt.links.new(lh.outputs[0], tone.inputs[0])
        edge = ramp(nt, 850, 1500, [(0.36, 1.0), (0.50, 0.0)], "EASE")
        nt.links.new(lv.outputs["Distance"], edge.inputs[0])
        lm = nt.nodes.new("ShaderNodeMix")
        lm.data_type = "RGBA"
        lm.inputs[6].default_value = (1, 1, 1, 1)
        nt.links.new(edge.outputs[0], lm.inputs["Factor"])
        nt.links.new(tone.outputs[0], lm.inputs[7])
        col = mul(nt, 950, 250, col, lm.outputs[2])
        # 잎 뭉치 사이 골은 그늘지게, 볼록한 곳은 밝게 (fluff 가 꼭짓점마다 적어 둔 높이. 없으면 1 = 그대로)
        at = nt.nodes.new("ShaderNodeAttribute")
        at.attribute_name = "puff"
        pr_ = ramp(nt, 850, 1700, [(0.0, (1.0, 1.0, 1.0)), (0.02, (0.60, 0.68, 0.60)), (0.45, (0.90, 0.94, 0.88)), (1.0, (1.14, 1.10, 1.0))])
        nt.links.new(at.outputs["Fac"], pr_.inputs[0])
        col = mul(nt, 980, 250, col, pr_.outputs[0])

    # 크레용 결 (가는 줄) + 종이 얼룩 (큰 무늬)
    if water:
        g = stroke_noise(nt, 600, -300, 1.6, 0.12, 0, 2.0)
        gr = ramp(nt, 800, -300, [(0.50, 0.97), (0.58, 1.0), (0.66, 1.22)], "LINEAR")
    else:
        g = stroke_noise(nt, 600, -300, 7.0, 0.18, 35)
        k = 1.8 if strong else 1.0  # 넓은 바닥(풀밭·모래)은 결을 더 진하게
        gr = ramp(nt, 800, -300, [(0.30, 1 - 0.14 * k), (0.55, 1.0), (0.72, 1 + 0.10 * k)])
    nt.links.new(g.outputs["Fac"], gr.inputs[0])
    col = mul(nt, 1000, 100, col, gr.outputs[0])
    p = stroke_noise(nt, 600, -600, 0.08, 1.0, 0, 4.0)
    pr = ramp(nt, 800, -600, [(0.35, 0.93), (0.65, 1.06)])
    nt.links.new(p.outputs["Fac"], pr.inputs[0])
    col = mul(nt, 1150, 0, col, pr.outputs[0])

    em = node(nt, "ShaderNodeEmission", 1250, 0, Strength=1.0)
    nt.links.new(col, em.inputs["Color"])
    nt.links.new(em.outputs[0], out.inputs[0])


def crayonize():
    C = ib.v1.C
    for key, m in list(ib.v1._mats.items()):
        if key == "outline":
            crayon(m, OUTLINE_COL, outline=True)
            continue
        crayon(m, TINT.get(key, C[key]), water=key in WATER, strong=key in STRONG, meadow=key in MEADOW, leafy=key in LEAFY)
    for o in bpy.data.objects:
        for md in o.modifiers:
            if md.type == "SOLIDIFY" and md.name == "Outline":
                md.thickness *= OUTLINE_SCALE
    # 바다 물결 막대(3D 띠)는 크레용 물결로 대신한다
    for o in list(bpy.data.objects):
        if o.name.startswith("Ripple"):
            bpy.data.objects.remove(o)


# ───────── 손그림 디오라마 급 집 (12-02 2차: 도형 합친 집 → 기와·창틀·덧문·화분·굴뚝 있는 오두막) ─────────

def _prism(name, pts, length, color, loc, rot, outline=0.02):
    """옆면 다각형(로컬 y,z)을 로컬 x 로 length 만큼 민 기둥 (박공 벽)."""
    me = bpy.data.meshes.new(name)
    n = len(pts)
    vs = [(-length / 2, y, z) for y, z in pts] + [(length / 2, y, z) for y, z in pts]
    faces = [list(range(n))[::-1], list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    me.from_pydata(vs, [], faces)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (0, 0, rot)
    return ib.finish(o, color, outline)


def _shade(key, k):
    """팔레트에 진한/밝은 변형 색을 만든다 (재질 이름 key_dk 등)."""
    name = f"{key}_{'dk' if k < 1 else 'lt'}"
    if name not in ib.v1.C:
        base = TINT.get(key, ib.v1.C[key])
        ib.v1.C[name] = tuple(min(1.0, c * k) for c in base)
    return name


SHUTTER = ["shutter_green", "shutter_blue", "shutter_red"]


def cozy_house(name, loc, size=1.0, colors=("wall", "roof"), rot=0.0, door_side=-1):
    C = ib.v1.C
    C.setdefault("shutter_green", (0.45, 0.62, 0.38))
    C.setdefault("shutter_blue", (0.42, 0.58, 0.78))
    C.setdefault("shutter_red", (0.80, 0.40, 0.32))
    box, cyl, ball = ib.box, ib.cyl, ib.ball
    s = size
    ruin = colors[0] == "ruin_wall"
    wall, roof = colors
    w, d, h = 1.3 * s, 1.1 * s, 0.95 * s
    x0, y0 = loc
    c, sn = math.cos(rot), math.sin(rot)

    def P(lx, ly, z):
        return (x0 + c * lx - sn * ly, y0 + sn * lx + c * ly, z)

    base = 0.15 + 0.12 * s
    top = base + h
    rnd = random.Random(zlib.crc32(name.encode()) & 0xFFFF)  # hash() 는 켤 때마다 값이 달라 그림이 매번 바뀌었다
    box(f"{name}Found", P(0, 0, 0.15 + 0.06 * s), (w + 0.12 * s, d + 0.12 * s, 0.12 * s), "stone", rot=(0, 0, rot), outline=0.012, bevel=0.03 * s)
    box(f"{name}Wall", P(0, 0, base + h / 2), (w, d, h), wall, rot=(0, 0, rot), outline=0.02, bevel=0.03 * s)
    # 반목조: 모서리 기둥 + 윗보
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(f"{name}Post{sx}{sy}", P(sx * w / 2, sy * d / 2, base + h / 2), (0.09 * s, 0.09 * s, h), "wood_dark", rot=(0, 0, rot), outline=0.01)
    box(f"{name}Beam", P(0, 0, top - 0.03 * s), (w + 0.06 * s, d + 0.06 * s, 0.07 * s), "wood_dark", rot=(0, 0, rot), outline=0.01)
    # 박공 벽 (지붕 아래 삼각형)
    rh = 0.62 * s
    _prism(f"{name}Gable", [(-d / 2, top), (d / 2, top), (0, top + rh)], w * 0.98, wall, P(0, 0, 0), rot, outline=0.015)
    # 지붕: 처마가 나온 두 판 + 기와 줄 + 용마루
    over = 0.2 * s
    half = d / 2 + over
    ang = math.atan2(rh + over * rh / (d / 2), half)
    L = math.hypot(half, rh + over * rh / (d / 2))
    thk = 0.09 * s
    roof_dk = _shade(roof, 0.78)
    for sgn in (-1, 1):
        if ruin and sgn == 1 and rnd.random() < 0.7:
            # 부서진 지붕: 반쪽은 판 몇 장만 남는다
            for k in range(3):
                t = (k - 1) * 0.3 * L
                yc = sgn * (half / 2 + math.cos(ang) * t)
                zc = top + rh / 2 - math.sin(ang) * t
                box(f"{name}Plank{k}", P(rnd.uniform(-0.3, 0.3) * w, yc, zc), (0.12 * s, L * 0.5, 0.04 * s), "wood",
                    rot=(-sgn * ang + rnd.uniform(-0.3, 0.3), 0, rot + rnd.uniform(-0.4, 0.4)), outline=0.008)
            continue
        yc, zc = sgn * half / 2, top + rh / 2 - over * rh / (d / 2) / 2 + 0.02 * s
        box(f"{name}Roof{sgn}", P(0, yc, zc), (w + 0.36 * s, L, thk), roof, rot=(-sgn * ang, 0, rot), outline=0.02, bevel=0.02 * s)
        u = (sgn * math.cos(ang), -math.sin(ang))
        nrm = (sgn * math.sin(ang), math.cos(ang))
        for k, t in enumerate((-0.32, -0.05, 0.22, 0.45)):
            ty = yc + u[0] * t * L + nrm[0] * (thk / 2 + 0.012 * s)
            tz = zc + u[1] * t * L + nrm[1] * (thk / 2 + 0.012 * s)
            if ruin and rnd.random() < 0.35:
                continue
            box(f"{name}Tile{sgn}{k}", P(0, ty, tz), (w + 0.38 * s, 0.07 * s, 0.035 * s), roof_dk, rot=(-sgn * ang, 0, rot), outline=0.0)
    box(f"{name}Ridge", P(0, 0, top + rh + 0.03 * s), (w + 0.42 * s, 0.14 * s, 0.09 * s), roof_dk, rot=(0, 0, rot), outline=0.01, bevel=0.02 * s)
    # 굴뚝
    box(f"{name}Chim", P(w * 0.28, -d * 0.18, top + rh * 0.7), (0.22 * s, 0.22 * s, 0.62 * s), "stone", rot=(0, 0, rot), outline=0.012, bevel=0.02 * s)
    box(f"{name}ChimCap", P(w * 0.28, -d * 0.18, top + rh * 0.7 + 0.33 * s), (0.28 * s, 0.28 * s, 0.06 * s), "stone_dk" if "stone_dk" in C else _shade("stone", 0.8), rot=(0, 0, rot), outline=0.01)
    # 문 (틀 + 문짝 + 계단 + 등)
    fy = door_side * (d / 2)
    box(f"{name}DoorF", P(-0.12 * s, fy + door_side * 0.02 * s, base + 0.32 * s), (0.42 * s, 0.05 * s, 0.66 * s), "wood_light", rot=(0, 0, rot), outline=0.01)
    box(f"{name}Door", P(-0.12 * s, fy + door_side * 0.045 * s, base + 0.29 * s), (0.30 * s, 0.04 * s, 0.56 * s), "wood_dark", rot=(0, 0, rot), outline=0.008)
    box(f"{name}Step", P(-0.12 * s, fy + door_side * 0.16 * s, 0.15 + 0.05 * s), (0.5 * s, 0.24 * s, 0.1 * s), "stone", rot=(0, 0, rot), outline=0.008)
    if not ruin:
        ball(f"{name}Lamp", P(0.16 * s, fy + door_side * 0.08 * s, base + 0.62 * s), 0.06 * s, "lamp_light", outline=0.006, sub=1)
    # 창: 앞면 1 + 옆면 2 (틀·유리·덧문·화분)
    sh = SHUTTER[rnd.randrange(len(SHUTTER))]
    wins = [(0.36 * s, fy, 0.0, door_side), (w / 2, 0.0, math.pi / 2, 1), (-w / 2, 0.0, math.pi / 2, -1)]
    for i, (lx, ly, wr, side) in enumerate(wins):
        def Q(a, out, z, lx=lx, ly=ly, wr=wr, side=side):
            # 창 면 기준: a = 가로, out = 바깥쪽
            if wr == 0.0:
                return P(lx + a, ly + side * out, z)
            return P(lx + side * out, ly + a, z)
        rr = (0, 0, rot + wr)
        zc = base + 0.55 * s
        box(f"{name}WinF{i}", Q(0, 0.02 * s, zc), (0.32 * s, 0.05 * s, 0.30 * s), "wood_light", rot=rr, outline=0.008)
        box(f"{name}Win{i}", Q(0, 0.045 * s, zc), (0.22 * s, 0.03 * s, 0.20 * s), "glass", rot=rr, outline=0.0)
        if ruin and rnd.random() < 0.5:
            continue
        for sx in (-1, 1):
            box(f"{name}Sh{i}{sx}", Q(sx * 0.22 * s, 0.04 * s, zc), (0.09 * s, 0.035 * s, 0.30 * s), sh, rot=rr, outline=0.006)
        box(f"{name}Box{i}", Q(0, 0.09 * s, zc - 0.2 * s), (0.34 * s, 0.12 * s, 0.08 * s), "wood", rot=rr, outline=0.006)
        for k in range(3):
            ball(f"{name}Fl{i}{k}", Q((k - 1) * 0.1 * s, 0.1 * s, zc - 0.13 * s), 0.05 * s,
                 rnd.choice(["flower_pink", "flower_yellow", "flower_white", "leaf"]), outline=0.004, sub=1)


LEAFY = {"leaf", "leaf_dark", "leaf_mid"}
LEAF_DAB_SCALE = 12.0  # 칸 ≈ 0.08 x 0.18 (나무 잎 반지름 0.72)


def fluff(o, rng):
    """거친 다각형 공 → 잎 뭉치가 올록볼록한 매끈한 덩어리 (A16). 크기(둘레 상자)는 그대로."""
    import bmesh
    old = o.data
    co = [v.co for v in old.vertices]
    lo = Vector([min(c[i] for c in co) for i in range(3)])
    hi = Vector([max(c[i] for c in co) for i in range(3)])
    mid, half = (lo + hi) / 2, (hi - lo) / 2
    big = max(half) > 0.3
    n = 22 if big else 12
    ph = rng.uniform(0, math.tau)
    dirs = []
    for i in range(n):  # 공 위에 고르게 퍼진 잎 뭉치 중심 (조금씩 흔들어 손그림처럼)
        z = 1 - 2 * (i + 0.5) / n
        t = ph + i * 2.39996
        q = math.sqrt(1 - z * z)
        d = Vector((q * math.cos(t), q * math.sin(t), z)) + Vector([rng.uniform(-0.16, 0.16) for _ in range(3)])
        dirs.append(d.normalized())
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=5 if big else 4, radius=1.0)
    spread = 3.6 / math.sqrt(n)  # 이웃 뭉치 사이 거리쯤
    puff = bm.verts.layers.float.new("puff")
    for v in bm.verts:
        d = v.co.normalized()
        near = min((d - c).length for c in dirs) / spread
        dip = min(near, 0.75) / 0.75
        k = 1.05 - 0.24 * dip ** 2
        v[puff] = max(0.03, 1.0 - dip ** 2)
        v.co = Vector((mid.x + d.x * half.x * k, mid.y + d.y * half.y * k, mid.z + d.z * half.z * k))
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(old)  # 재질 칸은 그대로 남는다
    bm.free()
    old.update()


def soften_greenery(rng):
    """나무·덤불을 손그림처럼: 한 덩이 공 → 둥근 잎 뭉치 3개 + 매끈한 음영 (같은 메시 복제라 가볍다)."""
    fluffy = os.environ.get("CMT_OLD_TREES") != "1"  # 전후 비교용
    frng = random.Random(29)  # 뭉치 배치(rng)는 예전 그대로 두려고 따로 쓴다
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            continue
        if o.name.startswith(("SL", "Bush", "AC")) or "Leaf" in o.name:
            if fluffy and len(o.data.vertices) >= 42:
                fluff(o, frng)
            for p in o.data.polygons:
                p.use_smooth = True
            if o.name.startswith(("SL", "AC")):
                r = max(o.dimensions) * 0.5
                for k in range(2):
                    a = rng.uniform(0, math.tau)
                    cp = o.copy()  # 메시 공유
                    for col in o.users_collection:
                        col.objects.link(cp)
                    sc = rng.uniform(0.6, 0.75)
                    cp.scale = (o.scale[0] * sc, o.scale[1] * sc, o.scale[2] * sc)
                    cp.location = o.location + Vector((math.cos(a) * r * 0.55, math.sin(a) * r * 0.55, -r * rng.uniform(0.15, 0.35)))
        elif o.name.startswith("Rock"):
            for p in o.data.polygons:
                p.use_smooth = True


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    ib.house = cozy_house  # 폐허 마을·랜드마크 집 전부 새 오두막으로
    # V01 빵집 항구·V02 과수원은 게임에서 손그림 디오라마 스프라이트(Art/Restore, 복구 단계별)를 얹는다 → 3D 마을은 비운다
    ib.bakery_village = lambda c: None
    ib.orchard_village = lambda c: None
    ib.build()
    soften_greenery(random.Random(11))
    crayonize()
    cam = ib.iw.camera(ortho=174.0, res=(8192, 8192), center=Vector((1.5, -1.5)))
    sc = bpy.context.scene
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "JPEG"
    sc.render.image_settings.quality = 90
    if TEST:
        sc.render.use_border = True
        sc.render.use_crop_to_border = True
        sc.render.border_min_x, sc.render.border_max_x = 0.48, 0.66
        sc.render.border_min_y, sc.render.border_max_y = 0.24, 0.42
        sc.render.image_settings.file_format = "PNG"
        sc.render.filepath = os.path.join(OUT_DIR, "crop_test.png")
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)
        return
    ib.write_pins(cam, os.path.join(OUT_DIR, "lobby_pins.txt"))
    # 8192 한 장은 GPU 가 끊긴다(VK_ERROR_DEVICE_LOST) → 4x4 타일(2048)로 나눠 렌더하고 이어 붙인다 (tile_<열>_<행>.png, 행 0 = 위)
    n = 4
    sc.render.use_border = True
    sc.render.use_crop_to_border = True
    sc.render.image_settings.file_format = "PNG"
    for row in range(n):
        for col in range(n):
            path = os.path.join(OUT_DIR, f"tile_{col}_{row}.png")
            if os.path.exists(path):
                continue
            sc.render.border_min_x, sc.render.border_max_x = col / n, (col + 1) / n
            sc.render.border_min_y, sc.render.border_max_y = 1 - (row + 1) / n, 1 - row / n
            sc.render.filepath = path
            bpy.ops.render.render(write_still=True)
            print("RENDERED", path, flush=True)


if __name__ == "__main__":
    main()
