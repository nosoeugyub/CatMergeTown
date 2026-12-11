# 12-11 아트 초안(2차) 프로젝트 적용 보정.
#   python -I Tools/ArtSpec/artdrop_1211_adjust.py <초안 Art 폴더> <Assets/CatMergeTown/Art>
# - fx_water_flow.png: 초안(딱딱한 크림색 줄무늬 + 전체 알파 8)은 V01 바다 붓결과 달라 새로 그린다.
#   마을 바다처럼 오른쪽 위로 비스듬한(45도) 짧은 붓결을 띄엄띄엄, 하늘색이 도는 흰색, 끝이 가늘게. 512 이음새 없음.
# - 갈매기·물고기·병: 납작한 면에 크레용 결(대각선 붓결 + 잔 얼룩)을 살짝 입힌다 (배경 bg.png 질감).
# - 나머지는 그대로 복사한다. PIL 없이 표준 라이브러리만 쓴다.
import math
import os
import shutil
import struct
import sys
import zlib


def load_png(path):
    d = open(path, 'rb').read()
    assert d[:8] == b'\x89PNG\r\n\x1a\n', path
    i, idat = 8, b''
    w = h = ct = None
    while i < len(d):
        n = struct.unpack('>I', d[i:i + 4])[0]
        t, c = d[i + 4:i + 8], d[i + 8:i + 8 + n]
        i += 12 + n
        if t == b'IHDR':
            w, h, bd, ct, _, _, il = struct.unpack('>IIBBBBB', c)
            assert bd == 8 and il == 0 and ct == 6, (path, bd, ct, il)
        elif t == b'IDAT':
            idat += c
    raw, st, ch = zlib.decompress(idat), w * 4, 4
    out, prev, p = bytearray(h * st), bytearray(st), 0
    for y in range(h):
        f = raw[p]; p += 1
        line = bytearray(raw[p:p + st]); p += st
        for x in range(st):
            a = line[x - ch] if x >= ch else 0
            b = prev[x]
            c = prev[x - ch] if x >= ch else 0
            if f == 1: line[x] = (line[x] + a) & 255
            elif f == 2: line[x] = (line[x] + b) & 255
            elif f == 3: line[x] = (line[x] + ((a + b) >> 1)) & 255
            elif f == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else (b if pb <= pc else c))) & 255
        out[y * st:(y + 1) * st] = line
        prev = line
    return w, h, out


def save_png(path, w, h, px):
    raw = b''.join(b'\x00' + bytes(px[y * w * 4:(y + 1) * w * 4]) for y in range(h))
    def chunk(t, c): return struct.pack('>I', len(c)) + t + c + struct.pack('>I', zlib.crc32(t + c) & 0xffffffff)
    data = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) + \
        chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b'')
    open(path, 'wb').write(data)


def hash01(i, j=0, seed=0):
    n = (i * 374761393 + j * 668265263 + seed * 2246822519) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def water_flow(size=512):
    """이음새 없는 바다 붓결. 마을 바다(bg.png)처럼 오른쪽 위로 비스듬한(45도) 짧은 붓결이 띄엄띄엄 있다 (bg 밝은 붓결 약 1.4%).
    줄 위치 p = (x - y), 줄 안 위치 v = (x + y) 가 512 마다 정수 주기라 위아래·좌우로 이어진다."""
    K, M = 9, 5             # 512 에 걸치는 줄 수, 줄 하나를 나눈 칸 수 (칸마다 붓결이 있을 수도 없을 수도)
    px = bytearray(size * size * 4)
    for y in range(size):
        for x in range(size):
            yy = size - 1 - y                       # PNG 는 위에서 아래 → 화면 위쪽을 +로
            p = (x - yy) / size * K
            k = int(math.floor(p)) % K
            v = (x + yy) / size * M + hash01(k, 3) * 3.0
            j = int(math.floor(v)) % M
            if hash01(k, j, 11) < 0.42:             # 이 칸은 비움 (띄엄띄엄)
                continue
            f = p - math.floor(p)
            d = abs(f - 0.5 - (hash01(k, j, 12) - 0.5) * 0.6)   # 붓결마다 줄 안에서 위치가 다르다
            thick = 0.022 + 0.02 * hash01(k, j, 13)
            line = 1.0 - smooth(thick, thick + 0.03, d)
            if line <= 0: continue
            fv = v - math.floor(v)
            length = 0.35 + 0.45 * hash01(k, j, 14)
            start = (1.0 - length) * hash01(k, j, 15)
            t = (fv - start) / length
            if t <= 0 or t >= 1: continue
            taper = math.sin(math.pi * t) ** 0.7     # 붓결 끝이 가늘게
            a = (70 + 50 * hash01(k, j, 16)) * line * taper
            i = (y * size + x) * 4
            px[i:i + 4] = bytes((222, 247, 255, int(a)))
    return px


def crayon(px, w, h, seed):
    """불투명 부분에 대각선 붓결(약 27도) + 잔 얼룩을 곱한다. 알파·외곽선 위치는 그대로."""
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            if px[i + 3] < 40: continue
            g = (hash01(x, y, seed) - 0.5) * 0.10
            s = math.sin((x + 2 * (h - y)) * 0.55 + hash01(x // 6, y // 3, seed + 1) * 2.0) * 0.035
            k = 1.0 + g + s
            for c in range(3):
                px[i + c] = max(0, min(255, int(px[i + c] * k)))


def main(src, dst):
    plan = {
        'Effects': ['fx_dust_00', 'fx_dust_01', 'fx_dust_02', 'fx_dust_03', 'fx_fish_00', 'fx_fish_01', 'fx_fish_02', 'fx_fish_03',
                    'fx_gull_00', 'fx_gull_01', 'fx_gull_02', 'fx_gull_03', 'fx_smoke', 'fx_water_flow', 'fx_water_glint', 'fx_window_light'],
        'UI': ['ui_bubble_task', 'ui_bubble_task_tail', 'ui_letter', 'ui_letter_seal'],
        'Lobby': ['lobby_bottle'],
    }
    textured = {'fx_gull_00', 'fx_gull_01', 'fx_gull_02', 'fx_gull_03', 'fx_fish_00', 'fx_fish_01', 'fx_fish_02', 'fx_fish_03', 'lobby_bottle'}
    for folder, names in plan.items():
        os.makedirs(os.path.join(dst, folder), exist_ok=True)
        for n in names:
            s, t = os.path.join(src, folder, n + '.png'), os.path.join(dst, folder, n + '.png')
            if n == 'fx_water_flow':
                save_png(t, 512, 512, water_flow())
            elif n in textured:
                w, h, px = load_png(s)
                crayon(px, w, h, seed=7 if n.startswith('fx_gull') else 3)  # 갈매기 4장은 같은 결 (프레임마다 결이 바뀌면 지글거림)
                save_png(t, w, h, px)
            else:
                shutil.copyfile(s, t)
            print(folder + '/' + n + '.png')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
