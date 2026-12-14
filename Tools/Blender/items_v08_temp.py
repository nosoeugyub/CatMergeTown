# 12-14 마을 8~10 아이템 임시 아이콘 (지피티 그림이 오기 전까지 게임에서 대체 아이콘이 뜨지 않게).
#   카카오 체인 J1~J8, 특제품 R1~R6, 생산기 카카오 바구니 — 마을과 같은 크레용 재질·아이소 카메라로 512x512 투명 PNG.
#   크림색 스티커 테두리는 Tools/Art/sticker_border.py 가 붙인다. 아트요청_12-14_마을8~10.md 의 그림이 오면 같은 이름으로 덮어쓴다.
# 실행: blender -b --factory-startup --python Tools/Blender/items_v08_temp.py -- <out_dir> [이름 ...]
import math
import os
import random
import sys

import bpy
from mathutils import Vector

TOOLS = os.path.dirname(os.path.abspath(__file__))
_args = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(_args[0])
ONLY = set(_args[1:])
sys.argv = sys.argv[:sys.argv.index("--") + 1] + [OUT]
sys.path.insert(0, TOOLS)
import village01_iso as vi  # noqa: E402
import village02_iso  # noqa: E402,F401  (색 이름: straw·wall_stone)
import village07_iso  # noqa: E402,F401  (색 이름: strawb·waffle·hay_dk)
import village08_iso as v8  # noqa: E402

v1, ic = vi.v1, vi.ic
box, cyl, ball, cone = v1.box, v1.cyl, v1.ball, v1.cone
C = v1.C
for k, v in {"apple_r": (0.92, 0.30, 0.26), "apple_in": (1.0, 0.94, 0.78), "pie": (0.94, 0.70, 0.40), "pie_dk": (0.80, 0.52, 0.28),
             "cream": (1.0, 0.97, 0.90), "sprout": (0.50, 0.80, 0.36), "knit": (0.98, 0.90, 0.76), "knit_dk": (0.90, 0.78, 0.62),
             "jar_glass": (0.86, 0.92, 0.94), "ribbon": (0.90, 0.26, 0.28), "snowflake": (0.80, 0.90, 1.0)}.items():
    C.setdefault(k, v)
O = 0.014


class R:
    k = 0

    def nm(self, t):
        R.k += 1
        return f"{t}{R.k}"


r = R()


def pod(x, y, z, s=1.0, col="pod", rot=(0, 0, 0)):
    o = ball(r.nm("Pod"), (x, y, z), 0.32 * s, col, scale=(0.8, 0.8, 1.45), outline=O, sub=3)
    o.rotation_euler = rot
    for k in range(6):  # 골
        t = math.tau * k / 6
        g = ball(r.nm("PodR"), (x + math.cos(t) * 0.22 * s, y + math.sin(t) * 0.22 * s, z), 0.05 * s, "pod_red" if col != "pod_red" else "pod", scale=(0.6, 0.6, 7.0), outline=0.0, sub=2)
        g.rotation_euler = rot
        g.location = Vector((x, y, z)) + (g.location - Vector((x, y, z)))
    return o


def bean(x, y, z, s=1.0, rot=0.0, cracked=False):
    o = ball(r.nm("Bean"), (x, y, z), 0.2 * s, "choc_mid", scale=(1.3, 0.85, 0.6), outline=O, sub=3)
    o.rotation_euler = (0, 0, rot)
    box(r.nm("BeanL"), (x, y, z + 0.11 * s), (0.36 * s, 0.025 * s, 0.02 * s), "choc_dk", rot=(0, 0, rot), outline=0.0)
    if cracked:
        ball(r.nm("BeanI"), (x, y, z + 0.09 * s), 0.13 * s, "choc_lt", scale=(1.3, 0.6, 0.35), outline=0.006, sub=2).rotation_euler = (0, 0, rot)


def chunk(x, y, z, s=1.0, rot=0.0, col="choc_mid"):
    box(r.nm("Chunk"), (x, y, z), (0.5 * s, 0.4 * s, 0.14 * s), col, rot=(0.1, 0.05, rot), outline=O)
    for i in range(2):
        box(r.nm("ChunkC"), (x + (i - 0.5) * 0.24 * s * math.cos(rot), y + (i - 0.5) * 0.24 * s * math.sin(rot), z + 0.075 * s), (0.2 * s, 0.32 * s, 0.03 * s), "choc_lt", rot=(0.1, 0.05, rot), outline=0.004)


