# 12-11 마을 활기 리소스 (외부 제작이 화풍에 안 맞아 블렌더로 다시):
#   boat  : V01 고친 배(boat_1) — village01_iso.py 와 같은 장면·카메라·크레용 재질로 배 모델만 바꿔 렌더하고
#           예전 boat_1 과 같은 자리(layout.json boat rect)로 잘라 212x352 그대로 낸다 (LobbyLayout 자리 값 그대로 씀)
#   gull  : 앉은 갈매기 fx_gull_sit 256x256 — 같은 아이소 카메라(방위 45°, 고도 32°)·재질·외곽선
# 실행: blender -b --factory-startup --python Tools/Blender/v01_boat_gull_1211.py -- <out_dir> <boat|gull> [layout.json]
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

TOOLS = os.path.dirname(os.path.abspath(__file__))
_args = sys.argv[sys.argv.index("--") + 1:]
OUT, MODE = os.path.abspath(_args[0]), _args[1]
LAYOUT = _args[2] if len(_args) > 2 else None
sys.argv = sys.argv[:sys.argv.index("--") + 1] + [OUT]   # village01_iso 가 읽는 인자 (출력 폴더만)
sys.path.insert(0, TOOLS)
import village01_iso as vi  # noqa: E402

v1, ic = vi.v1, vi.ic
C = v1.C
for k, v in {
    "cabin": (0.97, 0.91, 0.78), "window": (0.56, 0.80, 0.90), "fish_blue": (0.45, 0.64, 0.80),
    "gull_white": (0.97, 0.96, 0.93), "gull_grey": (0.64, 0.68, 0.73), "gull_dark": (0.32, 0.32, 0.36),
    "beak": (0.98, 0.76, 0.26), "leg": (0.95, 0.62, 0.32), "eye": (0.12, 0.09, 0.07),
}.items():
    C.setdefault(k, v)


def mesh_obj(name, verts, faces, color, outline=0.012, solid=0.0):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    if solid > 0:
        s = o.modifiers.new("Thick", "SOLIDIFY")
        s.thickness = solid
        s.offset = 0.0
    return v1.finish(o, color, outline)


def torus(name, loc, R, r, color, rot=(0, 0, 0), outline=0.006):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=20, minor_segments=8, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    return v1.finish(o, color, outline)


# ───────── 배 ─────────

def hull_plan(L, W, n=9):
    """배 평면 외곽 (로컬 x = 길이, +x 가 뱃머리): 뒤는 둥근 네모, 앞은 뾰족."""
    pts = []
    for i in range(n + 1):                       # 오른쪽 옆 (뒤 → 앞)
        t = i / n
        x = -L / 2 + L * t
        if x <= 0:
            hw = W / 2 * (1 - 0.18 * (abs(x) / (L / 2)) ** 3)
        else:
            hw = W / 2 * (1 - (x / (L / 2)) ** 1.8)
        pts.append((x, -hw))
    pts[-1] = (L / 2 + 0.06, 0.0)                # 뱃머리 끝
    left = [(x, -y) for x, y in pts[-2:0:-1]]    # 왼쪽 옆 (앞 → 뒤)
    return pts + left


