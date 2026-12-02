# CatMergeTown 로비 섬 — 컨셉 B "강으로 나뉜 5지역" (최대 20마을)
# 강 4줄기가 섬을 5지역으로 가르고, 지역마다 마을 4개. 지역을 모두 복구하면 다음 지역으로 가는 다리가 놓인다.
# 지금 열린 마을은 1지역의 V01 빵집 항구·V02 과수원 언덕 (디테일), 나머지는 복구 전 폐허 마을.
#
# 실행:
#   blender --background --factory-startup --python Tools/Blender/island_b.py -- <out_dir> [built_regions]
#   built_regions: 다리가 놓인 지역 수 (기본 0 = 1지역→2지역 다리도 아직 부서짐)
# 결과:
#   <out_dir>/lobby_world.png  로비 지도 (2560x2560)
#   <out_dir>/lobby_pins.txt   V01~V20 마을 중심 + 주민·나비 자리 (지도 비율, 왼쪽 아래 0,0)
#   <out_dir>/loading_bg.png   시작 화면 배경
#   <out_dir>/logo.png         입체 글자 로고
#   <out_dir>/island_b.blend
# 컨셉 시안: side-session-notes/…/섬컨셉_시안_20마을.html 의 시안 B (좌표는 시안 ×0.1, y 반전)

import bpy
import math
import os
import random
import sys
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import village01_bakery_harbor as v1  # noqa: E402
import lobby_world as lw  # noqa: E402
import island_world as iw  # noqa: E402  (house·stall·arch·fog·group 등 부품)

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("island_b_render")
BUILT = int(ARGV[1]) if len(ARGV) > 1 else 0

box, cyl, ball, cone, finish = v1.box, v1.cyl, v1.ball, v1.cone, v1.finish
house, stall, arch = iw.house, iw.stall, iw.arch

v1.C.update({
    "ruin_wall": (0.80, 0.74, 0.64),
    "ruin_roof": (0.62, 0.48, 0.40),
    "tape": (0.98, 0.82, 0.25),
    "cone_orange": (0.96, 0.52, 0.20),
    "field_green": (0.62, 0.78, 0.30),
    "pine": (0.24, 0.48, 0.24),
    "blue_roof": (0.36, 0.48, 0.78),
})

S = 0.3  # 시안 좌표 → 월드 (섬을 크게: 마을 사이를 가십하버처럼 넉넉히 띄운다)
VS = 2.0  # 마을 하나 크기 (12-02: 2.4 → 2.0, V01 아이소 마을 그림의 집 크기와 맞춘다)


def W(x, y):
    """시안(SVG) 좌표 → 월드 xy (시안은 화면 아래가 +x+y, Blender 카메라는 +x-y)."""
    return Vector((x * S, -y * S))


ISLAND_R = 262 * S
REGION_CENTERS = [W(150, 140), W(190, -70), W(20, -190), W(-180, -80), W(-120, 140)]
REGION_THEME = [
    ("1지역 바닷가 마을", "roof"),
    ("2지역 과수원 언덕", "barn"),
    ("3지역 풍차 들판", "blue_roof"),
    ("4지역 숲·호수", "wood"),
    ("5지역 등대 절벽", "lighthouse_red"),
]
RIVERS = [
    [W(80, 30), W(70, 150), W(60, 300)],  # 모든 강은 합류점(가운데)에서 바다 쪽으로
    [W(80, 30), W(200, 20), W(310, 10)],
    [W(80, 30), W(60, -90), W(100, -300)],
    [W(80, 30), W(-80, -40), W(-300, -60)],
]
# 지역 r → r+1 다리 (지역 중심 사이 중간)
BRIDGES = [(REGION_CENTERS[i] + REGION_CENTERS[i + 1]) / 2 for i in range(4)]


def village_centers():
    out = []
    for r, c in enumerate(REGION_CENTERS):
        for k in range(4):
            # 12-02: V01 이 지도 너비 0.12 짜리 아이소 마을 그림이 되면서, 화면 위쪽(아이소라 세로가 눌린다)에 붙은 V04 를 덮었다
            # → 간격 16 → 20, 1지역만 320° 돌려 V01 그림 둘레에 다른 마을이 들어오지 않게 한다 (village01_iso 와 함께 탐색한 값)
            a = k / 4 * math.tau + (math.radians(320) if r == 0 else r)
            # 시안과 같은 배치 (시안 y 반전이므로 각도도 반전)
            v = c + Vector((math.cos(a), -math.sin(a))) * 20.0
            # 해안 밖으로 나가지 않게 (마을 반지름 ≈ 3 + 모래사장)
            if v.length > ISLAND_R - 10.0:
                v = v.normalized() * (ISLAND_R - 10.0)
            out.append(v)
    return out


