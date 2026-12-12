"""Compose a quick hub mock frame at art resolution to judge the pixel art.
Usage: uv run --with numpy --with pillow python mock_hub.py <pixel_dir> <hero_png> <out.png>
"""
import sys
from pathlib import Path

from PIL import Image

src = Path(sys.argv[1])
VIEW_W, VIEW_H = 296, 166      # hub camera: ortho 2.6 at 16:9, 32 px per unit
GROUND_Y = 142                 # surface row (ground ~85% down, like the concept art)


def art(name):
    im = Image.open(src / name).convert("RGBA")
    return im.resize((im.width // 8, im.height // 8), Image.NEAREST) if im.width > 400 or name != "backdrop_px.png" else im


frame = Image.new("RGBA", (VIEW_W, VIEW_H))
back = Image.open(src / "backdrop_px.png").convert("RGBA")
k = VIEW_H / back.height
back = back.resize((round(back.width * k), VIEW_H), Image.NEAREST)
frame.alpha_composite(back, (-(back.width - VIEW_W) // 2, 0))

def put(name, x_center, y_bottom=GROUND_Y):
    im = Image.open(src / name).convert("RGBA")
    im = im.resize((im.width // 8, im.height // 8), Image.NEAREST)
    frame.alpha_composite(im, (round(x_center - im.width / 2), y_bottom - im.height))

ground = Image.open(src / "GroundTile.png").convert("RGBA")
ground = ground.resize((ground.width // 8, ground.height // 8), Image.NEAREST)
for x in range(0, VIEW_W, ground.width):
    frame.alpha_composite(ground, (x, GROUND_Y))

for spec in sys.argv[4:]:
    name, x = spec.split("@")
    put(name, float(x))

hero = Image.open(sys.argv[2]).convert("RGBA")
hero = hero.resize((round(hero.width * 32 / 420),) * 2, Image.BOX)
frame.alpha_composite(hero, (round(VIEW_W * 0.36 - hero.width / 2), GROUND_Y - hero.height + 2))
frame.resize((VIEW_W * 4, VIEW_H * 4), Image.NEAREST).save(sys.argv[3])
