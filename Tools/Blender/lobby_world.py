# CatMergeTown 로비 = 동물 마을들이 모인 3D 월드 (가십하버 홈처럼 하나의 세계 지도).
# 마을 1 빵집 항구 · 마을 2 과수원 언덕 · 잠긴 섬 3개(구름)를 바다 위에 두고 아이소메트릭 정사영으로 렌더한다.
#
# 실행:
#   blender --background --factory-startup --python Tools/Blender/lobby_world.py -- <out_dir>
# 결과:
#   <out_dir>/lobby_world.png      로비 지도 (1600x2100, 불투명 바다)
#   <out_dir>/lobby_pins.txt       마을별 핀 위치 (지도 비율 0~1, 왼쪽 아래 원점 = LobbyLayout.pins.mapPosition)
#   <out_dir>/loading_bg.png       시작(로딩) 화면 배경 (1080x1920, 같은 월드를 세로로)
#   <out_dir>/logo.png             입체 글자 로고 (투명)
#   <out_dir>/lobby_world.blend
# 마을 1 부품은 village01_bakery_harbor.py 를 그대로 쓴다.

import bpy
import math
import os
import random
import sys
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import village01_bakery_harbor as v1  # noqa: E402

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("lobby_render")

v1.C.update({
    "sea": (0.38, 0.72, 0.92),
    "sea_light": (0.60, 0.85, 0.97),
    "sand": (0.95, 0.85, 0.60),
    "apple": (0.90, 0.22, 0.20),
    "hill": (0.50, 0.68, 0.24),
    "barn": (0.86, 0.40, 0.30),
    "cloud": (0.98, 0.98, 1.0),
    "locked_grass": (0.62, 0.70, 0.52),
    "locked_cliff": (0.66, 0.58, 0.48),
    "logo_fill": (1.0, 0.78, 0.30),
    "logo_side": (0.86, 0.46, 0.20),
})

box, cyl, ball, cone, finish = v1.box, v1.cyl, v1.ball, v1.cone, v1.finish


