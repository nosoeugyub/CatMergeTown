"""새 마을 그림 조각을 섬 지도(lobby_world.jpg)에 이어 붙인다 — 나무가 잘리지 않게, 두 그림이 가장 닮은 곳(풀밭·모래·물)을 따라 경계를 고른다.

섬을 다시 렌더하면 나무·꽃 배치가 조금씩 달라진다. 지도 전체를 바꾸면 이미 맞춰 둔 마을 1·2 (산책길·굴뚝 연기 자리)가 어긋나므로 새 마을 자리만 갈아 끼운다.
마을 배경(bg.png)도 같은 경계로 합쳐 지도와 한 장처럼 이어지게 한다.

    python Tools/Art/join_village_map.py Logs/v03_render V03 [--write]
      <render>/v03_map_patch.png·json, <render>/V03_iso/ (island_iso.py -- <render> v03 결과)
      --write 가 없으면 Logs/ 에 미리보기만 만든다.
"""
import json
import math
import os
import shutil
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

Image.MAX_IMAGE_PIXELS = None
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "CatMergeTown", "Art")
MAP = os.path.join(ART, "Lobby", "lobby_world.jpg")
NT, NR = 2880, 700  # 경계를 찾는 각도·거리 칸


def seam_mask(old, new, keep, avoid):
    """avoid = 다른 마을 그림이 덮는 곳 (지도가 그대로여야 이어진다). keep(꼭 새 그림이어야 하는 곳) 바깥에서 두 그림 차이가 가장 작은 닫힌 경계 → 안쪽 = 새 그림."""
    h, w = keep.shape
    diff = np.abs(old.astype(int) - new.astype(int)).mean(2)
    cost_img = np.asarray(Image.fromarray(np.clip(diff * 3, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.5)), float)
    ys, xs = np.nonzero(keep)
    cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
    th = np.arange(NT) * math.tau / NT
    dx, dy = np.cos(th), np.sin(th)
    with np.errstate(divide="ignore"):
        lim = np.minimum(np.where(dx > 0, (w - 3 - cx) / dx, np.where(dx < 0, (2 - cx) / dx, 1e9)), np.where(dy > 0, (h - 3 - cy) / dy, np.where(dy < 0, (2 - cy) / dy, 1e9)))
    t = np.linspace(0, 1, NR)
    px = np.clip((cx + np.outer(lim * dx, t)).round().astype(int), 0, w - 1)
    py = np.clip((cy + np.outer(lim * dy, t)).round().astype(int), 0, h - 1)
    cost = 2.0 + cost_img[py, px] ** 2 / 8
    inside = np.maximum.accumulate(avoid[py, px], axis=1)
    cost[inside] = 1e6 + 3e4 * np.cumsum(inside, axis=1)[inside]  # 어쩔 수 없이 들어가도 얕게
    k = keep[py, px]
    last = np.where(k.any(1), NR - 1 - np.argmax(k[:, ::-1], axis=1), 0)  # 각도마다 새 그림이어야 하는 가장 먼 칸
    for a in range(NT):
        cost[a, : last[a] + 2] = 1e7
    step = 4

    def solve(c):
        acc, back = c[0].copy(), np.zeros((NT, NR), int)
        for a in range(1, NT):
            best, who = np.full(NR, 1e18), np.zeros(NR, int)
            for s in range(-step, step + 1):
                cand = np.full(NR, 1e18)
                lo, hi = max(0, s), min(NR, NR + s)
                cand[lo:hi] = acc[lo - s:hi - s] + abs(s) * 2.0
                m = cand < best
                best[m], who[m] = cand[m], s
            acc, back[a] = best + c[a], who
        return acc, back
    # 한 바퀴 돌아 만나게: 먼저 자유롭게 풀고, 시작 칸을 그 근처로 묶어 다시 푼다
    acc, back = solve(cost)
    r = int(np.argmin(acc))
    c2 = cost.copy()
    c2[0] += 1e6
    c2[0, r] -= 1e6
    acc, back = solve(c2)
    r = min(range(max(0, r - step), min(NR, r + step + 1)), key=lambda i: acc[i])
    path = np.zeros(NT, int)
    for a in range(NT - 1, -1, -1):
        path[a] = r
        r -= back[a, r]
    pts = [(int(px[a, path[a]]), int(py[a, path[a]])) for a in range(NT)]
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).polygon(pts, fill=255)
    seam = np.array([diff[y, x] for x, y in pts])
    print(f"경계 길이 {len(pts)}칸, 차이 평균 {seam.mean():.1f}, 차이 큰 칸(>25) {100 * (seam > 25).mean():.1f}%")
    return m.filter(ImageFilter.GaussianBlur(1.5)), pts


