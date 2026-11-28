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


def frame_and_render(name, direction=(-0.38, -1.0, 0.62), margin=1.24, res=512):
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
    direction = Vector(direction).normalized()
    cam.location = center + direction * 20
    cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()
    # 화면 투영 크기에 맞춰 여백 12%
    m = cam.matrix_world.inverted()
    cam_pts = [m @ p for p in pts]
    w = max(p.x for p in cam_pts) - min(p.x for p in cam_pts)
    h = max(p.y for p in cam_pts) - min(p.y for p in cam_pts)
    cam.data.ortho_scale = max(w, h) * margin
    sx = (max(p.x for p in cam_pts) + min(p.x for p in cam_pts)) / 2
    sy = (max(p.y for p in cam_pts) + min(p.y for p in cam_pts)) / 2
    cam.data.shift_x = sx / cam.data.ortho_scale
    cam.data.shift_y = sy / cam.data.ortho_scale
    sc.render.resolution_x = sc.render.resolution_y = res
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("RENDERED", name)



# ───────── 공용 도우미 ─────────
def apple(loc=(0, 0, 0), s=1.0, key="apple"):
    sphere(key, loc, 0.85 * s, (1, 1, 0.88))
    cyl("stem", (loc[0], loc[1], loc[2] + 0.85 * s), 0.05 * s, 0.4 * s, rot=(0, 12, 0), v=10, bevel=0)
    sphere("leaf", (loc[0] + 0.24 * s, loc[1], loc[2] + 0.9 * s), 0.25 * s, (1.0, 0.45, 0.12), rot=(0, -25, 15))


def loaf(loc=(0, 0, 0), s=1.0, key="crust"):
    cube(key, (loc[0], loc[1], loc[2] - 0.15 * s), (1.5 * s, 0.95 * s, 0.75 * s), bevel=0.14 * s, seg=6)
    cyl(key, (loc[0], loc[1], loc[2] + 0.22 * s), 0.48 * s, 1.52 * s, rot=(0, 90, 0), bevel=0.1 * s)
    for dx in (-0.4, 0, 0.4):  # 윗면 칼집
        cube("crust_dark", (loc[0] + dx * s, loc[1], loc[2] + 0.69 * s), (0.08 * s, 0.6 * s, 0.03 * s), rot=(0, 0, 0), bevel=0)


def basket(color="wood"):
    cone(color, (0, 0, 0), 0.72, 0.95, 0.75, v=40)
    torus("wood_dark", (0, 0, 0.38), 0.95, 0.07)
    torus("wood_dark", (0, 0, 0.38), 0.85, 0.05, rot=(90, 0, 0), scale=(1, 1, 1.1))


def cake(loc=(0, 0, 0), s=1.0, top="pink", fruit="red"):
    cyl("cream", (loc[0], loc[1], loc[2]), 0.85 * s, 0.6 * s, bevel=0.06 * s)
    cyl(top, (loc[0], loc[1], loc[2] + 0.33 * s), 0.87 * s, 0.1 * s, bevel=0.03 * s)
    for i in range(8):
        a = i * math.pi / 4
        sphere("cream", (loc[0] + math.cos(a) * 0.68 * s, loc[1] + math.sin(a) * 0.68 * s, loc[2] + 0.42 * s), 0.11 * s)
    if fruit:
        sphere(fruit, (loc[0], loc[1], loc[2] + 0.52 * s), 0.18 * s, (1, 1, 1.2))

