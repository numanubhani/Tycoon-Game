"""
Business Empire - store textures (all procedural, no downloaded images).
Run:  python3 generate_store_textures.py <output folder>
Every texture tiles seamlessly (noise is made periodic with FFT filtering).
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(42)


def periodic_noise(n, scale, seed=0):
    """Tileable smooth noise in 0..1: white noise low-passed in frequency space."""
    r = np.random.default_rng(seed)
    w = r.standard_normal((n, n))
    f = np.fft.fftfreq(n)
    fx, fy = np.meshgrid(f, f)
    k = np.sqrt(fx ** 2 + fy ** 2) * n
    spec = np.fft.fft2(w) * np.exp(-(k / scale) ** 2)
    x = np.real(np.fft.ifft2(spec))
    x -= x.min(); x /= x.max()
    return x


def save(name, arr):
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    img.save(os.path.join(OUT, name + ".png"))
    print(name, img.size)


def colour(rgb, n):
    return np.ones((n, n, 3)) * np.array(rgb, dtype=float)


# ---------- floor: 2 x 2 tiles of 60 cm (texture = 1.2 m) ----------
def floor_tiles(n=1024):
    base = colour((236, 228, 214), n)
    mottle = periodic_noise(n, 40, 1)[..., None] - 0.5
    fine = periodic_noise(n, 300, 2)[..., None] - 0.5
    img = base + mottle * 18 + fine * 8
    half = n // 2
    for ty in range(2):
        for tx in range(2):
            tint = rng.uniform(-6, 6)
            img[ty * half:(ty + 1) * half, tx * half:(tx + 1) * half] += tint
    g = 5  # grout half-width in px
    grout = np.array((196, 186, 170), dtype=float)
    for p in (0, half):
        for a in range(-g, g):
            img[(p + a) % n, :] = grout
            img[:, (p + a) % n] = grout
    # soft bevel next to the grout
    for p in (0, half):
        for a, d in ((g, -10), (g + 1, -5), (-g - 1, 6), (-g - 2, 3)):
            img[(p + a) % n, :] += d
            img[:, (p + a) % n] += d
    save("T_Store_FloorTile", img)


# ---------- wood planks (vertical boards, texture = 1.2 m) ----------
def streak_noise(n, along, across, seed):
    """Tileable noise stretched along Y: long thin streaks like wood grain."""
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(n) * n
    fx, fy = np.meshgrid(f, f)
    spec = np.fft.fft2(r.standard_normal((n, n))) * np.exp(-(fy / along) ** 2 - (fx / across) ** 2)
    x = np.real(np.fft.ifft2(spec))
    x -= x.min(); x /= x.max()
    return x


def wood(name, rgb, n=1024, planks=8, seed=3, contrast=1.0):
    img = colour(rgb, n)
    w = n // planks
    grain = streak_noise(n, 3, 90, seed) * 0.65 + streak_noise(n, 8, 300, seed + 1) * 0.35
    knots = periodic_noise(n, 25, seed + 2)
    out = img + ((grain - 0.5) * 46 * contrast + (knots - 0.5) * 14)[..., None]
    for p in range(planks):
        out[:, p * w:(p + 1) * w] += np.random.default_rng(seed + p).uniform(-12, 12)
        out[:, p * w:p * w + 3] -= 30  # board gap
        out[:, p * w + 3:p * w + 5] += 8   # light edge
    save(name, out)


# ---------- plaster ----------
def plaster(n=512):
    img = colour((238, 232, 222), n)
    img += (periodic_noise(n, 30, 5)[..., None] - 0.5) * 10 + (periodic_noise(n, 200, 6)[..., None] - 0.5) * 6
    save("T_Store_Plaster", img)


# ---------- ceiling tiles 60 cm (texture = 1.2 m) ----------
def ceiling(n=512):
    img = colour((242, 241, 238), n) + (periodic_noise(n, 120, 7)[..., None] - 0.5) * 8
    half = n // 2
    for p in (0, half):
        for a in range(-2, 2):
            img[(p + a) % n, :] = (200, 200, 198)
            img[:, (p + a) % n] = (200, 200, 198)
    save("T_Store_Ceiling", img)


# ---------- metal (racks, fridge trim) ----------
def metal(n=256):
    img = colour((170, 174, 180), n)
    brushed = periodic_noise(n, 3, 8)
    img += (np.repeat(brushed[:, :1], n, axis=1)[..., None] - 0.5) * 30
    save("T_Store_Metal", img)


# ---------- product packaging atlas: 8 x 8 labels ----------
CATEGORY_PALETTES = [  # one atlas row per category (8 designs each)
    ("Produce",      [(222, 60, 50), (250, 170, 40), (120, 190, 60), (245, 210, 60), (150, 60, 140), (240, 120, 50), (90, 160, 70), (210, 40, 70)]),
    ("Bakery",       [(214, 160, 90), (196, 120, 60), (240, 214, 160), (160, 100, 60), (230, 190, 120), (200, 80, 60), (250, 230, 190), (180, 130, 80)]),
    ("Dairy",        [(240, 244, 250), (90, 150, 220), (250, 235, 120), (120, 190, 240), (235, 240, 245), (60, 110, 200), (250, 200, 80), (200, 225, 250)]),
    ("Drinks",       [(220, 40, 40), (40, 120, 220), (250, 160, 30), (60, 180, 90), (30, 30, 40), (240, 220, 60), (150, 60, 200), (40, 190, 200)]),
    ("Snacks",       [(240, 70, 50), (250, 190, 30), (60, 140, 230), (230, 60, 140), (80, 190, 80), (250, 120, 30), (130, 80, 200), (40, 170, 180)]),
    ("Sweets",       [(240, 110, 170), (150, 80, 200), (250, 200, 60), (90, 50, 30), (240, 70, 90), (120, 200, 230), (250, 150, 200), (200, 60, 120)]),
    ("Pantry",       [(200, 50, 40), (90, 140, 60), (220, 170, 90), (120, 120, 60), (240, 230, 210), (180, 90, 40), (60, 90, 150), (230, 200, 60)]),
    ("Household",    [(40, 140, 220), (60, 190, 120), (250, 250, 250), (240, 120, 40), (120, 80, 200), (40, 180, 200), (230, 60, 60), (250, 210, 50)]),
    ("PersonalCare", [(250, 200, 220), (180, 220, 250), (210, 240, 220), (250, 240, 200), (200, 180, 240), (240, 160, 170), (160, 220, 210), (250, 250, 250)]),
]


def atlas(n=2048, cells=8, rows=9):
    """8 designs per category, one row per category in ProductCategory order (9 rows)."""
    c = n // cells
    ch = n // rows   # cell height (cells are a bit wider than tall)
    img = Image.new("RGB", (n, n), (255, 255, 255))
    font_path = "/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf"
    try:
        font = ImageFont.truetype(font_path, int(c * 0.17))
        small = ImageFont.truetype(font_path, int(c * 0.09))
    except OSError:
        font = small = ImageFont.load_default()
    words = ["FRESH", "YUMMY", "CRISP", "PURE", "BEST", "ZEST", "MAXI", "SOFT", "GOLD", "JOLLY", "COOL", "TOP"]
    r = np.random.default_rng(11)
    for row, (cat, pal) in enumerate(CATEGORY_PALETTES):
        for col in range(cells):
            cell = Image.new("RGB", (c, c))
            d = ImageDraw.Draw(cell)
            x0, y0 = 0, 0
            base = pal[col]
            accent = pal[(col + 3) % cells]
            dark = tuple(int(v * 0.45) for v in base)
            d.rectangle([x0, y0, x0 + c, y0 + c], fill=base)
            if cat == "Produce":   # fruit / veg pile seen from the top: lots of round shapes
                for _ in range(26):
                    rr = int(c * r.uniform(0.09, 0.14))
                    cx, cy = x0 + int(r.uniform(rr, c - rr)), y0 + int(r.uniform(rr, c - rr))
                    shade = tuple(int(min(255, v * r.uniform(0.8, 1.15))) for v in base)
                    d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=shade, outline=dark, width=3)
                    d.ellipse([cx - rr // 3, cy - rr // 2, cx, cy - rr // 5], fill=tuple(min(255, v + 60) for v in shade))
                img.paste(cell.resize((c, ch)), (col * c, row * ch))
                continue
            # packaging: band + logo circle + brand word + small text lines
            d.rectangle([x0, y0 + int(c * 0.55), x0 + c, y0 + int(c * 0.78)], fill=accent)
            d.ellipse([x0 + int(c * 0.25), y0 + int(c * 0.12), x0 + int(c * 0.75), y0 + int(c * 0.52)], fill=(255, 255, 255), outline=dark, width=6)
            d.ellipse([x0 + int(c * 0.33), y0 + int(c * 0.2), x0 + int(c * 0.67), y0 + int(c * 0.44)], fill=accent)
            word = words[(row * 3 + col) % len(words)]
            tw = d.textlength(word, font=font)
            d.text((x0 + (c - tw) / 2, y0 + int(c * 0.57)), word, font=font, fill=(255, 255, 255), stroke_width=3, stroke_fill=dark)
            for k in range(3):
                yy = y0 + int(c * (0.83 + k * 0.05))
                d.rectangle([x0 + int(c * 0.15), yy, x0 + int(c * (0.85 - 0.15 * k)), yy + int(c * 0.02)], fill=dark)
            d.rectangle([x0, y0, x0 + c - 1, y0 + c - 1], outline=dark, width=4)
            img.paste(cell.resize((c, ch)), (col * c, row * ch))
    img.save(os.path.join(OUT, "T_Store_Products.png"))
    print("T_Store_Products", img.size)


# ---------- store sign (emissive) ----------
def sign(w=2048, h=448):
    img = Image.new("RGB", (w, h), (18, 20, 26))
    d = ImageDraw.Draw(img)
    fb = "/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf"
    big = ImageFont.truetype(fb, 190)
    mid = ImageFont.truetype(fb, 120)
    t1, t2 = "BUSINESS", "EMPIRE"
    w1 = d.textlength(t1, font=big)
    d.text(((w - w1) / 2 - 170, 10), t1, font=big, fill=(255, 255, 255))
    w2 = d.textlength(t2, font=mid)
    d.text(((w - w1) / 2 - 170 + (w1 - w2) / 2, 235), t2, font=mid, fill=(255, 200, 40))
    # little rising bar chart logo on the right
    bx = int((w + w1) / 2 - 110)
    for i, bh in enumerate((90, 150, 220, 300)):
        d.rectangle([bx + i * 70, 390 - bh, bx + i * 70 + 50, 390], fill=(255, 200, 40))
    d.line([bx - 10, 300, bx + 90, 230, bx + 160, 250, bx + 280, 90], fill=(255, 255, 255), width=22)
    d.polygon([(bx + 300, 60), (bx + 250, 80), (bx + 295, 120)], fill=(255, 255, 255))
    img.save(os.path.join(OUT, "T_Store_Sign.png"))
    # emission mask: only the letters / logo glow
    arr = np.asarray(img).astype(float)
    glow = np.where(arr.max(axis=2, keepdims=True) > 60, arr, 0)
    Image.fromarray(glow.astype(np.uint8)).save(os.path.join(OUT, "T_Store_Sign_Emission.png"))
    print("T_Store_Sign", img.size)


# ---------- neon signs (RGBA: letters only, transparent background, for alpha-clip + emission) ----------
def neon(name, text, colour, w=2048, h=512, size=300, tube=16):
    from PIL import ImageFilter
    font = ImageFont.truetype("/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf", size)
    mask = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(mask)
    tw = d.textlength(text, font=font)
    bbox = d.textbbox((0, 0), text, font=font)
    y = (h - (bbox[3] - bbox[1])) / 2 - bbox[1]
    d.text(((w - tw) / 2, y), text, font=font, fill=255, stroke_width=tube, stroke_fill=255)
    inner = Image.new("L", (w, h), 0)
    ImageDraw.Draw(inner).text(((w - tw) / 2, y), text, font=font, fill=255)
    # neon look: coloured tube outline, bright near-white core in the middle of the letters
    core = inner.filter(ImageFilter.MinFilter(9))
    rgb = Image.new("RGB", (w, h), colour)
    white = Image.new("RGB", (w, h), tuple(min(255, c + 150) for c in colour))
    rgb.paste(white, (0, 0), core)
    img = rgb.convert("RGBA")
    img.putalpha(mask)
    img.save(os.path.join(OUT, name + ".png"))
    print(name)


def awning(n=512, stripes=8):
    img = Image.new("RGB", (n, n), (255, 255, 255))
    d = ImageDraw.Draw(img)
    w = n // stripes
    for i in range(0, stripes, 2):
        d.rectangle([i * w, 0, (i + 1) * w - 1, n], fill=(206, 40, 46))
    arr = np.asarray(img).astype(float)
    arr += (periodic_noise(n, 60, 9)[..., None] - 0.5) * 14
    save("T_Store_Awning", arr)


def poster(w=768, h=1024):
    img = Image.new("RGB", (w, h), (250, 204, 40))
    d = ImageDraw.Draw(img)
    fb = "/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf"
    d.rectangle([0, 0, w, 210], fill=(214, 40, 48))
    f1 = ImageFont.truetype(fb, 120)
    t = "DAILY"; d.text(((w - d.textlength(t, font=f1)) / 2, 30), t, font=f1, fill=(255, 255, 255))
    f2 = ImageFont.truetype(fb, 150)
    t = "DEALS"; d.text(((w - d.textlength(t, font=f2)) / 2, 230), t, font=f2, fill=(214, 40, 48))
    d.ellipse([w * 0.2, 470, w * 0.8, 470 + w * 0.6], fill=(214, 40, 48))
    f3 = ImageFont.truetype(fb, 170)
    t = "-20%"; d.text(((w - d.textlength(t, font=f3)) / 2, 520), t, font=f3, fill=(255, 255, 255))
    f4 = ImageFont.truetype(fb, 54)
    t = "on fresh fruit & snacks"; d.text(((w - d.textlength(t, font=f4)) / 2, 940), t, font=f4, fill=(60, 40, 20))
    d.rectangle([0, 0, w - 1, h - 1], outline=(60, 40, 20), width=10)
    img.save(os.path.join(OUT, "T_Store_Poster.png"))
    print("T_Store_Poster")


if __name__ == "__main__":
    floor_tiles()
    wood("T_Store_WoodLight", (196, 146, 96), seed=3)
    wood("T_Store_WoodDark", (92, 62, 42), seed=20, contrast=0.8)
    plaster()
    ceiling()
    metal()
    atlas()
    sign()
    neon("T_Store_NeonSuperMart", "SUPER MART", (255, 46, 160))
    neon("T_Store_NeonOpen", "OPEN", (40, 255, 120), w=1024, h=384, size=230, tube=14)
    awning()
    poster()
