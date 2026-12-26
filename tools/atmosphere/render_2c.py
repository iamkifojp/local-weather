# SPDX-License-Identifier: GPL-3.0-or-later
"""2C pictures. Player views use visible fields only. Diagnostic strips show the whole ledger.

Cloud texture varies with the hour number so shapes differ. It carries no weather information.
"""
import math

from PIL import Image, ImageDraw

from .render_2a import _draw_arrow, _font
from .words_2c import describe

CAUSES = dict(front=(38, 120, 190), monsoon=(20, 150, 120), convection=(230, 140, 40),
              upslope=(130, 100, 180), disturbance=(120, 130, 145))
VISIBLE = ('abs_hour', 'local_solar_hour', 'sun', 'light', 'low', 'heaped', 'depth', 'dark', 'mist', 'seen_mid',
           'seen_high', 'high_toward', 'low_toward', 'cover', 'sign', 'phase', 'mm', 'total_sfc_ms', 'total_sfc_from_deg',
           'total_sfc_u', 'total_sfc_v')


def visible(row):
    return {k: row[k] for k in VISIBLE}


def mix(a, b, t):
    t = min(1, max(0, t))
    return tuple(round(x+(y-x)*t) for x, y in zip(a, b))


def wobble(n):
    return math.sin(n*12.9898)*43758.5453 % 1


def paint_sky(row, w, h):
    """One hour of sky, w by h pixels, drawn at the caller's scale."""
    sun = row['sun']
    day = min(1, max(0, (sun+.08)/.30))
    clear = mix((18, 24, 46), (112, 172, 226), day)
    if -.1 < sun < .18:
        clear = mix(clear, (214, 168, 148), .35*(1-abs(sun-.04)/.14))
    grey = mix((30, 34, 46), (176, 184, 192), day)
    image = Image.new('RGB', (w, h), mix(clear, grey, .75*max(row['cover']-.3, 0)/.7))
    d = ImageDraw.Draw(image, 'RGBA')
    n = int(row['abs_hour'])
    if sun <= .02 and row['cover'] < .5:
        for k in range(int(9*(1-row['cover']*2))):
            x, y = wobble(n*31+k)*w, wobble(n*17+k*7)*h*.7
            d.ellipse((x, y, x+h*.02, y+h*.02), fill=(235, 238, 250, 230))
    if row['seen_high'] >= .35:
        d.rectangle((0, 0, w, h*.62), fill=(236, 240, 246, int(150*row['seen_high'])))
    if row['seen_high'] > .08:
        alpha = int(60+170*row['seen_high'])
        for k in range(2+int(5*row['seen_high'])):
            y = h*(.06+.24*wobble(n*7+k*3))
            x = w*(wobble(n*5+k)-.3)
            d.line((x, y+h*.035, x+w*.9, y), fill=(255, 255, 255, alpha), width=max(1, int(h*.018)))
    if row['seen_mid'] > .05:
        shade = mix((208, 214, 222), (150, 158, 170), row['seen_mid'])
        d.rectangle((0, h*.30, w, h*.55), fill=(*shade, int(225*min(1, row['seen_mid']*1.25))))
    return image


def paint_low(d, rows, x0, w, h, y0):
    """Low cloud as heaps or a layer, over consecutive hours."""
    for i, row in enumerate(rows):
        if row['low'] < .06:
            continue
        n, x = int(row['abs_hour']), x0+i*w
        day = min(1, max(0, (row['sun']+.08)/.30))
        colour = mix(mix((52, 58, 72), (250, 251, 252), day), mix((24, 27, 36), (92, 100, 114), day), row['dark'])
        base = y0+h*.80
        if row['heaped'] >= .5:
            tall = h*(.10+.52*row['depth'])
            count = max(1, round(3*row['low']))
            for k in range(count):
                cx = x+w*((k+.5)/count+.18*(wobble(n+k)-.5))
                half = w*(.16+.34*row['low'])*(.8+.4*wobble(n*3+k))
                d.ellipse((cx-half, base-tall, cx+half, base), fill=(*colour, 255))
                d.ellipse((cx-half*1.25, base-tall*.55, cx+half*1.25, base), fill=(*colour, 255))
            d.rectangle((x+w*.1, base-h*.05, x+w*.9, base), fill=(*mix(colour, (70, 78, 92), .35*day), 255))
        else:
            top = base-h*(.12+.34*row['low'])-h*.05*wobble(n)
            d.ellipse((x-w*.25, top, x+w*1.25, base+h*.02), fill=(*colour, int(255*min(1, .35+row['low']))))
            if row['low'] > .5:
                d.rectangle((x-1, top+h*.12, x+w+1, base), fill=(*colour, 255))


