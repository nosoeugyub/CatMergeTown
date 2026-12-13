# 섬 지도와 같은 크기·각도·화풍의 나무 한 그루씩을 투명 배경으로 렌더한다 (지도 이음새를 덮을 때, 12-13)
#   blender -b --factory-startup --python Tools/Blender/tree_stamp.py -- <out_dir>
# 결과: stamp_tree.png, stamp_tree_dark.png — 지도 8192 픽셀과 1:1
import os
import random
import sys

import bpy
from mathutils import Vector

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import island_iso as iso  # noqa: E402

MAP_ORTHO, MAP_PX, PX = 104.106, 8192, 420  # lobby_world.json ortho
iso.v1.reset()
iso.ib.iw.lw.light()
iso.build_protos()
iso.use_collection("BG")
tree = {k: iso.inst(k, 0, 0) for k in ("tree", "tree_dark")}
for col in iso.PROTO.values():
    bpy.context.scene.collection.children.unlink(col)
iso.ic.soften_greenery(random.Random(11))
iso.ic.crayonize()
cam = iso.ib.iw.camera(ortho=MAP_ORTHO * PX / MAP_PX, res=(PX, PX), center=Vector((0, 0, 0.9)))
iso.scene_setup(cam, PX, PX)
for k, o in tree.items():
    for j, p in tree.items():
        p.hide_render = j != k
    iso.render(os.path.join(OUT, f"stamp_{k}.png"), transparent=True)
