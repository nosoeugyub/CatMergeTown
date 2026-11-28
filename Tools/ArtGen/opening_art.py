"""T-043: 오프닝 컷 3장 (콘텐츠 §2-3 이야기 흐름).
1) 태풍이 지나간 바닷가  2) 고장 난 상단 마차와 홀로 남은 모카  3) 빵집 주인 보리가 도움을 청함
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(__file__))
import art_lib as A  # noqa: E402
import characters_art as C  # noqa: E402  (캐릭터 키를 팔레트에 먼저 등록)
import restore_art as RS  # noqa: E402
from art_lib import R, cone, cube, cyl, sphere, torus  # noqa: E402

RS.BASE.update({k: v for k, v in A.P.items() if k not in RS.BASE})
RS.BASE.update({"storm": (0.62, 0.64, 0.72), "rain": (0.72, 0.80, 0.90), "canvas": (0.96, 0.92, 0.82)})


def place(build, loc=(0, 0, 0), s=1.0, rz=0.0):
    before = set(bpy.context.scene.objects)
    build()
    new = [o for o in bpy.context.scene.objects if o not in before]
    root = bpy.data.objects.new("grp", None)
    bpy.context.scene.collection.objects.link(root)
    for o in new:
        o.parent = root
    root.location, root.scale, root.rotation_euler = loc, (s, s, s), (0, 0, R(rz))


def character(sp, who, expr):
    def b():
        C.body(sp)
        C.face(expr, sp)
        C.outfit(who)
    return b


def storm():
    for (x, y, z, r) in ((-1.5, 1.2, 3.0, 0.9), (-0.4, 1.4, 3.3, 1.1), (0.9, 1.2, 3.1, 0.95), (2.0, 1.0, 2.9, 0.8)):
        sphere("storm", (x, y, z), r, (1.3, 0.8, 0.6))
    for i in range(26):
        x = -2.6 + (i * 0.23) % 5.2
        y = -1.6 + (i * 0.47) % 3.0
        cyl("rain", (x, y, 1.6 + (i % 3) * 0.3), 0.012, 0.5, rot=(0, 15, 0), v=6, bevel=0)


def wagon_broken():
    cyl("sand", (0, 0, -0.15), 3.0, 0.3, v=64, bevel=0.06)
    cube("wood", (0, 0.3, 0.55), (2.2, 1.2, 0.6), rot=(0, -8, 0), bevel=0.05)
    cyl("canvas", (0, 0.3, 0.95), 0.62, 2.0, rot=(0, 90, 0), v=24, bevel=0.03)
    cyl("wood_dark", (-0.7, -0.32, 0.25), 0.38, 0.12, rot=(90, 0, 0), v=32)  # 붙어 있는 바퀴
    cyl("wood_dark", (1.4, -0.9, 0.06), 0.38, 0.1, rot=(0, 0, 0), v=32)  # 빠진 바퀴
    for (x, y, r) in ((1.6, 0.6, 30), (1.1, 1.2, -15), (-1.6, 0.9, 40)):
        cube("wood_light", (x, y, 0.2), (0.4, 0.4, 0.35), rot=(10, 5, r), bevel=0.04)
    A.apple((1.9, 0.2, 0.15), 0.18)
    A.apple((2.1, -0.2, 0.12), 0.15)


def cut1():
    RS.palette(0)
    RS.harbor(0)
    storm()


def cut2():
    RS.palette(1)
    wagon_broken()
    RS.palette(2)
    place(character("cat", "모카", "곤란"), (-0.6, -1.4, 0.0), 0.55, -10)


def cut3():
    RS.palette(0)
    RS.harbor(0)
    RS.palette(2)
    place(character("cat", "모카", "놀람"), (0.3, -1.7, 0.0), 0.6, 15)
    place(character("bear", "보리", "곤란"), (-0.9, -0.6, 0.0), 0.6, -15)


for name, fn in (("opening_1_태풍지난바닷가", cut1), ("opening_2_고장난마차", cut2), ("opening_3_보리의부탁", cut3)):
    A.reset()
    fn()
    A.frame_and_render(name, direction=(-0.45, -1.0, 0.6), margin=1.04, res=1024)
print("DONE")
