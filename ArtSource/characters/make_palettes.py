"""
Business Empire - character colour palettes (outfits / skin / hair) for the stylised characters.
Run: python3 make_palettes.py <output folder>
Each palette is a 128 x 64 PNG: 8 x 4 cells of 16 px, same layout as CELLS in make_characters.py.
One mesh + a different palette = a different person (T-shirt, blazer, uniform, safety vest ...).
"""
import os, sys
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)

CELLS = ["skin", "hair", "brow", "eyeWhite", "pupil", "mouth", "torsoFront", "torsoBody",
         "upperArm", "forearm", "thigh", "shin", "shoes", "sole", "belt", "badge",
         "accent", "hat", "hat2", "lips", "spare1", "spare2", "spare3", "spare4",
         "spare5", "spare6", "spare7", "spare8", "spare9", "spare10", "spare11", "spare12"]
COLS, ROWS, PX = 8, 4, 16

SKIN = {"light": (246, 214, 190), "tan": (236, 186, 150), "brown": (196, 140, 100), "dark": (128, 86, 60)}
HAIR = {"black": (34, 28, 26), "brown": (92, 58, 36), "blonde": (226, 186, 108), "red": (170, 74, 40), "grey": (150, 150, 155)}
WHITE, BLACK = (245, 245, 245), (30, 30, 34)


def outfit(skin, hair, top, sleeves="short", front=None, arm=None, legs=(52, 70, 110), shin=None, shoes=WHITE,
           belt=(40, 32, 28), badge=None, accent=(240, 190, 60), hat=(40, 60, 100), hat2=(25, 25, 30)):
    s, h = SKIN[skin], HAIR[hair]
    arm = arm or top
    return {
        "skin": s, "hair": h, "brow": tuple(int(c * 0.75) for c in h),
        "eyeWhite": (250, 250, 250), "pupil": (30, 24, 22), "mouth": (150, 60, 60), "lips": (200, 110, 110),
        "torsoFront": front or top, "torsoBody": top, "upperArm": arm,
        "forearm": s if sleeves == "short" else arm,
        "thigh": legs, "shin": shin or legs, "shoes": shoes, "sole": (60, 60, 66), "belt": belt,
        "badge": badge or top, "accent": accent, "hat": hat, "hat2": hat2,
    }


VARIANTS = {
    # ---- you
    "Owner":        outfit("tan", "black", top=(32, 44, 78), sleeves="long", front=WHITE, legs=(40, 44, 58), shoes=WHITE,
                           hat2=(20, 24, 36), belt=(90, 60, 40)),
    # ---- staff uniforms
    "Cashier":      outfit("light", "brown", top=(20, 150, 140), badge=WHITE, legs=(40, 44, 58), shoes=BLACK),
    "Cashier_F":    outfit("brown", "black", top=(20, 150, 140), badge=WHITE, legs=(40, 44, 58), shoes=BLACK),
    "Assistant":    outfit("dark", "black", top=(46, 110, 200), badge=WHITE, legs=(40, 44, 58), shoes=BLACK),
    "Loader":       outfit("tan", "brown", top=(255, 120, 20), front=(255, 120, 20), arm=(120, 120, 126), legs=(52, 70, 110),
                           badge=(220, 220, 225), shoes=(90, 70, 50), hat=(255, 120, 20), hat2=(60, 60, 60)),
    "Cleaner":      outfit("brown", "grey", top=(120, 170, 80), badge=WHITE, legs=(60, 80, 60), shoes=BLACK),
    "Guard":        outfit("dark", "black", top=(28, 40, 70), sleeves="long", badge=(240, 190, 60), legs=(28, 40, 70), shoes=BLACK,
                           hat=(28, 40, 70), hat2=(15, 18, 24)),
    "Manager":      outfit("light", "blonde", top=(110, 30, 40), sleeves="long", front=WHITE, legs=(40, 40, 44), shoes=BLACK, badge=(240, 190, 60)),
    "Chef":         outfit("tan", "black", top=WHITE, sleeves="long", legs=(40, 40, 44), shoes=BLACK, accent=(40, 40, 44), hat=WHITE),
    "Waiter":       outfit("light", "brown", top=BLACK, sleeves="long", front=WHITE, arm=WHITE, legs=BLACK, shoes=BLACK, badge=BLACK),
    "Waiter_F":     outfit("tan", "red", top=BLACK, sleeves="long", front=WHITE, arm=WHITE, legs=BLACK, shoes=BLACK, badge=BLACK),
    # ---- customers
    "Customer_01":  outfit("light", "blonde", top=(230, 70, 70), legs=(52, 70, 110)),
    "Customer_02":  outfit("dark", "black", top=(250, 200, 60), legs=(60, 60, 66), shoes=(240, 90, 60)),
    "Customer_03":  outfit("tan", "brown", top=(90, 180, 110), sleeves="long", legs=(190, 170, 140), shoes=(110, 80, 60)),
    "Customer_04":  outfit("brown", "black", top=(150, 90, 200), legs=(52, 70, 110), shoes=WHITE),
    "Customer_05":  outfit("light", "red", top=(240, 140, 180), legs=(240, 240, 240), shin=SKIN["light"], shoes=(240, 140, 180)),
    "Customer_06":  outfit("dark", "grey", top=(60, 120, 90), sleeves="long", front=(230, 220, 200), legs=(80, 70, 60), shoes=BLACK),
    "Customer_07":  outfit("tan", "black", top=(255, 170, 60), legs=(40, 44, 58), shin=SKIN["tan"], shoes=WHITE, hat=(230, 60, 60)),
    "Customer_08":  outfit("light", "brown", top=(70, 160, 230), sleeves="long", legs=(52, 70, 110), shoes=(250, 210, 60), hat=(40, 40, 44)),
    "Customer_09":  outfit("brown", "blonde", top=(250, 250, 250), front=(220, 60, 60), legs=(60, 60, 66), shoes=(220, 60, 60)),
    "Customer_10":  outfit("dark", "black", top=(200, 60, 90), sleeves="long", legs=(30, 30, 36), shoes=WHITE, hat=(250, 200, 60)),
    "Thief":        outfit("light", "black", top=(40, 40, 46), sleeves="long", legs=(30, 30, 36), shoes=BLACK, hat=(30, 30, 34)),
}
VARIANTS["Default"] = VARIANTS["Customer_04"]


def write(name, colors):
    img = Image.new("RGB", (COLS * PX, ROWS * PX), (255, 0, 255))
    for i, cname in enumerate(CELLS):
        if cname not in colors: continue
        c, r = i % COLS, i // COLS
        img.paste(Image.new("RGB", (PX, PX), colors[cname]), (c * PX, r * PX))
    img.save(os.path.join(OUT, f"CharacterPalette_{name}.png"))


if __name__ == "__main__":
    for name, colors in VARIANTS.items():
        write(name, colors)
    print(len(VARIANTS), "palettes")
