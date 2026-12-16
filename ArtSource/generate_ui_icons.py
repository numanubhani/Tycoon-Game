"""
Business Empire - HUD icons (procedural): coin, calendar, cart, and a rounded 9-slice panel.
Run: python3 generate_ui_icons.py <output folder>   (-> Assets/_Project/Resources/UI/Icons)
Drawn at 4x and scaled down for smooth edges.
"""
import os, sys
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)
S = 4  # supersampling
BOLD = "/usr/share/fonts/truetype/google-fonts/Poppins-Bold.ttf"


def finish(img, size, name):
    img.resize((size, size), Image.LANCZOS).save(os.path.join(OUT, name + ".png"))
    print(name)


def coin(size=128):
    n = size * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    m = n * 0.04
    d.ellipse([m, m + n * 0.03, n - m, n - m + n * 0.03 - n * 0.03], fill=(196, 128, 18, 255))      # dark rim / edge
    d.ellipse([m, m, n - m, n - m - n * 0.05], fill=(240, 176, 34, 255))                               # body
    i = n * 0.14
    d.ellipse([i, i, n - i, n - i - n * 0.05], fill=(255, 205, 64, 255), outline=(214, 146, 20, 255), width=int(n * 0.03))
    d.ellipse([n * 0.24, n * 0.2, n * 0.45, n * 0.36], fill=(255, 236, 150, 200))                      # shine
    f = ImageFont.truetype(BOLD, int(n * 0.5))
    tw = d.textlength("$", font=f)
    d.text(((n - tw) / 2, n * 0.14), "$", font=f, fill=(176, 104, 10, 255))
    finish(img, size, "Coin")


def calendar(size=128):
    n = size * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r = int(n * 0.12)
    d.rounded_rectangle([n * 0.08, n * 0.14, n * 0.92, n * 0.94], r, fill=(245, 247, 250, 255))
    d.rounded_rectangle([n * 0.08, n * 0.14, n * 0.92, n * 0.42], r, fill=(232, 72, 72, 255))
    d.rectangle([n * 0.08, n * 0.3, n * 0.92, n * 0.42], fill=(232, 72, 72, 255))
    for x in (0.3, 0.7):                                                                                  # binder rings
        d.rounded_rectangle([n * (x - 0.05), n * 0.04, n * (x + 0.05), n * 0.24], int(n * 0.04), fill=(90, 96, 110, 255))
    for row in range(3):                                                                                  # date grid
        for col in range(4):
            x0 = n * (0.18 + col * 0.18); y0 = n * (0.5 + row * 0.14)
            colour = (232, 72, 72, 255) if (row, col) == (1, 2) else (150, 158, 172, 255)
            d.rounded_rectangle([x0, y0, x0 + n * 0.11, y0 + n * 0.09], int(n * 0.02), fill=colour)
    finish(img, size, "Calendar")


def cart(size=128):
    n = size * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    w = int(n * 0.07)
    white = (255, 255, 255, 255)
    d.line([(n * 0.06, n * 0.18), (n * 0.2, n * 0.18), (n * 0.32, n * 0.66), (n * 0.82, n * 0.66)], fill=white, width=w, joint="curve")
    d.polygon([(n * 0.24, n * 0.28), (n * 0.92, n * 0.28), (n * 0.84, n * 0.56), (n * 0.31, n * 0.56)], fill=white)
    for x in (0.38, 0.76):
        d.ellipse([n * (x - 0.07), n * 0.74, n * (x + 0.07), n * 0.88], fill=white)
    finish(img, size, "Cart")


def missions(size=128):
    """Clipboard with a tick: the Missions button."""
    n = size * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([n * 0.16, n * 0.12, n * 0.84, n * 0.95], int(n * 0.08), fill=(214, 150, 70, 255))
    d.rounded_rectangle([n * 0.24, n * 0.2, n * 0.76, n * 0.88], int(n * 0.04), fill=(250, 250, 252, 255))
    d.rounded_rectangle([n * 0.36, n * 0.05, n * 0.64, n * 0.2], int(n * 0.05), fill=(110, 116, 130, 255))
    for k in range(3):
        y = n * (0.36 + k * 0.16)
        d.line([(n * 0.31, y), (n * 0.38, y + n * 0.05), (n * 0.47, y - n * 0.05)], fill=(60, 190, 90, 255), width=int(n * 0.035), joint="curve")
        d.rounded_rectangle([n * 0.52, y - n * 0.02, n * 0.7, y + n * 0.025], int(n * 0.02), fill=(150, 158, 172, 255))
    finish(img, size, "Missions")


def rounded(size=64, radius=18):
    n = size * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    ImageDraw.Draw(img).rounded_rectangle([0, 0, n - 1, n - 1], radius * S, fill=(255, 255, 255, 255))
    finish(img, size, "Rounded")


if __name__ == "__main__":
    coin(); calendar(); cart(); missions(); rounded()
