"""
지붕 기와 디테일 (12-03, 깃 조사 5순위 geometry-script 적용).

geometry-script(Blender 5.3 확장, carson-katri, GPL-3.0)로 만든 Geometry Nodes 그룹 "CMT Shingles".
지붕 판(박스)의 윗면에 납작한 기와 조각을 엇갈린 줄로 깔아, 판 하나짜리 지붕의 로우폴리 느낌을 줄인다.
섬 렌더(island_iso.py)는 이 파일이 없어도 그대로 돈다. 쓰려면:

    from geometry_script import agent
    agent.run("Tools/Blender/gn_shingles.py")             # 그룹을 만든다 (있으면 다시 만든다)
    mod = obj.modifiers.new("Shingles", "NODES"); mod.node_group = bpy.data.node_groups["CMT Shingles"]

설치: Blender 5.3 → 확장 geometry_script (blender --command extension install-file -r user_default -e <zip>)
"""
from geometry_script import *


@tree("CMT Shingles")
def cmt_shingles(geometry: Geometry, rows: int = 7, cols: int = 9, tile: float = 0.11, lift: float = 0.02):
    # 지붕 판 윗면(로컬 +Z)만 골라 그 크기에 맞춰 엇갈린 기와 격자를 깐다
    up = separate_xyz(vector=normal().normal).z
    top = separate_geometry(geometry=geometry, selection=up > 0.7, domain="FACE").selection
    box_ = bounding_box(geometry=top)
    size = separate_xyz(vector=box_.max - box_.min)
    center = (box_.max + box_.min) * 0.5
    g = grid(size_x=size.x * 0.92, size_y=size.y * 0.92, vertices_x=cols, vertices_y=rows).mesh
    pts = mesh_to_points(mesh=g).points
    row = math(operation="FLOOR", value=index().index / cols).value
    shift = math(operation="FLOORED_MODULO", value=row, value_2=2.0).value * (size.x * 0.46 / cols)
    pts = set_position(geometry=pts, offset=combine_xyz(x=shift, z=lift).vector + center).geometry
    piece = ico_sphere(radius=tile, subdivisions=1).mesh
    piece = transform_geometry(geometry=piece, scale=(1.0, 0.75, 0.32)).geometry
    tiles = instance_on_points(points=pts, instance=piece).instances
    return join_geometry(geometry=[geometry, realize_instances(geometry=tiles).geometry]).geometry
