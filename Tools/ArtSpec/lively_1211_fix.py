# 12-11 마을 활기 리소스(외부 제작 CatMergeTown_LivelyArtDrop) 보정.
#   python -I Tools/ArtSpec/lively_1211_fix.py <받은 Art 폴더> <프로젝트 Art 폴더> <출력 Art 폴더>
# 표준 라이브러리만 (PIL 없음). 고치는 것:
#   walk_N05~N08_00~07 : 받은 8장이 거의 같은 그림(프레임 차 알파 평균 ~1/255) → 원본 동작 프레임(anim_N0x_00)에서
#                        다리 아래 24% 만 좌우로 나눠 앞뒤로 흔들고(보폭), 드는 발은 올리고, 몸은 위아래로 → 8장 한 주기
#   ui_bubble_speech   : 꼬리 입구를 가로지르는 테두리 선을 지워 꼬리가 본체와 이어지게
#   fx_butterfly_00~03 : 날갯짓 중간 프레임에서 몸통이 날개와 떨어짐 → 새로 그림 (몸통 고정, 날개 폭만 접힘)
#   fx_wake_00~03      : 가는 V 선 두 줄 → 크레용 거품 붓결이 퍼지며 옅어지는 물살로 새로 그림
# 고치지 못하는 것(그대로 복사, README 에 표시): boat_1 (선실·상자·튜브가 배 밖 물 위에 떠 있음), fx_gull_sit (갈매기가 아닌 병아리 모양)
import math
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from artdrop_1211_adjust import load_png, save_png, hash01, smooth, crayon  # noqa: E402

INK = (110, 70, 32)


def sample(px, w, h, x, y):
    """양선형 샘플 (밖은 투명). 알파 곱해 섞는다."""
    x0, y0 = int(math.floor(x)), int(math.floor(y))
    fx, fy = x - x0, y - y0
    acc = [0.0, 0.0, 0.0, 0.0]
    for dy, wy in ((0, 1 - fy), (1, fy)):
        for dx, wx in ((0, 1 - fx), (1, fx)):
            xx, yy = x0 + dx, y0 + dy
            k = wx * wy
            if k <= 0 or xx < 0 or yy < 0 or xx >= w or yy >= h:
                continue
            i = (yy * w + xx) * 4
            a = px[i + 3] / 255.0 * k
            acc[0] += px[i] * a
            acc[1] += px[i + 1] * a
            acc[2] += px[i + 2] * a
            acc[3] += a
    if acc[3] <= 1e-6:
        return (0, 0, 0, 0)
    return (int(acc[0] / acc[3]), int(acc[1] / acc[3]), int(acc[2] / acc[3]), int(min(1.0, acc[3]) * 255))


LEG_FRAC = {'N05': 0.12, 'N06': 0.16, 'N07': 0.30, 'N08': 0.30}   # 다리로 움직일 높이 (치마는 발만)


def foot_split(px, w, y1, H):
    """맨 아래 6% 줄에서 발(덩어리) 두 개 사이 틈의 가운데 x. 지팡이처럼 가는 덩어리는 무시한다."""
    cols = [any(px[(y * w + x) * 4 + 3] > 40 for y in range(int(y1 - H * 0.06), y1 + 1)) for x in range(w)]
    runs, cur = [], None
    for x, c in enumerate(cols):
        if c and cur is None: cur = [x, x]
        elif c: cur[1] = x
        elif cur is not None: runs.append(cur); cur = None
    if cur: runs.append(cur)
    runs.sort(key=lambda r: r[1] - r[0], reverse=True)
    two = sorted(runs[:2])
    if len(two) < 2:   # 발이 붙어 있으면 가운데
        r = runs[0]
        return (r[0] + r[1]) / 2.0
    return (two[0][1] + two[1][0]) / 2.0