def item_J1():
    pod(0, 0, 0.5, 1.2, "pod", (0, math.radians(-25), 0))
    cyl(r.nm("Stem"), (0.18, 0, 1.02), 0.04, 0.2, "wood_dark", verts=8, rot=(0, -0.4, 0), outline=0.006)
    box(r.nm("Leaf"), (0.38, 0, 1.12), (0.5, 0.06, 0.2), "leaf", rot=(0, -0.6, 0.3), outline=0.008)


def item_J2():
    for k, (dx, dy, rot) in enumerate(((-0.25, 0.1, 0.3), (0.22, 0.15, -0.4), (0.0, -0.2, 1.2), (0.05, 0.38, 2.0))):
        bean(dx, dy, 0.14 + 0.03 * k, 1.0, rot, cracked=(k == 2))


def item_J3():
    cyl(r.nm("Bowl"), (0, 0, 0.2), 0.55, 0.36, "wood", verts=28, outline=O)
    cyl(r.nm("BowlR"), (0, 0, 0.38), 0.57, 0.05, "wood_light", verts=28, outline=0.008)
    ball(r.nm("Powder"), (0, 0, 0.38), 0.48, "choc_lt", scale=(1, 1, 0.45), outline=0.01, sub=3)
    cyl(r.nm("ScoopH"), (0.5, -0.2, 0.62), 0.04, 0.6, "wood_light", verts=8, rot=(0.3, 0.9, 0.2), outline=0.006)
    ball(r.nm("Scoop"), (0.25, -0.12, 0.5), 0.14, "wood_light", scale=(1, 1, 0.5), outline=0.008, sub=2)


def item_J4():
    chunk(-0.25, 0.1, 0.12, 1.1, 0.4)
    chunk(0.28, 0.05, 0.14, 1.0, -0.5, "choc_mid")
    chunk(0.0, -0.3, 0.3, 0.9, 0.1, "choc_dk")


def item_J5():
    box(r.nm("Bar"), (0, 0, 0.12), (1.3, 0.62, 0.14), "choc_mid", rot=(0, 0, 0.3), outline=O)
    for i in range(3):
        for j in range(2):
            box(r.nm("BarC"), (-0.4 + 0.27 * i, -0.15 + 0.3 * j, 0.2), (0.22, 0.24, 0.03), "choc_lt", rot=(0, 0, 0.3), outline=0.004)
    p = Vector((0.42, 0.12, 0.13))
    box(r.nm("Wrap"), tuple(p), (0.62, 0.68, 0.2), "ribbon", rot=(0, 0, 0.3), outline=O)
    box(r.nm("WrapG"), tuple(p + Vector((0, 0, 0.105))), (0.12, 0.69, 0.01), "gold_trim", rot=(0, 0, 0.3), outline=0.0)
    box(r.nm("Foil"), (0.1, 0.0, 0.16), (0.08, 0.64, 0.18), "gold_trim", rot=(0, 0, 0.3), outline=0.004)


def item_J6():
    box(r.nm("Box"), (0, 0, 0.14), (1.2, 1.2, 0.26), "pink_roof", outline=O)
    box(r.nm("BoxI"), (0, 0, 0.27), (1.08, 1.08, 0.02), "choc_dk", outline=0.0)
    for i in range(3):
        for j in range(3):
            cyl(r.nm("Cup"), (-0.34 + 0.34 * i, -0.34 + 0.34 * j, 0.3), 0.15, 0.06, "cream", verts=14, outline=0.004)
            ball(r.nm("Truf"), (-0.34 + 0.34 * i, -0.34 + 0.34 * j, 0.38), 0.13, ("choc_mid", "choc_dk", "choc_lt")[(i + j) % 3], scale=(1, 1, 0.8), outline=0.006, sub=2)
    box(r.nm("Rib"), (0, 0, 0.29), (0.1, 1.22, 0.03), "ribbon", outline=0.0)
    box(r.nm("Lid"), (0.15, 0.85, 0.5), (1.2, 0.1, 0.9), "pink_roof", rot=(0.5, 0, 0), outline=O)
    for sg in (-1, 1):
        ball(r.nm("Bow"), (sg * 0.16, 0.55, 0.62), 0.12, "ribbon", scale=(1.4, 0.6, 0.8), outline=0.006, sub=2)


