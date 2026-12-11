# 12-11 다이아 HUD 막대 만들기.
#   python -I Tools/ArtSpec/make_hud_diamond.py <ui_hud_gold.png> <ui_icon_diamond.png> <출력 ui_hud_diamond.png>
# 외부에서 받은 ui_hud_diamond 는 골드·에너지 막대와 틀 모양이 달라(둥근 사각 + 안쪽 민트 원, 사방 7px 작음) 나란히 두면 어긋난다.
# → 골드 막대 틀을 그대로 쓰고, 왼쪽 원 안의 코인만 지운 뒤 다이아 단독 아이콘을 줄여 넣는다. 세 막대가 같은 틀이 된다.
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from artdrop_1211_adjust import load_png, save_png  # noqa: E402

CX, CY, R = 52.0, 47.5, 29.0      # 골드 막대 왼쪽 원 안 코인 자리 (코인 외곽선 포함)
CREAM = (253, 239, 207)           # 원 안 바탕 (코인과 갈색 테두리 사이 크림)
ICON_BOX = 54                     # 다이아를 넣을 정사각 크기 (원 지름 약 56)


def main(gold_path, icon_path, out_path):
    w, h, bar = load_png(gold_path)
    # 1) 코인 자리를 크림으로 덮는다 (가장자리 1.5px 부드럽게 → 원래 원 테두리와 이어진다)
    for y in range(h):
        for x in range(110):
            d = ((x + 0.5 - CX) ** 2 + (y + 0.5 - CY) ** 2) ** 0.5
            if d > R + 1.5:
                continue
            t = 1.0 if d <= R else (R + 1.5 - d) / 1.5
            i = (y * w + x) * 4
            for c in range(3):
                bar[i + c] = int(bar[i + c] * (1 - t) + CREAM[c] * t)
    # 2) 다이아 아이콘의 그림 영역만 잘라 ICON_BOX 안에 비율 유지로 줄여 넣는다 (상자 평균 축소, 알파 합성)
    iw, ih, icon = load_png(icon_path)
    op = [(i % iw, i // iw) for i in range(iw * ih) if icon[i * 4 + 3] > 8]
    x0, y0 = min(p[0] for p in op), min(p[1] for p in op)
    x1, y1 = max(p[0] for p in op) + 1, max(p[1] for p in op) + 1
    s = ICON_BOX / max(x1 - x0, y1 - y0)
    tw, th = int(round((x1 - x0) * s)), int(round((y1 - y0) * s))
    ox, oy = int(round(CX - tw / 2)), int(round(CY - th / 2))
    for ty in range(th):
        for tx in range(tw):
            sx0, sx1 = x0 + tx / s, x0 + (tx + 1) / s
            sy0, sy1 = y0 + ty / s, y0 + (ty + 1) / s
            acc = [0.0, 0.0, 0.0, 0.0]
            n = 0
            for yy in range(int(sy0), max(int(sy0) + 1, int(sy1))):
                for xx in range(int(sx0), max(int(sx0) + 1, int(sx1))):
                    j = (yy * iw + xx) * 4
                    a = icon[j + 3] / 255.0
                    for c in range(3):
                        acc[c] += icon[j + c] * a
                    acc[3] += a
                    n += 1
            if acc[3] <= 0:
                continue
            a = acc[3] / n
            col = [acc[c] / acc[3] for c in range(3)]
            i = ((oy + ty) * w + (ox + tx)) * 4
            for c in range(3):
                bar[i + c] = int(bar[i + c] * (1 - a) + col[c] * a)
            bar[i + 3] = max(bar[i + 3], int(a * 255))
    save_png(out_path, w, h, bar)
    print(out_path, w, h, '다이아', tw, 'x', th, '위치', ox, oy)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3])
