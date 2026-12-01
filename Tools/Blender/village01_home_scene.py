# CatMergeTown 마을 1 홈 장면 (가십하버 홈처럼 가까운 카메라) — 크레용 페인트오버용 구도 가이드
# 태풍이 지나간 빵집 항구: 부서진 빵집(지붕 구멍·서까래·찢어진 차양), 무너진 부두, 뒤집힌 난파선, 광장 잔해,
# 쓰러진 상자·통·울타리, 물웅덩이, 덮개 천, 공사 테이프·라바콘, 화단. 과제 자리 = LobbyLayout.homes V01 tasks.
#
# 실행: blender --background --factory-startup --python Tools/Blender/village01_home_scene.py -- <out_dir> [stage]
#   stage 0 = 폐허(기본), 1 = 절반 복구, 2 = 완성
# 결과: <out_dir>/v01_home_stage{N}.png (1080x1920 세로), <out_dir>/v01_home_tasks.txt (과제 자리, 그림 비율)
# 이 렌더를 봇의 이미지 수정(gpt-image-2 edit)에 넣어 보드·캐릭터와 같은 크레용 톤으로 덧그린다 (프롬프트는 아래 PAINT_PROMPT).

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
import island_world as iw  # noqa: E402

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.abspath(ARGV[0]) if ARGV else os.path.abspath("v01_home")
STAGE = int(ARGV[1]) if len(ARGV) > 1 else 0

box, cyl, ball, cone, finish = v1.box, v1.cyl, v1.ball, v1.cone, v1.finish
v1.C.update({
    "tarp": (0.62, 0.70, 0.78), "tape": (0.98, 0.82, 0.25), "cone_orange": (0.96, 0.52, 0.20),
    "cobble": (0.84, 0.76, 0.60), "sand_floor": (0.90, 0.76, 0.48), "rope": (0.80, 0.68, 0.46),
    "ruin_wall": (0.86, 0.78, 0.64), "plank_wet": (0.52, 0.36, 0.22), "lifebuoy": (0.95, 0.40, 0.35),
})

PAINT_PROMPT = (
    "Repaint this 3D blockout as a cozy hand-drawn crayon/colored-pencil illustration in the exact style of the reference "
    "(warm pastel palette, soft crayon texture, brown outlines, mobile merge game). Keep every object position and the camera. "
    "A seaside bakery village right after a typhoon: broken roof tiles with holes and exposed rafters, torn red-white awning, "
    "collapsed wooden pier, capsized boat, scattered planks and crates, puddles, tarp-covered piles, caution tape and cones. "
    "No text, no characters."
)

# 과제 자리 (월드 xy) — 렌더 후 그림 비율로 내보내 LobbyLayout 에 넣는다
TASK_SPOTS = {
    "roof": (-2.4, 2.6, 3.0), "pier": (4.2, 2.8, 0.8), "boat": (6.8, 5.4, 0.8),
    "plaza": (2.6, -1.2, 0.3), "crates": (-4.2, -1.2, 0.6), "garden": (-3.2, -6.2, 0.4),
}
RESIDENT_SPOTS = {"N01": (-1.6, 0.6), "N02": (3.2, 1.6), "N03": (-2.6, -2.6), "N04": (2.0, -3.4)}


