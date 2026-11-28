"""아이콘 모아보기 시트: 줄 = 체인(A 빵, B 목재, C 과일, D 천), 열 = 1~8단계 + 생산기."""
import os

import bpy
import numpy as np

SRC = os.environ["ICON_OUT"]
DST = os.environ["SHEET_OUT"]
T = 192
files = sorted(os.listdir(SRC))
rows = []
for chain in "ABCD":
    row = [f for f in files if f.startswith(f"item_{chain}")]
    row.sort(key=lambda f: int(f.split("_")[1][1:]))
    row += [f for f in files if f.startswith(f"gen_{chain}")]
    rows.append(row)
W, H = T * 9, T * 4
sheet = np.ones((H, W, 4), dtype=np.float32)
sheet[:, :, :3] = (0.985, 0.965, 0.94)
for r, row in enumerate(rows):
    for c, f in enumerate(row):
        img = bpy.data.images.load(os.path.join(SRC, f))
        img.colorspace_settings.name = 'Non-Color'
        img.scale(T, T)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(T, T, 4)
        y0 = H - (r + 1) * T
        x0 = c * T
        a = px[:, :, 3:4]
        sheet[y0:y0 + T, x0:x0 + T, :3] = px[:, :, :3] * a + sheet[y0:y0 + T, x0:x0 + T, :3] * (1 - a)
        if c == 8:  # 생산기 칸 구분선
            sheet[y0:y0 + T, x0:x0 + 2, :3] = 0.8
out = bpy.data.images.new("sheet", W, H, alpha=True)
out.colorspace_settings.name = "Non-Color"
out.pixels = sheet.ravel()
out.filepath_raw = DST
out.file_format = "PNG"
out.save()
print("SHEET", DST)
