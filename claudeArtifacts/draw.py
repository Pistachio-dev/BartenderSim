from PIL import Image, ImageDraw, ImageChops
S = 4
N = 256
W = N * S
CREAM = (246, 238, 220, 255)
MILK = (240, 236, 226, 120)

def sc(points):
    return [(x * S, y * S) for x, y in points]

def mirror(right):
    left = [(N - x, y) for x, y in reversed(right)]
    return right + left

def mask_of(poly):
    m = Image.new('L', (W, W), 0)
    ImageDraw.Draw(m).polygon(sc(poly), fill=255)
    return m

def hatch(lean, spacing=11, width=4.2):
    m = Image.new('L', (W, W), 0)
    d = ImageDraw.Draw(m)
    for k in range(-N, 2 * N, spacing):
        d.line([(k * S, 0), ((k + N * lean) * S, N * S)], fill=255, width=int(width * S))
    return m

def outline(img, poly, width):
    d = ImageDraw.Draw(img)
    pts = sc(poly)
    d.line(pts, fill=CREAM, width=int(width * S), joint='curve')
    r = width * S / 2
    for x, y in sc(poly):
        d.ellipse([x - r, y - r, x + r, y + r], fill=CREAM)

def ring(img, cx, cy, r, width=2.2):
    d = ImageDraw.Draw(img)
    d.ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], outline=CREAM, width=int(width * S))

def glass(outer, inner, liquid_y, bubbles, extras=None, lean=1):
    img = Image.new('RGBA', (W, W), (0, 0, 0, 0))
    outer_mask = mask_of(outer)
    top = min(y for x, y in outer) - 2
    inner_mask = mask_of([(inner[0][0], top)] + inner + [(inner[-1][0], top)])
    wall = ImageChops.subtract(outer_mask, inner_mask)
    liquid_band = Image.new('L', (W, W), 0)
    ImageDraw.Draw(liquid_band).rectangle([0, liquid_y * S, W, W], fill=255)
    liquid = ImageChops.multiply(inner_mask, liquid_band)
    img.paste(Image.new('RGBA', (W, W), MILK), (0, 0), liquid)
    img.paste(Image.new('RGBA', (W, W), CREAM), (0, 0), ImageChops.multiply(wall, hatch(lean)))
    if extras:
        extras(img)
    outline(img, outer, 4.5)
    outline(img, inner, 3.2)
    d = ImageDraw.Draw(img)
    for o, i in ((outer[0], inner[0]), (outer[-1], inner[-1])):
        d.line(sc([o, i]), fill=CREAM, width=int(4.5 * S))
    xs = [x for x, y in inner if abs(y - liquid_y) < 200]
    row = [x for x in range(0, W) if liquid.getpixel((x, liquid_y * S + 2)) > 0]
    d = ImageDraw.Draw(img)
    d.line([(row[0], liquid_y * S), (row[-1], liquid_y * S)], fill=CREAM, width=int(3.2 * S))
    for cx, cy, r in bubbles:
        ring(img, cx, cy, r)
    liquid_only = Image.new('RGBA', (W, W), (0, 0, 0, 0))
    liquid_only.paste(Image.new('RGBA', (W, W), (200, 200, 200, 255)), (0, 0), liquid)
    return img.resize((N, N), Image.LANCZOS), liquid_only.resize((N, N), Image.LANCZOS)

def tumbler():
    outer = mirror([(198, 70), (196, 80), (186, 214), (180, 222), (128, 222)])
    inner = mirror([(186, 74), (176, 192), (170, 198), (128, 198)])
    return glass(outer, inner, 104, [(158, 92, 4), (168, 82, 2.6), (150, 80, 2.2)])

def tall():
    outer = mirror([(176, 16), (174, 26), (164, 234), (158, 242), (128, 242)])
    inner = mirror([(164, 20), (155, 214), (150, 220), (128, 220)])
    return glass(outer, inner, 56, [(146, 44, 3.6), (154, 34, 2.4), (138, 32, 2)])

def cocktail():
    outer = mirror([(226, 40), (222, 48), (138, 146), (136, 150), (136, 214), (128, 214)])
    inner = mirror([(210, 44), (128, 138)])
    def foot(img):
        d = ImageDraw.Draw(img)
        d.rounded_rectangle([86 * S, 210 * S, 170 * S, 226 * S], radius=8 * S, fill=CREAM)
        d.rectangle([121 * S, 146 * S, 135 * S, 214 * S], fill=CREAM)
    return glass(outer, inner, 70, [(150, 60, 3.6), (160, 50, 2.4), (142, 48, 2)], foot, lean=0)

for name, make in (('tumbler', tumbler), ('tall_glass', tall), ('cocktail_cup', cocktail)):
    art, liquid = make()
    art.save(f'{name}.png')
    liquid.save(f'{name}_liquid.png')

bg = Image.open('../4.png').convert('RGBA') if False else None
sheet = Image.new('RGBA', (3 * 280, 300), (88, 70, 62, 255))
for k, name in enumerate(('tumbler', 'tall_glass', 'cocktail_cup')):
    sheet.alpha_composite(Image.open(f'{name}.png'), (k * 280 + 12, 22))
sheet.save('preview.png')
