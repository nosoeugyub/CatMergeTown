"""12-14 지피티 주민 그림(마을 8~10, 24명 x 기본·웃음)을 캐릭터 규격에 맞춰 Art/Characters 에 넣는다.
규격 (README_ResourceSpec): 512 정사각 투명, 키 454, 발끝 y=486 (마지막 불투명 줄), 가운데.

- 표정을 바꿀 때 흔들리지 않게: 한 사람의 기본·웃음은 **기본 그림으로 정한 같은 배율·같은 이동**을 쓴다
  (받은 캔버스가 같을 때). 캔버스 크기가 다르면(N58) 캔버스 비율로 배율만 맞춘다.
- 가장자리 알파 1~7 잔티는 지운다.
- RENAME: N75 마시멜로 → 코코 (N60 마시멜로와 이름이 겹쳐서, 12-14).

    uv run --with pillow --with numpy python Tools/ArtSpec/fit_residents_1214.py <받은 Residents 폴더>
"""
import glob
import os
import re
import sys

import numpy as np
from PIL import Image

SRC = sys.argv[1]
DST = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "CatMergeTown", "Art", "Characters")
SIZE, HEIGHT, FOOT = 512, 454, 486
RENAME = {"N75": "코코"}


def clean(im):
    a = np.array(im.convert("RGBA"))
    a[a[..., 3] < 8] = 0
    return Image.fromarray(a)


def bbox(im):
    return im.getbbox()


def place(im, s, ox, oy):
    """원본 좌표 p → 새 좌표 p*s + (ox, oy)."""
    w, h = im.size
    big = im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS)
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    canvas.paste(big, (round(ox), round(oy)), big)
    a = np.array(canvas)
    a[a[..., 3] < 3] = 0
    return Image.fromarray(a)


people = {}
for f in sorted(glob.glob(os.path.join(SRC, "*.png"))):
    m = re.match(r"(N\d+)_(.+)_(기본|웃음)\.png$", os.path.basename(f))
    if not m:
        print("이름 규칙 아님, 건너뜀:", f)
        continue
    people.setdefault(m.group(1), {})["name"] = RENAME.get(m.group(1), m.group(2))
    people[m.group(1)][m.group(3)] = clean(Image.open(f))

for cid, p in sorted(people.items()):
    base, smile = p["기본"], p["웃음"]
    x0, y0, x1, y1 = bbox(base)
    s = HEIGHT / (y1 - y0)
    ox = SIZE / 2 - (x0 + x1) / 2 * s
    oy = (FOOT + 1) - y1 * s
    outs = {"기본": place(base, s, ox, oy)}
    if smile.size == base.size:
        outs["웃음"] = place(smile, s, ox, oy)
    else:  # 캔버스가 다르면(N58: 1024 / 1254) 같은 그림을 다른 크기로 뽑은 것 → 캔버스 비율로 배율만 바꾸고 이동은 같게
        s2 = s * base.size[0] / smile.size[0]
        outs["웃음"] = place(smile, s2, ox, oy)
    for ex, im in outs.items():
        path = os.path.join(DST, f"{cid}_{p['name']}_{ex}.png")
        im.save(path)
        b = im.getbbox()
        print(cid, p["name"], ex, "bbox", b, "키", b[3] - b[1], "발끝", b[3] - 1)
