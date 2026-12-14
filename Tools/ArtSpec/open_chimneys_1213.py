"""
12-13 디테일 점검: 마을 1·2 굴뚝이 전부 막힌 돌판 뚜껑이라 연기가 막힌 곳에서 나왔다.
→ 뚜껑 윗면에 검은 구멍을 그리고, 빵집 그림에 박혀 있던 멈춘 연기 덩어리를 지운다 (연기는 게임이 움직여 그린다).

굴뚝 자리 표(CAPS)는 그림 픽셀 좌표(왼쪽 위 0,0). 게임의 연기 자리(VillageWalkways.cs Chimneys)는 이 표의 가운데와 같다 — 테스트가 확인한다.
마을을 다시 렌더하면(village01_iso.py·village02_iso.py) 이 스크립트를 한 번 돌린다. 이미 뚫린 굴뚝은 건너뛴다.

실행: python Tools/ArtSpec/open_chimneys_1213.py            (원본에 바로 쓴다)
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "CatMergeTown", "Art", "Restore")

# 그림: [(윗면 가운데 x, y, 윗면 반너비, 반높이)]
CAPS = {
    "V01_iso/roof": [(569, 119, 72, 36), (196, 87, 31, 16), (908, 74, 31, 16)],
    "V01_iso/hall": [(350, 180, 42, 21)],
    "V01_iso/carp": [(274, 98, 43, 21)],
    "V01_iso/moka": [(255, 86, 37, 19)],
    "V01_iso/capt": [(273, 167, 39, 20)],
    "V02_iso/apple": [(153, 52, 22, 11)],
    "V02_iso/sew": [(166, 51, 22, 11)],
    "V02_iso/post": [(142, 69, 22, 11)],
    "V02_iso/chief": [(149, 103, 22, 11)],
    "V03_iso/seed": [(176, 54, 22, 11)],
    "V03_iso/press": [(167, 83, 22, 11)],
    "V03_iso/mayor": [(228, 126, 22, 11)],
    "V04_iso/tea": [(185, 58, 20, 12)],
    "V04_iso/post": [(215, 50, 20, 12)],
    "V04_iso/chief": [(219, 109, 20, 12)],
    "V05_iso/sand": [(179, 48, 20, 11)],
    "V05_iso/hut": [(130, 53, 18, 10)],
    "V05_iso/salt": [(152, 45, 19, 10)],
    "V06_iso/workshop": [(194, 100, 20, 11)],
    "V06_iso/forge": [(175, 35, 38, 21)],
    "V06_iso/inn": [(168, 51, 21, 11)],
    "V06_iso/chief": [(217, 187, 20, 10)],
    "V07_iso/dairy": [(198, 73, 24, 13)],
    "V07_iso/parlor": [(192, 119, 24, 13)],
    "V07_iso/chief": [(234, 157, 24, 13)],
    "V08_iso/roastery": [(352, 17, 33, 14)],
    "V08_iso/chocolatier": [(250, 92, 35, 17)],
    "V08_iso/cafe": [(254, 118, 36, 17)],
    "V09_iso/cottage": [(243, 9, 13, 6)],
    "V09_iso/bakery": [(207, 74, 25, 12)],
    "V09_iso/teahouse": [(263, 75, 25, 12)],
    "V10_iso/cabin": [(188, 68, 23, 12)],
    "V10_iso/workshop": [(341, 20, 20, 10)],
}
OPEN = 0.62  # 구멍 크기 / 윗면
INK = (92, 56, 34)


def diamond(cx, cy, w, h):
    return [(cx - w, cy), (cx, cy - h), (cx + w, cy), (cx, cy + h)]


def poly_mask(size, pts, k=4):
    m = Image.new("L", (size[0] * k, size[1] * k))
    ImageDraw.Draw(m).polygon([((x + 0.5) * k, (y + 0.5) * k) for x, y in pts], fill=255)
    return np.asarray(m.resize(size, Image.LANCZOS), np.float32) / 255.0


def paint(a, mask, color):
    m = mask[..., None]
    a[..., :3] = a[..., :3] * (1 - m) + np.array(color, np.float32) * m


def wipe_baked_smoke(a, name):
    """빵집·대장간 큰 굴뚝 위 멈춘 연기: 뚜껑 밖은 투명하게, 뚜껑 위는 돌색으로 다시 칠하고 외곽선을 잇는다."""
    cx, cy, w, h = CAPS[name][0]
    forge = name == "V06_iso/forge"
    d = 11 if forge else 16  # 뚜껑 두께
    H, W = a.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]
    hexa = [(cx - w, cy), (cx, cy - h), (cx + w, cy), (cx + w, cy + d), (cx, cy + h + d), (cx - w, cy + d)]
    inside = poly_mask((W, H), hexa)
    area = (xx < 655) & (yy > 30) & (((xx > 530) & (yy < cy + 2)) | ((xx > 492) & (yy < cy - 7)))
    if forge:
        area = (xx > 158) & (xx < 218) & (yy < cy + 5)
    stone = np.median(a[cy:cy + 14, cx - (16 if forge else 30):cx + (16 if forge else 30), :3].reshape(-1, 3), axis=0)
    a[area & (inside < 0.5), 3] = 0
    white = area & (inside >= 0.5)
    a[white, :3] = stone
    a[white, 3] = 255
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA")
    k = 4
    big = Image.new("RGBA", (W * k, H * k))
    ImageDraw.Draw(big).line([((x + 0.5) * k, (y + 0.5) * k) for x, y in [(cx - w, cy), (cx, cy - h), (cx + w, cy)]], fill=INK + (255,), width=(2 if forge else 4) * k, joint="curve")
    line = big.resize((W, H), Image.LANCZOS)
    if forge:  # 연기에 가렸던 쪽만 외곽선을 새로 잇는다
        keep = Image.new("L", (W, H), 0)
        keep.paste(line.getchannel("A").crop((158, 0, 219, H)), (158, 0))
        line.putalpha(keep)
    im.alpha_composite(line)
    return np.asarray(im, np.float32).copy()


def open_cap(a, cap):
    cx, cy, w, h = cap
    H, W = a.shape[:2]
    if a[cy, cx, :3].max() < 70:
        return False  # 이미 뚫렸다
    # 돌판 위에만 그린다: 탑·새·지붕이 앞에 겹친 곳은 그대로 둔다
    sy, sx = cy + h // 2, cx + w // 4
    stone = np.median(a[sy - 2:sy + 3, sx - 2:sx + 3, :3].reshape(-1, 3), axis=0)
    ok = (np.abs(a[..., :3] - stone).max(-1) < 34) & (a[..., 3] > 200)
    ok = np.asarray(Image.fromarray((ok * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(0.6)), np.float32) / 255.0
    ow, oh = w * OPEN, h * OPEN
    line = max(1.2, w * 0.045)
    paint(a, poly_mask((W, H), diamond(cx, cy, ow + line * 1.6, oh + line)) * ok, INK)          # 테두리
    paint(a, poly_mask((W, H), diamond(cx, cy, ow, oh)) * ok, (44, 30, 26))                      # 구멍
    dep = h * 0.34                                                                              # 안쪽 벽 (뒤쪽 두 면이 보인다)
    inner = np.clip(poly_mask((W, H), diamond(cx, cy, ow, oh)) - poly_mask((W, H), diamond(cx, cy + dep, ow, oh)), 0, 1)
    paint(a, inner * ok, (104, 78, 62))
    return True


def main():
    for name, caps in CAPS.items():
        path = os.path.join(ART, name + "_1.png")
        a = np.asarray(Image.open(path).convert("RGBA"), np.float32).copy()
        todo = a[caps[0][1], caps[0][0], :3].max() >= 70
        if name in ("V01_iso/roof", "V06_iso/forge") and todo:
            a = wipe_baked_smoke(a, name)
        done = [open_cap(a, c) for c in caps]
        if any(done):
            Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA").save(path, optimize=True)
        print(name, done)


if __name__ == "__main__":
    main()