VILLAGES = village_centers()  # V01..V20


# ───────── 바닥·강 ─────────

def ground():
    lw.new_collection("Ground")
    bpy.ops.mesh.primitive_plane_add(size=2000, location=(0, 0, -0.5))
    finish(bpy.context.active_object, "sea", outline=0.0)
    rng = random.Random(5)
    for i in range(260):
        box(f"Ripple{i}", (rng.uniform(-150, 150), rng.uniform(-150, 150), -0.48), (rng.uniform(0.8, 2.0), 0.1, 0.01),
            "sea_light", rot=(0, 0, math.radians(45)), outline=0.0)
    # 섬: 시안의 울퉁불퉁한 외곽선을 반지름 함수로
    n = 120
    verts = []
    for i in range(n):
        a = i / n * math.tau
        r = (262 + 14 * math.sin(3 * a + 1) + 8 * math.cos(6 * a)) * S
        verts.append((math.cos(a) * r, -math.sin(a) * r))

    def slab(name, scale, z, h, col):
        me = bpy.data.meshes.new(name)
        vs = [(x * scale, y * scale, z) for x, y in verts] + [(x * scale, y * scale, z + h) for x, y in verts]
        faces = [list(range(n - 1, -1, -1)), list(range(n, 2 * n))]
        faces += [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        me.from_pydata(vs, [], faces)
        me.update()
        o = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(o)
        bpy.context.view_layer.objects.active = o
        finish(o, col, outline=0.0 if name != "Grass" else 0.0)
        return o
    slab("Beach", 1.05, -0.45, 0.2, "beach")
    slab("Cliff", 1.0, -0.3, 0.38, "cliff")
    slab("Grass", 1.0, 0.0, 0.1, "grass")
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def ribbon(pts, width, z, col, name, outline=False):
    """점들을 잇는 납작한 띠 (강·길)."""
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        a, b = Vector(a), Vector(b)
        d = b - a
        mid = (a + b) / 2
        box(f"{name}{i}", (mid.x, mid.y, z), (d.length, width, 0.04), col, rot=(0, 0, math.atan2(d.y, d.x)), outline=0.0)
        cyl(f"{name}J{i}", (b.x, b.y, z), width / 2, 0.04, col, verts=20, outline=0.0)
    cyl(f"{name}J0s", (pts[0].x, pts[0].y, z), width / 2, 0.04, col, verts=20, outline=0.0)


def smooth(pts, steps=6):
    """2차 베지어로 부드럽게 (강이 꺾이지 않게)."""
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        p0 = (pts[i - 1] + pts[i]) / 2
        p2 = (pts[i] + pts[i + 1]) / 2
        for t in [k / steps for k in range(steps + 1)]:
            out.append(p0 * (1 - t) ** 2 + pts[i] * 2 * t * (1 - t) + p2 * t * t)
    out.append(pts[-1])
    return out


def clip_to_island(pts, margin=0.6):
    """강 끝이 바다 위로 튀어나오지 않게 섬 가장자리에서 자른다."""
    out = []
    for p in pts:
        if p.length > ISLAND_R - margin:
            out.append(p.normalized() * (ISLAND_R - margin))
            break
        out.append(p)
    return out


def rivers():
    lw.new_collection("Rivers")
    for i, r in enumerate(RIVERS):
        pts = clip_to_island(smooth(r))
        ribbon(pts, 4.2, 0.12, "cliff_dark", f"RiverBank{i}")
        ribbon(pts, 3.5, 0.14, "water", f"River{i}")
    # 강이 만나는 곳: 작은 호수
    c = W(80, 30)
    cyl("Confluence", (c.x, c.y, 0.14), 3.8, 0.04, "water", verts=28, outline=0.0)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def bridge(i, built):
    p = BRIDGES[i]
    a, b = REGION_CENTERS[i], REGION_CENTERS[i + 1]
    ang = math.atan2((b - a).y, (b - a).x)
    lw.new_collection(f"Bridge{i}")
    if built:
        box(f"BridgeDeck{i}", (p.x, p.y, 0.45), (5.4, 1.6, 0.18), "wood_light", rot=(0, 0, ang))
        for k in (-1, 1):
            off = Vector((-math.sin(ang), math.cos(ang))) * 0.65 * k
            box(f"BridgeRail{i}{k}", (p.x + off.x, p.y + off.y, 0.75), (5.4, 0.08, 0.3), "wood", rot=(0, 0, ang))
    else:
        # 부서진 다리: 양쪽 끝만 남은 판 + 기운 기둥 + 공사 테이프·라바콘 (가십하버의 '복구할 곳')
        d = Vector((math.cos(ang), math.sin(ang)))
        for k, s_ in ((-1, 1.25), (1, 1.25)):
            q = p + d * s_ * k
            box(f"BrokenDeck{i}{k}", (q.x, q.y, 0.4), (1.1, 1.4, 0.16), "wood", rot=(0, math.radians(8 * k), ang))
        for k in range(3):
            q = p + d * (k - 1) * 0.6
            box(f"FloatPlank{i}{k}", (q.x + 0.3, q.y - 0.2, 0.2), (0.8, 0.2, 0.06), "wood_light", rot=(0, 0, ang + 0.6 * k))
        q = p - d * 2.3
        for k in (-1, 1):
            off = Vector((-math.sin(ang), math.cos(ang))) * 0.9 * k
            cone(f"Cone{i}{k}", (q.x + off.x, q.y + off.y, 0.35), 0.18, 0.02, 0.5, "cone_orange", verts=10, outline=0.01)
        box(f"Tape{i}", (q.x, q.y, 0.55), (0.05, 1.8, 0.08), "tape", rot=(0, 0, ang), outline=0.0)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def roads():
    lw.new_collection("Roads")
    for r, c in enumerate(REGION_CENTERS):
        vs = VILLAGES[r * 4:r * 4 + 4]
        ring = vs + [vs[0]]
        ribbon(ring, 1.3, 0.12, "path", f"RegionRoad{r}")
    for i in range(4):
        a, b = REGION_CENTERS[i], REGION_CENTERS[i + 1]
        # 지역 길 → 다리
        ra = min(VILLAGES[i * 4:i * 4 + 4], key=lambda v: (v - BRIDGES[i]).length)
        rb = min(VILLAGES[(i + 1) * 4:(i + 1) * 4 + 4], key=lambda v: (v - BRIDGES[i]).length)
        ribbon([ra, BRIDGES[i], rb], 1.3, 0.12, "path", f"LinkRoad{i}")
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


# ───────── 마을 ─────────

def at(c, x, y):
    return (c.x + x, c.y + y)


def bakery_village(c):
    """V01 빵집 항구 (열림, 디테일): village01 빵집 + 부두 쪽 소품 + 집."""
    g = iw.group("V01_Bakery", Vector((c.x, c.y)), VS)
    rng = random.Random(11)
    bpy.ops.mesh.primitive_circle_add(vertices=24, radius=3.0, fill_type="NGON", location=(0.3, -0.3, 0.15))
    finish(bpy.context.active_object, "dirt", outline=0.0)
    v1.bakery(1)
    v1.tree(2)
    v1.props(1, rng)
    v1.debris(1, rng)
    house("WorkshopV01", (-3.4, -1.0), 1.0, ("wood_light", "roof_old"), rot=0.6)
    for k in range(3):
        cyl(f"LogV01{k}", (-2.6, -2.6 + k * 0.05, 0.25 + k * 0.22), 0.16, 1.2, "trunk", verts=10, rot=(0, math.radians(90), 0.4))
    house("HallV01", (3.2, 2.6), 1.3, ("wall", "lighthouse_red"), rot=-0.4)
    stall("FishV01", (3.3, -0.6), "awning_white", rot=0.8)
    iw.done(g)


def orchard_village(c):
    """V02 과수원 언덕 (열림, 디테일)."""
    g = iw.group("V02_Orchard", Vector((c.x, c.y)), VS)
    rng = random.Random(22)
    ball("Hill", (-0.6, 0.8, 0.0), 2.8, "hill", scale=(1.2, 1.0, 0.42))
    box("Barn", (1.5, -0.6, 0.6), (1.4, 1.1, 1.1), "barn", bevel=0.03)
    r = cyl("BarnRoof", (1.5, -0.6, 1.35), 0.9, 1.6, "roof", verts=3, rot=(math.radians(90), 0, math.radians(90)))
    r.scale = (1, 0.55, 1)
    for i, (x, y) in enumerate([(-1.8, 1.4), (-0.6, 2.0), (0.4, 1.3), (-1.4, 0.1), (-2.8, -0.6), (-2.2, 2.6)]):
        z = 0.75 if i < 4 else 0.3
        cyl(f"Trunk{i}", (x, y, z + 0.35), 0.12, 0.8, "trunk", verts=8)
        ball(f"Crown{i}", (x, y, z + 1.0), 0.55, "leaf")
        for k in range(4):
            a = k * math.pi / 2 + rng.uniform(0, 0.6)
            ball(f"Apple{i}_{k}", (x + math.cos(a) * 0.45, y + math.sin(a) * 0.45, z + 0.95), 0.09, "apple", outline=0.012, sub=1)
    house("Tailor", (-3.0, -2.4), 0.95, ("wall", "roof"), rot=0.5)
    house("PostOffice", (1.2, -3.0), 0.85, ("windmill", "wood"), rot=-0.3)
    box("MailboxBox", (2.1, -3.7, 0.85), (0.35, 0.25, 0.25), "lighthouse_red", outline=0.01)
    house("ChiefHouse", (3.0, 2.4), 1.2, ("wall", "barn"), rot=-0.5)
    iw.done(g)


def ruin_village(name, c, region, rng):
    """아직 복구 전인 마을: 부서진 집·무너진 지붕·잔해·공사 테이프. 지역 테마 랜드마크 1개."""
    g = iw.group(name, Vector((c.x, c.y)), VS)
    bpy.ops.mesh.primitive_circle_add(vertices=20, radius=2.6, fill_type="NGON", location=(0, 0, 0.15))
    finish(bpy.context.active_object, "dirt", outline=0.0)
    roof = REGION_THEME[region][1]
    for k in range(3):
        a = k / 3 * math.tau + rng.uniform(0, 1)
        rr = rng.uniform(1.6, 2.4)
        house(f"{name}H{k}", (math.cos(a) * rr, math.sin(a) * rr), rng.uniform(0.85, 1.1),
              ("ruin_wall", "ruin_roof" if k else roof), rot=a + math.pi / 2)
        # 지붕 구멍·서까래
        box(f"{name}Rafter{k}", (math.cos(a) * rr, math.sin(a) * rr, 1.55), (0.08, 1.2, 0.08), "wood", rot=(0.5, 0, a))
    for k in range(8):
        box(f"{name}Debris{k}", (rng.uniform(-2.2, 2.2), rng.uniform(-2.2, 2.2), 0.2), (rng.uniform(0.4, 0.8), 0.12, 0.06),
            rng.choice(["wood", "wood_light", "wood_dark"]), rot=(0, 0, rng.uniform(0, math.pi)), outline=0.01)
    box(f"{name}Tape", (0.3, -0.2, 0.5), (0.05, 2.2, 0.07), "tape", rot=(0, 0, rng.uniform(0, math.pi)), outline=0.0)
    cone(f"{name}Cone", (1.0, -1.1, 0.35), 0.18, 0.02, 0.5, "cone_orange", verts=10, outline=0.01)
    # 지역 랜드마크
    if region == 0:
        stall(f"{name}Stall", (0.2, 0.6), "awning_white", rot=0.4)
    elif region == 1:
        for k in range(4):
            cyl(f"{name}AT{k}", (-0.6 + k * 0.5, 1.6, 0.6), 0.1, 0.8, "trunk", verts=8)
            ball(f"{name}AC{k}", (-0.6 + k * 0.5, 1.6, 1.15), 0.45, "leaf")
    elif region == 2:
        cyl(f"{name}Mill", (0.3, 0.4, 1.1), 0.6, 2.2, "windmill", verts=10)
        cone(f"{name}MillRoof", (0.3, 0.4, 2.45), 0.75, 0.0, 0.7, "blue_roof", verts=10)
        for k in range(2):
            box(f"{name}Blade{k}", (0.3, -0.25, 1.9), (0.2, 0.05, 2.0), "wood_light", rot=(0, k * math.pi / 2 + 0.4, 0))
        for k in range(2):
            box(f"{name}Field{k}", (-1.6 + k * 1.3, -1.6, 0.18), (1.1, 1.1, 0.12), "wheat_field", outline=0.01)
    elif region == 3:
        for k in range(6):
            a = k / 6 * math.tau
            cone(f"{name}Pine{k}", (math.cos(a) * 1.0, math.sin(a) * 1.0, 1.0), 0.5, 0.0, 1.4, "pine", verts=8)
        cyl(f"{name}Pond", (0.0, 0.0, 0.17), 0.7, 0.04, "water", verts=16, outline=0.0)
    else:
        cyl(f"{name}LH", (0.4, 0.6, 1.6), 0.45, 3.2, "windmill", verts=12)
        for k in range(3):
            cyl(f"{name}LHS{k}", (0.4, 0.6, 0.6 + k * 1.0), 0.47, 0.28, "lighthouse_red", verts=12, outline=0.0)
        ball(f"{name}LHL", (0.4, 0.6, 3.3), 0.3, "lamp_light", outline=0.01)
    iw.done(g)


def scenery(rng):
    lw.new_collection("Scenery")
    spots = []
    guard = 0
    while len(spots) < 1300 and guard < 60000:
        guard += 1
        a, r = rng.uniform(0, math.tau), math.sqrt(rng.random()) * (ISLAND_R - 1.5)
        p = Vector((math.cos(a) * r, math.sin(a) * r))
        if any((p - v).length < 9.5 for v in VILLAGES):
            continue
        if any(min((p - q).length for q in clip_to_island(smooth(rv))) < 2.8 for rv in RIVERS):
            continue
        if any((p - b).length < 3.2 for b in BRIDGES):
            continue
        spots.append(p)
    for i, p in enumerate(spots):
        k = rng.random()
        if k < 0.12:
            ball(f"Rock{i}", (p.x, p.y, 0.25), rng.uniform(0.25, 0.45), "rock", scale=(1.3, 1.0, 0.7), sub=1)
        elif k < 0.22:
            ball(f"Bush{i}", (p.x, p.y, 0.25), 0.32, "leaf", scale=(1.2, 1, 0.7))
            ball(f"BushF{i}", (p.x + 0.1, p.y, 0.48), 0.08, rng.choice(["flower_pink", "flower_yellow", "flower_white"]), outline=0.006, sub=1)
        else:
            # 지역별 나무 모양 (4지역 숲 = 침엽수)
            reg = min(range(5), key=lambda r_: (p - REGION_CENTERS[r_]).length)
            if reg == 3:
                cone(f"PT{i}", (p.x, p.y, 0.9), rng.uniform(0.45, 0.6), 0.0, 1.4, "pine", verts=8)
            else:
                cyl(f"ST{i}", (p.x, p.y, 0.5), 0.11, 0.8, "trunk", verts=8)
                ball(f"SL{i}", (p.x, p.y, 1.15), rng.uniform(0.45, 0.65), rng.choice(["leaf", "leaf_dark"]))
    for i, (x, y, r) in enumerate([(60, -36, 30), (-56, -48, -20), (48, 44, 60), (-60, 36, 10)]):
        box(f"SeaBoat{i}", (x, y, -0.3), (1.2, 0.45, 0.3), "boat", rot=(0, 0, math.radians(r)), bevel=0.05)
        cone(f"SeaSail{i}", (x, y, 0.4), 0.5, 0.0, 1.0, "sail", verts=3, rot=(0, math.radians(90), math.radians(r)))
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def far_fog(region, seed):
    """먼 지역(4·5) 위에 옅은 구름 몇 덩이 (마을이 보이도록 반만 가린다)."""
    lw.new_collection(f"Fog{region}")
    rng = random.Random(seed)
    c = REGION_CENTERS[region]
    for i in range(6):
        a = i / 6 * math.tau + rng.uniform(0, 0.5)
        rr = rng.uniform(4.0, 7.0)
        ball(f"Fog{region}_{i}", (c.x + math.cos(a) * rr, c.y + math.sin(a) * rr, 3.4 + rng.uniform(0, 0.8)),
             rng.uniform(1.4, 2.0), "cloud", scale=(1.4, 1.0, 0.5), outline=0.0)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


# 주민·나비 자리 (마을 중심 기준 로컬, 0.75 배율 적용 전 좌표)
SPOTS = {
    "NAVI": ("V01", (-1.3, -2.2)),
    "N01": ("V01", (-0.4, -0.4)), "N02": ("V01", (2.9, -2.9)), "N03": ("V01", (-3.0, -2.3)), "N04": ("V01", (2.4, 1.3)),
    "N05": ("V02", (-0.9, -0.9)), "N06": ("V02", (-2.4, -3.1)), "N07": ("V02", (1.4, -3.8)), "N08": ("V02", (2.3, 1.3)),
}


# 마을 1 복구 퀘스트 자리 (마을 로컬 x, y, 높이) — 그 오브젝트 바로 위에 말풍선
TASKS_V01 = {
    "roof": (-1.0, 0.9, 2.2),      # 빵집 지붕
    "pier": (2.3, -2.2, 0.6),      # 부두
    "boat": (-3.2, 2.0, 1.4),      # 낡은 집
    "plaza": (0.9, -0.9, 0.4),     # 광장 잔해
    "crates": (-2.6, -2.6, 0.8),   # 목공소 통나무·상자
    "garden": (3.3, 2.6, 1.6),     # 마을 회관
}


def build():
    v1.reset()
    rng = random.Random(3)
    ground()
    rivers()
    roads()
    for i in range(4):
        bridge(i, i < BUILT)
    bakery_village(VILLAGES[0])
    orchard_village(VILLAGES[1])
    for i in range(2, 20):
        ruin_village(f"V{i + 1:02d}", VILLAGES[i], i // 4, random.Random(100 + i))
    scenery(rng)
    far_fog(3, 7)
    far_fog(4, 8)
    lw.light()


def write_pins(cam, path):
    sc = bpy.context.scene
    lines = []
    for i, v in enumerate(VILLAGES):
        p = world_to_camera_view(sc, cam, Vector((v.x, v.y, 0.8)))
        lines.append(f"V{i + 1:02d} {p.x:.4f} {p.y:.4f}")
    for who, (vid, (lx, ly)) in SPOTS.items():
        c = VILLAGES[int(vid[1:]) - 1]
        w = c + Vector((lx, ly)) * VS
        p = world_to_camera_view(sc, cam, Vector((w.x, w.y, 0.15)))
        lines.append(f"{who} {p.x:.4f} {p.y:.4f}")
    for tid, (lx, ly, lz) in TASKS_V01.items():
        w = VILLAGES[0] + Vector((lx, ly)) * VS
        p = world_to_camera_view(sc, cam, Vector((w.x, w.y, lz * VS)))
        lines.append(f"task_{tid} {p.x:.4f} {p.y:.4f}")
    open(path, "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("PINS", lines[:2], "...", len(lines))


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    build()
    cam = iw.camera(ortho=174.0, res=(8192, 8192), center=Vector((1.5, -1.5)))
    write_pins(cam, os.path.join(OUT_DIR, "lobby_pins.txt"))
    # 8192 지도는 PNG 면 50MB 가 넘는다 → JPEG (바다·잔디 단색이라 품질 손실이 거의 없다)
    sc = bpy.context.scene
    sc.render.image_settings.file_format = "JPEG"
    sc.render.image_settings.quality = 90
    sc.view_settings.view_transform = "Standard"  # lw.render 와 같게 (AgX 기본값이면 색이 바랜다)
    sc.render.film_transparent = False
    sc.render.filepath = os.path.join(OUT_DIR, "lobby_world.jpg")
    bpy.ops.render.render(write_still=True)
    print("RENDERED lobby_world.jpg")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "island_b.blend"))
    bpy.data.objects.remove(cam)
    mid = (VILLAGES[0] + VILLAGES[1]) / 2
    iw.camera(ortho=60.0, res=(1080, 1920), center=mid + Vector((0, 0)))
    lw.render(os.path.join(OUT_DIR, "loading_bg.png"))
    lw.build_logo()
    lw.render(os.path.join(OUT_DIR, "logo.png"), transparent=True)


if __name__ == "__main__":
    main()