def item_J7():
    cyl(r.nm("Pool"), (0, 0, 0.1), 0.62, 0.2, "wall_stone", verts=28, outline=O)
    cyl(r.nm("PoolC"), (0, 0, 0.2), 0.54, 0.02, "choc_mid", verts=28, outline=0.0)
    cyl(r.nm("Col"), (0, 0, 0.55), 0.06, 0.8, "wall_stone", verts=12, outline=0.008)
    for k, (z, rad) in enumerate(((0.42, 0.42), (0.72, 0.28), (0.96, 0.16))):
        cyl(r.nm("Tier"), (0, 0, z), rad, 0.07, "wall_stone", verts=24, outline=0.009)
        cyl(r.nm("TierC"), (0, 0, z + 0.04), rad * 0.9, 0.01, "choc_mid", verts=24, outline=0.0)
        for j in range(9):
            t = math.tau * j / 9 + k
            ln = (0.12, 0.2, 0.16)[j % 3]
            cyl(r.nm("Drip"), (math.cos(t) * rad, math.sin(t) * rad, z - ln / 2), 0.025, ln, "choc_mid", verts=6, outline=0.0)
    ball(r.nm("Top"), (0, 0, 1.06), 0.08, "choc_dk", outline=0.006, sub=2)
    for k in range(5):
        t = math.tau * k / 5 + 0.4
        ball(r.nm("Straw"), (math.cos(t) * 0.75, math.sin(t) * 0.6, 0.12), 0.09, "strawb", scale=(1, 1, 1.2), outline=0.006, sub=2)


def item_J8():
    box(r.nm("Keep"), (0, 0.1, 0.42), (0.9, 0.7, 0.7), "choc_mid", outline=O)
    for i in range(4):
        box(r.nm("Crn"), (-0.33 + 0.22 * i, -0.25, 0.83), (0.12, 0.08, 0.14), "choc_mid", outline=0.006)
    for sx in (-1, 1):
        cyl(r.nm("Tow"), (sx * 0.55, -0.05, 0.55), 0.2, 1.1, "choc_lt", verts=16, outline=O)
        cone(r.nm("TowR"), (sx * 0.55, -0.05, 1.28), 0.26, 0.0, 0.4, "pink_roof", verts=16, outline=0.01)
        cyl(r.nm("Wafer"), (sx * 0.55, -0.05, 0.75), 0.205, 0.05, "waffle", verts=16, outline=0.0)
        cyl(r.nm("FlagP"), (sx * 0.55, -0.05, 1.58), 0.012, 0.24, "wood_dark", verts=5, outline=0.0)
        box(r.nm("Flag"), (sx * 0.55 + 0.08, -0.05, 1.64), (0.14, 0.01, 0.08), ("strawb", "pod_y")[sx > 0], outline=0.003)
    box(r.nm("Gate"), (0, -0.26, 0.28), (0.26, 0.04, 0.36), "choc_dk", outline=0.006)
    cyl(r.nm("GateT"), (0, -0.26, 0.46), 0.13, 0.04, "choc_dk", verts=16, rot=(math.radians(90), 0, 0), outline=0.0)
    for k in range(6):  # 하얀 아이싱
        box(r.nm("Ice"), (-0.4 + 0.16 * k, -0.26, 0.78), (0.1, 0.02, 0.05), "cream", outline=0.0)


def mug(x, y, z, s, col):
    v8.mug(r, x, y, z, s, col, marsh=False)


def item_R1():
    mug(0, 0, 0, 1.6, "cream")
    ball(r.nm("Cream"), (0, 0, 1.0), 0.32, "cream", scale=(1, 1, 0.55), outline=0.009, sub=3)
    ball(r.nm("Cream2"), (0, 0, 1.15), 0.18, "cream", scale=(1, 1, 0.8), outline=0.007, sub=2)
    box(r.nm("Apple"), (-0.42, -0.1, 0.96), (0.08, 0.36, 0.3), "apple_in", rot=(0, 0.3, 0.2), outline=0.007)
    box(r.nm("AppleS"), (-0.45, -0.1, 0.96), (0.03, 0.37, 0.31), "apple_r", rot=(0, 0.3, 0.2), outline=0.0)
    for k in range(4):
        ball(r.nm("Spark"), (0.6 * math.cos(k * 1.6), -0.4, 0.4 + 0.25 * k), 0.04, "gold_trim", outline=0.0, sub=1)


