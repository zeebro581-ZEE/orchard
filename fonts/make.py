# Cuts static weights out of a variable font (all three used here are SIL OFL 1.1). Usage: make.py <font> <folder> [clock|text|serif|arabic]
import sys
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from fontTools import subset
src = sys.argv[1]; out = sys.argv[2]; stem = sys.argv[3] if len(sys.argv) > 3 else 'clock'
f = TTFont(src); axes = {a.axisTag: (a.minValue, a.defaultValue, a.maxValue) for a in f['fvar'].axes}; print(axes, f.sfntVersion.encode(), len(f.getGlyphOrder()))
lo, hi = axes['wght'][0], axes['wght'][2]
for w in range(100, 1000, 100):
    f = TTFont(src); loc = {'wght': min(hi, max(lo, w))}
    if 'opsz' in axes: loc['opsz'] = axes['opsz'][0 if stem == 'text' else 2]
    if 'slnt' in axes: loc['slnt'] = 0
    f = instantiateVariableFont(f, loc); f.flavor = None
    o = subset.Options(); o.layout_features = ['kern', 'case', 'init', 'medi', 'fina', 'isol', 'rlig', 'lnum', 'mark', 'ccmp']; o.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
    s = subset.Subsetter(o); s.populate(unicodes=list(range(32, 127)) + list(range(0xA0, 0x180)) + [0x2013, 0x2019, 0x2022, 0x2026, 0xB0] + list(range(0x660, 0x66A)) + ([] if stem != 'arabic' else list(range(0x600, 0x6FF)))); s.subset(f)
    for n in f['name'].names:
        if n.nameID in (1, 4): n.string = 'Scenery %s %d' % (stem.capitalize(), w)
        if n.nameID == 2: n.string = 'Regular'
        if n.nameID == 6: n.string = 'Scenery%s-%d' % (stem.capitalize(), w)
    for i in (16, 17): f['name'].removeNames(nameID=i)
    f['OS/2'].fsSelection = 0x40; f['head'].macStyle = 0
    f.save('%s/%s-%d.ttf' % (out, stem, w))
