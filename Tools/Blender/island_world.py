# CatMergeTown 로비 = 큰 섬 하나 (가십하버 홈처럼 한 장소 안에 구역별 마을).
# 섬을 복구해 나가는 개념: 남쪽 해안 = 마을 1 빵집 항구, 동쪽 언덕 = 마을 2 과수원,
# 북서 풍차 들판·북동 숲과 등대 = 아직 잠긴 구역(안개 구름). 가운데 광장·분수와 흙길이 구역을 잇는다.
#
# 실행:
#   blender --background --factory-startup --python Tools/Blender/island_world.py -- <out_dir>
# 결과:
#   <out_dir>/lobby_world.png   로비 지도 (2048x2560, 불투명 바다) — 끌어서 둘러본다 (LobbyScreenView.PanBy)
#   <out_dir>/lobby_pins.txt    구역(마을)별 핀 위치 (지도 비율, 왼쪽 아래 0,0)
#   <out_dir>/loading_bg.png    시작 화면 배경 (1080x1920)
#   <out_dir>/logo.png          입체 글자 로고
#   <out_dir>/island_world.blend

import bpy
import math
import os
import random
import sys
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import village01_bakery_harbor as v1  # noqa: E402
import lobby_world as lw  # noqa: E402  (색·카메라·렌더·로고 함수 재사용)

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("island_render")

v1.C.update({
    "beach": (0.96, 0.86, 0.62),
    "fountain": (0.80, 0.82, 0.86),
    "windmill": (0.96, 0.92, 0.84),
    "wheat_field": (0.92, 0.78, 0.36),
    "rock": (0.66, 0.64, 0.60),
    "lighthouse_red": (0.88, 0.30, 0.28),
})
box, cyl, ball, cone, finish = v1.box, v1.cyl, v1.ball, v1.cone, v1.finish

# 구역 중심 (월드 xy). 화면에서 아래 = (+x,-y) 방향.
ZONES = {
    "V01": Vector((6.5, -8.0)),    # 남쪽 해안 빵집 항구
    "V02": Vector((8.5, 3.5)),     # 동쪽 과수원 언덕
    "V03": Vector((-8.0, -4.0)),   # 서쪽 풍차 들판 (잠김)
    "V04": Vector((-4.0, 8.5)),    # 북쪽 숲·등대 (잠김)
    "PLAZA": Vector((1.0, 0.0)),
}


HOUSE_COLORS = [("wall", "roof"), ("wall", "barn"), ("wall_dirty", "roof_old"), ("windmill", "lighthouse_red"), ("wall", "wood")]


def house(name, loc, size=1.0, colors=("wall", "roof"), rot=0.0, door_side=-1):
    """작은 집: 벽 상자 + 박공 지붕 + 문·창. loc 는 바닥 중심."""
    w, d, h = 1.3 * size, 1.1 * size, 1.0 * size
    x, y = loc
    box(f"{name}Wall", (x, y, 0.15 + h / 2), (w, d, h), colors[0], rot=(0, 0, rot), bevel=0.02)
    r = cyl(f"{name}Roof", (x, y, 0.15 + h + 0.3 * size), 0.85 * size, w + 0.25 * size, colors[1], verts=3,
            rot=(math.radians(90), 0, math.radians(90) + rot))
    r.scale = (1, 0.6, 1)
    c, sn = math.cos(rot), math.sin(rot)
    fx, fy = -sn * (d / 2 + 0.01) * -door_side, c * (d / 2 + 0.01) * door_side
    box(f"{name}Door", (x + fx, y + fy, 0.15 + 0.32 * size), (0.32 * size, 0.04, 0.55 * size), "wood_dark", rot=(0, 0, rot), outline=0.012)
    box(f"{name}Win", (x + fx + c * 0.38 * size, y + fy + sn * 0.38 * size, 0.15 + 0.6 * size), (0.28 * size, 0.04, 0.26 * size),
        "glass", rot=(0, 0, rot), outline=0.012)