def item_R2():
    cyl(r.nm("Tin"), (0, 0, 0.1), 0.75, 0.2, "pie_dk", verts=30, outline=O)
    cyl(r.nm("Pie"), (0, 0, 0.22), 0.7, 0.08, "pie", verts=30, outline=0.009)
    for k in range(5):
        for sg in (0, 1):
            box(r.nm("Lat"), (-0.5 + 0.25 * k if sg == 0 else 0, 0 if sg == 0 else -0.5 + 0.25 * k, 0.28), (0.08 if sg == 0 else 1.2, 1.2 if sg == 0 else 0.08, 0.04), "pie_dk", outline=0.003)
    for k in range(4):
        box(r.nm("Drz"), (0, 0, 0.32), (1.1, 0.05, 0.02), "choc_dk", rot=(0, 0, 0.6 + 0.6 * k), outline=0.0)
    for k in range(3):
        ball(r.nm("ApS"), (-0.25 + 0.25 * k, -0.45, 0.32), 0.07, "apple_r", scale=(1.4, 0.6, 0.5), outline=0.004, sub=2)


def item_R3():
    cyl(r.nm("Dish"), (0, 0, 0.08), 0.75, 0.12, "jar_glass", verts=30, outline=O)
    for k, (dx, dy) in enumerate(((-0.25, 0.1), (0.2, 0.15), (0.0, -0.2), (0.35, -0.2), (-0.35, -0.25))):
        ball(r.nm("Truf"), (dx, dy, 0.3), 0.2, ("choc_mid", "choc_dk")[k % 2], outline=0.01, sub=3)
        for j in range(2):
            ball(r.nm("Pet"), (dx + 0.08 * (j - 0.5), dy - 0.05, 0.48), 0.06, ("flower_pink", "petal_coral")[j], scale=(1.4, 0.7, 0.3), outline=0.003, sub=1)


def item_R4():
    box(r.nm("Brow"), (0, 0, 0.25), (0.9, 0.9, 0.46), "choc_mid", rot=(0, 0, 0.3), outline=O)
    box(r.nm("BrowT"), (0, 0, 0.49), (0.86, 0.86, 0.04), "choc_dk", rot=(0, 0, 0.3), outline=0.0)
    cyl(r.nm("SprS"), (0, 0, 0.68), 0.025, 0.36, "sprout", verts=6, outline=0.004)
    for sg in (-1, 1):
        ball(r.nm("SprL"), (sg * 0.14, 0, 0.86), 0.12, "sprout", scale=(1.4, 0.5, 0.6), outline=0.006, sub=2)
    ball(r.nm("Mint"), (0.3, -0.25, 0.55), 0.1, "leaf", scale=(1.4, 0.6, 0.3), outline=0.004, sub=2)


def item_R5():
    ball(r.nm("Pouch"), (0, 0, 0.42), 0.5, "knit", scale=(1, 1, 1.0), outline=O, sub=3)
    for k in range(5):
        cyl(r.nm("KnitL"), (0, 0, 0.16 + 0.14 * k), 0.47 * math.sin(math.pi * (0.2 + 0.15 * k)) + 0.05, 0.015, "knit_dk", verts=24, outline=0.0)
    cyl(r.nm("Neck"), (0, 0, 0.9), 0.24, 0.1, "knit", verts=20, outline=0.008)
    for k in range(3):
        ball(r.nm("Choc"), (-0.12 + 0.12 * k, 0, 1.0), 0.1, ("choc_mid", "choc_dk", "choc_lt")[k], outline=0.006, sub=2)
    for sg in (-1, 1):
        ball(r.nm("Bow"), (sg * 0.16, -0.24, 0.86), 0.1, "ribbon", scale=(1.5, 0.6, 0.8), outline=0.006, sub=2)
    box(r.nm("BowT"), (0.04, -0.28, 0.7), (0.05, 0.03, 0.28), "ribbon", rot=(0, 0.3, 0), outline=0.003)


