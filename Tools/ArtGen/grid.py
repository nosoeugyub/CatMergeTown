"""PNG 들을 격자로 모은 미리보기 시트. env: GRID_FILES (| 구분), GRID_COLS, GRID_OUT, GRID_TILE."""
import os

import bpy
import numpy as np

files = os.environ["GRID_FILES"].split("|")
cols = int(os.environ.get("GRID_COLS", "6"))
T = int(os.environ.get("GRID_TILE", "192"))
rows = (len(files) + cols - 1) // cols
W, H = T * cols, T * rows
sheet = np.ones((H, W, 4), dtype=np.float32)
sheet[:, :, :3] = (0.985, 0.965, 0.94)
for i, f in enumerate(files):
    img = bpy.data.images.load(f)
    img.colorspace_settings.name = "Non-Color"
    img.scale(T, T)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(T, T, 4)
    r, c = divmod(i, cols)
    y0, x0 = H - (r + 1) * T, c * T
    a = px[:, :, 3:4]
    sheet[y0:y0 + T, x0:x0 + T, :3] = px[:, :, :3] * a + sheet[y0:y0 + T, x0:x0 + T, :3] * (1 - a)
out = bpy.data.images.new("sheet", W, H, alpha=True)
out.colorspace_settings.name = "Non-Color"
out.pixels = sheet.ravel()
out.filepath_raw = os.environ["GRID_OUT"]
out.file_format = "PNG"
out.save()
print("SHEET", os.environ["GRID_OUT"])