def stall(name, loc, color, rot=0.0):
    """시장 노점: 탁자 + 줄무늬 천막."""
    x, y = loc
    box(f"{name}Table", (x, y, 0.45), (1.0, 0.6, 0.12), "wood", rot=(0, 0, rot))
    for k, (dx, dy) in enumerate([(-0.45, -0.25), (0.45, -0.25), (-0.45, 0.25), (0.45, 0.25)]):
        cyl(f"{name}Leg{k}", (x + dx, y + dy, 0.6), 0.04, 0.9, "wood_dark", verts=6, outline=0.0)
    box(f"{name}Awning", (x, y, 1.1), (1.15, 0.75, 0.08), color, rot=(math.radians(8), 0, rot), outline=0.015)
    for k in range(3):
        ball(f"{name}Goods{k}", (x - 0.3 + k * 0.3, y, 0.58), 0.1, ["bread", "apple", "flower_yellow"][k], outline=0.008, sub=1)


def group(name, origin, scale=1.0):
    """원점에 부품을 만든 뒤 구역 위치로 옮기는 콜렉션."""
    col = lw.new_collection(name)
    return col, origin, scale


def done(g):
    col, origin, scale = g
    lw.place(col, (origin.x, origin.y, 0), scale)


# ───────── 섬 바닥 ─────────

def island_ground():
    lw.new_collection("Ground")
    # 바다
    bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 0, -0.5))
    finish(bpy.context.active_object, "sea", outline=0.0)
    rng = random.Random(5)
    for i in range(120):
        box(f"Ripple{i}", (rng.uniform(-45, 45), rng.uniform(-45, 45), -0.48), (rng.uniform(0.8, 1.8), 0.1, 0.01),
            "sea_light", rot=(0, 0, math.radians(45)), outline=0.0)
    # 섬 모양: 원기둥 여러 개를 겹쳐 울퉁불퉁한 큰 섬 (모래사장 → 절벽 → 잔디 윗면)
    blobs = [((0, 0), 11.0), ((6, -6), 7.5), ((8, 4), 7.0), ((-7, -3), 7.0), ((-3, 8), 7.0), ((3, 7), 5.5), ((-6, 5), 5.0), ((1, -9), 5.0)]
    for i, ((x, y), r) in enumerate(blobs):
        cyl(f"Beach{i}", (x, y, -0.42), r + 0.9, 0.2, "beach", verts=48, outline=0.0)
        cyl(f"Cliff{i}", (x, y, -0.2), r, 0.5, "cliff", verts=48, outline=0.0)
        cyl(f"Grass{i}", (x, y, 0.07), r + 0.05, 0.08, "grass", verts=48, outline=0.0)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def path(points, width=0.9, name="Path"):
    """흙길: 점들을 잇는 납작한 판."""
    for i, (a, b) in enumerate(zip(points, points[1:])):
        a, b = Vector(a), Vector(b)
        mid = (a + b) / 2
        d = b - a
        box(f"{name}{i}", (mid.x, mid.y, 0.13), (d.length + width * 0.6, width, 0.03), "path",
            rot=(0, 0, math.atan2(d.y, d.x)), outline=0.0)
        cyl(f"{name}Joint{i}", (b.x, b.y, 0.13), width * 0.5, 0.03, "path", verts=16, outline=0.0)


