"""Validate proposed animation frames against the project's original portraits.

Run with numpy/Pillow: python Tools/Art/validate_animation_fix.py WALK_DIR IDLE_DIR REPORT_CSV
A matching canvas and bounded alpha silhouette do not prove animation quality;
the generated contact sheets must also be visually reviewed in Unity.
"""
import csv
import hashlib
import pathlib
import sys
import numpy as np
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parents[2]
CHAR = ROOT / "Assets/CatMergeTown/Art/Characters"
SIZE = (512, 512)

def metrics(path):
    im = Image.open(path).convert("RGBA")
    assert im.size == SIZE, f"{path}: bad dimensions {im.size}"
    arr = np.asarray(im)
    mask = arr[:, :, 3] > 64
    y, x = np.nonzero(mask)
    assert len(x), f"{path}: empty alpha"
    return np.array([x.min(), y.min(), x.max(), y.max(), len(x)], float), hashlib.sha256(arr.tobytes()).hexdigest()

def major_components(path):
    """Number of significant 8-connected pieces of silhouette (128px thumbnail)."""
    a = np.asarray(Image.open(path).convert("RGBA").getchannel("A").resize((128, 128), Image.Resampling.LANCZOS)) > 96
    left = set(zip(*np.nonzero(a)))
    sizes = []
    while left:
        seed = left.pop()
        todo = [seed]
        n = 0
        while todo:
            y, x = todo.pop()
            n += 1
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    q = (y+dy, x+dx)
                    if q in left:
                        left.remove(q)
                        todo.append(q)
        if n >= 6:
            sizes.append(n)
    return len(sizes)

def review(kind, directory, expected_count):
    rows = []
    for folder in sorted(directory.iterdir()):
        if not folder.is_dir():
            continue
        cid = folder.name
        base = next(CHAR.glob(f"{cid}_*_기본.png"))
        paths = sorted(folder.glob(f"{kind}_{cid}_*.png"))
        assert len(paths) == expected_count, (cid, kind, len(paths))
        assert [p.name for p in paths] == [f"{kind}_{cid}_{i:02}.png" for i in range(expected_count)]
        baseline, _ = metrics(base)
        base_components = major_components(base)
        old_paths = [CHAR / "Anim" / cid / p.name for p in paths]
        old = np.array([metrics(p)[0] for p in old_paths])
        new_metrics = [metrics(p) for p in paths]
        new = np.array([x[0] for x in new_metrics])
        unique = len(set(x[1] for x in new_metrics))
        old_area = max(abs(old[:,4] / baseline[4] - 1))*100
        area = max(abs(new[:,4] / baseline[4] - 1))*100
        bbox = max(np.max(abs(new[:,:4] - baseline[:4]), axis=1))
        old_foot = max(abs(old[:,3] - baseline[3]))
        foot = max(abs(new[:,3] - baseline[3]))
        extra = max(max(0, major_components(p)-base_components) for p in paths)
        reasons = []
        if unique < 4: reasons.append("animation nearly static")
        if area > 6: reasons.append("area shift >6%")
        if bbox > 20: reasons.append("bbox shift >20px")
        if foot > 12: reasons.append("foot drift >12px")
        if extra > 0: reasons.append("new detached alpha component")
        rows.append(dict(npc=cid,kind=kind,frames=expected_count,unique=unique,
                         old_area_pct=round(old_area,2),new_area_pct=round(area,2),
                         new_bbox_shift=int(bbox),old_foot_drift=int(old_foot),new_foot_drift=int(foot),
                         new_major_components=int(extra),flags="; ".join(reasons)))
    return rows

def main():
    walk, idle, out = map(pathlib.Path, sys.argv[1:4])
    rows = review("walk", walk, 8) + review("anim", idle, 12)
    assert sum(r["kind"]=="walk" for r in rows)==41
    assert sum(r["kind"]=="anim" for r in rows)==4
    with out.open("w",encoding="utf-8-sig",newline="") as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
    flagged=[r for r in rows if r["flags"]]
    print(f"Reviewed {len(rows)} clips, {sum(r['frames'] for r in rows)} frames; {len(flagged)} flagged")
    for r in flagged: print(r["npc"],r["kind"],r["flags"])
    return bool(flagged)

if __name__=="__main__":
    raise SystemExit(main())
