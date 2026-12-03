"""
색 팔레트 비교 (12-03, 깃 조사 5순위 color-thief 적용).

두 묶음의 스크린샷(예: 가십하버 vs 우리 빌드)에서 color-thief 로 대표색을 뽑아
- 묶음별 대표 팔레트(가중치 순) 스와치
- 평균 밝기·채도·따뜻함(난색 비율)·명암 대비
를 수치로 비교한 PNG 한 장과 JSON 을 만든다.

설치 (프로젝트 밖 가상환경 권장):
    python -m venv D:/WorkSpace/CatMergeTown_Builds/venv_art
    D:/WorkSpace/CatMergeTown_Builds/venv_art/Scripts/python -m pip install colorthief

사용:
    python Tools/Art/palette_compare.py --a "ref/*.png" --a-name 가십하버 --b "ours/*.png" --b-name 캣머지타운 --out out/board
    (--crop 0.1,0.25,0.9,0.85 처럼 화면 비율로 잘라 같은 영역끼리 비교할 수 있다)

참고 스크린샷은 비교에만 쓰고 레포에 넣지 않는다.
"""
import argparse
import colorsys
import glob
import io
import json
import os

from colorthief import ColorThief
from PIL import Image, ImageDraw, ImageFont


def pixels(im):
    """Pillow 14 에서 getdata 가 빠져서 새 이름이 있으면 그걸 쓴다."""
    f = getattr(im, "get_flattened_data", None)
    return list(f() if f else im.getdata())


def load(path, crop):
    im = Image.open(path).convert("RGB")
    if crop:
        w, h = im.size
        x0, y0, x1, y1 = crop
        im = im.crop((int(x0 * w), int(y0 * h), int(x1 * w), int(y1 * h)))
    im.thumbnail((360, 360))
    return im


def palette_of(im, n):
    """color-thief 대표색 + 각 색이 차지하는 비율(가장 가까운 대표색으로 픽셀을 나눠 센다)."""
    buf = io.BytesIO()
    im.save(buf, "PNG")
    buf.seek(0)
    ct = ColorThief(buf)
    pal = ct.get_palette(color_count=n, quality=2)
    px = pixels(im)
    counts = [0] * len(pal)
    for p in px[::3]:
        best = min(range(len(pal)), key=lambda i: sum((p[k] - pal[i][k]) ** 2 for k in range(3)))
        counts[best] += 1
    total = float(sum(counts)) or 1.0
    return [(tuple(c), counts[i] / total) for i, c in enumerate(pal)]


def stats(im):
    px = pixels(im)[::2]
    lum, sat, warm, n = [], [], 0, 0
    for r, g, b in px:
        h, l, s = colorsys.rgb_to_hls(r / 255, g / 255, b / 255)
        lum.append(l)
        sat.append(s if 0.08 < l < 0.92 else 0.0)
        if s > 0.15 and 0.08 < l < 0.92:
            n += 1
            deg = h * 360
            if deg < 70 or deg > 320:
                warm += 1
    lum.sort()
    p5, p95 = lum[int(len(lum) * 0.05)], lum[int(len(lum) * 0.95)]
    return {
        "brightness": sum(lum) / len(lum),
        "saturation": sum(sat) / len(sat),
        "warm_ratio": warm / n if n else 0.0,
        "contrast": p95 - p5,
    }


def merge(palettes, k):
    """여러 장의 (색, 비율) 을 비슷한 색끼리 합쳐 묶음 대표 팔레트 k 개로 줄인다."""
    pool = []
    for pal in palettes:
        pool.extend(pal)
    clusters = []  # [sumR, sumG, sumB, weight]
    for c, w in sorted(pool, key=lambda x: -x[1]):
        for cl in clusters:
            m = [cl[i] / cl[3] for i in range(3)]
            if sum((c[i] - m[i]) ** 2 for i in range(3)) < 28 ** 2:
                for i in range(3):
                    cl[i] += c[i] * w
                cl[3] += w
                break
        else:
            clusters.append([c[0] * w, c[1] * w, c[2] * w, w])
    total = sum(cl[3] for cl in clusters) or 1.0
    out = [((int(cl[0] / cl[3]), int(cl[1] / cl[3]), int(cl[2] / cl[3])), cl[3] / total) for cl in clusters]
    out.sort(key=lambda x: -x[1])
    return out[:k]