def main():
    rdir, vid, write = sys.argv[1], sys.argv[2], "--write" in sys.argv
    vdir = os.path.join(rdir, f"{vid}_iso")
    area = json.load(open(os.path.join(rdir, f"{vid.lower()}_map_patch.json")))
    lay = json.load(open(os.path.join(vdir, "layout.json")))
    world = Image.open(MAP).convert("RGB")
    W = world.width
    patch = Image.open(os.path.join(rdir, f"{vid.lower()}_map_patch.png")).convert("RGB")
    # 렌더 조각의 자리는 반올림이 1px 어긋날 수 있다 → 가장 잘 맞는 자리를 고른다 (물·모래·길이 같은 곳이 기준)
    x0, y0 = round(area[0] * W), round((1 - area[3]) * W)
    q = np.asarray(patch, int)
    best = min(((np.median(np.abs(np.asarray(world.crop((x0 + i, y0 + j, x0 + i + patch.width, y0 + j + patch.height)), int) - q).mean(2)), i, j) for i in range(-2, 3) for j in range(-2, 3)))
    x0, y0 = x0 + best[1], y0 + best[2]
    old = world.crop((x0, y0, x0 + patch.width, y0 + patch.height))

    # 마을 그림(배경) 자리 (지도 픽셀)
    w, h = lay["size"]
    mw = lay["mapWidth"] * W
    bx, by = lay["mapCenter"][0] * W - mw / 2 - x0, (1 - lay["mapCenter"][1]) * W - mw * h / w / 2 - y0
    k = mw / w
    # 꼭 새 그림이어야 하는 곳: 과제 자리 + 새 개울·길·예전 집 자리 (광장 둘레)
    keep = Image.new("L", patch.size, 0)
    d = ImageDraw.Draw(keep)
    for o in lay["objects"]:
        a0, b0, a1, b1 = o["rect"]
        d.rectangle((bx + a0 * w * k - 14, by + (1 - b1) * h * k - 14, bx + a1 * w * k + 14, by + (1 - b0) * h * k + 14), fill=255)
    keep_file = os.path.join(rdir, f"{vid.lower()}_keep.json")  # 추가 영역 (배경 그림 비율 좌표, 왼쪽 위 0,0)
    if os.path.exists(keep_file):
        for poly in json.load(open(keep_file)):
            d.polygon([(bx + u * w * k, by + v * h * k) for u, v in poly], fill=255)
    avoid = np.zeros((patch.height, patch.width), bool)
    others = Image.new("L", (w, h), 255)  # 다른 마을 그림 자리는 배경을 비운다 (고친 건물을 덮지 않게)
    for name in os.listdir(os.path.join(ART, "Restore")):
        f = os.path.join(ART, "Restore", name, "layout.json")
        if not os.path.exists(f) or name == f"{vid}_iso":
            continue
        o = json.load(open(f))
        hw, hh = o["mapWidth"] / 2, o["mapWidth"] * o["size"][1] / o["size"][0] / 2
        a0, a1 = (o["mapCenter"][0] - hw) * W - x0 - 8, (o["mapCenter"][0] + hw) * W - x0 + 8
        b0, b1 = (1 - o["mapCenter"][1] - hh) * W - y0 - 8, (1 - o["mapCenter"][1] + hh) * W - y0 + 8
        avoid[max(0, int(b0)):max(0, int(b1)), max(0, int(a0)):max(0, int(a1))] = True
        ImageDraw.Draw(others).rectangle(((a0 - bx) / k, (b0 - by) / k, (a1 - bx) / k, (b1 - by) / k), fill=0)
    avoid &= ~(np.asarray(keep) > 0)  # 꼭 새 그림이어야 하는 곳은 이웃 마을 자리라도 바꾼다 (이웃 배경은 아래에서 같이 갈아 끼운다)
    mask, pts = seam_mask(np.asarray(old), np.asarray(patch), np.asarray(keep) > 0, avoid)
    print("다른 마을 자리 침범 칸:", sum(bool(avoid[y, x]) for x, y in pts))

    joined = Image.composite(patch, old, mask)
    world.paste(joined, (x0, y0))
    # 이음새 손질 (자리 = 조각 픽셀): ["grass", x, y, rx, ry, 가져올 x, y] 풀밭으로 메우기 / ["line", x0, y0, x1, y1, 반폭] / ["ink", [[x, y]…]] / ["tree"|"tree_dark", 밑동 x, y] 같은 화풍 나무 덮어 심기
    fix_file = os.path.join(rdir, f"{vid.lower()}_fixes.json")
    touched = Image.new("L", patch.size, 0)
    if os.path.exists(fix_file):
        ops = json.load(open(fix_file))
        for op in [o for o in ops if o[0] == "grass"]:
            _, gx, gy, rx, ry, fx, fy = op
            src = world.crop((x0 + fx - rx, y0 + fy - ry, x0 + fx + rx, y0 + fy + ry))
            e = Image.new("L", src.size, 0)
            ImageDraw.Draw(e).ellipse((4, 4, src.width - 5, src.height - 5), fill=255)
            world.paste(src, (x0 + gx - rx, y0 + gy - ry), e.filter(ImageFilter.GaussianBlur(2.5)))
            ImageDraw.Draw(touched).rectangle((gx - rx, gy - ry, gx + rx, gy + ry), fill=255)
        for op in [o for o in ops if o[0] == "line"]:  # 물 위 가는 선: 선 위·아래 색으로 잇는다
            _, lx0, ly0, lx1, ly1, half = op
            for lx in range(lx0, lx1 + 1):
                ly = round(ly0 + (ly1 - ly0) * (lx - lx0) / max(1, lx1 - lx0))
                up, dn = (world.getpixel((x0 + lx, y0 + ly + k * half)) for k in (-1, 1))
                for k in range(-half + 1, half):
                    f = (k + half) / (2 * half)
                    world.putpixel((x0 + lx, y0 + ly + k), tuple(round(u + (v - u) * f) for u, v in zip(up, dn)))
            ImageDraw.Draw(touched).rectangle((lx0, min(ly0, ly1) - half, lx1, max(ly0, ly1) + half), fill=255)
        for op in [o for o in ops if o[0] == "ink"]:  # 끊어진 외곽선 잇기
            pts_ = [(x0 + u, y0 + v) for u, v in op[1]]
            ImageDraw.Draw(world).line(pts_, fill=(114, 72, 38), width=4, joint="curve")
            ImageDraw.Draw(touched).rectangle((min(u for u, _ in op[1]) - 4, min(v for _, v in op[1]) - 4, max(u for u, _ in op[1]) + 4, max(v for _, v in op[1]) + 4), fill=255)
        for kind, sx, sy in sorted((o for o in ops if o[0] in ("tree", "tree_dark")), key=lambda o: o[2]):
            t = Image.open(os.path.join(rdir, f"stamp_{kind}.png")).convert("RGBA")
            t = t.crop(t.getchannel("A").getbbox())
            world.paste(t.convert("RGB"), (x0 + sx - t.width // 2, y0 + sy - t.height), t.getchannel("A"))
            ImageDraw.Draw(touched).rectangle((sx - t.width // 2 - 2, sy - t.height - 2, sx + t.width // 2 + 2, sy + 2), fill=255)
        joined = world.crop((x0, y0, x0 + patch.width, y0 + patch.height))
    # 배경: 같은 경계로 안쪽 = 새 배경, 바깥 = 지도 그림 (가장자리 투명은 그대로)
    bg = Image.open(os.path.join(vdir, "bg.png")).convert("RGBA")
    box = (bx / 1, by / 1, bx + mw, by + mw * h / w)
    old_bg = joined.resize((w, h), Image.LANCZOS, box=box)  # 경계 바깥 = 이어 붙인 지도 그대로
    m_bg = mask.filter(ImageFilter.MinFilter(9)).resize((w, h), Image.BILINEAR, box=box)
    t_bg = touched.resize((w, h), Image.BILINEAR, box=box)  # 손질한 자리도 지도 그림을 쓴다
    m_bg = Image.fromarray(np.minimum(np.asarray(m_bg), 255 - np.asarray(t_bg)))
    out_bg = Image.composite(bg.convert("RGB"), old_bg, m_bg).convert("RGBA")
    others = others.filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(3))
    others = np.maximum(np.asarray(others), np.asarray(m_bg))  # 이웃 자리라도 새 그림이 들어간 곳은 덮는다 (지도에 찍힌 부서진 모습이 비치지 않게)
    out_bg.putalpha(Image.fromarray(np.minimum(np.asarray(bg.getchannel("A")), others)))
    if os.path.exists(fix_file):  # ["solid", u0, v0, u1, v1] 배경 그림 비율(왼쪽 위 0,0): 가장자리 투명을 없앤다 (지도에 찍힌 부서진 배가 고친 배 밑에 비치지 않게)
        solid = out_bg.getchannel("A")
        for _, u0, v0, u1, v1 in [o for o in ops if o[0] == "solid"]:
            e = Image.new("L", (w, h), 0)
            ImageDraw.Draw(e).rectangle((u0 * w, (v0 - 0.02) * h, (u1 + 0.01) * w, (v1 + 0.02) * h), fill=255)
            e = e.filter(ImageFilter.GaussianBlur(10))
            ImageDraw.Draw(e).rectangle((u0 * w, v0 * h, u1 * w, v1 * h), fill=255)
            solid = Image.fromarray(np.maximum(np.asarray(solid), np.asarray(e)))
        out_bg.putalpha(solid)
    clean = world.copy()  # 건물이 없는 지도 = 이웃 배경에 넣을 그림
    part = Image.merge("RGBA", (*out_bg.convert("RGB").split(), bg.getchannel("A"))).resize((round(mw), round(mw * h / w)), Image.LANCZOS)  # 손질한 나무까지 든 배경
    clean.paste(part.convert("RGB"), (round(x0 + bx), round(y0 + by)), part.getchannel("A"))

    # 이웃 마을 배경: 새 그림이 들어간 자리만 새 지도로 바꾼다 (가장자리 투명은 그대로)
    neighbors = {}
    for name in os.listdir(os.path.join(ART, "Restore")):
        f = os.path.join(ART, "Restore", name, "layout.json")
        if not os.path.exists(f) or name == f"{vid}_iso":
            continue
        o = json.load(open(f))
        nw, nh = o["size"]
        ow = o["mapWidth"] * W
        ox, oy = o["mapCenter"][0] * W - ow / 2 - x0, (1 - o["mapCenter"][1]) * W - ow * nh / nw / 2 - y0
        full = Image.new("L", (math.ceil(ow), math.ceil(ow * nh / nw)), 0)  # 이웃 마을 칸으로 옮긴 경계
        full.paste(ImageChops.lighter(mask, touched), (-round(ox), -round(oy)))
        m_n = np.asarray(full.resize((nw, nh), Image.BILINEAR), float) / 255
        if m_n.max() < 0.5:
            continue
        path = os.path.join(ART, "Restore", name, "bg.png")
        nb = np.asarray(Image.open(path).convert("RGBA"), float).copy()
        new = np.asarray(clean.resize((nw, nh), Image.LANCZOS, box=(x0 + ox, y0 + oy, x0 + ox + ow, y0 + oy + ow * nh / nw)), float)
        nb[..., :3] += (new - nb[..., :3]) * m_n[..., None]
        neighbors[path] = Image.fromarray(nb.round().clip(0, 255).astype(np.uint8), "RGBA")
        neighbors[path].save(os.path.join(ROOT, "Logs", f"join_neighbor_{name}.png"))
        print(f"이웃 배경 손질: {name} {100 * (m_n > 0.5).mean():.2f}%")

    pv = world.crop((x0 - 420, y0 - 300, min(W, x0 + patch.width + 260), y0 + patch.height + 200))
    pv.resize((1500, round(1500 * pv.height / pv.width)), Image.LANCZOS).save(os.path.join(ROOT, "Logs", "join_preview.png"))
    dbg = joined.copy()
    ImageDraw.Draw(dbg).line(pts + [pts[0]], fill=(255, 0, 0), width=5)
    dbg.resize((1400, round(1400 * dbg.height / dbg.width)), Image.LANCZOS).save(os.path.join(ROOT, "Logs", "join_seam.png"))
    joined.save(os.path.join(ROOT, "Logs", "join_full.png"))
    out_bg.save(os.path.join(ROOT, "Logs", "join_bg.png"))
    if not write:
        print("미리보기만: Logs/join_preview.png, join_seam.png, join_bg.png")
        return
    world.save(MAP, quality=92, subsampling=0)
    for path, im in neighbors.items():
        im.save(path, optimize=True)
    dst = os.path.join(ART, "Restore", f"{vid}_iso")
    os.makedirs(dst, exist_ok=True)
    for o in lay["objects"]:
        for st in (0, 1):
            shutil.copyfile(os.path.join(vdir, f"{o['id']}_{st}.png"), os.path.join(dst, f"{o['id']}_{st}.png"))
    out_bg.save(os.path.join(dst, "bg.png"), optimize=True)
    shutil.copyfile(os.path.join(vdir, "layout.json"), os.path.join(dst, "layout.json"))
    print("저장:", MAP, dst)


if __name__ == "__main__":
    main()