def roads():
    lw.new_collection("Roads")
    p = ZONES["PLAZA"]
    for vid in ("V01", "V02", "V03", "V04"):
        z = ZONES[vid]
        mid = (p + z) / 2 + Vector((-(z - p).y, (z - p).x)).normalized() * 1.2  # 살짝 굽은 길
        path([p, mid, z], name=f"Road{vid}")
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def plaza():
    g = group("Plaza", ZONES["PLAZA"])
    cyl("PlazaStone", (0, 0, 0.14), 2.6, 0.05, "stone", verts=24, outline=0.02)
    cyl("FountainBase", (0, 0, 0.35), 1.1, 0.4, "fountain", verts=20)
    cyl("FountainWater", (0, 0, 0.52), 0.9, 0.06, "water", verts=20, outline=0.0)
    cyl("FountainPillar", (0, 0, 0.9), 0.18, 0.8, "fountain", verts=12)
    ball("FountainTop", (0, 0, 1.35), 0.3, "water", outline=0.01)
    for i in range(6):
        a = i / 6 * math.tau
        box(f"Bench{i}", (math.cos(a) * 2.1, math.sin(a) * 2.1, 0.3), (0.7, 0.25, 0.15), "wood", rot=(0, 0, a + math.pi / 2))
    # 광장을 둘러싼 마을 중심가 집들과 시장 노점
    for i, a in enumerate([0.9, 1.9, 2.9, 4.4, 5.4]):
        house(f"PlazaHouse{i}", (math.cos(a) * 4.0, math.sin(a) * 4.0), 1.0, HOUSE_COLORS[i % len(HOUSE_COLORS)], rot=a + math.pi / 2)
    stall("StallA", (2.9, -1.6), "awning_red", rot=0.4)
    stall("StallB", (-2.8, -1.8), "flag1", rot=-0.5)
    for i in range(4):
        a = i / 4 * math.tau + 0.4
        cyl(f"PlazaLamp{i}", (math.cos(a) * 2.7, math.sin(a) * 2.7, 0.8), 0.05, 1.4, "lamp", verts=8)
        ball(f"PlazaBulb{i}", (math.cos(a) * 2.7, math.sin(a) * 2.7, 1.55), 0.13, "lamp_light", outline=0.01)
    done(g)


def bakery_zone():
    """마을 1: 빵집·부두·소품 (village01 부품 재사용, 바닥은 큰 섬 것을 쓴다)."""
    g = group("V01_BakeryHarbor", ZONES["V01"], 1.15)
    rng = random.Random(11)
    stage = 1
    bpy.ops.mesh.primitive_circle_add(vertices=24, radius=2.6, fill_type="NGON", location=(0.4, -0.2, 0.15))
    finish(bpy.context.active_object, "dirt", outline=0.0)
    v1.bakery(stage)
    v1.pier(stage, rng)
    v1.tree(2)
    v1.props(stage, rng)
    v1.debris(stage, rng)
    house("HarborHouseA", (-3.0, 1.5), 0.9, ("wall_dirty", "roof_old"), rot=0.3)
    house("HarborHouseB", (2.4, 2.4), 0.85, ("wall", "barn"), rot=-0.2)
    stall("FishStall", (2.6, 0.2), "awning_white", rot=0.8)
    done(g)


def orchard_zone():
    """마을 2: 언덕·사과나무·헛간."""
    g = group("V02_OrchardHill", ZONES["V02"], 1.1)
    rng = random.Random(22)
    ball("Hill", (-0.6, 0.8, 0.0), 2.6, "hill", scale=(1.2, 1.0, 0.45))
    box("Barn", (1.4, -0.6, 0.6), (1.4, 1.1, 1.1), "barn", bevel=0.03)
    r = cyl("BarnRoof", (1.4, -0.6, 1.35), 0.9, 1.6, "roof", verts=3, rot=(math.radians(90), 0, math.radians(90)))
    r.scale = (1, 0.55, 1)
    box("BarnDoor", (1.4, -1.18, 0.45), (0.5, 0.05, 0.7), "wood_dark")
    for i, (x, y) in enumerate([(-1.8, 1.4), (-0.6, 2.0), (0.4, 1.3), (-1.4, 0.1), (-2.8, -0.6), (-0.2, -1.8), (-2.2, 2.6)]):
        z = 0.75 if i < 4 else 0.3
        cyl(f"Trunk{i}", (x, y, z + 0.35), 0.12, 0.8, "trunk", verts=8)
        ball(f"Crown{i}", (x, y, z + 1.0), 0.55, "leaf")
        for k in range(4):
            a = k * math.pi / 2 + rng.uniform(0, 0.6)
            ball(f"Apple{i}_{k}", (x + math.cos(a) * 0.45, y + math.sin(a) * 0.45, z + 0.95 + rng.uniform(-0.1, 0.2)),
                 0.09, "apple", outline=0.012, sub=1)
    for i in range(7):
        box(f"OrchardFence{i}", (2.6, -2.2 + i * 0.6, 0.35), (0.06, 0.12, 0.55), "fence")
    box("AppleCrate", (2.4, 0.9, 0.3), (0.6, 0.5, 0.4), "wood")
    house("FarmHouseA", (-3.2, -2.0), 0.9, ("wall", "roof"), rot=0.5)
    house("FarmHouseB", (0.8, -2.9), 0.8, ("windmill", "wood"), rot=-0.3)
    done(g)