def analyse(pattern, crop, n):
    files = sorted(glob.glob(pattern))
    if not files:
        raise SystemExit(f"이미지 없음: {pattern}")
    pals, sts = [], []
    for f in files:
        im = load(f, crop)
        pals.append(palette_of(im, n))
        sts.append(stats(im))
    avg = {k: sum(s[k] for s in sts) / len(sts) for k in sts[0]}
    return files, merge(pals, 10), avg


def font(size):
    for f in ["C:/Windows/Fonts/malgun.ttf", "C:/Windows/Fonts/arial.ttf"]:
        if os.path.exists(f):
            return ImageFont.truetype(f, size)
    return ImageFont.load_default()


def render(out_png, groups):
    W, row = 1100, 230
    img = Image.new("RGB", (W, 90 + row * len(groups) + 200), (250, 247, 240))
    d = ImageDraw.Draw(img)
    d.text((24, 24), "색 팔레트 비교 (color-thief)", fill=(40, 40, 40), font=font(30))
    y = 90
    for name, files, pal, avg in groups:
        d.text((24, y), f"{name}  ({len(files)}장)", fill=(40, 40, 40), font=font(22))
        x = 24
        for c, w in pal:
            bw = max(18, int(1050 * w))
            d.rectangle([x, y + 40, x + bw, y + 140], fill=c)
            if bw > 60:
                d.text((x + 6, y + 146), "#%02x%02x%02x" % c, fill=(70, 70, 70), font=font(14))
            x += bw
            if x > W - 30:
                break
        d.text((24, y + 172), "밝기 %.2f · 채도 %.2f · 난색 %.0f%% · 대비 %.2f" % (
            avg["brightness"], avg["saturation"], avg["warm_ratio"] * 100, avg["contrast"]), fill=(60, 60, 60), font=font(18))
        y += row
    if len(groups) == 2:
        a, b = groups[0][3], groups[1][3]
        lines = ["차이 (%s 기준, %s - %s):" % (groups[0][0], groups[1][0], groups[0][0])]
        for key, label in [("brightness", "밝기"), ("saturation", "채도"), ("warm_ratio", "난색 비율"), ("contrast", "대비")]:
            diff = b[key] - a[key]
            lines.append("  %s %+.2f" % (label, diff))
        d.multiline_text((24, y + 10), "\n".join(lines), fill=(30, 30, 30), font=font(18), spacing=8)
    img.save(out_png)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--a", required=True)
    ap.add_argument("--a-name", default="A")
    ap.add_argument("--b", required=True)
    ap.add_argument("--b-name", default="B")
    ap.add_argument("--out", required=True, help="출력 경로 (확장자 없이). .png 와 .json 을 만든다")
    ap.add_argument("--crop", default="", help="x0,y0,x1,y1 (0~1 화면 비율, 두 묶음 공통)")
    ap.add_argument("--a-crop", default="", help="A 묶음만 자르기 (화면 배치가 다를 때)")
    ap.add_argument("--b-crop", default="", help="B 묶음만 자르기")
    ap.add_argument("--colors", type=int, default=8)
    args = ap.parse_args()
    def parse(text):
        return tuple(float(v) for v in text.split(",")) if text else None

    crop = parse(args.crop)
    groups = []
    for pattern, name, own in [(args.a, args.a_name, args.a_crop), (args.b, args.b_name, args.b_crop)]:
        files, pal, avg = analyse(pattern, parse(own) or crop, args.colors)
        groups.append((name, files, pal, avg))
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    render(args.out + ".png", groups)
    with open(args.out + ".json", "w", encoding="utf-8") as f:
        json.dump({g[0]: {"files": len(g[1]), "palette": [["#%02x%02x%02x" % c, round(w, 3)] for c, w in g[2]], **{k: round(v, 3) for k, v in g[3].items()}} for g in groups},
                  f, ensure_ascii=False, indent=2)
    for g in groups:
        print(g[0], {k: round(v, 3) for k, v in g[3].items()})


if __name__ == "__main__":
    main()