def new_collection(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection.children[name]
    return col


def place(col, offset, scale):
    """콜렉션 안 물체를 원점 기준으로 키우고 옮긴다 (부품은 원점에 만든 뒤 배치)."""
    for o in col.objects:
        o.location = Vector(o.location) * scale + Vector(offset)
        o.scale = Vector(o.scale) * scale
        for m in o.modifiers:
            if m.type == "SOLIDIFY":
                m.thickness *= 1.0 / max(scale, 1e-3) * 1.0  # 외곽선 두께는 화면 기준 비슷하게
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


# ───────── 섬들 ─────────

def village01(offset, scale):
    col = new_collection("V01_BakeryHarbor")
    rng = random.Random(11)
    stage = 1  # 로비에서는 복구 중인 모습
    v1.island(rng)
    v1.bakery(stage)
    v1.pier(stage, rng)
    v1.fence(stage, rng)
    v1.tree(2)
    v1.props(stage, rng)
    v1.debris(stage, rng)
    place(col, offset, scale)


def village02(offset, scale):
    """과수원 언덕: 둥근 언덕 + 사과나무 + 작은 헛간 + 울타리."""
    col = new_collection("V02_OrchardHill")
    rng = random.Random(22)
    cyl("Cliff", (0, 0, -0.45), 4.0, 0.9, "cliff", verts=40)
    cyl("Grass", (0, 0, 0.02), 4.05, 0.12, "grass", verts=40)
    ball("Hill", (-0.6, 0.8, 0.0), 2.4, "hill", scale=(1.2, 1.0, 0.45))
    # 헛간
    box("Barn", (1.4, -0.4, 0.6), (1.4, 1.1, 1.1), "barn", bevel=0.03)
    r = cyl("BarnRoof", (1.4, -0.4, 1.35), 0.9, 1.6, "roof", verts=3, rot=(math.radians(90), 0, math.radians(90)))
    r.scale = (1, 0.55, 1)
    box("BarnDoor", (1.4, -0.98, 0.45), (0.5, 0.05, 0.7), "wood_dark")
    # 사과나무
    for i, (x, y) in enumerate([(-1.8, 1.4), (-0.6, 2.0), (0.4, 1.3), (-1.4, 0.1), (-2.6, -0.6), (-0.2, -1.6)]):
        z = 0.75 if i < 4 else 0.3
        cyl(f"Trunk{i}", (x, y, z + 0.35), 0.12, 0.8, "trunk", verts=8)
        ball(f"Crown{i}", (x, y, z + 1.0), 0.55, "leaf")
        for k in range(4):
            a = k * math.pi / 2 + rng.uniform(0, 0.6)
            ball(f"Apple{i}_{k}", (x + math.cos(a) * 0.45, y + math.sin(a) * 0.45, z + 0.95 + rng.uniform(-0.1, 0.2)),
                 0.09, "apple", outline=0.012, sub=1)
    # 울타리
    for i in range(8):
        a = math.radians(-70 + i * 12)
        box(f"Fence{i}", (math.cos(a) * 3.7, math.sin(a) * 3.7, 0.35), (0.12, 0.06, 0.55), "fence", rot=(0, 0, a + math.pi / 2))
    # 바구니 상자
    box("AppleCrate", (2.4, 0.9, 0.3), (0.6, 0.5, 0.4), "wood")
    for k in range(3):
        ball(f"CrateApple{k}", (2.25 + k * 0.15, 0.9, 0.55), 0.1, "apple", outline=0.01, sub=1)
    place(col, offset, scale)


def locked_island(name, offset, scale, seed):
    """아직 열리지 않은 섬: 색을 죽이고 구름으로 덮는다."""
    col = new_collection(name)
    rng = random.Random(seed)
    cyl("Cliff", (0, 0, -0.45), 3.6, 0.9, "locked_cliff", verts=32)
    cyl("Grass", (0, 0, 0.02), 3.65, 0.12, "locked_grass", verts=32)
    for i in range(5):
        x, y = rng.uniform(-2.4, 2.4), rng.uniform(-2.4, 2.4)
        cyl(f"T{i}", (x, y, 0.45), 0.1, 0.7, "trunk", verts=8)
        ball(f"L{i}", (x, y, 1.0), 0.5, "leaf_dark")
    box("House", (0.3, -0.2, 0.5), (1.2, 1.0, 0.9), "wall_dirty")
    # 구름 덩어리 (섬 위를 반쯤 가린다)
    for i in range(9):
        a = i / 9 * math.tau
        rr = rng.uniform(1.2, 2.6)
        ball(f"Cloud{i}", (math.cos(a) * rr, math.sin(a) * rr, 2.0 + rng.uniform(0, 0.6)),
             rng.uniform(0.9, 1.4), "cloud", scale=(1.3, 1.0, 0.6), outline=0.0)
    ball("CloudTop", (0, 0, 2.6), 1.6, "cloud", scale=(1.4, 1.2, 0.6), outline=0.0)
    place(col, offset, scale)


def sea(rng):
    bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, -0.35))
    finish(bpy.context.active_object, "sea", outline=0.0)
    # 잔물결
    for i in range(70):
        box(f"Ripple{i}", (rng.uniform(-30, 30), rng.uniform(-30, 30), -0.33), (rng.uniform(0.6, 1.4), 0.08, 0.01),
            "sea_light", rot=(0, 0, math.radians(45)), outline=0.0)
    # 섬 사이 뱃길 (점선 부표)
    route = [ISLANDS[vid][0] for vid, _, _ in LAYOUT]
    for (a, b) in zip(route, route[1:]):
        for t in (0.35, 0.5, 0.65):
            x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
            cyl(f"Buoy{x:.1f}_{y:.1f}", (x, y, -0.25), 0.12, 0.2, "flower_white", verts=10, outline=0.01)


# ───────── 카메라·렌더 ─────────

def camera(ortho, res, loc_xy=(0, 0)):
    cx, cy = loc_xy
    bpy.ops.object.camera_add(location=(cx + 30, cy - 30, 28.5), rotation=(math.radians(58), 0, math.radians(45)))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    return cam