def windmill_zone():
    """잠긴 구역 1: 풍차와 밀밭."""
    g = group("V03_Windmill", ZONES["V03"], 0.9)
    for i in range(3):
        for k in range(3):
            box(f"Field{i}_{k}", (-1.5 + i * 1.4, -1.5 + k * 1.4, 0.2), (1.2, 1.2, 0.15), "wheat_field", outline=0.012)
    cyl("MillBody", (1.6, 1.4, 1.1), 0.7, 2.2, "windmill", verts=10)
    cone("MillRoof", (1.6, 1.4, 2.5), 0.85, 0.0, 0.8, "roof", verts=10)
    house("MillHouse", (-2.4, 1.8), 0.9, ("windmill", "roof"), rot=0.2)
    for k in range(4):
        a = k * math.pi / 2 + 0.3
        box(f"Blade{k}", (1.6 + 0.0, 1.4 - 0.75, 1.9), (0.25, 0.05, 2.2), "wood_light", rot=(0, a, 0))
    done(g)


def forest_zone():
    """잠긴 구역 2: 숲과 등대 (북쪽 끝)."""
    g = group("V04_ForestLighthouse", ZONES["V04"], 0.9)
    rng = random.Random(44)
    for i in range(16):
        x, y = rng.uniform(-3.0, 2.0), rng.uniform(-2.5, 2.5)
        cyl(f"FT{i}", (x, y, 0.5), 0.12, 0.8, "trunk", verts=8)
        cone(f"FL{i}", (x, y, 1.4), 0.6, 0.0, 1.4, "leaf_dark", verts=8)
    house("ForestCabin", (0.6, -1.6), 0.9, ("wood_light", "roof_old"), rot=-0.4)
    cyl("Lighthouse", (2.6, 2.4, 1.6), 0.55, 3.2, "windmill", verts=12)
    for k in range(3):
        cyl(f"LHStripe{k}", (2.6, 2.4, 0.6 + k * 1.0), 0.57, 0.3, "lighthouse_red", verts=12, outline=0.0)
    ball("LHLamp", (2.6, 2.4, 3.4), 0.35, "lamp_light", outline=0.01)
    cone("LHRoof", (2.6, 2.4, 3.85), 0.55, 0.0, 0.5, "roof", verts=12)
    done(g)


def fog(vid, radius=4.2, seed=0):
    """잠긴 구역을 덮는 안개 구름."""
    g = group(f"Fog_{vid}", ZONES[vid])
    rng = random.Random(seed)
    for i in range(12):
        a = i / 12 * math.tau
        rr = rng.uniform(0.6, 1.0) * radius
        ball(f"Fog{i}", (math.cos(a) * rr, math.sin(a) * rr, 2.6 + rng.uniform(0, 0.8)), rng.uniform(1.3, 1.9),
             "cloud", scale=(1.3, 1.0, 0.55), outline=0.0)
    ball("FogCenter", (0, 0, 3.2), radius * 0.7, "cloud", scale=(1.3, 1.1, 0.5), outline=0.0)
    done(g)


