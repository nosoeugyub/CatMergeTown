"""12-14 지피티 아이콘(마을 8~10, 15장)을 규격표 §4 에 맞춰 넣는다: 512 정사각, 그림 긴 변 416, 가운데.
받은 그림은 캔버스를 거의 꽉 채워(긴 변 491~512) 와서 줄인다. 가장자리 알파 1~3 짜리 잔티는 지운다.
.meta 는 건드리지 않는다 (GUID·임포트 설정 유지).

    uv run --with pillow --with numpy python Tools/ArtSpec/fit_icons_1214.py <받은 폴더>
"""
import glob
import os
import sys

import numpy as np
from PIL import Image

SRC = sys.argv[1]
DST = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "CatMergeTown", "Art", "Items")
LONG = 414
for f in sorted(glob.glob(os.path.join(SRC, "*.png"))):
    name = os.path.basename(f)
    if not os.path.exists(os.path.join(DST, name + ".meta")):
        print("건너뜀 (프로젝트에 같은 이름 없음)", name)
        continue
    im = Image.open(f).convert("RGBA")
    a = np.array(im)
    a[a[..., 3] < 8] = 0                    # 잔티
    im = Image.fromarray(a)
    im = im.crop(im.getbbox())
    k = LONG / max(im.size)
    im = im.resize((round(im.size[0] * k), round(im.size[1] * k)), Image.LANCZOS)
    out = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    out.alpha_composite(im, ((512 - im.size[0]) // 2, (512 - im.size[1]) // 2))
    a = np.array(out)
    a[a[..., 3] < 3] = 0
    Image.fromarray(a).save(os.path.join(DST, name))
    b = Image.fromarray(a).getbbox()
    print("OK", name, "긴 변", max(b[2] - b[0], b[3] - b[1]), "bbox", b)