def item_R6():
    cyl(r.nm("Jar"), (0, 0, 0.45), 0.4, 0.9, "jar_glass", verts=24, outline=O)
    cyl(r.nm("Cocoa"), (0, 0, 0.36), 0.37, 0.66, "choc_lt", verts=24, outline=0.0)
    cyl(r.nm("Cozy"), (0, 0, 0.3), 0.42, 0.42, "knit", verts=24, outline=0.01)
    for k in range(3):
        cyl(r.nm("KnitL"), (0, 0, 0.14 + 0.13 * k), 0.425, 0.015, "knit_dk", verts=24, outline=0.0)
    cyl(r.nm("Lid"), (0, 0, 0.94), 0.42, 0.1, "ribbon", verts=24, outline=0.008)
    for sg in (-1, 1):
        ball(r.nm("Bow"), (sg * 0.2, -0.05, 1.08), 0.14, "ribbon", scale=(1.5, 0.6, 0.8), outline=0.007, sub=2)
    for j in range(3):
        box(r.nm("Flake"), (0.3, -0.4, 0.62), (0.18, 0.015, 0.03), "snowflake", rot=(0, math.radians(60 * j), 0), outline=0.002)


def gen_J():
    cyl(r.nm("Bsk"), (0, 0, 0.3), 0.62, 0.56, "straw", verts=28, outline=O)
    for k in range(4):
        cyl(r.nm("BskW"), (0, 0, 0.1 + 0.13 * k), 0.63, 0.02, "hay_dk", verts=28, outline=0.0)
    cyl(r.nm("BskR"), (0, 0, 0.58), 0.66, 0.08, "hay_dk", verts=28, outline=0.008)
    for k, (dx, dy, c, rot) in enumerate(((-0.25, 0.1, "pod", (0.9, 0, 0.3)), (0.22, 0.12, "pod_y", (0.8, 0, -0.6)), (0.0, -0.18, "pod_red", (1.2, 0, 1.4)), (0.05, 0.3, "pod", (0.6, 0, 2.2)))):
        pod(dx, dy, 0.72 + 0.04 * k, 0.75, c, rot)
    box(r.nm("Leaf"), (0.45, -0.3, 0.9), (0.5, 0.06, 0.2), "leaf", rot=(0, -0.5, -0.5), outline=0.008)
    for sg in (-1, 1):
        ball(r.nm("Bow"), (sg * 0.13 - 0.3, -0.58, 0.5), 0.09, "ribbon", scale=(1.5, 0.6, 0.8), outline=0.006, sub=2)


ITEMS = {"item_J1_카카오열매": item_J1, "item_J2_카카오콩": item_J2, "item_J3_코코아가루": item_J3, "item_J4_초콜릿조각": item_J4,
         "item_J5_초콜릿바": item_J5, "item_J6_초콜릿상자": item_J6, "item_J7_초콜릿분수": item_J7, "item_J8_초콜릿성": item_J8,
         "item_R1_사과핫초코": item_R1, "item_R2_초코사과파이": item_R2, "item_R3_꽃잎초코볼": item_R3, "item_R4_새싹브라우니": item_R4,
         "item_R5_카카오선물주머니": item_R5, "item_R6_리본코코아선물": item_R6, "gen_J_카카오바구니": gen_J}


def render_one(name, fn):
    v1.reset()
    vi.ib.lw.light()
    fn()
    ic.crayonize()
    for ob in bpy.data.objects:  # crayonize 가 섬 크기로 키운 외곽선을 되돌린다
        for md in ob.modifiers:
            if md.type == "SOLIDIFY" and md.name == "Outline":
                md.thickness /= ic.OUTLINE_SCALE
    cam = vi.ib.iw.camera(ortho=1.0, res=(512, 512), center=Vector((0, 0, 0)))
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
    cam.data.ortho_scale = max(w, h) / 0.78
    sc = bpy.context.scene
    engines = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    vi.render(os.path.join(OUT, name + ".png"))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    random.seed(8)
    for name, fn in ITEMS.items():
        if not ONLY or name in ONLY:
            render_one(name, fn)
            print("ITEM", name, flush=True)