def paint_fall(d, rows, x0, w, h, y0):
    for i, row in enumerate(rows):
        x, n = x0+i*w, int(row['abs_hour'])
        if row['mist'] >= .3:
            d.rectangle((x, y0+h*.84, x+w, y0+h), fill=(222, 226, 230, int(90+140*row['mist'])))
        if row['mm'] <= 0:
            continue
        count = 3 if row['mm'] < 1 else 6 if row['mm'] < 6 else 11
        for k in range(count):
            a, b = x+w*(k+.5)/count, y0+h*(.82+.10*wobble(n+k*5))
            if row['phase'] == 'snow':
                r = h*.018
                d.ellipse((a-r, b-r, a+r, b+r), fill=(255, 255, 255, 255))
            else:
                d.line((a, b-h*.02, a-w*.06, b+h*.08), fill=(40, 92, 190, 255), width=max(1, int(h*.018)))


def player_view(rows, name, path, held=None):
    """Ten days as someone outside would see them, one row for each local day. Shadows off."""
    rows = [visible(r) for r in rows]
    for i, r in enumerate(rows):
        r['held'] = held is not None and bool(held[i]) and r['mm'] > 0
        if r['held']:
            r['mm'] = 0.
    days = []
    for r in rows:
        if not days or r['local_solar_hour'] < days[-1][-1]['local_solar_hour']:
            days.append([])
        days[-1].append(r)
    s, cell, band, left, right, head = 2, 34, 78, 74, 510, 62
    W, H = left+24*cell+right, head+len(days)*(band+22)+16
    image = Image.new('RGB', (W*s, H*s), (244, 242, 236))
    d = ImageDraw.Draw(image, 'RGBA')
    d.text((left*s, 12*s), f'{name}: what you can see from outside', fill=(34, 34, 34), font=_font(19*s))
    d.text((left*s, 38*s), 'Arrows show where the wind blows towards. The yellow line is sunlight. Time runs from midnight to midnight.',
           fill=(92, 92, 92), font=_font(11*s))
    for i, day in enumerate(days):
        y = (head+i*(band+22))*s
        d.text((14*s, y+28*s), f'Day {i+1}', fill=(34, 34, 34), font=_font(14*s))
        start = (left+int(day[0]['local_solar_hour'])*cell)*s
        for k, r in enumerate(day):
            image.paste(paint_sky(r, cell*s, band*s), (start+k*cell*s, y))
        layer = Image.new('RGBA', image.size)
        ld = ImageDraw.Draw(layer)
        paint_low(ld, day, start, cell*s, band*s, y)
        paint_fall(ld, day, start, cell*s, band*s, y)
        end = start+len(day)*cell*s
        box = (start, y, end, y+band*s)
        image.paste(layer.crop(box), box[:2], layer.crop(box))
        for k, r in enumerate(day):
            x = start+k*cell*s
            d.rectangle((x, y+band*s, x+cell*s, y+(band+3)*s), fill=(*mix((70, 70, 76), (250, 206, 70), r['light']), 255))
            hour = int(r['local_solar_hour'])
            if hour % 4 == 2 and r['total_sfc_ms'] >= .7:
                _draw_arrow(d, x+cell*s/2, y+(band+11)*s, r['total_sfc_u'], r['total_sfc_v'],
                            (7+1.6*min(6, r['total_sfc_ms']))*s, (60, 72, 88), width=2*s)
        notes = []
        for label, at in (('Morning', 8), ('Midday', 13), ('Evening', 19)):
            r = next((r for r in day if int(r['local_solar_hour']) == at), None)
            if r:
                t = describe(r, r['held'])
                notes.append((label, t['title'], t['wind']+('. '+t['above'] if t['above'] else '')))
        for k, (label, title, wind) in enumerate(notes):
            x, yy = (left+24*cell+12)*s, y+(2+k*27)*s
            d.text((x, yy), label, fill=(120, 112, 96), font=_font(11*s))
            d.text((x+62*s, yy), title, fill=(34, 34, 34), font=_font(11*s))
            d.text((x+62*s, yy+13*s), wind, fill=(108, 108, 108), font=_font(10*s))
    path.parent.mkdir(parents=True, exist_ok=True)
    image.save(path)