def light():
    bpy.ops.object.light_add(type="SUN", location=(0, 0, 20), rotation=(math.radians(40), math.radians(10), math.radians(-30)))
    sun = bpy.context.active_object
    sun.data.energy = 2.2
    sun.data.angle = math.radians(25)
    world = bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (1.0, 0.95, 0.85, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6


def render(path, transparent=False):
    sc = bpy.context.scene
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.render.film_transparent = transparent
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    sc.view_settings.view_transform = "Standard"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path)


FORESHORTEN = math.cos(math.radians(58))  # 카메라가 58° 기울어 바닥의 '화면 위' 방향이 이만큼 짧아 보인다


def screen_to_world(u, v):
    """화면 좌표(u = 오른쪽, v = 위, 월드 단위) → 바닥 xy. 카메라 오른쪽 = (1,1)/√2, 바닥의 화면 위 = (-1,1)/√2."""
    k = 1 / math.sqrt(2)
    g = v / FORESHORTEN
    return (u * k - g * k, u * k + g * k)


# 마을 id: (화면 위치 u·v, 크기) — 세로 지도에서 아래(마을 1)부터 지그재그로 올라가는 여정
LAYOUT = [
    # 로비 하단 UI(안내 캐릭터·마을 이름 상자)에 가리지 않게 마을 1 은 지도 높이 30% 쯤, 위로 15% 간격
    ("V01", (-3.4, -4.0), 0.85),
    ("V02", (4.0, -0.1), 0.85),
    ("V03", (-4.0, 3.8), 0.75),
    ("V04", (4.2, 7.9), 0.75),
    ("V05", (-3.0, 12.1), 0.7),
]
ISLANDS = {vid: (screen_to_world(*uv), s) for vid, uv, s in LAYOUT}


def build_world():
    v1.reset()
    rng = random.Random(3)
    sea(rng)
    village01((*ISLANDS["V01"][0], 0), ISLANDS["V01"][1])
    village02((*ISLANDS["V02"][0], 0), ISLANDS["V02"][1])
    for i, vid in enumerate(["V03", "V04", "V05"]):
        locked_island(f"{vid}_Locked", (*ISLANDS[vid][0], 0), ISLANDS[vid][1], 40 + i)
    light()


def write_pins(cam, path):
    sc = bpy.context.scene
    lines = []
    for vid, (xy, s) in ISLANDS.items():
        p = world_to_camera_view(sc, cam, Vector((xy[0], xy[1], 0.6)))
        lines.append(f"{vid} {p.x:.3f} {p.y:.3f}")
    open(path, "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("PINS", lines)


def build_logo():
    v1.reset()
    bpy.ops.object.text_add(location=(0, 0, 0), rotation=(math.radians(90), 0, 0))
    t = bpy.context.active_object
    t.data.body = "Cat Merge\nTown"
    t.data.align_x = "CENTER"
    t.data.align_y = "CENTER"
    t.data.space_line = 0.85
    t.data.extrude = 0.12
    t.data.bevel_depth = 0.035
    t.data.bevel_resolution = 2
    t.data.materials.append(v1.mat("logo_fill"))
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.active_object
    o.data.materials.append(v1.outline_mat())
    s = o.modifiers.new("Outline", "SOLIDIFY")
    s.thickness = 0.06
    s.offset = 1.0
    s.use_flip_normals = True
    s.material_offset = 1
    bpy.ops.object.camera_add(location=(0, -10, 0.3), rotation=(math.radians(88), 0, 0))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 5.2
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1024, 640
    light()


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    build_world()
    cam = camera(ortho=26.0, res=(1600, 2100))
    write_pins(cam, os.path.join(OUT_DIR, "lobby_pins.txt"))
    render(os.path.join(OUT_DIR, "lobby_world.png"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "lobby_world.blend"))
    # 시작 화면 배경: 같은 월드를 세로로, 마을 1·2 쪽을 크게
    bpy.data.objects.remove(cam)
    mid = Vector(ISLANDS["V01"][0]).lerp(Vector(ISLANDS["V02"][0]), 0.5)
    camera(ortho=17.0, res=(1080, 1920), loc_xy=(mid.x, mid.y))
    render(os.path.join(OUT_DIR, "loading_bg.png"))
    build_logo()
    render(os.path.join(OUT_DIR, "logo.png"), transparent=True)


if __name__ == "__main__":
    main()
