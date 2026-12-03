# CatMergeTown 섬 주민 3D 모델 + 역할별 동작 프레임 렌더 (12-03, Blender 5.x).
#
# 2D 스탠딩(Art/Characters/Nxx_이름_기본.png)을 보고 기본 도형으로 만든 로우폴리 꼬마 동물 9명.
# 지도와 같은 아이소 카메라(내려다봄 58°, z 45°, 정사영)로 한 바퀴 도는 동작을 FRAMES 장씩 투명 PNG 로 렌더한다.
#
# 실행:
#   blender -b --factory-startup --python Tools/Blender/residents_iso.py -- <out_dir> [N01 N02 ...] [--frames 12] [--sheet]
# 결과:
#   <out_dir>/Nxx/Nxx_00.png ... (RES_X x RES_Y, 투명, 발끝 = 아래에서 FOOT_FRAC)
#   <out_dir>/residents_meta.json (프레임 수·초당 프레임·발끝 위치)
#   --sheet: <out_dir>/residents_sheet.png (확인용 한 장)
#
# 역할별 동작
#   N01 보리(빵집)      반죽 치대기        N02 갈매 선장(항구)  두리번거리며 바다 살피기
#   N03 톱니(목수)      망치질             N04 느림보 이장       지팡이 짚고 끄덕끄덕
#   N05 사과 할멈(과수원) 사과 던졌다 받기   N06 바늘(재봉)        바느질
#   N07 쪽지(우체부)    편지 흔들기        N08 언덕 촌장         지팡이로 땅 두드리기
#   N09 나비(안내)      손 흔들기

import bpy
import bmesh
import json
import math
import os
import sys

from mathutils import Vector

TOOLS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, TOOLS)
ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
_argv, sys.argv = sys.argv, sys.argv[:1]  # v1 은 불러올 때 자기 인자를 읽으므로 잠시 비운다
import village01_bakery_harbor as v1  # noqa: E402  (단색 툰 재질 + 갈색 외곽선 규칙을 지도와 같게)
sys.argv = _argv

FRAMES = 12
FPS = 10
SHEET = "--sheet" in ARGV
if "--frames" in ARGV:
    FRAMES = int(ARGV[ARGV.index("--frames") + 1])
POS = [a for i, a in enumerate(ARGV) if not a.startswith("--") and (i == 0 or ARGV[i - 1] != "--frames")]
OUT_DIR = os.path.abspath(POS[0]) if POS else os.path.abspath("residents_render")
ONLY = set(POS[1:])

RES_X, RES_Y = 340, 400        # 지도 스탠딩 칸 비율 0.85 : 1
ORTHO = 2.8                    # 모든 주민 같은 배율 (키 차이가 그대로 보이게)
FOOT_FRAC = 0.10               # 발끝이 그림 아래에서 10% (앞에 놓인 작업대가 잘리지 않게)
TILT = math.radians(58)
FACE = math.radians(22)        # 몸 방향: 카메라 정면(45°)에서 살짝 비켜 3/4 시점

C = v1.C
for k, v in {
    "ink": (0.16, 0.11, 0.08), "blush": (0.96, 0.62, 0.62), "white": (0.98, 0.97, 0.94),
    "bear": (0.66, 0.43, 0.24), "bear_light": (0.88, 0.72, 0.52), "apron": (0.97, 0.93, 0.82), "chef": (0.99, 0.98, 0.96),
    "gull": (0.97, 0.97, 0.95), "gull_wing": (0.62, 0.66, 0.72), "beak": (0.98, 0.76, 0.22), "navy": (0.16, 0.24, 0.45),
    "gold": (0.96, 0.78, 0.30), "brass": (0.82, 0.62, 0.26),
    "beaver": (0.58, 0.36, 0.20), "beaver_tail": (0.36, 0.22, 0.14), "hardhat": (0.99, 0.80, 0.18), "denim": (0.32, 0.47, 0.72),
    "shirt": (0.93, 0.86, 0.68), "belt": (0.48, 0.30, 0.16), "steel": (0.62, 0.64, 0.68),
    "turtle": (0.54, 0.70, 0.38), "shell": (0.30, 0.44, 0.24), "shell_rim": (0.86, 0.78, 0.52), "vest": (0.56, 0.38, 0.22),
    "glass_frame": (0.30, 0.20, 0.12), "lens": (0.86, 0.94, 0.96), "tie": (0.30, 0.48, 0.30),
    "hog": (0.82, 0.64, 0.46), "spine": (0.42, 0.30, 0.20), "scarf_yel": (0.97, 0.80, 0.42), "dress_red": (0.86, 0.40, 0.28),
    "apple": (0.90, 0.20, 0.18), "leaf_g": (0.40, 0.65, 0.25),
    "rabbit": (0.98, 0.96, 0.94), "ear_pink": (0.98, 0.70, 0.74), "dress_pink": (0.98, 0.74, 0.80), "tape": (0.98, 0.86, 0.36),
    "cloth": (0.80, 0.88, 0.98),
    "squirrel": (0.94, 0.52, 0.20), "cream": (0.99, 0.90, 0.74), "post_blue": (0.20, 0.31, 0.58), "satchel": (0.58, 0.38, 0.20),
    "letter": (0.99, 0.97, 0.90),
    "goat": (0.97, 0.96, 0.91), "horn": (0.84, 0.74, 0.56), "coat_green": (0.24, 0.45, 0.30), "pants": (0.42, 0.40, 0.26),
    "staff": (0.50, 0.32, 0.17),
    "cat": (0.66, 0.66, 0.82), "scarf_teal": (0.38, 0.70, 0.66), "skirt": (0.28, 0.55, 0.48), "blouse": (0.97, 0.93, 0.84),
    "boot": (0.48, 0.32, 0.20), "scroll": (0.96, 0.90, 0.72),
    "counter": (0.74, 0.52, 0.30), "dough": (0.98, 0.92, 0.78), "stump": (0.62, 0.44, 0.26), "stump_top": (0.88, 0.74, 0.52),
}.items():
    C.setdefault(k, v)