def strip(rows, events, title, path, held=None):
    """Hourly diagnostic: events, pressure, winds, cloud, temperature, precipitation, cause and sign."""
    W, left, right = 1500, 120, 24
    span = W-left-right
    h0, n = rows[0]['abs_hour'], len(rows)
    X = lambda hour: left+(hour-h0)/n*span
    image = Image.new('RGB', (W, 1010), (248, 249, 252))
    d = ImageDraw.Draw(image, 'RGBA')
    small, ink = _font(11), (35, 42, 54)
    d.text((left, 10), title, fill=(22, 26, 34), font=_font(16))
    panels = dict(events=(44, 92), pressure=(104, 194), wind=(206, 366), high=(378, 438), mid=(442, 502),
                  low=(506, 586), light=(598, 638), temperature=(650, 760), fall=(772, 892), sign=(904, 934))
    names = dict(events='Systems and\nfronts', pressure='Surface\npressure\n(relative hPa)', wind='Wind m/s\nsurface\n850 hPa\n250 hPa / 5',
                 high='High cloud', mid='Middle cloud', low='Low cloud\n(dark = deep)', light='Sunlight', temperature='Temperature\n°C',
                 fall='Rain or snow\nmm per hour', sign='Player sign')
    for key, (a, b) in panels.items():
        for i in range(n):
            if rows[i]['sun'] <= .02:
                d.rectangle((X(h0+i), a, X(h0+i+1), b), fill=(226, 230, 240))
        d.rectangle((left, a, left+span, b), outline=(130, 138, 150))
        d.text((8, a+2), names[key], fill=ink, font=small)
    for day in range(int(h0//24), int((h0+n)//24)+1):
        if h0 <= day*24 < h0+n:
            for a, b in panels.values():
                d.line((X(day*24), a, X(day*24), b), fill=(190, 196, 206))
            d.text((X(day*24)+3, 984), f'Day {day%60}', fill=(70, 78, 92), font=small)

    def line(key, values, lo, hi, colour, width=2):
        a, b = panels[key]
        d.line([(X(h0+i+.5), b-4-(v-lo)/max(hi-lo, 1e-9)*(b-a-8)) for i, v in enumerate(values)], fill=colour, width=width)

    def scale(key, lo, hi):
        a, b = panels[key]
        for text, y in ((f'{hi:.0f}', a+1), (f'{lo:.0f}', b-13)):
            d.text((left-6-d.textlength(text, font=small), y), text, fill=(110, 118, 130), font=small)
    pressure = [r['total_p_sfc'] for r in rows]
    line('pressure', pressure, min(pressure)-1, max(pressure)+1, (28, 78, 178))
    scale('pressure', min(pressure)-1, max(pressure)+1)
    top = max(8, max(max(r['total_sfc_ms'], r['total_low_ms'], r['total_upp_ms']/5) for r in rows))
    a, b = panels['wind']
    for key, colour, factor in (('sfc', (28, 65, 128), 1), ('low', (30, 145, 130), 1), ('upp', (142, 82, 185), .2)):
        d.line([(X(h0+i+.5), b-56-r[f'total_{key}_ms']*factor/top*(b-a-62)) for i, r in enumerate(rows)], fill=colour, width=2)
    for i in range(3, n, 6):
        for k, (key, colour) in enumerate((('upp', (142, 82, 185)), ('low', (30, 145, 130)), ('sfc', (28, 65, 128)))):
            _draw_arrow(d, X(h0+i), b-44+k*16, rows[i][f'total_{key}_u'], rows[i][f'total_{key}_v'], 11, colour)
    scale('wind', 0, top)
    for key in ('high', 'mid', 'low'):
        a, b = panels[key]
        for i, r in enumerate(rows):
            x, y = X(h0+i), b-r[key]*(b-a-2)
            shade = mix((150, 176, 208), (52, 62, 82), r['dark']) if key == 'low' else (150, 176, 208)
            if r[key] > .01:
                d.rectangle((x, y, X(h0+i+1), b), fill=shade)
            if key == 'high' and r['high_withheld']:
                d.rectangle((x, a, X(h0+i+1), b), fill=(215, 90, 70, 110))
            if i % 12 == 6:
                t = math.radians(r[key+'_toward'])
                _draw_arrow(d, x, a+10, math.sin(t), math.cos(t), 11, (60, 60, 70))
    if any(r['high_withheld'] for r in rows):
        d.text((left+6, panels['high'][1]-14), 'red = clue withheld, upper wind unreliable here', fill=(150, 40, 25), font=small)
    a, b = panels['light']
    for i, r in enumerate(rows):
        d.rectangle((X(h0+i), b-r['light']*(b-a), X(h0+i+1), b), fill=(244, 196, 60))
    t = [r['temperature_c'] for r in rows]
    base = [r['baseline_c'] for r in rows]
    lo, hi = min(t+base)-1, max(t+base)+1
    line('temperature', base, lo, hi, (170, 176, 186), 1)
    line('temperature', t, lo, hi, (200, 80, 40))
    scale('temperature', lo, hi)
    a, b = panels['fall']
    most = max(2, max(r['mm'] for r in rows))
    for i, r in enumerate(rows):
        blocked = held is not None and held[i]
        if r['mm'] > 0:
            y = b-max(3, r['mm']/most*(b-a-16))
            box = (X(h0+i), y, X(h0+i+1)-1, b)
            if blocked:
                d.rectangle(box, outline=(190, 30, 30))
            else:
                d.rectangle(box, fill=CAUSES[r['cause']])
            if r['phase'] == 'snow':
                d.ellipse((X(h0+i), y-7, X(h0+i)+5, y-2), fill=(90, 130, 200))
        elif r['state'] == 'possible':
            d.line((X(h0+i), b-2, X(h0+i+1), b-2), fill=(210, 170, 90), width=2)
    scale('fall', 0, most)
    x = left+6
    for name, colour in CAUSES.items():
        d.rectangle((x, a+4, x+9, a+13), fill=colour)
        d.text((x+13, a+2), name, fill=ink, font=small)
        x += 26+d.textlength(name, font=small)
    d.text((x+4, a+2), 'dot = snow, tan line = possible but dry' + (', red outline = blocked' if held is not None else ''), fill=ink, font=small)
    a, b = panels['sign']
    labels = ['held' if (held is not None and held[i] and rows[i]['mm'] > 0) else str(rows[i]['sign']) for i in range(n)]
    start = 0
    for i in range(1, n+1):
        if i == n or labels[i] != labels[start]:
            text = labels[start].replace('_', ' ')
            x = X(h0+start)
            d.line((x, a, x, b), fill=(170, 176, 186))
            if d.textlength(text, font=small)+4 < X(h0+i)-x:
                d.text((x+3, a+8), text, fill=ink, font=small)
            start = i
    colours = dict(cold=(18, 150, 190), warm=(210, 48, 48))
    a, b = panels['events']
    shown = [e for e in events if e['clearing_hour'] >= h0 and e['approach_hour'] <= h0+n]
    for k, e in enumerate(shown):
        y = a+4+(k % 2)*21
        x0, x1 = max(left, X(e['approach_hour'])), min(left+span, X(e['clearing_hour']))
        d.rectangle((x0, y, x1, y+17), fill=(52, 118, 200) if e['system_kind'] == 'low' else (212, 142, 34))
        width = d.textlength(e['system_id'], font=small)
        x = x0+3 if x1-x0 > width+6 else x1+3 if x1+width+6 < left+span else x0-width-3
        d.text((x, y+2), e['system_id'], fill=(255, 255, 255) if x == x0+3 else ink, font=small)
        marks = [(e[kind+'_front_hour'], colours[kind]) for kind in colours if e[kind+'_front_hour'] is not None]
        for hour, colour in marks or [(e['crossing_hour'], (120, 130, 145))]:
            if h0 <= hour <= h0+n:
                for p, q in panels.values():
                    d.line((X(hour), p, X(hour), q), fill=colour, width=1)
    d.text((left, 942), 'Vertical lines: red warm front, blue cold front, grey closest approach. Arrows show motion towards. '
           'Shaded hours are night.', fill=(85, 95, 110), font=small)
    d.text((left, 960), f'Hours [{h0:.0f}, {h0+n:.0f})', fill=(85, 95, 110), font=small)
    path.parent.mkdir(parents=True, exist_ok=True)
    image.save(path)