def walk_cycle(src, out_dir, npc):
    """원본 동작 프레임 한 장 → 걷기 8장. 다리 영역만 원래 자리(왼쪽/오른쪽 다리)를 따져서 옮긴다:
    출력 픽셀마다 '오른쪽 다리였다면 원래 어디', '왼쪽 다리였다면 원래 어디' 를 거꾸로 찾아 실제로 그 다리 픽셀인 것만 쓴다
    (복제·얼룩 없음). 겹치면 오른쪽(화면 앞) 다리가 위. 몸은 발이 지나갈 때 올라간다."""
    w, h, px = load_png(src)
    op = [(i % w, i // w) for i in range(w * h) if px[i * 4 + 3] > 40]
    y0, y1 = min(p[1] for p in op), max(p[1] for p in op)
    H = y1 - y0
    cx = foot_split(px, w, y1, H)
    leg = H * LEG_FRAC.get(npc, 0.24)
    hip = y1 - leg
    stride, lift, bob = H * 0.04, H * 0.03, H * 0.016
    for f in range(8):
        th = 2 * math.pi * f / 8
        legs = (  # (보폭 dx, 드는 높이, 원래 쪽인지)
            (stride * math.cos(th), lift * max(0.0, math.sin(th)), lambda sx: sx >= cx),      # 오른쪽(앞) 다리
            (-stride * math.cos(th), lift * max(0.0, -math.sin(th)), lambda sx: sx < cx),     # 왼쪽(뒤) 다리
        )
        up = bob * abs(math.sin(th))
        out = bytearray(w * h * 4)
        for y in range(h):
            for x in range(w):
                if y < hip:
                    c = sample(px, w, h, x, y + up)
                else:
                    u = smooth(0.0, 1.0, (y - hip) / leg)
                    c = (0, 0, 0, 0)
                    for dx, li, mine in legs:
                        sx = x - u * dx
                        sy = y + (1 - u) * up + u * li
                        if not mine(sx) or sy >= h:
                            continue
                        cc = sample(px, w, h, sx, sy)
                        if cc[3] > 0:
                            c = cc
                            break
                if c[3]:
                    out[(y * w + x) * 4:(y * w + x) * 4 + 4] = bytes(c)
        save_png(os.path.join(out_dir, f'walk_{npc}_{f:02d}.png'), w, h, out)


def fix_bubble(src, dst):
    w, h, px = load_png(src)
    P = lambda x, y: px[(y * w + x) * 4:(y * w + x) * 4 + 4]
    cx = w // 2
    # 가운데 세로줄에서 아래부터: 꼬리 끝 선 → 꼬리 안 크림 → 본체 아래 테두리(지울 선) → 본체 크림
    ys = [y for y in range(h) if P(cx, y)[3] > 200]
    dark = lambda c: c[3] > 150 and c[0] + c[1] + c[2] < 400
    cream = None
    runs, cur = [], None
    for y in ys:
        d = dark(P(cx, y))
        if cur and cur[0] == d and y == cur[2] + 1:
            cur[2] = y
        else:
            cur = [d, y, y]
            runs.append(cur)
    dark_runs = [r for r in runs if r[0]]
    assert len(dark_runs) >= 3, dark_runs   # 위 테두리, 아래 테두리, 꼬리 끝
    seam = dark_runs[-2]                     # 본체 아래 테두리
    cream = bytes(P(cx, seam[1] - 4))
    tail_in = seam[2] + 3                    # 꼬리 안 크림 줄
    fixed = 0
    for y in range(seam[1], seam[2] + 1):
        for sgn in (1, -1):
            x = cx if sgn == 1 else cx - 1
            while 0 < x < w - 1 and not dark(P(x, tail_in)) and P(x, tail_in)[3] > 200:
                i = (y * w + x) * 4
                px[i:i + 4] = cream
                fixed += 1
                x += sgn
    save_png(dst, w, h, px)
    return fixed


def butterfly(dst_dir):
    N = 256
    wing_up = ((255, 196, 80), (234, 150, 60))     # 노랑 (몸·가장자리 쪽 진하게)
    wing_lo = ((244, 150, 176), (214, 104, 140))   # 분홍
    for f, sx in enumerate((1.0, 0.68, 0.32, 0.68)):
        px = bytearray(N * N * 4)
        bx, by = 128.0, 132.0
        for y in range(N):
            for x in range(N):
                X, Y = x + 0.5 - bx, y + 0.5 - by
                best = None
                # 날개 (좌우 대칭, 폭만 sx 로 접힌다)
                for (cxw, cyw, a, b, rot, col) in ((44, -22, 44, 32, -0.45, wing_up), (30, 22, 28, 22, 0.5, wing_lo)):
                    u = abs(X) / max(0.05, sx)
                    if u < 2:
                        continue
                    du, dv = u - cxw, Y - cyw
                    cr, sr = math.cos(rot), math.sin(rot)
                    p, q = du * cr - dv * sr, du * sr + dv * cr
                    r = math.sqrt((p / a) ** 2 + (q / b) ** 2)
                    edge = 3.2 / (min(a, b) * max(0.35, sx))
                    if r < 1 + edge * 0.4:
                        t = min(1.0, r)
                        base = tuple(int(col[0][k] * (1 - t * 0.5) + col[1][k] * t * 0.5) for k in range(3))
                        hl = smooth(0.0, 1.0, -(X * (1 if X < 0 else -1) * 0 + Y) / 40.0) * 0.12   # 위쪽 밝게
                        base = tuple(min(255, int(v * (1 + hl))) for v in base)
                        ink = smooth(1 - edge, 1 - edge * 0.3, r)
                        c = tuple(int(base[k] * (1 - ink) + INK[k] * ink) for k in range(3))
                        alpha = 1.0 - smooth(1 + edge * 0.1, 1 + edge * 0.4, r)
                        if best is None or alpha > best[3] / 255:
                            best = c + (int(alpha * 255),)
                # 점무늬
                if best and best[3] > 200:
                    for (sxp, syp, rr) in ((52, -26, 7), (34, 20, 5)):
                        d = math.hypot(abs(X) / max(0.05, sx) - sxp, Y - syp)
                        if d < rr:
                            best = (250, 240, 220, best[3])
                # 몸통·더듬이 (날개 위)
                d_body = math.hypot(X / 6.0, (Y - 4) / 22.0)
                if d_body < 1.05:
                    a = 1.0 - smooth(0.95, 1.05, d_body)
                    c = (96, 62, 34) if d_body < 0.8 else INK
                    best = c + (int(a * 255),)
                for s in (-1, 1):
                    # 더듬이: (0,-18) → (s*14,-40)
                    t = max(0.0, min(1.0, ((X * s) * 14 + (Y + 18) * -22) / (14 * 14 + 22 * 22)))
                    px_, py_ = s * 14 * t, -18 - 22 * t
                    d = math.hypot(X - px_, Y - py_)
                    if d < 1.8 or math.hypot(X - s * 14, Y + 41) < 3.2:
                        best = INK + (255,)
                if best:
                    i = (y * N + x) * 4
                    px[i:i + 4] = bytes(best)
        crayon(px, N, N, 31 + f)
        save_png(os.path.join(dst_dir, f'fx_butterfly_{f:02d}.png'), N, N, px)


def wake(dst_dir):
    N = 256
    for f in range(4):
        px = bytearray(N * N * 4)
        k = (f + 1) / 4.0
        apex = (128.0, 44.0)
        length = 70 + 110 * k
        spread = 0.42 + 0.12 * k
        fade = 1.0 - 0.55 * k
        dabs = []
        for side in (-1, 1):
            n = int(26 + 30 * k)
            for j in range(n):
                t = (j + hash01(j, side + 5, f) * 0.6) / n
                along = t * length
                x = apex[0] + side * along * spread + (hash01(j, 1, f + side) - 0.5) * 6 * (1 + t)
                y = apex[1] + along + (hash01(j, 2, f + side) - 0.5) * 4
                r = 3.5 + 4.5 * (1 - t) * (0.6 + 0.4 * hash01(j, 3, f)) + 2.0 * k
                a = fade * (1 - t) ** 0.8 * (0.65 + 0.35 * hash01(j, 4, f))
                dabs.append((x, y, r, a))
                if hash01(j, 6, f) < 0.35:   # 바깥으로 흩어지는 작은 거품
                    dabs.append((x + side * (6 + 10 * t), y + 4, r * 0.45, a * 0.7))
        # 뱃머리 물보라 (가운데)
        for j in range(8):
            dabs.append((apex[0] + (hash01(j, 7, f) - 0.5) * 14, apex[1] + hash01(j, 8, f) * 10, 4 + 3 * hash01(j, 9, f), fade * 0.9))
        for (x0, y0, r, a) in dabs:
            for y in range(max(0, int(y0 - r - 2)), min(N, int(y0 + r + 3))):
                for x in range(max(0, int(x0 - r - 2)), min(N, int(x0 + r + 3))):
                    d = math.hypot(x + 0.5 - x0, y + 0.5 - y0)
                    v = (1 - smooth(r * 0.55, r, d)) * a
                    v *= 0.8 + 0.2 * math.sin((x + 2 * y) * 0.9)          # 크레용 결
                    if v <= 0:
                        continue
                    i = (y * N + x) * 4
                    old = px[i + 3] / 255
                    na = old + v * (1 - old)
                    px[i:i + 4] = bytes((236, 250, 255, int(min(1.0, na) * 235)))
        save_png(os.path.join(dst_dir, f'fx_wake_{f:02d}.png'), N, N, px)


def main(src_art, proj_art, out_art):
    for d in ('Characters', 'Effects', 'Lobby', 'UI'):
        os.makedirs(os.path.join(out_art, d), exist_ok=True)
    for npc in ('N05', 'N06', 'N07', 'N08'):
        walk_cycle(os.path.join(proj_art, 'Characters', 'Anim', npc, f'anim_{npc}_00.png'), os.path.join(out_art, 'Characters'), npc)
        print('walk', npc)
    print('bubble 지운 선 픽셀', fix_bubble(os.path.join(src_art, 'UI', 'ui_bubble_speech.png'), os.path.join(out_art, 'UI', 'ui_bubble_speech.png')))
    butterfly(os.path.join(out_art, 'Effects'))
    wake(os.path.join(out_art, 'Effects'))
    for rel in (('Lobby', 'boat_1.png'), ('Effects', 'fx_gull_sit.png')):   # 못 고친 것: 그대로
        shutil.copy(os.path.join(src_art, *rel), os.path.join(out_art, *rel))
    print('done')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3])