def scenery():
    """섬 곳곳: 나무·바위·꽃밭·개울과 다리·작은 배."""
    lw.new_collection("Scenery")
    rng = random.Random(9)
    # 개울 (광장 서쪽에서 남서 바다로) + 다리
    for i in range(7):
        t = i / 6
        x, y = -1.5 - t * 6.5, -2.0 - t * 5.0
        cyl(f"Creek{i}", (x, y, 0.13), 0.75, 0.03, "water", verts=16, outline=0.0)
    box("Bridge", (-3.6, -3.6, 0.3), (1.8, 0.9, 0.12), "wood_light", rot=(0, 0, math.radians(-50)))
    for k in (-1, 1):
        box(f"BridgeRail{k}", (-3.6 + k * 0.33, -3.6 + k * 0.27, 0.5), (1.8, 0.06, 0.25), "wood", rot=(0, 0, math.radians(-50)))
    # 흩어진 나무
    spots = []
    while len(spots) < 40:
        x, y = rng.uniform(-12, 12), rng.uniform(-12, 12)
        p = Vector((x, y))
        if p.length > 11.5 or any((p - z).length < (5.2 if k == "PLAZA" else 4.6) for k, z in ZONES.items()):
            continue
        spots.append(p)
    for i, p in enumerate(spots):
        if i % 3 == 0:
            ball(f"Rock{i}", (p.x, p.y, 0.25), rng.uniform(0.25, 0.45), "rock", scale=(1.3, 1.0, 0.7), sub=1)
        else:
            cyl(f"ST{i}", (p.x, p.y, 0.5), 0.11, 0.8, "trunk", verts=8)
            ball(f"SL{i}", (p.x, p.y, 1.15), rng.uniform(0.45, 0.65), rng.choice(["leaf", "leaf_dark"]))
    # 꽃밭
    flowers = ["flower_pink", "flower_yellow", "flower_white"]
    for i in range(14):
        p = spots[i] + Vector((0.8, 0.6))
        ball(f"FB{i}", (p.x, p.y, 0.25), 0.32, "leaf", scale=(1.2, 1, 0.7))
        for k in range(3):
            ball(f"FF{i}_{k}", (p.x + rng.uniform(-0.2, 0.2), p.y + rng.uniform(-0.2, 0.2), 0.46), 0.07,
                 flowers[(i + k) % 3], outline=0.006, sub=1)
    # 바다의 작은 배 두 척
    for i, (x, y, r) in enumerate([(14.0, -10.0, 30), (-14.0, -12.0, -20)]):
        box(f"SeaBoat{i}", (x, y, -0.3), (1.2, 0.45, 0.3), "boat", rot=(0, 0, math.radians(r)), bevel=0.05)
        cone(f"SeaSail{i}", (x, y, 0.4), 0.5, 0.0, 1.0, "sail", verts=3, rot=(0, math.radians(90), math.radians(r)))
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def build():
    v1.reset()
    island_ground()
    roads()
    plaza()
    bakery_zone()
    orchard_zone()
    windmill_zone()
    forest_zone()
    scenery()
    fog("V03", 4.4, 1)
    fog("V04", 4.6, 2)
    lw.light()


def camera(ortho, res, center):
    """center(월드 xy)를 화면 가운데에 두는 아이소메트릭 정사영 카메라."""
    tilt = math.radians(58)
    dist = 40.0
    # 카메라는 center 에서 (+x,-y) 쪽 위에 있고 center 를 내려다본다
    horiz = dist * math.sin(tilt)
    loc = Vector((center.x + horiz / math.sqrt(2), center.y - horiz / math.sqrt(2), dist * math.cos(tilt)))
    bpy.ops.object.camera_add(location=loc, rotation=(tilt, 0, math.radians(45)))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho
    cam.data.clip_end = 200
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    return cam


def write_pins(cam, path):
    sc = bpy.context.scene
    lines = []
    for vid in ("V01", "V02", "V03", "V04"):
        z = ZONES[vid]
        p = world_to_camera_view(sc, cam, Vector((z.x, z.y, 0.8)))
        lines.append(f"{vid} {p.x:.3f} {p.y:.3f}")
    open(path, "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("PINS", lines)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    build()
    cam = camera(ortho=36.0, res=(2048, 2560), center=Vector((-1.2, -0.2)))
    write_pins(cam, os.path.join(OUT_DIR, "lobby_pins.txt"))
    lw.render(os.path.join(OUT_DIR, "lobby_world.png"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "island_world.blend"))
    bpy.data.objects.remove(cam)
    camera(ortho=24.0, res=(1080, 1920), center=Vector((3.0, -3.0)))
    lw.render(os.path.join(OUT_DIR, "loading_bg.png"))
    lw.build_logo()
    lw.render(os.path.join(OUT_DIR, "logo.png"), transparent=True)


if __name__ == "__main__":
    main()
