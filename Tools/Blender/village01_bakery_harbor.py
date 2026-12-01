# CatMergeTown 마을 1 "빵집 항구" 3D 블록아웃 (Blender 5.x, bpy).
# 참고: Assets/CatMergeTown/Art/Restore/ch1_빵집항구_{0,1,2}_*.png (아이소메트릭 섬 디오라마)
#
# 실행 (배경 렌더):
#   blender --background --factory-startup --python Tools/Blender/village01_bakery_harbor.py -- <out_dir> [stage...]
#   stage: 0 = 파손, 1 = 중간 40%, 2 = 복구 100% (생략하면 셋 다)
# 결과: <out_dir>/v01_3d_stage{N}.png (1024x1024, 투명 배경) + <out_dir>/village01.blend
#
# Blender MCP(uvx blender-mcp)에서도 같은 코드를 execute_blender_code 로 실행할 수 있다.
# 모든 모양은 기본 도형 조합(로우폴리) — 최종 아트는 이 렌더를 밑그림으로 다듬는 것을 전제로 한다.

import bpy
import math
import os
import random
import sys
from mathutils import Vector

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("village_render")
STAGES = [int(a) for a in ARGV[1:]] or [0, 1, 2]
RES = 1024

# ───────── 색 (참고 일러스트에서 고른 따뜻한 파스텔) ─────────
C = {
    "grass": (0.55, 0.70, 0.25),
    "grass_dark": (0.40, 0.56, 0.18),
    "dirt": (0.86, 0.68, 0.40),
    "cliff": (0.72, 0.52, 0.30),
    "cliff_dark": (0.55, 0.38, 0.22),
    "path": (0.90, 0.76, 0.50),
    "water": (0.30, 0.66, 0.90),
    "water_deep": (0.20, 0.52, 0.80),
    "wall": (0.98, 0.93, 0.80),
    "wall_dirty": (0.86, 0.76, 0.58),
    "roof": (0.92, 0.33, 0.33),
    "roof_old": (0.80, 0.36, 0.28),
    "awning_red": (0.90, 0.30, 0.30),
    "awning_white": (0.98, 0.96, 0.92),
    "wood": (0.66, 0.42, 0.22),
    "wood_dark": (0.48, 0.29, 0.15),
    "wood_light": (0.80, 0.58, 0.34),
    "fence": (0.98, 0.95, 0.88),
    "leaf": (0.45, 0.68, 0.22),
    "leaf_dark": (0.32, 0.52, 0.16),
    "trunk": (0.55, 0.36, 0.20),
    "flower_pink": (0.96, 0.55, 0.65),
    "flower_yellow": (0.99, 0.82, 0.30),
    "flower_white": (0.98, 0.97, 0.92),
    "pot": (0.86, 0.36, 0.32),
    "lamp": (0.36, 0.25, 0.18),
    "lamp_light": (1.0, 0.86, 0.35),
    "bread": (0.86, 0.56, 0.24),
    "cake": (0.98, 0.70, 0.78),
    "glass": (0.62, 0.84, 0.95),
    "stone": (0.78, 0.74, 0.66),
    "sail": (0.98, 0.97, 0.93),
    "boat": (0.90, 0.28, 0.28),
    "outline": (0.33, 0.20, 0.12),
    "flag1": (0.92, 0.40, 0.38),
    "flag2": (0.98, 0.95, 0.88),
}

_mats = {}