def floor():
    lw.new_collection("Floor")
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -0.6))
    finish(bpy.context.active_object, "sea", outline=0.0)
    # 땅: 왼쪽 아래 절반, 오른쪽 위는 바다 (대각선 해안)
    # 땅 = 해안선 x + y = 5 의 안쪽 (화면 오른쪽이 바다: 부두가 바다로 뻗는다)
    bpy.ops.mesh.primitive_plane_add(size=1, location=(-8.1, -8.1, 0))
    o = bpy.context.active_object
    o.scale = (30, 80, 1)
    o.rotation_euler = (0, 0, math.radians(45))
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    finish(o, "grass", outline=0.0)
    box("Shore", (2.5, 2.5, -0.25), (60, 1.2, 0.5), "beach", rot=(0, 0, math.radians(-45)), outline=0.0)
    # 흙 광장
    bpy.ops.mesh.primitive_circle_add(vertices=40, radius=6.5, fill_type="NGON", location=(0.5, -1.0, 0.02))
    finish(bpy.context.active_object, "sand_floor", outline=0.0)
    rng = random.Random(4)
    for i in range(60):  # 돌바닥 조각
        a, r = rng.uniform(0, math.tau), rng.uniform(0, 6)
        box(f"Cobble{i}", (0.5 + math.cos(a) * r, -1 + math.sin(a) * r, 0.04), (rng.uniform(0.25, 0.45), rng.uniform(0.2, 0.35), 0.03),
            "cobble", rot=(0, 0, rng.uniform(0, 1)), outline=0.006)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def bakery(stage):
    lw.new_collection("Bakery")
    ox, oy = -2.6, 2.4
    wall = "wall" if stage == 2 else "ruin_wall"
    box("BWall", (ox, oy, 1.4), (3.6, 3.0, 2.6), wall, bevel=0.04)
    box("BWall2", (ox - 2.2, oy + 1.2, 1.8), (1.6, 1.8, 3.4), wall, bevel=0.04)  # 옆 탑
    cone("BTowerRoof", (ox - 2.2, oy + 1.2, 4.0), 1.3, 0.0, 1.2, "roof" if stage else "roof_old", verts=4, rot=(0, 0, math.radians(45)))
    if stage == 2:
        r = cyl("BRoof", (ox, oy, 3.25), 2.2, 4.0, "roof", verts=3, rot=(math.radians(90), 0, math.radians(90)))
        r.scale = (1, 0.6, 1)
    else:
        n = 7 if stage == 0 else 4
        rng = random.Random(9)
        for i in range(n):
            box(f"BTile{i}", (ox - 1.4 + i * 0.5, oy - 0.4 + rng.uniform(-0.2, 0.2), 3.05 + rng.uniform(-0.1, 0.1)),
                (0.45, 1.5, 0.1), "roof_old", rot=(math.radians(30), rng.uniform(-0.2, 0.2), 0))
        for i in range(5):
            box(f"BRafter{i}", (ox - 1.6 + i * 0.8, oy + 0.6, 3.2), (0.1, 2.4, 0.1), "wood", rot=(math.radians(-28), 0, 0))
        if stage == 1:
            box("BRoofPatch", (ox, oy + 0.6, 3.25), (3.8, 1.6, 0.12), "roof", rot=(math.radians(-28), 0, 0))
    box("BDoor", (ox + 0.4, oy - 1.52, 0.75), (0.8, 0.06, 1.4), "wood_dark")
    box("BStep", (ox + 0.4, oy - 1.8, 0.1), (1.2, 0.5, 0.16), "stone")
    for k, x in enumerate((-1.0, 1.4)):
        box(f"BWin{k}", (ox + x, oy - 1.52, 1.5), (0.8, 0.06, 0.7), "glass")
        box(f"BWinF{k}", (ox + x, oy - 1.55, 1.12), (1.0, 0.1, 0.1), "wood")
    for i in range(8):  # 차양 (폐허면 찢어져 처짐)
        sag = 0 if stage == 2 else (0.25 if i % 3 == 1 else 0.0)
        box(f"BAwn{i}", (ox - 1.6 + i * 0.45, oy - 1.9, 2.25 - sag), (0.45, 0.9, 0.06),
            "awning_red" if i % 2 == 0 else "awning_white", rot=(math.radians(-25 - sag * 60), 0, 0), outline=0.01)
    box("BSign", (ox + 0.4, oy - 1.58, 2.7), (1.6, 0.08, 0.45), "wood_light", rot=(0, math.radians(0 if stage else 12), 0))
    cyl("BLamp", (ox + 2.3, oy - 1.8, 1.3), 0.05, 2.6, "lamp", verts=8)
    ball("BLampB", (ox + 2.3, oy - 1.8, 2.65), 0.2, "lamp_light", outline=0.01)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def pier(stage):
    lw.new_collection("Pier")
    rng = random.Random(7)
    base = Vector((3.0, 2.0))
    d = Vector((0.707, 0.707))
    for i in range(12):
        p = base + d * (i * 0.55)
        broken = stage == 0 and i % 4 in (1, 3)
        if broken:
            box(f"PlankF{i}", (p.x + 0.4, p.y - 0.3, -0.35), (1.6, 0.3, 0.06), "plank_wet", rot=(0, 0, rng.uniform(0, 3)))
            continue
        box(f"Plank{i}", (p.x, p.y, 0.25), (2.2, 0.45, 0.1), "wood_light", rot=(0, 0, math.radians(-45 + (0 if stage == 2 else rng.uniform(-8, 8)))))
    for i in range(6):
        p = base + d * (i * 1.2)
        for s_ in (-1, 1):
            q = p + Vector((-0.707, 0.707)) * 1.05 * s_
            cyl(f"PPost{i}{s_}", (q.x, q.y, -0.1), 0.14, 1.0 if not (stage == 0 and i == 3) else 0.5, "wood", verts=10)
    # 난파선 (폐허) / 작은 돛단배 (완성)
    if stage < 2:
        box("Wreck", (6.8, 5.4, -0.2), (3.4, 1.4, 0.8), "plank_wet", rot=(math.radians(25), 0, math.radians(40)), bevel=0.1)
        for k in range(4):
            box(f"WreckRib{k}", (6.0 + k * 0.5, 4.8 + k * 0.5, 0.4), (0.1, 1.4, 0.8), "wood", rot=(math.radians(25), 0, math.radians(40)))
    else:
        box("Boat", (6.8, 5.4, -0.2), (3.0, 1.2, 0.6), "boat", rot=(0, 0, math.radians(40)), bevel=0.08)
        cone("Sail", (6.8, 5.4, 1.4), 1.1, 0.0, 2.2, "sail", verts=3, rot=(0, math.radians(90), math.radians(40)))
    cyl("Buoy", (5.2, 3.0, -0.2), 0.4, 0.15, "lifebuoy", verts=16, rot=(math.radians(70), 0, 0))
    cyl("Barrel", (4.4, 1.0, 0.4), 0.35, 0.8, "wood", verts=12, rot=(0, 0, 0) if stage else (math.radians(90), 0, 0.5))
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def debris(stage):
    lw.new_collection("Debris")
    rng = random.Random(12)
    n = {0: 40, 1: 14, 2: 0}[stage]
    for i in range(n):
        x, y = rng.uniform(-5, 6), rng.uniform(-6, 2)
        box(f"D{i}", (x, y, 0.12), (rng.uniform(0.6, 1.4), 0.18, 0.08), rng.choice(["wood", "wood_light", "plank_wet"]),
            rot=(rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), rng.uniform(0, math.pi)), outline=0.008)
    for i in range({0: 6, 1: 2, 2: 0}[stage]):  # 물웅덩이
        bpy.ops.mesh.primitive_circle_add(vertices=20, radius=rng.uniform(0.6, 1.2), fill_type="NGON",
                                          location=(rng.uniform(-4, 5), rng.uniform(-6, 1), 0.05))
        o = bpy.context.active_object
        o.scale = (1.5, 0.8, 1)
        finish(o, "water", outline=0.0)
    # 광장 잔해 더미 (과제: plaza) + 덮개 천
    if stage < 2:
        for k in range(5):
            box(f"Pile{k}", (2.6 + rng.uniform(-0.6, 0.6), -1.2 + rng.uniform(-0.6, 0.6), 0.2 + k * 0.12), (1.4, 0.3, 0.14), "wood",
                rot=(0, 0, rng.uniform(0, 3)))
        ball("Tarp", (-0.2, -4.2, 0.2), 1.1, "tarp", scale=(1.4, 1.0, 0.45), outline=0.012)
        for k in range(2):
            cone(f"Cone{k}", (1.4 + k * 2.4, -2.4, 0.35), 0.22, 0.03, 0.6, "cone_orange", verts=10)
        box("Tape", (2.6, -2.4, 0.55), (2.6, 0.04, 0.08), "tape", outline=0.0)
    # 상자 (과제: crates) — 폐허면 부서져 쓰러짐
    for k in range(4):
        x, y = -4.4 + (k % 2) * 0.9, -1.0 + (k // 2) * 0.9
        rot = (0, 0, 0) if stage == 2 else (rng.uniform(-0.6, 0.6), rng.uniform(-0.4, 0.4), rng.uniform(0, 1))
        box(f"Crate{k}", (x, y, 0.4), (0.8, 0.8, 0.7), "wood", rot=rot, bevel=0.03)
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def greenery(stage):
    lw.new_collection("Green")
    rng = random.Random(21)
    for i in range(16):
        x, y = rng.uniform(-9, -1), rng.uniform(-9, -4)
        ball(f"Bush{i}", (x, y, 0.35), rng.uniform(0.5, 0.8), "leaf", scale=(1.3, 1.0, 0.7))
        if stage > 0 or i % 3 == 0:
            for k in range(3):
                ball(f"Fl{i}{k}", (x + rng.uniform(-0.3, 0.3), y + rng.uniform(-0.3, 0.3), 0.75), 0.1,
                     rng.choice(["flower_pink", "flower_yellow", "flower_white"]), outline=0.006, sub=1)
    for i, (x, y) in enumerate([(-7, 1), (-8, -2), (-6.5, 4.5)]):
        cyl(f"T{i}", (x, y, 0.9), 0.2, 1.8, "trunk", verts=10)
        ball(f"TC{i}", (x, y, 2.3), 1.1, "leaf_dark" if stage == 0 else "leaf")
    # 화단 상자 (과제: garden)
    for k in range(3):
        box(f"Planter{k}", (-3.6 + k * 1.2, -6.2, 0.3), (1.0, 0.7, 0.5), "wood")
        if stage > 0:
            ball(f"PlF{k}", (-3.6 + k * 1.2, -6.2, 0.7), 0.35, "flower_pink" if k % 2 else "flower_yellow")
    bpy.context.view_layer.active_layer_collection = bpy.context.view_layer.layer_collection


def camera():
    tilt = math.radians(55)
    center = Vector((1.6, -0.4))
    dist = 120
    horiz = dist * math.sin(tilt)
    loc = Vector((center.x + horiz / math.sqrt(2), center.y - horiz / math.sqrt(2), dist * math.cos(tilt)))
    bpy.ops.object.camera_add(location=loc, rotation=(tilt, 0, math.radians(45)))
    cam = bpy.context.active_object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 21.0
    cam.data.clip_end = 600
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1080, 1920
    return cam


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    v1.reset()
    floor()
    bakery(STAGE)
    pier(STAGE)
    debris(STAGE)
    greenery(STAGE)
    lw.light()
    cam = camera()
    sc = bpy.context.scene
    lines = []
    for k, (x, y, z) in TASK_SPOTS.items():
        p = world_to_camera_view(sc, cam, Vector((x, y, z)))
        lines.append(f"task {k} {p.x:.3f} {p.y:.3f}")
    for k, (x, y) in RESIDENT_SPOTS.items():
        p = world_to_camera_view(sc, cam, Vector((x, y, 0.0)))
        lines.append(f"res {k} {p.x:.3f} {p.y:.3f}")
    open(os.path.join(OUT_DIR, "v01_home_tasks.txt"), "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("SPOTS", lines)
    lw.render(os.path.join(OUT_DIR, f"v01_home_stage{STAGE}.png"))


if __name__ == "__main__":
    main()