OUT = 0.022  # 외곽선 두께 (주민 키 ≈ 2)


# ───────── 도형 (부모 기준 좌표) ─────────


def _mesh(name, bm, parent, loc, rot, color, outline, smooth):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.parent = parent
    o.location = loc
    o.rotation_euler = rot
    v1.finish(o, color, outline)
    if smooth:
        for p in o.data.polygons:
            p.use_smooth = True
    return o


def _scale(bm, s):
    for v in bm.verts:
        v.co.x *= s[0]
        v.co.y *= s[1]
        v.co.z *= s[2]


def ball(name, parent, loc, r, color, s=(1, 1, 1), rot=(0, 0, 0), outline=OUT, sub=3, smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    _scale(bm, s)
    return _mesh(name, bm, parent, loc, rot, color, outline, smooth)


def cyl(name, parent, loc, r, h, color, rot=(0, 0, 0), r2=None, seg=16, outline=OUT, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    return _mesh(name, bm, parent, loc, rot, color, outline, smooth)


def box(name, parent, loc, size, color, rot=(0, 0, 0), outline=OUT):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    _scale(bm, size)
    return _mesh(name, bm, parent, loc, rot, color, outline, False)


def pivot(name, parent, loc, rot=(0, 0, 0)):
    e = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(e)
    e.parent = parent
    e.location = loc
    e.rotation_euler = rot
    e["rest"] = list(rot)
    return e


# ───────── 공통 몸 ─────────
# 몸은 -y 를 바라보게 만든다. 주민의 오른손 = -x (화면에선 왼쪽).


class Rig:
    pass


def body(cid, fur, outfit, sleeve=None, leg=None, head_r=0.42, torso=(0.36, 0.30, 0.40), long_coat=False, skirt=None):
    r = Rig()
    r.id = cid
    r.root = pivot(cid, None, (0, 0, 0), (0, 0, FACE))
    leg = leg or fur
    for sx, n in ((1, "L"), (-1, "R")):
        cyl(f"{cid}_Leg{n}", r.root, (0.13 * sx, 0, 0.16), 0.09, 0.32, leg, smooth=True)
        ball(f"{cid}_Foot{n}", r.root, (0.13 * sx, -0.04, 0.04), 0.1, leg, s=(1, 1.3, 0.6))
    r.hips = pivot(f"{cid}_Hips", r.root, (0, 0, 0.34))
    ball(f"{cid}_Torso", r.hips, (0, 0, torso[2] * 0.8), 1.0, outfit, s=torso)
    if skirt:
        cyl(f"{cid}_Skirt", r.hips, (0, 0, 0.08), 0.24, 0.42, skirt, r2=0.42, seg=18)
    if long_coat:
        cyl(f"{cid}_Coat", r.hips, (0, 0.0, 0.05), 0.30, 0.5, outfit, r2=0.36, seg=18)
    r.neck = pivot(f"{cid}_Neck", r.hips, (0, 0, torso[2] * 1.55))
    r.head = ball(f"{cid}_Head", r.neck, (0, 0, head_r * 0.92), head_r, fur, s=(1.0, 0.95, 0.92))
    r.head_r = head_r
    hz = head_r * 0.92
    # 눈·볼 (외곽선 없음)
    for sx in (1, -1):
        ball(f"{cid}_Eye{sx}", r.neck, (0.15 * sx, -head_r * 0.86, hz + 0.04), 0.045, "ink", s=(1, 0.6, 1.25), outline=0, sub=2)
        ball(f"{cid}_Blush{sx}", r.neck, (0.25 * sx, -head_r * 0.78, hz - 0.07), 0.055, "blush", s=(1, 0.4, 0.6), outline=0, sub=2)
    r.hz = hz
    sleeve = sleeve or outfit
    sh_z = torso[2] * 1.25
    r.arm = {}
    for sx, n in ((1, "L"), (-1, "R")):
        p = pivot(f"{cid}_Shoulder{n}", r.hips, (torso[0] * 0.95 * sx, 0, sh_z), (0, -0.18 * sx, 0))
        cyl(f"{cid}_Arm{n}", p, (0, 0, -0.17), 0.075, 0.34, sleeve, smooth=True)
        ball(f"{cid}_Hand{n}", p, (0, 0, -0.36), 0.085, fur)
        p["hand"] = Vector((0, 0, -0.38))
        r.arm[n] = p
    return r


def hand_prop(r, side):
    """손에 쥐는 물건의 부모 (손 위치, 팔 방향 따라 움직인다)."""
    g = pivot(f"{r.id}_Grip{side}", r.arm[side], (0, 0, -0.38))
    return g


def upright(r, g):
    """손에 쥔 지팡이를 팔 각도와 상관없이 몸과 같은 방향으로 세운다 (위치는 손 그대로)."""
    bpy.context.view_layer.update()
    pos = g.matrix_world.to_translation()
    m = r.root.matrix_world.to_3x3().to_4x4()
    m.translation = pos
    g.matrix_world = m



def round_ears(r, color, inner=None, size=0.13):
    for sx in (1, -1):
        ball(f"{r.id}_Ear{sx}", r.neck, (0.29 * sx, 0.02, r.hz + 0.30), size, color, s=(1, 0.6, 1))
        if inner:
            ball(f"{r.id}_EarIn{sx}", r.neck, (0.29 * sx, -0.05, r.hz + 0.30), size * 0.6, inner, s=(1, 0.3, 1), outline=0, sub=2)


def pointy_ears(r, color, inner=None, h=0.26, spread=0.24, tilt=0.25):
    for sx in (1, -1):
        cyl(f"{r.id}_Ear{sx}", r.neck, (spread * sx, 0.02, r.hz + 0.34), 0.12, h, color, r2=0.0, seg=4, rot=(0, -tilt * sx, math.radians(45)))
        if inner:
            cyl(f"{r.id}_EarIn{sx}", r.neck, (spread * sx, -0.05, r.hz + 0.32), 0.07, h * 0.7, inner, r2=0.0, seg=4,
                rot=(0, -tilt * sx, math.radians(45)), outline=0)


def muzzle(r, color, nose="ink", y=None, z=-0.08, s=(1.2, 0.8, 0.85), size=0.14):
    y = -r.head_r * 0.82 if y is None else y
    ball(f"{r.id}_Muzzle", r.neck, (0, y, r.hz + z), size, color, s=s)
    ball(f"{r.id}_Nose", r.neck, (0, y - size * 0.75, r.hz + z + 0.05), 0.045, nose, s=(1.3, 0.8, 0.9), outline=0, sub=2)


def tail_chain(r, color, pts, radius):
    """엉덩이 뒤에서 이어지는 공 꼬리 (pivot 하나라 통째로 흔든다)."""
    t = pivot(f"{r.id}_Tail", r.hips, (0, 0.22, 0.12))
    for i, (p, rr) in enumerate(zip(pts, radius)):
        ball(f"{r.id}_Tail{i}", t, p, rr, color)
    r.tail = t
    return t


# ───────── 주민 9명 ─────────


def n01():
    r = body("N01", "bear", "bear", torso=(0.40, 0.33, 0.42))
    round_ears(r, "bear", "bear_light")
    muzzle(r, "bear_light")
    box("N01_Apron", r.hips, (0, -0.30, 0.28), (0.5, 0.04, 0.5), "apron")
    box("N01_ApronTop", r.hips, (0, -0.28, 0.58), (0.3, 0.04, 0.2), "apron")
    cyl("N01_HatBand", r.neck, (0, 0.02, r.hz + 0.36), 0.25, 0.16, "chef", seg=18)
    ball("N01_HatPuff", r.neck, (0, 0.02, r.hz + 0.52), 0.3, "chef", s=(1, 1, 0.65))
    # 반죽대
    tbl = pivot("N01_Table", r.root, (0, -0.50, 0))
    box("N01_TableTop", tbl, (0, 0, 0.48), (0.52, 0.30, 0.05), "counter")
    for sx in (1, -1):
        box(f"N01_TableLeg{sx}", tbl, (0.21 * sx, 0, 0.23), (0.05, 0.05, 0.46), "counter")
    r.dough = ball("N01_Dough", tbl, (0, 0, 0.56), 0.12, "dough", s=(1.4, 1.1, 0.7))

    def pose(t, ph):
        push = max(0.0, math.sin(ph))
        r.hips.rotation_euler.x = -0.10 - 0.10 * push
        r.hips.location.z = 0.34 - 0.02 * push
        for n in ("L", "R"):
            r.arm[n].rotation_euler.x = -0.95 + 0.30 * push
        r.dough.scale = (1 + 0.18 * push, 1 + 0.18 * push, 1 - 0.30 * push)
        r.neck.rotation_euler.x = 0.15 + 0.05 * push
    r.pose = pose
    return r


def n02():
    """갈매 선장: 공통 꼬마 몸 대신 새 전용 몸 (길쭉한 머리·큰 갈고리 부리·옆눈·깃털 날개·가는 다리·물갈퀴)."""
    cid = "N02"
    r = Rig()
    r.id = cid
    r.root = pivot(cid, None, (0, 0, 0), (0, 0, FACE))
    hip_z = 0.40
    # 가는 노란 다리 + 물갈퀴 발
    for sx, n in ((1, "L"), (-1, "R")):
        cyl(f"{cid}_Leg{n}", r.root, (0.10 * sx, 0, 0.21), 0.032, 0.40, "beak", seg=8)
        cyl(f"{cid}_Foot{n}", r.root, (0.10 * sx, -0.07, 0.02), 0.11, 0.035, "beak", seg=3, rot=(0, 0, math.radians(-90)))
    r.hips = pivot(f"{cid}_Hips", r.root, (0, 0, hip_z))
    # 몸: 아래가 퍼진 남색 코트 + 흰 가슴·목
    cyl(f"{cid}_CoatSkirt", r.hips, (0, 0.02, 0.10), 0.24, 0.26, "navy", r2=0.29, seg=18, rot=(math.pi, 0, 0))
    ball(f"{cid}_Torso", r.hips, (0, 0.02, 0.40), 1.0, "navy", s=(0.27, 0.25, 0.36))
    box(f"{cid}_Chest", r.hips, (0, -0.215, 0.62), (0.09, 0.04, 0.14), "gull", outline=0)
    box(f"{cid}_Tie", r.hips, (0, -0.24, 0.60), (0.025, 0.02, 0.10), "ink", outline=0)
    for i, z in enumerate((0.22, 0.34, 0.46)):
        for sx in (1, -1):
            ball(f"{cid}_Btn{i}{sx}", r.hips, (0.085 * sx, -0.245, z), 0.026, "gold", outline=0, sub=1)
    for sx in (1, -1):
        box(f"{cid}_Epaulet{sx}", r.hips, (0.22 * sx, 0.0, 0.66), (0.10, 0.12, 0.03), "gold", outline=0.01)
    # 꼬리 깃
    cyl(f"{cid}_Tail", r.hips, (0, 0.30, 0.05), 0.10, 0.22, "gull_wing", r2=0.0, seg=4, rot=(math.radians(-70), 0, math.radians(45)))
    # 목·머리 (앞뒤로 긴 새 머리, 이마는 납작)
    r.neck = pivot(f"{cid}_Neck", r.hips, (0, 0, 0.70))
    cyl(f"{cid}_NeckCol", r.neck, (0, -0.02, 0.06), 0.12, 0.16, "gull", seg=12, smooth=True)
    r.head = ball(f"{cid}_Head", r.neck, (0, -0.05, 0.27), 0.25, "gull", s=(0.88, 1.18, 0.95))
    r.head_r, r.hz = 0.25, 0.27
    # 큰 갈고리 부리: 윗부리 + 끝 갈고리 + 아랫부리 + 빨간 점
    cyl(f"{cid}_BeakUp", r.neck, (0, -0.42, 0.24), 0.075, 0.28, "beak", r2=0.025, seg=6, rot=(math.radians(97), 0, 0))
    ball(f"{cid}_BeakHook", r.neck, (0, -0.555, 0.215), 0.032, "beak", s=(1, 1, 1.3))
    cyl(f"{cid}_BeakLow", r.neck, (0, -0.39, 0.18), 0.05, 0.20, "beak", r2=0.02, seg=6, rot=(math.radians(80), 0, 0))
    ball(f"{cid}_BeakSpot", r.neck, (0, -0.45, 0.175), 0.022, "apple", outline=0, sub=1)
    # 눈: 머리 옆, 작게 (볼터치 없음)
    for sx in (1, -1):
        ball(f"{cid}_Eye{sx}", r.neck, (0.19 * sx, -0.20, 0.32), 0.038, "ink", s=(0.6, 1, 1.1), outline=0, sub=2)
    # 선장모: 흰 윗판 + 남색 띠 + 검은 챙 + 금 닻
    cyl(f"{cid}_CapBand", r.neck, (0, 0.0, 0.47), 0.22, 0.09, "navy", seg=18)
    cyl(f"{cid}_CapTop", r.neck, (0, 0.02, 0.55), 0.27, 0.08, "white", r2=0.24, seg=18)
    box(f"{cid}_CapBrim", r.neck, (0, -0.21, 0.465), (0.22, 0.10, 0.02), "navy", rot=(0.15, 0, 0))
    box(f"{cid}_AnchorV", r.neck, (0, -0.225, 0.485), (0.014, 0.012, 0.07), "gold", outline=0)
    box(f"{cid}_AnchorH", r.neck, (0, -0.225, 0.505), (0.05, 0.012, 0.012), "gold", outline=0)
    ball(f"{cid}_AnchorB", r.neck, (0, -0.225, 0.455), 0.016, "gold", s=(1.6, 0.6, 0.6), outline=0, sub=1)
    # 날개: 회색 깃털 판 + 검은 끝 + 흰 점 (팔 대신)
    r.arm = {}
    for sx, n in ((1, "L"), (-1, "R")):
        p = pivot(f"{cid}_Shoulder{n}", r.hips, (0.25 * sx, 0.04, 0.60), (0, -0.10 * sx, 0))
        ball(f"{cid}_Wing{n}", p, (0.02 * sx, 0.04, -0.20), 1.0, "gull_wing", s=(0.07, 0.17, 0.27))
        ball(f"{cid}_WingTip{n}", p, (0.02 * sx, 0.10, -0.42), 1.0, "ink", s=(0.05, 0.09, 0.12))
        ball(f"{cid}_WingDot{n}", p, (0.07 * sx, 0.10, -0.40), 0.022, "white", outline=0, sub=1)
        r.arm[n] = p

    def pose(t, ph):
        s = math.sin(ph)
        r.hips.rotation_euler.z = 0.30 * s
        r.neck.rotation_euler.z = 0.12 * s
        r.arm["R"].rotation_euler = (-0.05, -0.10 - 0.12 * max(0.0, s), 0)  # 날개는 내리고 살짝 들썩
        r.arm["L"].rotation_euler = (-0.05, 0.10 + 0.12 * max(0.0, -s), 0)
        r.hips.location.z = hip_z + 0.01 * math.sin(2 * ph)
    r.pose = pose
    return r


def n03():
    r = body("N03", "beaver", "denim", sleeve="shirt", torso=(0.38, 0.32, 0.42))
    round_ears(r, "beaver", size=0.09)
    muzzle(r, "bear_light", size=0.15)
    for sx in (1, -1):
        box(f"N03_Tooth{sx}", r.neck, (0.035 * sx, -r.head_r * 0.98, r.hz - 0.2), (0.06, 0.03, 0.08), "white", outline=0.01)
    ball("N03_Hat", r.neck, (0, 0.0, r.hz + 0.20), 0.37, "hardhat", s=(1, 1, 0.75))
    cyl("N03_HatBrim", r.neck, (0, -0.04, r.hz + 0.17), 0.42, 0.04, "hardhat", seg=18)
    cyl("N03_Belt", r.hips, (0, 0, 0.18), 0.37, 0.07, "belt", seg=18)
    box("N03_Tail", r.hips, (0, 0.40, 0.02), (0.24, 0.34, 0.06), "beaver_tail", rot=(-0.5, 0, 0))
    g = hand_prop(r, "R")
    cyl("N03_Handle", g, (0, -0.12, 0), 0.03, 0.30, "wood", rot=(math.radians(90), 0, 0))
    box("N03_Head", g, (0, -0.28, 0), (0.18, 0.08, 0.08), "steel")
    stump = pivot("N03_Stump", r.root, (-0.12, -0.58, 0))
    cyl("N03_StumpBody", stump, (0, 0, 0.2), 0.2, 0.4, "stump", seg=12)
    cyl("N03_StumpTop", stump, (0, 0, 0.405), 0.19, 0.02, "stump_top", seg=12, outline=0)
    box("N03_Plank", stump, (0, 0, 0.44), (0.34, 0.14, 0.05), "wood_light")

    def pose(t, ph):
        # 0~0.55 천천히 들기, 0.55~0.7 내려치기, 나머지 멈춤
        if t < 0.55:
            k = t / 0.55
            a = -0.9 - 1.5 * (0.5 - 0.5 * math.cos(math.pi * k))
        elif t < 0.7:
            k = (t - 0.55) / 0.15
            a = -2.4 + 1.75 * k * k
        else:
            a = -0.65
        r.arm["R"].rotation_euler = (a, 0.0, 0.25)
        r.arm["L"].rotation_euler = (-0.7, -0.2, 0)
        hit = 1.0 if 0.68 <= t < 0.8 else 0.0
        r.hips.rotation_euler.x = -0.12 - 0.06 * hit
        r.neck.rotation_euler.x = 0.18
    r.pose = pose
    return r


def n04():
    r = body("N04", "turtle", "vest", sleeve="turtle", torso=(0.38, 0.32, 0.42))
    box("N04_Shirt", r.hips, (0, -0.31, 0.48), (0.16, 0.03, 0.3), "shirt", outline=0)
    box("N04_Tie", r.hips, (0, -0.33, 0.47), (0.06, 0.03, 0.22), "tie", outline=0)
    ball("N04_Shell", r.hips, (0, 0.24, 0.40), 0.46, "shell", s=(1, 0.55, 1.05))
    ball("N04_ShellRim", r.hips, (0, 0.20, 0.40), 0.48, "shell_rim", s=(1, 0.35, 1.08), outline=0)
    for sx in (1, -1):
        cyl(f"N04_Glass{sx}", r.neck, (0.15 * sx, -r.head_r * 0.92, r.hz + 0.04), 0.09, 0.03, "glass_frame", rot=(math.radians(90), 0, 0))
        cyl(f"N04_Lens{sx}", r.neck, (0.15 * sx, -r.head_r * 0.92 - 0.02, r.hz + 0.04), 0.07, 0.02, "lens", rot=(math.radians(90), 0, 0), outline=0)
    g = hand_prop(r, "R")
    cyl("N04_Cane", g, (0, 0, -0.26), 0.03, 0.56, "wood_dark")
    ball("N04_CaneTop", g, (0, -0.04, 0.03), 0.05, "wood_dark", s=(1, 1.6, 1))

    def pose(t, ph):
        s = math.sin(ph)
        r.arm["R"].rotation_euler = (-0.25, 0.30, 0)
        r.arm["L"].rotation_euler = (0.25, -0.15, 0)  # 뒷짐
        r.hips.rotation_euler.y = 0.05 * s
        r.hips.rotation_euler.x = -0.08
        r.neck.rotation_euler.x = 0.10 + 0.10 * max(0.0, math.sin(2 * ph))
        r.hips.location.z = 0.34 + 0.01 * math.sin(2 * ph)
        upright(r, g)
    r.pose = pose
    return r


def n05():
    r = body("N05", "hog", "dress_red", torso=(0.38, 0.32, 0.40), skirt="dress_red")
    box("N05_Apron", r.hips, (0, -0.30, 0.18), (0.42, 0.04, 0.5), "apron")
    cyl("N05_Snout", r.neck, (0, -r.head_r * 0.95, r.hz - 0.06), 0.13, 0.26, "hog", r2=0.03, seg=10, rot=(math.radians(90), 0, 0))
    ball("N05_Nose", r.neck, (0, -r.head_r * 0.95 - 0.14, r.hz - 0.06), 0.04, "ink", outline=0, sub=2)
    ball("N05_Scarf", r.neck, (0, 0.15, r.hz + 0.12), 0.43, "scarf_yel", s=(1.04, 0.9, 0.92))
    ball("N05_Knot", r.neck, (0.18, -0.2, r.hz - 0.28), 0.08, "scarf_yel")
    # 등 가시
    for i in range(16):
        a = (i % 5 - 2) * 0.32
        z = 0.15 + (i // 5) * 0.22
        cyl(f"N05_Spine{i}", r.hips, (math.sin(a) * 0.32, 0.26 + math.cos(a) * 0.08, z), 0.07, 0.28, "spine", r2=0.0, seg=5,
            rot=(-1.25, 0, a), outline=0.012)
    r.apple = pivot("N05_AppleP", r.root, (0, 0, 0))
    ball("N05_Apple", r.apple, (0, 0, 0), 0.09, "apple")
    cyl("N05_Leaf", r.apple, (0.03, 0, 0.09), 0.03, 0.06, "leaf_g", seg=4, outline=0)

    def pose(t, ph):
        up = max(0.0, math.sin(ph))
        r.arm["R"].rotation_euler = (-1.0 - 0.25 * up, 0.0, 0.15)
        r.arm["L"].rotation_euler = (-0.55, -0.1, -0.2)
        r.hips.location.z = 0.34 + 0.015 * up
        bpy.context.view_layer.update()
        hand = r.arm["R"].matrix_world @ Vector((0, 0, -0.44))
        r.apple.matrix_world.translation = hand + Vector((0, 0, 0.5 * up))
        r.apple.rotation_euler = (0, 0, ph)
        r.neck.rotation_euler.x = -0.12 * up
    r.pose = pose
    return r


def n06():
    r = body("N06", "rabbit", "dress_pink", sleeve="dress_pink", torso=(0.32, 0.28, 0.40), skirt="dress_pink")
    for sx in (1, -1):
        ball(f"N06_Ear{sx}", r.neck, (0.13 * sx, 0.02, r.hz + 0.52), 0.11, "rabbit", s=(0.9, 0.55, 3.0), rot=(0, -0.12 * sx, 0))
        ball(f"N06_EarIn{sx}", r.neck, (0.13 * sx, -0.05, r.hz + 0.52), 0.06, "ear_pink", s=(0.9, 0.3, 3.2), rot=(0, -0.12 * sx, 0), outline=0)
    muzzle(r, "rabbit", nose="ear_pink", size=0.1)
    for sx in (1, -1):
        box(f"N06_Tape{sx}", r.hips, (0.13 * sx, -0.30, 0.42), (0.05, 0.03, 0.46), "tape", outline=0.01)
    g = hand_prop(r, "R")
    cyl("N06_Needle", g, (0, -0.05, 0.08), 0.012, 0.22, "steel", rot=(0.4, 0, 0), outline=0.008)
    gl = hand_prop(r, "L")
    box("N06_Cloth", gl, (-0.1, -0.08, 0), (0.30, 0.22, 0.02), "cloth", rot=(0.3, 0, 0))

    def pose(t, ph):
        pull = 0.5 - 0.5 * math.cos(ph)
        r.arm["L"].rotation_euler = (-1.05, 0.0, -0.45)
        r.arm["R"].rotation_euler = (-1.05 - 0.75 * pull, 0.0, 0.35 + 0.35 * pull)
        r.neck.rotation_euler = (0.22, 0.12 * math.sin(ph), 0)
        r.hips.location.z = 0.34 + 0.01 * pull
    r.pose = pose
    return r


def n07():
    r = body("N07", "squirrel", "post_blue", torso=(0.34, 0.30, 0.42))
    pointy_ears(r, "squirrel", "cream", h=0.22)
    muzzle(r, "cream", size=0.13)
    cyl("N07_Cap", r.neck, (0, 0.03, r.hz + 0.36), 0.27, 0.14, "post_blue", r2=0.30, seg=18)
    box("N07_CapBrim", r.neck, (0, -0.28, r.hz + 0.31), (0.28, 0.12, 0.025), "post_blue", rot=(0.35, 0, 0))
    box("N07_Strap", r.hips, (0, -0.31, 0.42), (0.06, 0.03, 0.6), "satchel", rot=(0, 0.75, 0), outline=0)
    box("N07_Bag", r.hips, (0.36, -0.12, 0.12), (0.12, 0.30, 0.26), "satchel")
    tail_chain(r, "squirrel", [(0, 0.12, 0.05), (0, 0.28, 0.25), (0, 0.32, 0.52), (0, 0.22, 0.78)], [0.17, 0.21, 0.22, 0.18])
    g = hand_prop(r, "R")
    box("N07_Letter", g, (0, -0.06, -0.06), (0.24, 0.02, 0.16), "letter", rot=(0, 0.3, 0))

    def pose(t, ph):
        s = math.sin(ph)
        r.arm["R"].rotation_euler = (-0.4, 2.35 + 0.35 * s, 0)  # 오른손을 들어 흔든다 (-x 쪽으로 올림)
        r.arm["L"].rotation_euler = (0.1, -0.2, 0)
        r.tail.rotation_euler = (0.18 * math.sin(ph + 1.0), 0, 0.1 * s)
        r.hips.location.z = 0.34 + 0.02 * abs(math.sin(ph))
        r.neck.rotation_euler = (0, -0.1 * s, 0.1)
    r.pose = pose
    return r


def n08():
    r = body("N08", "goat", "coat_green", sleeve="coat_green", leg="pants", torso=(0.34, 0.30, 0.46), long_coat=True)
    for sx in (1, -1):
        cyl(f"N08_Horn{sx}", r.neck, (0.13 * sx, 0.12, r.hz + 0.38), 0.06, 0.32, "horn", r2=0.0, seg=6, rot=(0.7, 0.25 * sx, 0))
        ball(f"N08_Ear{sx}", r.neck, (0.38 * sx, 0.0, r.hz + 0.08), 0.1, "goat", s=(1.8, 0.6, 0.7), rot=(0, 0.3 * sx, 0))
    muzzle(r, "goat", nose="spine", size=0.15, s=(1.0, 0.9, 1.0))
    cyl("N08_Beard", r.neck, (0, -r.head_r * 0.82, r.hz - 0.30), 0.09, 0.28, "goat", r2=0.0, seg=6, rot=(math.radians(180), 0, 0))
    g = hand_prop(r, "R")
    cyl("N08_Staff", g, (0, 0, -0.18), 0.032, 1.05, "staff")
    ball("N08_StaffCurl", g, (0, 0, 0.38), 0.08, "staff", s=(1, 0.6, 1))

    def pose(t, ph):
        lift = max(0.0, math.sin(ph))
        tap = 1.0 if math.sin(ph) < -0.85 else 0.0
        r.arm["R"].rotation_euler = (-0.35 - 0.10 * lift, 0.25, 0)
        r.arm["L"].rotation_euler = (0.2, -0.15, 0)
        r.hips.location.z = 0.34 + 0.03 * lift
        r.neck.rotation_euler.x = 0.06 + 0.10 * tap
        upright(r, g)
    r.pose = pose
    return r


def n09():
    r = body("N09", "cat", "blouse", sleeve="blouse", leg="boot", torso=(0.32, 0.28, 0.40), skirt="skirt")
    pointy_ears(r, "cat", "ear_pink", h=0.26)
    muzzle(r, "white", nose="ear_pink", size=0.09)
    cyl("N09_Scarf", r.hips, (0, 0, 0.62), 0.24, 0.1, "scarf_teal", r2=0.20, seg=18)
    box("N09_ScarfTail", r.hips, (0.08, -0.26, 0.5), (0.12, 0.03, 0.18), "scarf_teal", rot=(0, 0.3, 0))
    tail_chain(r, "cat", [(0, 0.14, 0.0), (0, 0.28, 0.08), (0, 0.36, 0.22), (0, 0.36, 0.38)], [0.07, 0.07, 0.07, 0.075])
    g = hand_prop(r, "L")
    cyl("N09_Scroll", g, (0, -0.04, 0), 0.05, 0.36, "scroll", rot=(0, math.radians(90), 0))

    def pose(t, ph):
        s = math.sin(ph)
        r.arm["R"].rotation_euler = (-0.3, 2.3 + 0.4 * s, 0)
        r.arm["L"].rotation_euler = (-0.6, -0.1, -0.2)
        r.tail.rotation_euler = (0, 0, 0.35 * math.sin(ph + 0.8))
        r.neck.rotation_euler = (0, -0.12 * s, 0.08)
        r.hips.location.z = 0.34 + 0.012 * math.sin(2 * ph)
    r.pose = pose
    return r


CAST = {"N01": n01, "N02": n02, "N03": n03, "N04": n04, "N05": n05, "N06": n06, "N07": n07, "N08": n08, "N09": n09}


# ───────── 장면·카메라 ─────────


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    v1._mats.clear()


def camera():
    """지도와 같은 각도. 발(원점)이 그림 아래에서 FOOT_FRAC 에 오도록 중심 높이를 맞춘다."""
    up = math.sin(TILT)  # 수직 1 이 화면에서 차지하는 높이
    tz = (0.5 - FOOT_FRAC) * ORTHO / up
    target = Vector((0, 0, tz))
    dist = 30.0
    horiz = dist * math.sin(TILT)
    loc = target + Vector((horiz / math.sqrt(2), -horiz / math.sqrt(2), dist * math.cos(TILT)))
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.ortho_scale = ORTHO
    cd.clip_end = 200
    cam = bpy.data.objects.new("Cam", cd)
    bpy.context.scene.collection.objects.link(cam)
    cam.location = loc
    cam.rotation_euler = (TILT, 0, math.radians(45))
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = RES_X, RES_Y
    sc.render.resolution_percentage = 100
    return cam


def light():
    sd = bpy.data.lights.new("Sun", "SUN")
    sd.energy = 3.2
    sd.angle = math.radians(25)
    sun = bpy.data.objects.new("Sun", sd)
    bpy.context.scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(40), math.radians(10), math.radians(-30))
    world = bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (1.0, 0.95, 0.85, 1)
    bg.inputs["Strength"].default_value = 1.0


def render_settings():
    sc = bpy.context.scene
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    sc.render.filter_size = 1.2


def render_one(cid):
    reset()
    render_settings()
    camera()
    light()
    rig = CAST[cid]()
    d = os.path.join(OUT_DIR, cid)
    os.makedirs(d, exist_ok=True)
    paths = []
    for i in range(FRAMES):
        t = i / FRAMES
        rig.pose(t, 2 * math.pi * t)
        bpy.context.view_layer.update()
        p = os.path.join(d, f"anim_{cid}_{i:02d}.png")
        bpy.context.scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
    print("RENDERED", cid, len(paths), flush=True)
    return paths


def contact_sheet(all_paths, out):
    """주민별 한 줄, 프레임을 가로로 늘어놓은 확인용 그림 (Blender 이미지 API 만 사용)."""
    rows = list(all_paths.items())
    cols = max(len(p) for _, p in rows)
    W, H = RES_X // 2, RES_Y // 2
    import numpy as np
    sheet = np.ones((H * len(rows), W * cols, 4), dtype=np.float32)
    sheet[:, :, :3] = 0.94
    for ri, (_, paths) in enumerate(rows):
        for ci, p in enumerate(paths):
            img = bpy.data.images.load(p)
            px = np.array(img.pixels[:], dtype=np.float32).reshape(RES_Y, RES_X, 4)[::2, ::2]
            bpy.data.images.remove(img)
            y0 = (len(rows) - 1 - ri) * H
            a = px[:, :, 3:4]
            cell = sheet[y0:y0 + H, ci * W:(ci + 1) * W]
            cell[:, :, :3] = px[:, :, :3] * a + cell[:, :, :3] * (1 - a)
    out_img = bpy.data.images.new("sheet", W * cols, H * len(rows), alpha=True)
    out_img.pixels = sheet.ravel()
    out_img.filepath_raw = out
    out_img.file_format = "PNG"
    out_img.save()
    print("SHEET", out, flush=True)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    ids = [c for c in CAST if not ONLY or c in ONLY]
    all_paths = {}
    for cid in ids:
        all_paths[cid] = render_one(cid)
    meta = {"frames": FRAMES, "fps": FPS, "foot_frac": FOOT_FRAC, "size": [RES_X, RES_Y], "residents": ids}
    with open(os.path.join(OUT_DIR, "residents_meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)
    if SHEET:
        contact_sheet(all_paths, os.path.join(OUT_DIR, "residents_sheet.png"))


if __name__ == "__main__":
    main()
