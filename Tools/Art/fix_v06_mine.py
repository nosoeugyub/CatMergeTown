"""마을 6 광산 입구(mine_1.png) 굴 안: 렌더의 노란 원 두 개를 지우고, 갱목이 안으로 이어지는 은은한 불빛으로 그린다.
village06_iso.py 로 다시 렌더한 뒤 한 번 돌린다: python Tools/Art/fix_v06_mine.py <렌더 mine_1.png> <저장할 mine_1.png>"""
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

K, INK = 4, (58, 36, 24)


def main(src, dst):
    im = Image.open(src).convert("RGBA")
    w, h = im.size
    a = np.asarray(im, np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    box = (xx >= 173) & (xx <= 285) & (yy >= 230) & (yy < 340)
    disc = (xx > 196) & (xx < 262) & (yy < 310)  # 노란 원이 있던 자리
    m = box & (disc | (np.maximum(np.maximum(r, g), b) < 60))
    mask = Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(0.6))
    keep = box & ~disc & (np.maximum(np.maximum(r, g), b) >= 90)  # 버팀목·곡괭이·레일은 그대로
    mask = np.where(keep | ~box, 0, np.asarray(mask)).astype(np.float32)[..., None] / 255
    d = np.clip(np.hypot((xx - 229) / 60.0, (yy - 296) / 66.0), 0, 1)[..., None]
    glow = (1 - d) ** 1.6
    back = np.array([30, 21, 18], np.float32) * (1 - glow) + np.array([250, 190, 96], np.float32) * glow
    big = Image.new("RGBA", (w * K, h * K))
    dr = ImageDraw.Draw(big)
    for half, top, bot, t, col in ((22, 273, 326, 4, (190, 124, 60)), (38, 256, 339, 7, (122, 78, 44))):
        for x0, y0, x1, y1 in ((229 - half - t, top, 229 - half, bot), (229 + half, top, 229 + half + t, bot), (229 - half - t - 3, top - t, 229 + half + t + 3, top + 1)):
            dr.rectangle((x0 * K, y0 * K, x1 * K, y1 * K), fill=col + (255,), outline=INK + (255,), width=K)
    wood = np.asarray(big.resize((w, h), Image.LANCZOS), np.float32)
    al = wood[..., 3:] / 255
    back = back * (1 - al) + wood[..., :3] * al
    out = a.copy()
    out[..., :3] = a[..., :3] * (1 - mask) + back * mask
    Image.fromarray(out.clip(0, 255).astype(np.uint8), "RGBA").save(dst, optimize=True)


if __name__ == "__main__":
    main(*sys.argv[1:3])
