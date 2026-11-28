"""CatMergeTown 아이템 32종 + 생산기 4종 아이콘.
톤: 파스텔, 밝고 따뜻함, 친근한 2D (툰 2단 셰이딩 + 갈색 외곽선), 투명 배경 512px, 같은 카메라 각도.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

OUT = os.environ.get("ICON_OUT", "C:/Temp/icons")
ONLY = os.environ.get("ICON_ONLY", "")
os.makedirs(OUT, exist_ok=True)
R = math.radians

# ───────── 팔레트 (파스텔) ─────────
P = {
    "wheat": (0.96, 0.82, 0.46), "flour": (0.97, 0.94, 0.88), "dough": (0.99, 0.92, 0.80), "crust": (0.93, 0.66, 0.36),
    "crust_dark": (0.86, 0.55, 0.28), "cream": (1.0, 0.97, 0.92), "pink": (0.98, 0.70, 0.76), "straw": (0.95, 0.40, 0.45),
    "wood": (0.82, 0.60, 0.42), "wood_dark": (0.66, 0.46, 0.32), "wood_light": (0.90, 0.74, 0.56), "leaf": (0.58, 0.82, 0.50),
    "apple": (0.96, 0.42, 0.44), "juice": (0.99, 0.80, 0.42), "glass": (0.86, 0.94, 0.98), "jam": (0.86, 0.30, 0.38),
    "lid": (0.98, 0.62, 0.60), "label": (1.0, 0.98, 0.90), "grape": (0.70, 0.58, 0.88), "orange": (1.0, 0.70, 0.40),
    "kiwi": (0.68, 0.84, 0.44), "blue": (0.62, 0.78, 0.96), "mint": (0.62, 0.88, 0.80), "lilac": (0.80, 0.70, 0.94),
    "yellow": (1.0, 0.90, 0.50), "red": (0.95, 0.46, 0.46), "white": (0.99, 0.98, 0.96), "roof": (0.94, 0.52, 0.50),
    "metal": (0.78, 0.80, 0.86), "gold": (1.0, 0.82, 0.38), "stem": (0.50, 0.34, 0.22),
}
_mats: dict = {}


def _lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def mat(key):
    if key in _mats:
        return _mats[key]
    color = tuple(_lin(c) for c in P[key])  # 팔레트는 sRGB 값 → 렌더용 선형값
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    emit = nt.nodes.new("ShaderNodeEmission")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    ramp.color_ramp.interpolation = "CONSTANT"
    # 그림자: 약간 따뜻한 쪽으로 어둡게
    shadow = (color[0] * 0.78, color[1] * 0.70, color[2] * 0.74, 1)
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = shadow
    ramp.color_ramp.elements[1].position = 0.58
    ramp.color_ramp.elements[1].color = (*color, 1)
    hl = ramp.color_ramp.elements.new(0.92)
    hl.color = (min(1, color[0] * 1.06 + 0.04), min(1, color[1] * 1.06 + 0.04), min(1, color[2] * 1.06 + 0.04), 1)
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], emit.inputs[0])
    nt.links.new(emit.outputs[0], out.inputs[0])
    _mats[key] = m
    return m


def _finish(o, key, smooth=True, bevel=0.0, seg=4):
    o.data.materials.append(mat(key))
    if smooth:
        for p in o.data.polygons:
            p.use_smooth = True
    if bevel:
        b = o.modifiers.new("bev", "BEVEL")
        b.width, b.segments = bevel, seg
        b.limit_method = "ANGLE"
    return o


def sphere(key, loc=(0, 0, 0), r=0.5, scale=(1, 1, 1), rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=loc, segments=40, ring_count=20)
    o = bpy.context.object
    o.scale, o.rotation_euler = scale, [R(a) for a in rot]
    return _finish(o, key)


def cube(key, loc=(0, 0, 0), size=(1, 1, 1), rot=(0, 0, 0), bevel=0.06, seg=4):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object
    o.scale, o.rotation_euler = size, [R(a) for a in rot]
    bpy.ops.object.transform_apply(scale=True)
    return _finish(o, key, smooth=False, bevel=bevel, seg=seg)


def cyl(key, loc=(0, 0, 0), r=0.5, h=1, rot=(0, 0, 0), v=40, bevel=0.03):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=h, location=loc, vertices=v)
    o = bpy.context.object
    o.rotation_euler = [R(a) for a in rot]
    _finish(o, key, smooth=True, bevel=bevel, seg=3)
    for p in o.data.polygons:  # 윗면·아랫면은 평평하게
        p.use_smooth = abs(p.normal.z) < 0.9
    return o


def cone(key, loc=(0, 0, 0), r1=0.5, r2=0.0, h=1, rot=(0, 0, 0), v=40):
    bpy.ops.mesh.primitive_cone_add(radius1=r1, radius2=r2, depth=h, location=loc, vertices=v)
    o = bpy.context.object
    o.rotation_euler = [R(a) for a in rot]
    return _finish(o, key)


def torus(key, loc=(0, 0, 0), R1=0.5, r2=0.12, rot=(0, 0, 0), scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R1, minor_radius=r2, location=loc, major_segments=48, minor_segments=16)
    o = bpy.context.object
    o.rotation_euler, o.scale = [R(a) for a in rot], scale
    return _finish(o, key)


def sparkle(loc, s=0.12):
    """상위 단계용 반짝이 (작은 별 4개 꼭지)."""
    for rot in ((0, 0, 0), (0, 0, 90)):
        cube("gold", loc, (s * 0.25, s * 0.05, s * 1.4), rot=(0, 0, rot[2]), bevel=0)
        cube("gold", loc, (s * 1.4, s * 0.05, s * 0.25), rot=(0, 0, rot[2]), bevel=0)


# ───────── 장면 ─────────
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _mats.clear()
    sc = bpy.context.scene
    engines = bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys()
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.render.resolution_x = sc.render.resolution_y = 512
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    sc.render.use_freestyle = True
    sc.render.line_thickness_mode = "ABSOLUTE"
    sc.render.line_thickness = 2.6
    fs = sc.view_layers[0].freestyle_settings
    ls = fs.linesets[0] if fs.linesets else fs.linesets.new("L")
    if ls.linestyle is None:
        ls.linestyle = bpy.data.linestyles.new("LS")
    ls.linestyle.color = (0.36, 0.24, 0.20)
    ls.select_silhouette = ls.select_border = True
    ls.select_crease = False
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    sc.world = world
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.0
    sun.rotation_euler = (R(45), R(-30), R(-25))
    sc.collection.objects.link(sun)


def frame_and_render(name):
    sc = bpy.context.scene
    objs = [o for o in sc.objects if o.type == "MESH"]
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in objs:
        oe = o.evaluated_get(dg)
        pts += [oe.matrix_world @ Vector(c) for c in oe.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (lo + hi) / 2
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.type = "ORTHO"
    sc.collection.objects.link(cam)
    sc.camera = cam
    direction = Vector((-0.38, -1.0, 0.62)).normalized()  # 왼쪽 앞 위에서 내려다봄 (모든 아이콘 동일)
    cam.location = center + direction * 20
    cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()
    # 화면 투영 크기에 맞춰 여백 12%
    m = cam.matrix_world.inverted()
    cam_pts = [m @ p for p in pts]
    w = max(p.x for p in cam_pts) - min(p.x for p in cam_pts)
    h = max(p.y for p in cam_pts) - min(p.y for p in cam_pts)
    cam.data.ortho_scale = max(w, h) * 1.24
    sx = (max(p.x for p in cam_pts) + min(p.x for p in cam_pts)) / 2
    sy = (max(p.y for p in cam_pts) + min(p.y for p in cam_pts)) / 2
    cam.data.shift_x = sx / cam.data.ortho_scale
    cam.data.shift_y = sy / cam.data.ortho_scale
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("RENDERED", name)


# ───────── 빵 체인 A ─────────
def A1():  # 밀
    for i, a in enumerate((-14, 0, 14)):
        x = math.sin(R(a)) * 0.6
        cyl("stem", (x * 0.5, 0, 0), 0.035, 1.6, rot=(0, a, 0), v=12, bevel=0)
        for k in range(5):
            z = 0.75 + k * 0.13
            for s in (-1, 1):
                sphere("wheat", (x + s * 0.06 + math.sin(R(a)) * (z - 0.8), 0, z), 0.09, (0.7, 0.7, 1.4), rot=(0, s * 30 + a, 0))
    cyl("pink", (0, 0, 0.05), 0.14, 0.12, v=24, bevel=0.02)


def A2():  # 밀가루 포대
    cube("flour", (0, 0, 0), (1.2, 0.8, 1.3), bevel=0.3, seg=8)
    cone("flour", (0, 0, 0.85), 0.32, 0.5, 0.45)
    torus("pink", (0, 0, 0.72), 0.3, 0.06)
    cube("pink", (0, -0.41, -0.05), (0.9, 0.03, 0.18), bevel=0.02)
    sphere("wheat", (0, -0.42, 0.25), 0.13, (0.6, 0.2, 1.3))


def A3():  # 반죽
    sphere("dough", (0, 0, 0), 0.8, (1.1, 1.0, 0.62))
    sphere("flour", (0.25, -0.3, 0.42), 0.12, (1, 1, 0.3))
    sphere("flour", (-0.35, 0.1, 0.45), 0.09, (1, 1, 0.3))
    sphere("dough", (0.55, 0.45, 0.25), 0.28, (1, 1, 0.7))


def loaf(loc=(0, 0, 0), s=1.0, key="crust"):
    cube(key, (loc[0], loc[1], loc[2] - 0.15 * s), (1.5 * s, 0.95 * s, 0.75 * s), bevel=0.14 * s, seg=6)
    cyl(key, (loc[0], loc[1], loc[2] + 0.22 * s), 0.48 * s, 1.52 * s, rot=(0, 90, 0), bevel=0.1 * s)
    for dx in (-0.4, 0, 0.4):  # 윗면 칼집
        cube("crust_dark", (loc[0] + dx * s, loc[1], loc[2] + 0.69 * s), (0.08 * s, 0.6 * s, 0.03 * s), rot=(0, 0, 0), bevel=0)


def A4():  # 식빵
    loaf()


def A5():  # 크림빵
    sphere("crust", (0, 0, 0), 0.8, (1.15, 1.0, 0.62))
    for i in range(4):
        torus("cream", (0, 0, 0.42 + i * 0.1), 0.38 - i * 0.08, 0.1)
    sphere("pink", (0, 0, 0.85), 0.11)


def cake(loc=(0, 0, 0), s=1.0, top="pink", fruit="red"):
    cyl("cream", (loc[0], loc[1], loc[2]), 0.85 * s, 0.6 * s, bevel=0.06 * s)
    cyl(top, (loc[0], loc[1], loc[2] + 0.33 * s), 0.87 * s, 0.1 * s, bevel=0.03 * s)
    for i in range(8):
        a = i * math.pi / 4
        sphere("cream", (loc[0] + math.cos(a) * 0.68 * s, loc[1] + math.sin(a) * 0.68 * s, loc[2] + 0.42 * s), 0.11 * s)
    if fruit:
        sphere(fruit, (loc[0], loc[1], loc[2] + 0.52 * s), 0.18 * s, (1, 1, 1.2))


def A6():  # 케이크
    cake()


def A7():  # 웨딩 케이크
    cyl("pink", (0, 0, -0.2), 1.1, 0.06, v=48)
    cake((0, 0, 0.12), 1.0, top="cream", fruit=None)
    cake((0, 0, 0.72), 0.72, top="pink", fruit=None)
    cake((0, 0, 1.18), 0.48, top="cream", fruit="red")
    sparkle((0.85, -0.2, 1.4))


def A8():  # 빵 궁전
    loaf((0, 0, 0), 1.3)
    for x in (-1.05, 1.05):
        cyl("crust", (x, 0, 0.55), 0.32, 1.6, bevel=0.05)
        cone("pink", (x, 0, 1.6), 0.42, 0, 0.6)
    cyl("crust_dark", (0, 0, 1.15), 0.3, 0.8, bevel=0.05)
    cone("roof", (0, 0, 1.85), 0.4, 0, 0.7)
    cube("wood_dark", (0, -0.62, -0.25), (0.35, 0.05, 0.5), bevel=0.05)
    sparkle((1.4, -0.3, 2.0))


# ───────── 목재 체인 B ─────────
def B1():  # 나뭇가지
    cyl("wood", (0, 0, 0), 0.08, 1.8, rot=(0, 70, 10), v=16)
    cyl("wood", (0.25, 0, 0.25), 0.05, 0.6, rot=(0, 30, 0), v=12)
    sphere("leaf", (0.42, 0, 0.55), 0.17, (1, 0.45, 0.2), rot=(0, -30, 0))
    sphere("leaf", (-0.6, 0, 0.12), 0.14, (1, 0.45, 0.2), rot=(0, 40, 0))


def B2():  # 판자
    cube("wood_light", (0, 0, 0), (2.0, 0.55, 0.12), rot=(0, 0, 8), bevel=0.03)
    cube("wood", (0.05, 0.1, 0.14), (2.0, 0.55, 0.12), rot=(0, 0, -6), bevel=0.03)


def B3():  # 나무 상자
    cube("wood", (0, 0, 0), (1.2, 1.2, 1.0), bevel=0.04)
    for z in (-0.28, 0.0, 0.28):
        cube("wood_light", (0, -0.61, z), (1.1, 0.04, 0.2), bevel=0.02)
    for x in (-0.55, 0.55):
        cube("wood_dark", (x, -0.62, 0), (0.12, 0.05, 1.0), bevel=0.02)


def B4():  # 의자
    cube("wood", (0, 0, 0), (1.2, 1.1, 0.16), bevel=0.04)
    for x in (-0.48, 0.48):
        for y in (-0.42, 0.42):
            cyl("wood", (x, y, -0.5), 0.07, 0.9, v=16)
    cube("wood", (0, 0.5, 0.65), (1.2, 0.12, 1.1), bevel=0.06)
    cube("pink", (0, -0.05, 0.12), (1.05, 0.95, 0.12), bevel=0.06)


def B5():  # 테이블
    cyl("wood_light", (0, 0, 0.5), 1.0, 0.14, v=48)
    cyl("wood", (0, 0, 0), 0.1, 1.0, v=16)
    cyl("wood", (0, 0, -0.5), 0.45, 0.08, v=32)
    cyl("glass", (0.3, -0.2, 0.68), 0.14, 0.22, v=24)
    sphere("pink", (0.3, -0.2, 0.84), 0.1)


def B6():  # 책장
    cube("wood", (0, 0, 0), (1.4, 0.5, 1.8), bevel=0.04)
    cube("wood_dark", (0, -0.02, 0), (1.25, 0.46, 1.65), bevel=0)
    for z in (-0.45, 0.15, 0.7):
        cube("wood", (0, -0.03, z - 0.18), (1.25, 0.45, 0.06), bevel=0)
        x = -0.52
        for i, c in enumerate(("red", "blue", "yellow", "mint", "lilac", "pink")):
            w = 0.14 + (i % 2) * 0.03
            cube(c, (x + w / 2, -0.08, z + 0.07), (w, 0.36, 0.42 - (i % 3) * 0.05), bevel=0.01)
            x += w + 0.02


def B7():  # 옷장
    cube("wood", (0, 0, 0), (1.5, 0.7, 2.1), bevel=0.06)
    for x in (-0.37, 0.37):
        cube("wood_light", (x, -0.36, 0.05), (0.66, 0.04, 1.75), bevel=0.03)
        sphere("gold", (x * 0.25, -0.4, 0.1), 0.06)
    cube("wood_dark", (0, 0, 1.1), (1.6, 0.8, 0.12), bevel=0.04)
    sparkle((0.95, -0.4, 1.2), 0.1)


def B8():  # 나무 집
    cube("wood_light", (0, 0, 0), (1.6, 1.4, 1.2), bevel=0.05)
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=1.35, depth=0.9, location=(0, 0, 1.05))
    roof = bpy.context.object
    roof.rotation_euler = (0, 0, R(45))
    roof.scale = (1.0, 0.9, 1)
    _finish(roof, "roof", smooth=False)
    cube("wood_dark", (0, -0.71, -0.2), (0.4, 0.05, 0.75), bevel=0.04)
    cube("glass", (0.5, -0.71, 0.15), (0.35, 0.04, 0.35), bevel=0.03)
    cyl("wood", (0.5, 0.3, 1.25), 0.12, 0.5, v=16)
    sparkle((1.0, -0.5, 1.6))


# ───────── 과일 체인 C ─────────
def apple(loc=(0, 0, 0), s=1.0, key="apple"):
    sphere(key, loc, 0.85 * s, (1, 1, 0.88))
    cyl("stem", (loc[0], loc[1], loc[2] + 0.85 * s), 0.05 * s, 0.4 * s, rot=(0, 12, 0), v=10, bevel=0)
    sphere("leaf", (loc[0] + 0.24 * s, loc[1], loc[2] + 0.9 * s), 0.25 * s, (1.0, 0.45, 0.12), rot=(0, -25, 15))


def C1():
    apple()


def C2():  # 사과 주스
    cyl("juice", (0, 0, -0.05), 0.55, 1.3, v=40, bevel=0.04)
    torus("glass", (0, 0, 0.62), 0.55, 0.06)
    cyl("glass", (0, 0, -0.72), 0.56, 0.08, v=40, bevel=0.02)
    cube("white", (-0.3, -0.48, 0.1), (0.08, 0.05, 0.7), rot=(0, 0, -20), bevel=0)
    cyl("straw", (0.2, 0, 0.6), 0.05, 1.2, rot=(0, 15, 0), v=12, bevel=0)
    sphere("apple", (-0.5, 0, 0.7), 0.2, (0.5, 1, 1))


def C3():  # 사과 잼
    cyl("jam", (0, 0, 0), 0.62, 1.1, v=40, bevel=0.06)
    cyl("lid", (0, 0, 0.62), 0.66, 0.22, v=40, bevel=0.05)
    cube("label", (0, -0.6, 0), (0.7, 0.05, 0.45), bevel=0.03)
    apple((0, -0.66, 0.0), 0.16)


def pie_base(loc=(0, 0, 0), s=1.0, key="crust"):
    cyl(key, loc, 0.95 * s, 0.35 * s, v=48, bevel=0.08 * s)
    torus("crust_dark", (loc[0], loc[1], loc[2] + 0.18 * s), 0.9 * s, 0.09 * s)


def C4():  # 사과 파이
    pie_base()
    for x in (-0.45, 0, 0.45):
        cube("crust_dark", (x, 0, 0.2), (0.12, 1.6, 0.06), bevel=0.02)
        cube("crust_dark", (0, x, 0.23), (1.6, 0.12, 0.06), bevel=0.02)


def C5():  # 과일 타르트
    pie_base(key="wood_light")
    cyl("cream", (0, 0, 0.18), 0.82, 0.06, v=48, bevel=0)
    for i, (r, k) in enumerate(((0.55, "red"), (0.55, "kiwi"), (0.55, "orange"), (0.55, "grape"), (0.3, "red"), (0.3, "grape"))):
        a = i * 1.05
        sphere(k, (math.cos(a) * r, math.sin(a) * r, 0.3), 0.18, (1, 1, 0.8))
    sphere("apple", (0, 0, 0.33), 0.2)


def C6():  # 과일 케이크
    cake(top="cream", fruit=None)
    for i, k in enumerate(("red", "kiwi", "orange", "grape", "apple", "red")):
        a = i * math.pi / 3
        sphere(k, (math.cos(a) * 0.4, math.sin(a) * 0.4, 0.5), 0.15)
    sphere("apple", (0, 0, 0.55), 0.2)


def C7():  # 과일 탑
    cyl("white", (0, 0, -0.1), 1.1, 0.1, v=48)
    keys = ("apple", "orange", "kiwi", "grape", "red")
    n = 0
    for level, (r, z, cnt) in enumerate(((0.7, 0.2, 7), (0.45, 0.6, 5), (0.22, 0.95, 3))):
        for i in range(cnt):
            a = i * 2 * math.pi / cnt
            sphere(keys[n % 5], (math.cos(a) * r, math.sin(a) * r, z), 0.26)
            n += 1
    apple((0, 0, 1.3), 0.3)
    sparkle((0.9, -0.3, 1.5))


def C8():  # 과일 마차
    cube("wood", (0, 0, 0.3), (2.0, 1.1, 0.6), bevel=0.05)
    for x in (-0.65, 0.65):
        cyl("wood_dark", (x, -0.6, -0.1), 0.38, 0.12, rot=(90, 0, 0), v=32)
        cyl("gold", (x, -0.67, -0.1), 0.08, 0.06, rot=(90, 0, 0), v=16)
    cyl("wood_dark", (1.3, 0, 0.2), 0.05, 1.0, rot=(0, 80, 0), v=12)
    for i, k in enumerate(("apple", "orange", "apple", "kiwi", "apple", "grape", "red")):
        sphere(k, (-0.7 + (i % 4) * 0.45, -0.2 + (i // 4) * 0.4, 0.75 + (i // 4) * 0.12), 0.24)
    cube("pink", (0, 0.4, 0.95), (2.1, 0.06, 0.5), rot=(15, 0, 0), bevel=0.03)
    sparkle((1.2, -0.4, 1.3))


# ───────── 천 체인 D ─────────
def D1():  # 실 (실패)
    cyl("wood_light", (0, 0, 0.5), 0.55, 0.12, v=32)
    cyl("wood_light", (0, 0, -0.5), 0.55, 0.12, v=32)
    cyl("blue", (0, 0, 0), 0.42, 0.9, v=32, bevel=0)
    cyl("blue", (0.5, -0.2, -0.45), 0.02, 0.6, rot=(0, 60, 30), v=8, bevel=0)


def D2():  # 천 조각
    cube("mint", (0, 0, 0), (1.5, 1.3, 0.12), rot=(0, 0, 10), bevel=0.05)
    cube("mint", (0.1, -0.1, 0.13), (1.3, 1.1, 0.12), rot=(0, 0, -5), bevel=0.05)
    for i in range(3):
        cube("white", (-0.3 + i * 0.3, -0.1, 0.2), (0.06, 1.0, 0.02), rot=(0, 0, -5), bevel=0)


def D3():  # 리본
    sphere("pink", (-0.5, 0, 0.1), 0.45, (1.2, 0.45, 0.75), rot=(0, 15, 0))
    sphere("pink", (0.5, 0, 0.1), 0.45, (1.2, 0.45, 0.75), rot=(0, -15, 0))
    sphere("red", (0, 0, 0.1), 0.22, (1, 0.6, 1))
    cube("pink", (-0.25, 0, -0.45), (0.22, 0.12, 0.75), rot=(0, -20, 0), bevel=0.03)
    cube("pink", (0.25, 0, -0.45), (0.22, 0.12, 0.75), rot=(0, 20, 0), bevel=0.03)


def D4():  # 쿠션
    cube("lilac", (0, 0, 0), (1.5, 1.5, 0.5), bevel=0.22, seg=8)
    sphere("white", (0, -0.1, 0.26), 0.1, (1, 1, 0.4))


def D5():  # 이불
    for i, k in enumerate(("blue", "yellow", "pink")):
        cube(k, (0, 0, i * 0.3), (1.7, 1.2, 0.28), rot=(0, 0, (i - 1) * 4), bevel=0.12, seg=6)
    cube("white", (0, -0.6, 0.6), (1.5, 0.05, 0.06), bevel=0)


def D6():  # 커튼
    cyl("wood", (0, 0, 1.0), 0.06, 2.2, rot=(0, 90, 0), v=12)
    for x in (-0.65, 0.65):
        for i in range(4):
            cyl("pink" if i % 2 else "lilac", (x + (i - 1.5) * 0.15, 0, 0.0), 0.11, 1.9, v=16, bevel=0)
        torus("gold", (x, 0, -0.1), 0.35, 0.04, rot=(90, 0, 0), scale=(1, 0.6, 1))


def D7():  # 텐트
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=1.3, depth=1.6, location=(0, 0, 0.3))
    t = bpy.context.object
    t.rotation_euler = (0, 0, R(45))
    _finish(t, "yellow", smooth=False)
    bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.42, depth=0.06, location=(0, -0.62, -0.15))
    d = bpy.context.object
    d.rotation_euler = (R(90 - 31), 0, R(90))
    _finish(d, "roof", smooth=False)
    cyl("wood_dark", (0, 0, 1.35), 0.03, 0.5, v=8, bevel=0)
    cube("red", (0.17, 0, 1.52), (0.3, 0.03, 0.18), bevel=0)
    sparkle((1.1, -0.6, 1.4))


def D8():  # 열기구
    sphere("pink", (0, 0, 1.0), 1.0, (1, 1, 1.15))
    torus("yellow", (0, 0, 1.0), 1.0, 0.09)
    torus("yellow", (0, 0, 0.45), 0.72, 0.07)
    cube("wood", (0, 0, -0.75), (0.7, 0.7, 0.45), bevel=0.05)
    for x in (-0.3, 0.3):
        cyl("wood_dark", (x, 0, -0.2), 0.02, 0.7, v=8, bevel=0)
    sparkle((1.2, -0.4, 1.8))


# ───────── 생산기 ─────────
def basket(color="wood"):
    cone(color, (0, 0, 0), 0.72, 0.95, 0.75, v=40)
    torus("wood_dark", (0, 0, 0.38), 0.95, 0.07)
    torus("wood_dark", (0, 0, 0.38), 0.85, 0.05, rot=(90, 0, 0), scale=(1, 1, 1.1))


def G_A():  # 밀 바구니
    basket()
    for i in range(5):
        a = i * 1.25
        cyl("stem", (math.cos(a) * 0.3, math.sin(a) * 0.3, 0.6), 0.03, 0.6, rot=(math.sin(a) * 15, math.cos(a) * 15, 0), v=8, bevel=0)
        sphere("wheat", (math.cos(a) * 0.35, math.sin(a) * 0.35, 0.95), 0.1, (0.7, 0.7, 1.8))


def G_B():  # 공구 상자
    cube("red", (0, 0, 0), (1.6, 0.8, 0.8), bevel=0.06)
    cube("metal", (0, 0, 0.42), (1.65, 0.85, 0.06), bevel=0.02)
    torus("metal", (0, 0, 0.6), 0.3, 0.05, rot=(90, 0, 0), scale=(1.2, 1, 1))
    cyl("wood", (0.5, 0, 0.6), 0.05, 0.6, rot=(0, 70, 0), v=12)
    cube("metal", (0.75, 0, 0.75), (0.2, 0.12, 0.12), bevel=0.02)


def G_C():  # 과일 바구니
    basket("wood_light")
    for i, k in enumerate(("apple", "apple", "red", "apple", "orange")):
        a = i * 1.25
        sphere(k, (math.cos(a) * 0.38, math.sin(a) * 0.38, 0.55), 0.3)
    apple((0, 0, 0.75), 0.32)


def G_D():  # 실타래 (털실 바구니)
    basket("lilac")
    for i, k in enumerate(("blue", "pink", "yellow", "mint")):
        a = i * 1.57
        sphere(k, (math.cos(a) * 0.35, math.sin(a) * 0.35, 0.6), 0.34)
        torus("white", (math.cos(a) * 0.35, math.sin(a) * 0.35, 0.6), 0.3, 0.02, rot=(60, a * 50, 0))
    cyl("wood_light", (0.3, 0.2, 1.0), 0.03, 0.9, rot=(30, 20, 0), v=8, bevel=0)


ITEMS = [
    ("item_A1_밀", A1), ("item_A2_밀가루", A2), ("item_A3_반죽", A3), ("item_A4_식빵", A4),
    ("item_A5_크림빵", A5), ("item_A6_케이크", A6), ("item_A7_웨딩케이크", A7), ("item_A8_빵궁전", A8),
    ("item_B1_나뭇가지", B1), ("item_B2_판자", B2), ("item_B3_나무상자", B3), ("item_B4_의자", B4),
    ("item_B5_테이블", B5), ("item_B6_책장", B6), ("item_B7_옷장", B7), ("item_B8_나무집", B8),
    ("item_C1_사과", C1), ("item_C2_사과주스", C2), ("item_C3_사과잼", C3), ("item_C4_사과파이", C4),
    ("item_C5_과일타르트", C5), ("item_C6_과일케이크", C6), ("item_C7_과일탑", C7), ("item_C8_과일마차", C8),
    ("item_D1_실", D1), ("item_D2_천조각", D2), ("item_D3_리본", D3), ("item_D4_쿠션", D4),
    ("item_D5_이불", D5), ("item_D6_커튼", D6), ("item_D7_텐트", D7), ("item_D8_열기구", D8),
    ("gen_A_밀바구니", G_A), ("gen_B_공구상자", G_B), ("gen_C_과일바구니", G_C), ("gen_D_실타래", G_D),
]

failed = []
for name, fn in ITEMS:
    if ONLY and ONLY not in name:
        continue
    try:
        reset()
        fn()
        frame_and_render(name)
    except Exception as e:  # noqa: BLE001
        failed.append(f"{name}: {e}")
        print("FAILED", name, e)
print("DONE failed=", failed)
