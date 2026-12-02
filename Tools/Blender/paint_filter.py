# 렌더한 지도에 손그림 필터 (쿠와하라 = 붓 터치처럼 색을 뭉친다). 디오라마·NPC 손그림 톤과 맞추는 마지막 단계.
# 실행: blender --background --factory-startup --python Tools/Blender/paint_filter.py -- <in.png|jpg> <out.jpg|png> [size]
import bpy
import os
import sys

ARGV = sys.argv[sys.argv.index("--") + 1:]
SRC, DST = os.path.abspath(ARGV[0]), os.path.abspath(ARGV[1])
SIZE = int(ARGV[2]) if len(ARGV) > 2 else 6

sc = bpy.context.scene
img = bpy.data.images.load(SRC)
sc.render.resolution_x, sc.render.resolution_y = img.size
sc.render.resolution_percentage = 100
bpy.ops.object.camera_add()
sc.camera = bpy.context.active_object
sc.view_settings.view_transform = "Standard"

tree = bpy.data.node_groups.new("Paint", "CompositorNodeTree")
sc.compositing_node_group = tree
tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
n_img = tree.nodes.new("CompositorNodeImage")
n_img.image = img
kw = tree.nodes.new("CompositorNodeKuwahara")
for inp in kw.inputs:
    if inp.name == "Size":
        inp.default_value = SIZE
    elif inp.name.lower().startswith("variation") or inp.name == "Type":
        pass
out = tree.nodes.new("NodeGroupOutput")
tree.links.new(n_img.outputs["Image"], kw.inputs[0])
tree.links.new(kw.outputs[0], out.inputs[0])
print("KUWAHARA INPUTS", [(i.name, getattr(i, "default_value", None)) for i in kw.inputs])

sc.render.use_compositing = True
ext = os.path.splitext(DST)[1].lower()
sc.render.image_settings.file_format = "JPEG" if ext in (".jpg", ".jpeg") else "PNG"
if ext in (".jpg", ".jpeg"):
    sc.render.image_settings.quality = 90
sc.render.filepath = DST
bpy.ops.render.render(write_still=True)
print("FILTERED", DST)