def mat(name):
    """단색 + 툰 느낌(거칠기 1, 반사 없음). 같은 이름은 재사용."""
    if name in _mats:
        return _mats[name]
    m = bpy.data.materials.new("M_" + name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    col = tuple(c ** 2.2 for c in C[name])  # 표의 색은 sRGB → Blender 선형값으로
    bsdf.inputs["Base Color"].default_value = (*col, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.0
    if name == "lamp_light":
        bsdf.inputs["Emission Color"].default_value = (*col, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 2.0
    _mats[name] = m
    return m


def outline_mat():
    if "outline" in _mats:
        return _mats["outline"]
    m = bpy.data.materials.new("M_outline")
    m.use_nodes = True
    m.use_backface_culling = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*(c ** 2.2 for c in C["outline"]), 1.0)
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs[0], out.inputs[0])
    _mats["outline"] = m
    return m


def finish(obj, color, outline=0.03, bevel=0.0):
    obj.data.materials.append(mat(color))
    if bevel > 0:
        b = obj.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = 2
    if outline > 0:
        # 스티커 같은 갈색 외곽선: 뒤집은 껍데기 (inverted hull)
        obj.data.materials.append(outline_mat())
        s = obj.modifiers.new("Outline", "SOLIDIFY")
        s.thickness = outline
        s.offset = 1.0
        s.use_flip_normals = True
        s.material_offset = len(obj.data.materials) - 1
    for p in obj.data.polygons:
        p.use_smooth = False
    return obj


def box(name, loc, size, color, rot=(0, 0, 0), outline=0.03, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    return finish(o, color, outline, bevel)


def cyl(name, loc, r, h, color, verts=16, rot=(0, 0, 0), outline=0.03):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    return finish(o, color, outline)


def ball(name, loc, r, color, scale=(1, 1, 1), outline=0.03, sub=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    return finish(o, color, outline)


def cone(name, loc, r1, r2, h, color, verts=4, rot=(0, 0, 0), outline=0.03):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    return finish(o, color, outline)


# ───────── 장면 ─────────

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _mats.clear()


def island(rng):
    # 섬 바닥: 납작한 원기둥 2단 (흙 절벽 + 잔디 윗면), 오른쪽 아래는 물
    cyl("Cliff", (0, 0, -0.45), 4.2, 0.9, "cliff", verts=40, outline=0.03)
    cyl("CliffBottom", (0, 0, -0.95), 4.0, 0.2, "cliff_dark", verts=40, outline=0.0)
    cyl("Grass", (0, 0, 0.02), 4.25, 0.12, "grass", verts=40, outline=0.025)
    # 흙 광장 (가운데~오른쪽)
    bpy.ops.mesh.primitive_circle_add(vertices=24, radius=2.3, fill_type="NGON", location=(0.6, -0.3, 0.09))
    o = bpy.context.active_object
    o.name = "Plaza"
    o.scale = (1.15, 0.85, 1)
    bpy.ops.object.transform_apply(scale=True)
    finish(o, "dirt", outline=0.0)
    # 돌바닥 조각
    for i in range(14):
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(0.3, 1.9)
        box(f"PathStone{i}", (0.6 + math.cos(a) * rr * 1.1, -0.3 + math.sin(a) * rr * 0.8, 0.1),
            (rng.uniform(0.18, 0.3), rng.uniform(0.14, 0.24), 0.02), "path", rot=(0, 0, rng.uniform(0, 1)), outline=0.0)


def water():
    # 오른쪽 아래 바다: 섬 바깥으로 흘러나가는 물 판 (섬 가장자리를 깎은 것처럼 보이게)
    # 섬 오른쪽 아래를 파고드는 만(灣): 잔디보다 살짝 위, 섬 반지름 안쪽에 둔다
    bpy.ops.mesh.primitive_circle_add(vertices=32, radius=2.3, fill_type="NGON", location=(3.0, -3.0, 0.1))
    o = bpy.context.active_object
    o.name = "Water"
    o.scale = (1.0, 1.0, 1)
    bpy.ops.object.transform_apply(scale=True)
    finish(o, "water", outline=0.02)
    for i, (x, y) in enumerate([(2.6, -2.6), (3.0, -1.9), (1.8, -3.0)]):
        box(f"Wave{i}", (x, y, 0.12), (0.35, 0.04, 0.01), "flower_white", rot=(0, 0, 0.6), outline=0.0)


def bakery(stage):
    wall = "wall" if stage == 2 else "wall_dirty"
    box("Wall", (-1.0, 0.9, 0.85), (1.9, 1.5, 1.5), wall, bevel=0.03)
    # 지붕: 박공 (삼각기둥 = 4각뿔 절반 대신 회전한 원기둥 3각)
    if stage == 2:
        r = cyl("Roof", (-1.0, 0.9, 1.75), 1.25, 2.2, "roof", verts=3, rot=(math.radians(90), 0, math.radians(90)), outline=0.03)
        r.scale = (1, 0.55, 1)
    else:
        # 부서진 지붕: 남은 판 몇 장 + 서까래
        for i, (dx, rz) in enumerate([(-0.6, 0.0), (0.0, 0.15), (0.55, -0.2)]):
            box(f"RoofPiece{i}", (-1.0 + dx, 0.75, 1.72), (0.55, 0.9, 0.08), "roof_old", rot=(math.radians(28), rz, 0))
        for i in range(4 if stage == 0 else 2):
            box(f"Rafter{i}", (-1.6 + i * 0.4, 1.0, 1.85), (0.08, 1.4, 0.08), "wood", rot=(math.radians(25), 0, 0.1 * i))
        if stage == 1:
            box("RoofPatch", (-1.0, 1.05, 1.75), (1.6, 0.8, 0.08), "roof", rot=(math.radians(-28), 0, 0))
    # 문·창
    box("Door", (-0.75, 0.13, 0.5), (0.42, 0.06, 0.75), "wood_dark")
    box("DoorStep", (-0.75, -0.02, 0.12), (0.6, 0.3, 0.12), "stone", outline=0.012)
    box("Window", (-0.15, 0.13, 0.78), (0.5, 0.06, 0.45), "glass")
    box("WindowFrame", (-0.15, 0.12, 0.54), (0.6, 0.08, 0.06), "wood")
    box("SideWindow", (-1.97, 0.9, 1.0), (0.06, 0.4, 0.45), "glass")
    if stage >= 1:
        for i in range(3):
            ball(f"WindowBread{i}", (-0.32 + i * 0.17, 0.08, 0.66), 0.07, "bread", outline=0.01)
    # 어닝 (줄무늬)
    n = 6
    for i in range(n):
        col = "awning_red" if i % 2 == 0 else "awning_white"
        x = -1.85 + (i + 0.5) * (1.7 / n)
        box(f"Awning{i}", (x, -0.05, 1.27), (1.7 / n, 0.55, 0.06), col, rot=(math.radians(-25), 0, 0), outline=0.012)
    # 간판
    if stage >= 1:
        box("Sign", (-0.9, 0.12, 1.5), (0.8, 0.06, 0.24), "wood_light")
        ball("SignBread", (-0.9, 0.07, 1.5), 0.08, "bread", scale=(1.4, 0.6, 0.8), outline=0.008)


def pier(stage, rng):
    # 물가(1.3,-1.0)에서 바다 쪽(-45° 방향)으로 뻗는 부두. 판자는 진행 방향에 직각.
    d = Vector((0.707, -0.707, 0))
    side = Vector((0.707, 0.707, 0))
    start = Vector((1.55, -1.45, 0.2))
    n = 8
    for i in range(n):
        if stage == 0 and i in (3, 6):
            continue
        p = start + d * (i * 0.3)
        jitter = 0 if stage == 2 else rng.uniform(-10, 10)
        box(f"Plank{i}", tuple(p), (0.95, 0.24, 0.07), "wood_light", rot=(0, 0, math.radians(45 + jitter)), outline=0.02)
    for i, t in enumerate([0.9, 2.1]):
        for sgn in (-1, 1):
            q = start + d * t + side * (0.5 * sgn)
            cyl(f"Post{i}_{sgn}", (q.x, q.y, 0.0), 0.09, 0.55, "wood", verts=10)
    if stage == 2:
        bx = start + d * 1.6 + side * 1.1
        box("Boat", (bx.x, bx.y, 0.2), (0.75, 0.3, 0.18), "boat", rot=(0, 0, math.radians(-45)), bevel=0.04)
        cone("Sail", (bx.x, bx.y, 0.65), 0.32, 0.0, 0.65, "sail", verts=3, rot=(0, math.radians(90), math.radians(-45)))


def fence(stage, rng):
    # 왼쪽 아래 가장자리를 따라 흰 울타리
    for i in range(9):
        a = math.radians(200 + i * 9)
        x, y = math.cos(a) * 3.85, math.sin(a) * 3.85
        if stage == 0 and i in (3, 6, 7):
            box(f"FenceDown{i}", (x * 0.95, y * 0.95, 0.12), (0.12, 0.5, 0.05), "fence", rot=(0, math.radians(80), a + rng.uniform(-0.5, 0.5)))
            continue
        box(f"Fence{i}", (x, y, 0.35), (0.12, 0.06, 0.55), "fence", rot=(0, 0, a + math.pi / 2), outline=0.012)
    # 오른쪽 위 울타리
    for i in range(5):
        box(f"FenceR{i}", (1.5 + i * 0.4, 2.7 - i * 0.15, 0.35), (0.12, 0.06, 0.55), "fence", outline=0.012)


def tree(stage):
    if stage == 0:
        # 쓰러진 나무
        cyl("FallenTrunk", (-3.0, 0.4, 0.25), 0.18, 2.0, "trunk", verts=10, rot=(0, math.radians(80), math.radians(30)))
        ball("FallenLeaves", (-2.2, 0.0, 0.35), 0.5, "leaf_dark", scale=(1.2, 0.8, 0.6))
        return
    cyl("Trunk", (-3.0, 1.3, 0.75), 0.18, 1.5, "trunk", verts=10)
    ball("Leaves1", (-3.0, 1.3, 1.75), 0.75, "leaf")
    ball("Leaves2", (-2.55, 1.0, 1.5), 0.5, "leaf_dark")
    ball("Leaves3", (-3.4, 1.5, 1.55), 0.5, "leaf")


def props(stage, rng):
    # 빵·케이크 상자
    box("Crate1", (-1.6, -1.1, 0.35), (0.7, 0.6, 0.5), "wood", bevel=0.02)
    if stage == 2:
        box("Crate2", (-0.75, -1.35, 0.35), (0.7, 0.6, 0.5), "wood", bevel=0.02)
        for i in range(4):
            ball(f"CrateBread{i}", (-1.8 + (i % 2) * 0.35, -1.15 + (i // 2) * 0.22, 0.65), 0.13, "bread", outline=0.01)
            ball(f"CrateCake{i}", (-0.95 + (i % 2) * 0.35, -1.4 + (i // 2) * 0.22, 0.65), 0.12, "cake", outline=0.01)
    # 가로등
    if stage >= 1:
        cyl("LampPost", (0.5, 1.4, 0.8), 0.05, 1.6, "lamp", verts=8)
        ball("LampBulb", (0.5, 1.4, 1.65), 0.15, "lamp_light", outline=0.01)
    # 화분·꽃 덤불
    flowers = ["flower_pink", "flower_yellow", "flower_white"]
    n = 3 if stage == 0 else 7 if stage == 1 else 12
    spots = [(-2.4, -0.6), (-0.2, -0.3), (1.2, 1.3), (2.0, 1.7), (-2.0, 2.2), (0.1, 2.3), (-3.2, -1.2),
             (1.6, 0.9), (-1.9, -1.8), (2.6, 0.6), (-2.8, 1.9), (0.9, 2.5)]
    for i in range(n):
        x, y = spots[i]
        ball(f"Bush{i}", (x, y, 0.25), 0.35, "leaf", scale=(1.2, 1, 0.75))
        for k in range(3):
            ball(f"Flower{i}_{k}", (x + rng.uniform(-0.25, 0.25), y + rng.uniform(-0.2, 0.2), 0.48), 0.07,
                 flowers[(i + k) % 3], outline=0.006, sub=1)
    if stage == 2:
        cyl("Pot", (0.25, 0.05, 0.2), 0.16, 0.3, "pot", verts=12)
        ball("PotFlower", (0.25, 0.05, 0.45), 0.2, "flower_yellow", outline=0.01)
        # 깃발 줄
        for i in range(6):
            cone(f"Flag{i}", (-0.2 + i * 0.45, 1.9 - i * 0.1, 1.9 - abs(i - 2.5) * 0.06), 0.13, 0.0, 0.25,
                 "flag1" if i % 2 == 0 else "flag2", verts=3, rot=(math.radians(180), 0, 0), outline=0.006)


def debris(stage, rng):
    if stage == 2:
        return
    n = 16 if stage == 0 else 6
    for i in range(n):
        x = rng.uniform(-1.5, 2.6)
        y = rng.uniform(-2.2, 1.6)
        box(f"Debris{i}", (x, y, 0.13), (rng.uniform(0.4, 0.9), 0.14, 0.06), rng.choice(["wood", "wood_light", "wood_dark"]),
            rot=(rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), rng.uniform(0, math.pi)), outline=0.01)
    # 물웅덩이
    for i in range(4 if stage == 0 else 2):
        bpy.ops.mesh.primitive_circle_add(vertices=16, radius=rng.uniform(0.3, 0.55), fill_type="NGON",
                                          location=(rng.uniform(-1.0, 2.0), rng.uniform(-2.0, 0.5), 0.1))
        o = bpy.context.active_object
        o.name = f"Puddle{i}"
        o.scale = (1.4, 0.8, 1)
        bpy.ops.object.transform_apply(scale=True)
        finish(o, "water", outline=0.0)


def camera_and_light():
    # 아이소메트릭 고정 시점: 정사영 카메라, 아래로 54.7°(정아이소) 대신 참고 그림처럼 약간 더 내려다봄
    bpy.ops.object.camera_add(location=(11, -11, 10.5), rotation=(math.radians(58), 0, math.radians(45)))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 10.2
    bpy.context.scene.camera = cam
    # 부드러운 주광 + 하늘빛 환경
    bpy.ops.object.light_add(type="SUN", location=(0, 0, 10), rotation=(math.radians(40), math.radians(10), math.radians(-30)))
    sun = bpy.context.active_object
    sun.data.energy = 2.2
    sun.data.angle = math.radians(25)
    world = bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (1.0, 0.95, 0.85, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6


def render_settings():
    sc = bpy.context.scene
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.render.resolution_x = RES
    sc.render.resolution_y = RES
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"  # 단색이 그대로 나오게 (Filmic/AgX 는 색이 바랜다)


def build(stage):
    reset()
    rng = random.Random(7 + stage)
    island(rng)
    water()
    bakery(stage)
    pier(stage, rng)
    fence(stage, rng)
    tree(stage)
    props(stage, rng)
    debris(stage, rng)
    camera_and_light()
    render_settings()


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for st in STAGES:
        build(st)
        path = os.path.join(OUT_DIR, f"v01_3d_stage{st}.png")
        bpy.context.scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        print("RENDERED", path)
        if st == STAGES[-1]:
            bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "village01.blend"))


if __name__ == "__main__":  # lobby_world.py 에서 import 해서 부품으로도 쓴다
    main()
