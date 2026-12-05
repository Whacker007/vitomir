# The sample's button pictures, drawn from nothing: a parchment tile in a dark frame, as the status bar's own buttons are, with a
# steel glyph. Drawn eight times over and brought down, so the edges are smooth.
#
#   python draw_pictures.py Data/ui/Materials        (needs Pillow: pip install pillow)
import sys
from PIL import Image, ImageDraw
W, H, S = 22, 28, 8
def tile(pressed):
    im = Image.new('RGBA', (W*S, H*S), (0, 0, 0, 255))
    d = ImageDraw.Draw(im)
    face = (150, 136, 98) if pressed else (186, 172, 128)
    d.rectangle([2*S, 2*S, (W-2)*S-1, (H-2)*S-1], fill=(52, 47, 33))
    d.rectangle([int(2.6*S), int(2.6*S), int((W-2.6)*S)-1, int((H-2.6)*S)-1], fill=face)
    # a soft light along the top and left, a shade along the bottom and right (reversed when held)
    lite, dark = ((120, 110, 80), (220, 208, 165)) if pressed else ((220, 208, 165), (120, 110, 80))
    d.line([int(2.6*S), int(2.6*S), int((W-2.6)*S), int(2.6*S)], fill=lite, width=S//2)
    d.line([int(2.6*S), int(2.6*S), int(2.6*S), int((H-2.6)*S)], fill=lite, width=S//2)
    d.line([int(2.6*S), int((H-2.6)*S)-2, int((W-2.6)*S), int((H-2.6)*S)-2], fill=dark, width=S//2)
    d.line([int((W-2.6)*S)-2, int(2.6*S), int((W-2.6)*S)-2, int((H-2.6)*S)], fill=dark, width=S//2)
    return im, d
def steel(d, poly, off):
    poly = [(x*S+off, y*S+off) for x, y in poly]
    d.polygon(poly, fill=(30, 28, 26))
    inner = [(x, y) for x, y in poly]
    cx = sum(x for x, _ in inner)/len(inner); cy = sum(y for _, y in inner)/len(inner)
    shrink = [(cx+(x-cx)*0.82, cy+(y-cy)*0.82) for x, y in inner]
    d.polygon(shrink, fill=(168, 160, 158))
def advance(pressed):
    im, d = tile(pressed); off = S if pressed else 0
    for i, top in enumerate((6.0, 11.0, 16.0)):   # three chevrons rising
        steel(d, [(11, top), (17.5, top+5.5), (15.5, top+7.5), (11, top+3.5), (6.5, top+7.5), (4.5, top+5.5)], off)
    return im
def vault(pressed):
    im, d = tile(pressed); off = S if pressed else 0
    steel(d, [(5, 12), (6, 9), (8, 8), (14, 8), (16, 9), (17, 12)], off)        # the lid
    steel(d, [(5, 13), (17, 13), (17, 21), (5, 21)], off)                        # the chest
    d.rectangle([9.8*S+off, 12*S+off, 12.2*S+off, 15.5*S+off], fill=(30, 28, 26))   # the lock
    d.rectangle([10.4*S+off, 12.6*S+off, 11.6*S+off, 14.9*S+off], fill=(200, 170, 90))
    return im
out = sys.argv[1]
for name, f in (("sbxAdvance", advance), ("sbxVault", vault)):
    for pressed in (False, True):
        small = f(pressed).resize((W, H), Image.LANCZOS)
        small.save(f"{out}/{name}{'Down' if pressed else ''}.tga")
