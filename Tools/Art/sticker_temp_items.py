# 12-14 블렌더 임시 아이템 아이콘에 기존 아이콘처럼 크림색 스티커 테두리를 붙여 Art/Items 에 넣는다.
# 실행: uv run --with pillow --with numpy python Tools/Art/sticker_temp_items.py Logs/items_temp
import glob
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

SRC = sys.argv[1]
DST = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "CatMergeTown", "Art", "Items")
for f in sorted(glob.glob(os.path.join(SRC, "*.png"))):
    name = os.path.basename(f)
    if name.startswith("_"):
        continue
    im = Image.open(f).convert("RGBA")
    im = im.resize((440, 440), Image.LANCZOS)
    canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    canvas.alpha_composite(im, (36, 36))
    a = canvas.split()[3].point(lambda v: 255 if v > 90 else 0)
    inner = a.filter(ImageFilter.MaxFilter(19)).filter(ImageFilter.GaussianBlur(2)).point(lambda v: 255 if v > 110 else 0)
    outer = inner.filter(ImageFilter.MaxFilter(5))
    out = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    out.paste(Image.new("RGBA", (512, 512), (196, 156, 104, 255)), (0, 0), outer)   # 얇은 갈색 바깥선
    out.paste(Image.new("RGBA", (512, 512), (255, 249, 232, 255)), (0, 0), inner)   # 크림 스티커
    out.alpha_composite(canvas)
    box = out.getbbox()  # 규격표 §4: 그림(스티커 포함) 긴 변 416, 가운데
    out = out.crop(box)
    k = 414 / max(out.size)
    out = out.resize((max(1, round(out.size[0] * k)), max(1, round(out.size[1] * k))), Image.LANCZOS)
    fin = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    fin.alpha_composite(out, ((512 - out.size[0]) // 2, (512 - out.size[1]) // 2))
    out = fin
    out.save(os.path.join(DST, name))
    print("OK", name, np.array(out)[..., 3].mean().round(1))