def hull_layer(name, plan, z0, z1, shrink, color, L_, outline=0.014):
    n = len(plan)
    vs = [L_(x * shrink, y * shrink, z0) for x, y in plan] + [L_(x, y, z1) for x, y in plan]
    faces = [list(range(n))[::-1], list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    return mesh_obj(name, vs, faces, color, outline)


def obj_boat_v2(st, rng):
    if not st:
        return vi._orig_boat(st, rng)   # 부서진 배는 그대로
    c = vi.WV(*vi.P["boat"])
    rot = vi.SCREEN_ROT + math.radians(10)
    ca, sa = math.cos(rot), math.sin(rot)

    def L_(dx, dy, z):
        return (c.x + dx * ca - dy * sa, c.y + dx * sa + dy * ca, z)

    Lh, Wh = 1.42, 0.62
    plan = hull_plan(Lh, Wh)
    # 물 위 하얀 물결 테 (선체보다 조금 크게, 아주 얇게)
    hull_layer("BoatFoam", [(x * 1.16, y * 1.3) for x, y in plan], 0.0, 0.02, 1.0, "foam", L_, outline=0.0)
    hull_layer("BoatHullLow", plan, 0.02, 0.16, 0.82, "boat", L_)                    # 빨간 아래 선체
    hull_layer("BoatHullUp", [(x * 1.04, y * 1.06) for x, y in plan], 0.16, 0.34, 0.96, "wood", L_)   # 나무 판자 윗선체
    hull_layer("BoatDeck", [(x * 0.94, y * 0.9) for x, y in plan], 0.34, 0.36, 1.0, "wood_light", L_, outline=0.006)
    # 판자 줄 (윗선체 바깥 가로줄)
    for k, z in enumerate((0.22, 0.28)):
        hull_layer(f"BoatPlank{k}", [(x * 1.05, y * 1.075) for x, y in plan], z, z + 0.012, 1.0, "wood_dark", L_, outline=0.0)

    # 선실 (뒤쪽)
    cx_ = -0.36
    v1.box("BoatCabin", L_(cx_, 0, 0.53), (0.44, 0.40, 0.34), "cabin", rot=(0, 0, rot), outline=0.012)
    v1.box("BoatCabinRoof", L_(cx_, 0, 0.73), (0.54, 0.50, 0.07), "teal_roof", rot=(0, 0, rot), outline=0.012, bevel=0.02)
    for sgn in (-1, 1):
        v1.box(f"BoatWindow{sgn}", L_(cx_ + 0.02, sgn * 0.205, 0.56), (0.16, 0.02, 0.12), "window", rot=(0, 0, rot), outline=0.006)
    v1.box("BoatWindowBack", L_(cx_ - 0.225, 0, 0.56), (0.02, 0.16, 0.12), "window", rot=(0, 0, rot), outline=0.006)
    # 구명 튜브 (카메라 쪽 선실 옆)
    torus("BoatBuoy", L_(cx_ + 0.14, -0.215, 0.52), 0.075, 0.026, "buoy_red", rot=(math.radians(90), 0, rot), outline=0.005)

    # 돛대·활대·돛
    mx = 0.12
    mtop = 1.78
    v1.cyl("BoatMast", L_(mx, 0, (0.36 + mtop) / 2), 0.035, mtop - 0.36, "wood_dark", verts=8, outline=0.006)
    # 돛: 카메라가 뱃머리 쪽에서 보므로 배 방향과 같은 면이면 옆선만 보인다 → 활대를 옆으로 70° 돌려(순풍) 돛 면이 화면을 보게
    phi = math.radians(70)
    dx_, dy_ = -math.cos(phi), -math.sin(phi)

    def S_(a, off, z):   # 돛대에서 활대 방향으로 a, 돛 면에 수직으로 off(부풂)
        return L_(mx + a * dx_ - off * dy_, a * dy_ + off * dx_, z)

    boom_c = S_(0.33, 0, 0.62)
    v1.cyl("BoatBoom", boom_c, 0.025, 0.68, "wood_dark", verts=8, rot=(0, math.radians(90), rot + math.atan2(dy_, dx_)), outline=0.005)
    belly = 0.1
    sail = [S_(0.02, 0, mtop - 0.08), S_(0.02, 0, 0.66), S_(0.64, 0, 0.66), S_(0.3, belly, 1.02), S_(0.16, belly * 0.6, 1.4)]
    mesh_obj("BoatSail", sail, [[0, 1, 4], [1, 3, 4], [1, 2, 3]], "sail", outline=0.008, solid=0.012)
    # 돛 아래쪽 빨간 띠 (돛 면 위에 붙인 얇은 띠)
    stripe = [S_(0.04, 0.012, 0.74), S_(0.58, 0.012, 0.74), S_(0.6, 0.012, 0.69), S_(0.04, 0.012, 0.69)]
    mesh_obj("BoatSailStripe", stripe, [[0, 1, 2, 3]], "flag1", outline=0.0, solid=0.006)
    jib = [L_(mx + 0.02, 0, mtop - 0.12), L_(Lh / 2 + 0.02, 0, 0.40), L_(mx + 0.1, -0.32, 0.6)]
    mesh_obj("BoatJib", jib, [[0, 1, 2]], "sail", outline=0.006, solid=0.01)
    fl = [L_(mx, 0, mtop + 0.1), L_(mx, 0, mtop - 0.04), S_(0.24, 0, mtop + 0.03)]
    mesh_obj("BoatFlag", fl, [[0, 1, 2]], "flag1", outline=0.004, solid=0.01)

    # 뱃머리 물고기 상자 + 밧줄 감은 것
    v1.box("BoatFishCrate", L_(0.42, 0.06, 0.43), (0.22, 0.2, 0.12), "wood_light", rot=(0, 0, rot + 0.2), outline=0.006)
    for k in range(2):
        v1.ball(f"BoatFish{k}", L_(0.40 + k * 0.06, 0.05 - k * 0.03, 0.5), 0.045, "fish_blue", scale=(1.6, 0.7, 0.6), outline=0.004)
    torus("BoatRope", L_(-0.02, 0.16, 0.38), 0.06, 0.018, "rope", outline=0.004)


def run_boat():
    # 카메라는 예전 배로 만든 장면 그대로 (setup_camera 가 모든 오브젝트 꼭짓점에 화면을 맞추므로 새 배로 하면 화면이 달라진다)
    vi.build()
    cam0 = vi.setup_camera()
    if not os.path.exists(os.path.join(OUT, "boat_1_old_full.png")):   # 맞춤 기준 (한 번만)
        vi.show_only({"OBJ_boat_1"}, True)
        vi.render(os.path.join(OUT, "boat_1_old_full.png"))
    bpy.context.view_layer.update()   # setup_camera 가 옮긴 위치를 matrix_world 에 반영 (안 하면 옮기기 전 값이 복사된다)
    keep = (cam0.matrix_world.copy(), cam0.data.ortho_scale, bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y)
    vi._orig_boat = vi.OBJ_FUNCS["boat"]
    vi.OBJ_FUNCS["boat"] = obj_boat_v2
    vi.build()
    cam = vi.setup_camera()
    cam.matrix_world, cam.data.ortho_scale = keep[0], keep[1]
    bpy.context.view_layer.update()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = keep[2], keep[3]
    # 지금 village01_iso.py 의 배경 구성이 커밋된 layout.json 때(1927x2048)와 달라 화면 위치는 다르다.
    # 크기(정사영 배율)는 같으므로 같은 렌더에서 예전 배도 함께 그려, 커밋된 boat_1.png 와 겹쳐 맞는 오프셋을 찾아 새 배에 그대로 쓴다.
    raw_new = os.path.join(OUT, "boat_1_full.png")
    vi.show_only({"OBJ_boat_1"}, True)
    vi.render(raw_new)
    print("BOAT_RES", sc.render.resolution_x, sc.render.resolution_y, flush=True)
    # 커밋된 boat_1.png(212x352)에 예전 배 렌더를 겹쳐 찾은 자리 (12-11, 2048x1992 렌더 기준, 위에서부터 y): 알파 차 평균 2.9/255
    X0, Y0, CW, CH = 1157, 1325, 212, 352
    arr = vi.load_rgba(raw_new)                      # 아래에서부터 y
    H_ = arr.shape[0]
    crop = np.ascontiguousarray(arr[H_ - Y0 - CH:H_ - Y0, X0:X0 + CW])
    lost = int((arr[:, :, 3] > 0.08).sum() - (crop[:, :, 3] > 0.08).sum())
    print("BOAT_CROP", crop.shape, "잘려 나간 픽셀", lost, flush=True)
    vi.save_rgba(crop, os.path.join(OUT, "boat_1.png"))


# ───────── 앉은 갈매기 ─────────

def run_gull():
    v1.reset()
    vi.ib.lw.light()
    yaw = math.radians(45)          # 화면 오른쪽 = 월드 (1,1) → 오른쪽을 본다
    cy_, sy_ = math.cos(yaw), math.sin(yaw)

    def G(dx, dy, z):               # 갈매기 로컬 (x 앞, y 왼쪽, z 위)
        return (dx * cy_ - dy * sy_, dx * sy_ + dy * cy_, z)

    o = 0.009   # 기존 fx_gull 처럼 얇은 진갈색 선 (작은 물체라 섬 렌더 값보다 훨씬 얇게)
    v1.ball("GullBody", G(-0.02, 0, 0.30), 0.2, "gull_white", scale=(1.75, 0.8, 0.72), outline=o, sub=3)
    v1.ball("GullNeck", G(0.2, 0, 0.40), 0.11, "gull_white", outline=0.0, sub=3)
    v1.ball("GullHead", G(0.3, 0, 0.50), 0.095, "gull_white", scale=(1.15, 0.95, 0.95), outline=o, sub=3)
    v1.cone("GullBeak", G(0.44, 0, 0.485), 0.026, 0.008, 0.16, "beak", verts=8, rot=(0, math.radians(95), yaw), outline=0.002)
    for sgn in (-1, 1):
        v1.ball(f"GullEye{sgn}", G(0.34, sgn * 0.075, 0.53), 0.014, "eye", outline=0.0, sub=2)
        # 접은 날개: 몸 옆 위를 덮는 길쭉한 회색 + 꼬리 너머로 나온 검은 날개 끝
        v1.ball(f"GullWing{sgn}", G(-0.08, sgn * 0.12, 0.36), 0.2, "gull_grey", scale=(1.6, 0.25, 0.4), outline=o, sub=3)
        v1.ball(f"GullWingTip{sgn}", G(-0.4, sgn * 0.045, 0.36), 0.1, "gull_dark", scale=(1.5, 0.3, 0.26), outline=o, sub=3)
        v1.cyl(f"GullLeg{sgn}", G(0.02, sgn * 0.06, 0.08), 0.012, 0.16, "leg", verts=6, outline=0.002)
        v1.ball(f"GullFoot{sgn}", G(0.06, sgn * 0.06, 0.01), 0.04, "leg", scale=(1.5, 0.8, 0.25), outline=0.002, sub=2)
    v1.ball("GullTail", G(-0.36, 0, 0.32), 0.09, "gull_white", scale=(1.4, 0.7, 0.4), outline=o, sub=2)
    ic.crayonize()
    for ob in bpy.data.objects:   # crayonize 가 섬 크기에 맞춰 외곽선을 키운 것을 되돌린다
        for md in ob.modifiers:
            if md.type == "SOLIDIFY" and md.name == "Outline":
                md.thickness /= ic.OUTLINE_SCALE

    cam = vi.ib.iw.camera(ortho=1.0, res=(256, 256), center=Vector((0, 0, 0)))
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    xs, ys = [], []
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        m = inv @ ob.matrix_world
        for v in ob.data.vertices:
            p = m @ v.co
            xs.append(p.x)
            ys.append(p.y)
    w, h = max(xs) - min(xs), max(ys) - min(ys)
    cam.location = cam.matrix_world @ Vector(((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, 0))
    cam.data.ortho_scale = max(w, h) / 0.80        # 가장자리 여백 10%
    sc = bpy.context.scene
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    vi.render(os.path.join(OUT, "fx_gull_sit.png"))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    run_boat() if MODE == "boat" else run_gull()
