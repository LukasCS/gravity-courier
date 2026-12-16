"""Draws chosen steps of site/data/recording.json as 1280x800 PNG files with Pillow.

The pictures use the same layout and colours as the replay page (site/replay.js). They are drawn from
the recorded run, not taken from the Unity game, and each one says so in its top line.

Usage: python tools/draw_frames.py            (writes shots/*.png and site/shots/*.png)
"""
import json
import pathlib
import shutil
from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(__file__).resolve().parent.parent
T, HUD = 40, 80
C = dict(sky="#0f1626", wall="#2c3e66", edge="#4a6aa8", spike="#e05a5a", dropFill="#1e4637", dropEdge="#3fbf7f",
         parcel="#f0b542", tape="#96641e", body="#e8eef7", visor="#5ad1e6", top="#0a0f1b", note="#f0b542")

# (file name, level index, step as a fraction of the level's run, or "end")
SHOTS = [
    ("01_first_shift_start.png", 0, 0.08),
    ("02_two_boxes_carrying.png", 2, 0.45),
    ("03_service_shaft_upside_down.png", 3, None),
    ("04_spike_garden.png", 4, 0.6),
    ("05_night_delivery_done.png", 5, "end"),
]


def font(size, bold=False):
    for name in (["DejaVuSans-Bold.ttf"] if bold else []) + ["DejaVuSans.ttf"]:
        for d in ("/usr/share/fonts/truetype/dejavu", "/usr/share/fonts/dejavu"):
            p = pathlib.Path(d) / name
            if p.exists():
                return ImageFont.truetype(str(p), size)
    return ImageFont.load_default()


def solid(g, x, y):
    return y < 0 or y >= len(g) or x < 0 or x >= len(g[0]) or g[y][x] == "#"


def parcel(d, cx, cy, faded=False):
    s = T * 0.6
    box = [cx - s / 2, cy - s / 2, cx + s / 2, cy + s / 2]
    fill = "#7a6236" if faded else C["parcel"]
    d.rectangle(box, fill=fill, outline=C["tape"], width=3)
    d.line([cx, cy - s / 2, cx, cy + s / 2], fill=C["tape"], width=3)
    d.line([cx - s / 2, cy, cx + s / 2, cy], fill=C["tape"], width=3)


def courier(img, x, y, w, h, gravity, facing):
    small = Image.new("RGBA", (14, 18), (0, 0, 0, 0))
    d = ImageDraw.Draw(small)
    for r in ((3, 14, 6, 18), (8, 14, 11, 18), (2, 5, 12, 14), (3, 0, 11, 5)):
        d.rectangle([r[0], r[1], r[2] - 1, r[3] - 1], fill=C["body"])
    d.rectangle([6, 2, 10, 3], fill=C["visor"])
    if facing < 0:
        small = small.transpose(Image.FLIP_LEFT_RIGHT)
    if gravity < 0:
        small = small.transpose(Image.FLIP_TOP_BOTTOM)
    big = small.resize((round(w), round(h)), Image.NEAREST)
    img.paste(big, (round(x), round(y)), big)


def draw(rec, L, frame):
    img = Image.new("RGB", (1280, 800), C["sky"])
    d = ImageDraw.Draw(img)
    g = L["grid"]
    for y, row in enumerate(g):
        for x, ch in enumerate(row):
            px, py = x * T, HUD + y * T
            if ch == "#":
                d.rectangle([px, py, px + T - 1, py + T - 1], fill=C["wall"])
                if not solid(g, x, y - 1):
                    d.rectangle([px, py, px + T - 1, py + 4], fill=C["edge"])
                if not solid(g, x, y + 1):
                    d.rectangle([px, py + T - 5, px + T - 1, py + T - 1], fill=C["edge"])
            elif ch == "^":
                up = solid(g, x, y + 1) or not solid(g, x, y - 1)
                for k in range(2):
                    x0 = px + k * T / 2
                    pts = ([(x0 + 2, py + T), (x0 + T / 4, py + 8), (x0 + T / 2 - 2, py + T)] if up else
                           [(x0 + 2, py), (x0 + T / 4, py + T - 8), (x0 + T / 2 - 2, py)])
                    d.polygon(pts, fill=C["spike"])
            elif ch == "D":
                d.rectangle([px, py, px + T - 1, py + T - 1], fill=C["dropFill"], outline=C["dropEdge"], width=3)
    x, y, grav, facing, carrying, mask, _ev = L["frames"][frame]
    k = T / rec["sub_units_per_tile"]
    for i, (pxl, pyl) in enumerate(L["parcels"]):
        if mask & (1 << i):
            dx, dy = L["drops"][i % len(L["drops"])]
            parcel(d, dx * T + T / 2, HUD + dy * T + T / 2, faded=True)
        elif carrying != i:
            parcel(d, pxl * T + T / 2, HUD + pyl * T + T / 2)
    w, h = rec["body"][0] * k, rec["body"][1] * k
    px, py = x * k, HUD + y * k
    courier(img, px, py, w, h, grav, facing)
    if carrying >= 0:
        parcel(d, px + w / 2, py + h / 2 - grav * 0.7 * T)
    d.rectangle([0, 0, 1279, HUD - 1], fill=C["top"])
    delivered = sum(1 for i in range(len(L["parcels"])) if mask & (1 << i))
    t = (frame + 1) / rec["steps_per_second"]
    d.text((16, 14), f"{L['name']}   time {t:.2f} s / par {L['par']} s   parcels {delivered}/{len(L['parcels'])}",
           font=font(26, True), fill=C["body"])
    d.text((16, 48), f"Drawn from the recording of a real run ({rec['recorded_at'][:10]}), step {frame + 1} of "
           f"{len(L['frames'])}. Not a Unity screenshot.", font=font(20), fill=C["note"])
    return img


def main():
    rec = json.loads((ROOT / "site" / "data" / "recording.json").read_text())
    out = ROOT / "shots"
    out.mkdir(exist_ok=True)
    (ROOT / "site" / "shots").mkdir(exist_ok=True)
    for name, li, where in SHOTS:
        L = rec["levels"][li]
        n = len(L["frames"])
        if where == "end":
            f = n - 1
        elif where is None:  # first step where gravity points up and the courier stands on a ceiling for a while
            f = next(i for i in range(n // 3, n) if L["frames"][i][2] < 0 and L["frames"][i - 1][1] == L["frames"][i][1])
        else:
            f = int(n * where)
        img = draw(rec, L, f)
        img.save(out / name)
        shutil.copy(out / name, ROOT / "site" / "shots" / name)
        print(f"{name}: level {li + 1} ({L['name']}), step {f + 1} of {n}")


if __name__ == "__main__":
    main()
