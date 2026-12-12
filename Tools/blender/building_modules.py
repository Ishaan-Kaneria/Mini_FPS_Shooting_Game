"""Shared Blender building modules: mesh accumulator, flat review materials, and the module library (windows, doors,
gates, jali, rails, grilles, sunshades, rolling shutters, furniture and equipment). Blender's Python only.

The KesarBuildingSet copy of the module builders in the bungalow session's kesar_bungalow.py (same shapes, sizes and
material names; that file stays the bungalow's), made importable, with the building set's additions: the rolling
shutter, shop furniture (counter, gaddi, shelving, spice display, sacks, sign board), handcart, bins, solar rack,
bicycle, meter board, pergola and steel canopy. Every module is one mesh in 00_Module_Library, marked as an asset,
and instanced wherever it repeats.
"""
import bpy, math

EPS = 1e-4

BASE_COLOURS = {
    'plaster_ext': '#e9dcc4', 'plaster_int': '#f3ede2', 'plinth': '#b49a78', 'slab_edge': '#d8ccb4', 'floor': '#d7c7a6',
    'floor_wet': '#b9c7c6', 'terrace': '#c99a72', 'stone': '#c8b89a', 'wood': '#7a4e2d', 'wood_light': '#b48a5e',
    'metal': '#3a3f42', 'jali': '#c98a5a', 'fabric': '#6f8f9a', 'fabric_warm': '#b86b4b', 'mattress': '#ece6da',
    'white': '#f4f2ee', 'steel': '#9aa3a6', 'solar': '#22344f', 'tank': '#e8e8e2', 'green': '#8fae6a', 'grass': '#a5b87c',
    'paving': '#cdbfa6', 'porch': '#bfb4a0', 'street': '#6e6c68', 'context': '#d9cfbc', 'foliage': '#5f8a45',
    'trunk': '#6b5139', 'soil': '#8a6a4a', 'car': '#7d8d96', 'yellow': '#d9b53a', 'screen': '#1d2226',
    # building set
    'brick': '#a65f45', 'shutter': '#7f8c86', 'accent': '#2f6f6a', 'jute': '#b99a63', 'spice_red': '#b3412b',
    'spice_yellow': '#d9a520', 'roof_tile': '#a4553a', 'spice_green': '#6c8a3a', 'goods': '#c9b48a', 'sign': '#1f2a2e', 'sign_edge': '#e0a23a',
    'bin_green': '#4f7a4a', 'bin_blue': '#3d5f88', 'pergola': '#5a4636', 'creeper': '#6f9a4f'}


def lin(h):
    h = h.lstrip('#'); c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


class Kit:
    """Materials, collections and the module registry of one Blender file."""

    def __init__(self, COL, palette=None):
        self.COL = COL
        self.MATS, self.MODS = {}, {}
        cols = dict(BASE_COLOURS); cols.update(palette or {})
        self.M = {k: self.mat('M_' + k, lin(v)) for k, v in cols.items()}
        self.M['glass'] = self.mat('M_glass', lin('#9fc4d4'), 0.35)
        self.MC = {k: self.mat('C_' + k, lin(v), {'window': 0.7}.get(k, 1.0)) for k, v in {
            'wall': '#3d6f8f', 'window': '#5aa1c9', 'barrier': '#b0602f', 'door': '#5d9b4d', 'floor': '#d9c27a',
            'stair': '#e0a03a', 'furniture': '#9a8fb4', 'column': '#3d6f8f'}.items()}
        self.MR = {'player': self.mat('R_player_route', lin('#e8621e')), 'npc': self.mat('R_npc_route', lin('#1f6fb2')),
                   'anchor': self.mat('R_anchor', lin('#2a7a5f'))}

    def mat(self, name, rgb, alpha=1.0):
        if name in self.MATS:
            return self.MATS[name]
        m = bpy.data.materials.new(name)
        m.diffuse_color = (*rgb, alpha)
        try:
            m.use_nodes = True
        except Exception:
            pass
        if m.node_tree:
            b = m.node_tree.nodes.get('Principled BSDF')
            if b:
                b.inputs['Base Color'].default_value = (*rgb, 1)
                b.inputs['Roughness'].default_value = 0.8
                if alpha < 1:
                    b.inputs['Alpha'].default_value = alpha
        self.MATS[name] = m
        return m

    def obj(self, name, data, coll, level=None, parent=None, loc=(0, 0, 0), rot=0.0):
        o = bpy.data.objects.new(name, data)
        self.COL[coll].objects.link(o)
        o.location = loc; o.rotation_euler = (0, 0, rot)
        if parent:
            o.parent = parent
        if level:
            o['level'] = level
        return o

    def module(self, name, build):
        if name not in self.MODS:
            g = Geo(); build(g)
            me = g.mesh(name)
            o = self.obj(name, me, '00_Module_Library')
            try:
                o.asset_mark()
            except Exception:
                pass
            self.MODS[name] = me
        return self.MODS[name]

    # ------------------------------------------------------------------ windows, sunshades, doors, gates, shutters
    def window_mod(self, w, h, kind):
        """Origin at the sill centre, along local x, centred in a wall (local y = across the wall)."""
        M = self.M

        def b(g):
            f, d = 0.06, 0.08
            g.box((-w / 2, -d / 2, 0, w / 2, d / 2, f), M['wood_light'])
            g.box((-w / 2, -d / 2, h - f, w / 2, d / 2, h), M['wood_light'])
            g.box((-w / 2, -d / 2, f, -w / 2 + f, d / 2, h - f), M['wood_light'], skip=('top', 'bottom'))
            g.box((w / 2 - f, -d / 2, f, w / 2, d / 2, h - f), M['wood_light'], skip=('top', 'bottom'))
            if kind == 'jali':
                n = max(2, round(w / 0.15))
                for i in range(1, n):
                    x = -w / 2 + i * w / n
                    g.box((x - 0.015, -0.03, f, x + 0.015, 0.03, h - f), M['jali'], skip=('top', 'bottom'))
                for j in range(1, max(2, round(h / 0.3))):
                    z = f + j * (h - 2 * f) / max(2, round(h / 0.3))
                    g.box((-w / 2 + f, -0.025, z - 0.015, w / 2 - f, 0.025, z + 0.015), M['jali'], skip=('-x', '+x'))
            elif kind == 'vent':
                for j in range(1, 4):
                    z = f + j * (h - 2 * f) / 4
                    g.box((-w / 2 + f, -0.03, z - 0.02, w / 2 - f, 0.03, z + 0.02), M['wood_light'], skip=('-x', '+x'))
            else:
                g.face([(-w / 2 + f, 0, f), (w / 2 - f, 0, f), (w / 2 - f, 0, h - f), (-w / 2 + f, 0, h - f)], M['glass'])
                if w > 0.9:
                    g.box((-0.025, -0.03, f, 0.025, 0.03, h - f), M['wood_light'], skip=('top', 'bottom'))
        return self.module(f'MOD_Window_{kind}_{w:.2f}x{h:.2f}', b)

    def chajja_mod(self, w):
        return self.module(f'MOD_Sunshade_{w:.2f}', lambda g: g.box((-w / 2 - 0.15, 0, 0, w / 2 + 0.15, 0.45, 0.08), self.M['plaster_ext']))

    def door_mod(self, w, h, kind, main=False, paint=None):
        """Leaf from the hinge (origin) along local +x, centred on local y; origin at the bottom of the leaf."""
        M = self.M
        wood = M[paint] if paint else M['wood']

        def b(g):
            if kind == 'gate':
                f = 0.05
                g.box((0.02, -0.025, 0, w - 0.02, 0.025, f), M['metal'])
                g.box((0.02, -0.025, h - f, w - 0.02, 0.025, h), M['metal'])
                g.box((0.02, -0.025, f, 0.02 + f, 0.025, h - f), M['metal'], skip=('top', 'bottom'))
                g.box((w - 0.02 - f, -0.025, f, w - 0.02, 0.025, h - f), M['metal'], skip=('top', 'bottom'))
                g.box((0.02, -0.02, 0.9, w - 0.02, 0.02, 0.95), M['metal'], skip=('-x', '+x'))
                n = max(2, math.ceil((w - 0.04) / 0.13))
                for i in range(1, n):
                    xx = 0.02 + i * (w - 0.04) / n
                    g.rod(xx, 0, f, h - f, 0.012, M['metal'], sides=4)
            else:
                g.box((0.01, -0.02, 0, w - 0.01, 0.02, h), wood)
                for sy in (-1, 1):
                    g.box((w - 0.14, min(sy * 0.02, sy * 0.06), 0.95, w - 0.1, max(sy * 0.02, sy * 0.06), 1.1), M['steel'], skip=('+y',) if sy < 0 else ('-y',))
                    if main:
                        for z0, z1 in ((0.25, 0.85), (1.15, h - 0.2)):
                            g.box((0.08, min(sy * 0.02, sy * 0.03), z0, w - 0.08, max(sy * 0.02, sy * 0.03), z1), M['wood_light'], skip=('+y',) if sy < 0 else ('-y',))
        return self.module(f"MOD_{'Gate' if kind == 'gate' else 'Door'}{'_Main' if main else ''}{'_' + paint if paint else ''}_{w:.2f}x{h:.2f}", b)

    def sliding_gate_mod(self, w, h):
        """A solid perforated steel sliding gate (Shoonya-like), origin at its closed-position left end."""
        M = self.M

        def b(g):
            g.box((0, -0.03, 0.05, w, 0.03, h), M['metal'])
            for i in range(1, int(w / 0.25)):
                x = i * 0.25
                g.box((x - 0.04, -0.035, h - 0.5, x + 0.04, 0.035, h - 0.1), M['accent'], skip=('top', 'bottom'))
            for xx in (0.15, w - 0.15):
                g.rod(xx, 0, 0, 0.05, 0.04, M['steel'], sides=6)
        return self.module(f'MOD_Sliding_Gate_{w:.2f}x{h:.2f}', b)

    def shutter_down_mod(self, w, head):
        """A rolling shutter pulled down (a closed shop): drum box, guides and the slatted curtain to the floor."""
        M = self.M

        def b(g):
            g.box((-w / 2 - 0.05, -0.2, head, w / 2 + 0.05, 0.05, head + 0.35), M['shutter'])
            for sx in (-1, 1):
                x = sx * (w / 2 + 0.01)
                g.box((x - 0.04, -0.05, 0, x + 0.04, 0.0, head), M['shutter'], skip=('bottom', 'top'))
            g.box((-w / 2, -0.04, 0, w / 2, -0.02, head), M['shutter'], skip=('bottom', 'top', '-x', '+x'))
            for i in range(1, int(head / 0.3)):
                g.box((-w / 2, -0.05, i * 0.3 - 0.01, w / 2, -0.04, i * 0.3 + 0.01), M['metal'], skip=('bottom', 'top', '-x', '+x', '+y'))
            g.box((-0.15, -0.07, 0.05, 0.15, -0.04, 0.12), M['steel'])       # the padlocked bottom rail
        return self.module(f'MOD_Rolling_Shutter_Down_{w:.2f}x{head:.2f}', b)

    def shutter_mod(self, w, head):
        """Rolling shutter rolled up by day: the drum box under the head, the two guide channels, the bottom rail
        showing below the box. Origin at the opening centre on the floor, along local x."""
        M = self.M

        def b(g):
            g.box((-w / 2 - 0.05, -0.2, head, w / 2 + 0.05, 0.05, head + 0.35), M['shutter'])
            for sx in (-1, 1):
                x = sx * (w / 2 + 0.01)
                g.box((x - 0.04, -0.05, 0, x + 0.04, 0.0, head), M['shutter'], skip=('bottom', 'top'))
            g.box((-w / 2, -0.12, head - 0.05, w / 2, -0.04, head), M['metal'])
            g.box((-0.15, -0.13, head - 0.08, 0.15, -0.11, head - 0.05), M['steel'])
        return self.module(f'MOD_Rolling_Shutter_{w:.2f}x{head:.2f}', b)

    # ------------------------------------------------------------------ balustrades, rails, grilles
    def jali_bay(self, w, h):
        M = self.M

        def b(g):
            g.box((0, -0.05, 0, w, 0.05, 0.12), M['stone'], skip=('bottom',))
            g.box((0, -0.06, h - 0.06, w, 0.06, h), M['wood'])
            n = max(2, round(w / 0.14))
            for i in range(n):
                x = (i + 0.5) * w / n
                g.box((x - 0.02, -0.03, 0.12, x + 0.02, 0.03, h - 0.06), M['jali'], skip=('top', 'bottom'))
            g.box((0, -0.025, 0.45, w, 0.025, 0.49), M['jali'], skip=('-x', '+x'))
        return self.module(f'MOD_Jali_Balustrade_{w:.2f}x{h:.2f}', b)

    def rail_bay(self, w, h):
        M = self.M

        def b(g):
            g.box((0, -0.03, h - 0.05, w, 0.03, h), M['steel'])
            n = max(2, math.ceil(w / 0.12))
            for i in range(n):
                x = (i + 0.5) * w / n
                g.rod(x, 0, 0, h - 0.05, 0.012, M['steel'], sides=4)
        return self.module(f'MOD_Rail_{w:.2f}x{h:.2f}', b)

    def grille_bay(self, w, h):
        M = self.M

        def b(g):
            g.box((0, -0.025, h - 0.05, w, 0.025, h), M['metal'])
            g.box((0, -0.02, 0, w, 0.02, 0.04), M['metal'], skip=('bottom',))
            n = max(2, math.ceil(w / 0.13))
            for i in range(n):
                x = (i + 0.5) * w / n
                g.rod(x, 0, 0.04, h - 0.05, 0.012, M['metal'], sides=4)
        return self.module(f'MOD_Grille_{w:.2f}x{h:.2f}', b)

    # ------------------------------------------------------------------ furniture and equipment
    FUR_MAT = {'bed_double': 'wood', 'wardrobe': 'wood', 'sofa3': 'fabric', 'armchair': 'fabric', 'dining_table': 'wood',
               'chair': 'wood_light', 'fridge': 'white', 'shelves': 'wood_light', 'bookshelf': 'wood_light', 'desk': 'wood_light',
               'dresser': 'wood', 'wc': 'white', 'basin': 'white', 'charpai': 'wood_light', 'awg_unit': 'steel', 'ac_unit': 'white',
               'washing_machine': 'white', 'wash_sink': 'stone', 'shoe_cabinet': 'wood', 'nightstand': 'wood',
               'meter_board': 'steel', 'voice_box': 'steel'}

    def furniture_mod(self, t, sx, sy, h, zt, tag=''):
        """zt: clear height above the item's floor (swings hang from it)."""
        M = self.M

        def b(g):
            W, D = sx / 2, sy / 2
            m = M[self.FUR_MAT.get(t, 'wood_light')]
            if t == 'bed_double':
                g.box((-W, -D, 0, W, D, 0.3), M['wood'], skip=('bottom',))
                g.box((-W + 0.05, -D + 0.05, 0.3, W - 0.05, D - 0.1, 0.5), M['mattress'], skip=('bottom',))
                g.box((-W, D - 0.08, 0.3, W, D, 0.95), M['wood'], skip=('bottom',))
                g.box((-W + 0.15, D - 0.5, 0.5, W - 0.15, D - 0.12, 0.6), M['fabric'], skip=('bottom',))
            elif t in ('sofa3', 'armchair'):
                g.box((-W, -D, 0, W, D, 0.42), M['fabric'], skip=('bottom',))
                g.box((-W, D - 0.2, 0.42, W, D, 0.82), M['fabric'], skip=('bottom',))
                g.box((-W, -D, 0.42, -W + 0.15, D - 0.2, 0.62), M['fabric'], skip=('bottom', '+y'))
                g.box((W - 0.15, -D, 0.42, W, D - 0.2, 0.62), M['fabric'], skip=('bottom', '+y'))
            elif t in ('coffee_table', 'outdoor_table'):
                g.box((-W, -D, h - 0.05, W, D, h), M['wood_light'])
                g.box((-W * 0.5, -D * 0.5, 0, W * 0.5, D * 0.5, h - 0.05), M['wood'], skip=('bottom', 'top'))
            elif t == 'dining_table':
                g.box((-W, -D, h - 0.05, W, D, h), M['wood'])
                for xx in (-W + 0.2, W - 0.3):
                    g.box((xx, -D + 0.25, 0, xx + 0.1, D - 0.25, h - 0.05), M['wood'], skip=('bottom', 'top'))
            elif t == 'chair':
                g.box((-W, -D, 0.42, W, D, 0.47), M['wood_light'])
                g.box((-W, D - 0.05, 0.47, W, D, 0.9), M['wood_light'], skip=('bottom',))
                g.box((-0.12, -0.12, 0, 0.12, 0.12, 0.42), M['wood'], skip=('bottom', 'top'))
            elif t == 'desk':
                g.box((-W, -D, h - 0.04, W, D, h), M['wood_light'])
                g.box((-W, -D, 0, -W + 0.04, D, h - 0.04), M['wood_light'], skip=('bottom', 'top'))
                g.box((W - 0.45, -D, 0, W, D, h - 0.04), M['wood_light'], skip=('bottom', 'top'))
            elif t in ('counter_w', 'counter_n'):
                g.box((-W, -D, 0, W, D, 0.86), M['wood_light'], skip=('bottom',))
                g.box((-W, -D - 0.02, 0.86, W, D, 0.9), M['stone'], skip=('bottom',))
                g.box((-0.3, -D + 0.05, 0.9, 0.3, D - 0.05, 0.92), M['steel'], skip=('bottom',))
            elif t == 'wc':
                g.box((-W, -D, 0, W, D - 0.15, 0.4), M['white'], skip=('bottom',))
                g.box((-W, D - 0.15, 0, W, D, 0.8), M['white'], skip=('bottom',))
            elif t == 'basin':
                g.box((-0.08, D - 0.2, 0, 0.08, D, 0.7), M['white'], skip=('bottom', 'top'))
                g.box((-W, -D, 0.7, W, D, 0.85), M['white'])
            elif t == 'shower':
                g.box((-W, -D, 0, W, D, 0.03), M['floor_wet'], skip=('bottom',))
                g.box((W - 0.02, -D, 0.03, W, D, 2.0), M['glass'], skip=('bottom',))
            elif t == 'tulsi':
                g.box((-W, -D, 0, W, D, 0.75), M['stone'], skip=('bottom',))
                g.blob(0, 0, 0.95, 0.3, 0.25, M['foliage'])
            elif t == 'planter':
                g.box((-W, -D, 0, W, D, 0.45), M['soil'], skip=('bottom',))
                g.blob(0, 0, 0.7, 0.32, 0.3, M['foliage'])
            elif t == 'shrub':
                g.blob(0, 0, 0.45 * 0.8507, W, 0.45, M['foliage'])
            elif t == 'swing':
                g.box((-W, -D, 0.45, W, D, 0.5), M['wood'])
                for xx in (-W + 0.05, W - 0.05):
                    for yy in (-D + 0.05, D - 0.05):
                        g.rod(xx, yy, 0.5, zt, 0.012, M['steel'], sides=4)
            elif t == 'charpai':
                g.box((-W, -D, 0.36, W, D, 0.42), M['jali'])
                for xx in (-W + 0.03, W - 0.03):
                    for yy in (-D + 0.03, D - 0.03):
                        g.rod(xx, yy, 0, 0.36, 0.03, M['wood'], sides=4)
            elif t == 'water_tank':
                g.prism([(0.72 * math.cos(2 * math.pi * i / 12), 0.72 * math.sin(2 * math.pi * i / 12)) for i in range(12)], 0, h, M['tank'])
            elif t == 'clothes_line':
                g.rod(-W, 0, 0, h, 0.03, M['steel'], sides=4); g.rod(W, 0, 0, h, 0.03, M['steel'], sides=4)
                g.box((-W, -0.006, h - 0.1, W, 0.006, h - 0.09), M['white'], skip=('-x', '+x'))
                g.box((-W * 0.6, -0.005, h - 0.75, -W * 0.1, 0.005, h - 0.1), M['fabric_warm'], skip=('-x', '+x'))
                g.box((W * 0.05, -0.005, h - 0.6, W * 0.5, 0.005, h - 0.1), M['fabric'], skip=('-x', '+x'))
            elif t == 'charge_post':
                g.box((-W, -D, 0, W, D, h), M['steel'], skip=('bottom',))
                g.box((-W + 0.03, -D - 0.01, h - 0.4, W - 0.03, -D, h - 0.1), M['screen'], skip=('bottom', '+y'))
            elif t == 'awg_unit':
                g.box((-W, -D, 0, W, D, h), M['steel'], skip=('bottom',))
                g.prism([(0.3 * math.cos(2 * math.pi * i / 8), 0.3 * math.sin(2 * math.pi * i / 8)) for i in range(8)], h, h + 0.08, M['metal'])
            elif t == 'wall_screen':
                g.box((-W, -D, 0, W, D, h), M['screen'])
            elif t in ('rug', 'tactile_strip', 'sump_lid', 'floor_cushion'):
                mm = {'rug': M['fabric_warm'], 'tactile_strip': M['yellow'], 'sump_lid': M['metal'], 'floor_cushion': M['fabric_warm']}[t]
                g.box((-W, -D, 0, W, D, h), mm, skip=('bottom',))
            elif t == 'dresser':
                g.box((-W, -D, 0, W, D, h), M['wood'], skip=('bottom',))
                g.box((-W * 0.6, D - 0.03, h, W * 0.6, D, h + 0.7), M['glass'], skip=('bottom',))
            elif t == 'bench':
                g.box((-W, -D, 0.4, W, D, 0.45), M['wood_light'])
                for xx in (-W + 0.1, W - 0.2):
                    g.box((xx, -D + 0.05, 0, xx + 0.1, D - 0.05, 0.4), M['stone'], skip=('bottom', 'top'))
            # ---- building set
            elif t == 'shop_counter':
                g.box((-W, -D, 0, W, D, h - 0.05), M['wood'], skip=('bottom',))
                g.box((-W - 0.03, -D - 0.03, h - 0.05, W + 0.03, D + 0.03, h), M['stone'])
                g.box((-W + 0.1, -D - 0.01, 0.15, W - 0.1, -D, h - 0.2), M['glass'], skip=('+y',))
                for i, c in enumerate(('spice_red', 'spice_yellow', 'spice_green')):      # glass jars on the counter
                    x = -W + 0.3 + i * 0.35
                    g.prism([(x + 0.08 * math.cos(2 * math.pi * k / 6), 0.08 * math.sin(2 * math.pi * k / 6)) for k in range(6)], h, h + 0.22, M[c])
            elif t == 'gaddi':
                g.box((-W, -D, 0, W, D, 0.25), M['wood'], skip=('bottom',))
                g.box((-W + 0.03, -D + 0.03, 0.25, W - 0.03, D - 0.03, h), M['white'], skip=('bottom',))
                g.box((-W + 0.1, D - 0.3, h, W - 0.1, D - 0.05, h + 0.3), M['fabric_warm'], skip=('bottom',))   # bolster (takiya)
            elif t == 'spice_display':
                for k, c in enumerate(('spice_red', 'spice_yellow', 'spice_green', 'jute')):
                    x0 = -W + k * sx / 4
                    g.box((x0 + 0.02, -D, 0, x0 + sx / 4 - 0.02, D, h - 0.15), M['jute'], skip=('bottom',))
                    g.prism([(x0 + sx / 8 + 0.12 * math.cos(2 * math.pi * i / 6), 0.18 * math.sin(2 * math.pi * i / 6)) for i in range(6)], h - 0.15, h, M[c])
            elif t == 'sack_stack':
                for k in range(3):
                    z0 = k * h / 3
                    ww = W * (1 - 0.08 * k)
                    g.box((-ww, -D + 0.04 * k, z0, ww, D - 0.04 * k, z0 + h / 3), M['jute'], skip=('bottom',) if k == 0 else ())
            elif t == 'shop_shelf':
                g.box((-W, D - 0.03, 0, W, D, h), M['wood'], skip=('bottom',))
                for xx in (-W, W - 0.04):
                    g.box((xx, -D, 0, xx + 0.04, D - 0.03, h), M['wood'], skip=('bottom',))
                for k in range(5):
                    z = 0.1 + k * (h - 0.15) / 4
                    g.box((-W + 0.04, -D, z, W - 0.04, D - 0.03, z + 0.03), M['wood_light'])
                    if k < 4:
                        for j in range(4):
                            x0 = -W + 0.08 + j * (sx - 0.16) / 4
                            c = ('goods', 'spice_red', 'goods', 'spice_yellow')[(j + k) % 4]
                            g.box((x0, -D + 0.06, z + 0.03, x0 + (sx - 0.16) / 4 - 0.05, D - 0.06, z + 0.03 + (h - 0.15) / 4 * 0.6), M[c])
            elif t == 'sign_board':
                g.box((-W, -D, 0, W, D, h), M['sign_edge'])
                g.box((-W + 0.05, -D - 0.005, 0.05, W - 0.05, -D, h - 0.05), M['sign'], skip=('+y',))
            elif t == 'meter_board':
                g.box((-W, -D, 0, W, D, h), M['steel'])
                for k in range(3):
                    g.box((-W + 0.06 + k * (sx - 0.12) / 3, -D - 0.01, h * 0.45, -W + 0.06 + (k + 0.7) * (sx - 0.12) / 3, -D, h * 0.75), M['screen'], skip=('+y',))
            elif t == 'handcart':
                g.box((-W, -D, 0.55, W, D, 0.62), M['wood_light'])
                for sxx in (-1, 1):
                    g.box((sxx * (W - 0.05) - 0.03, -0.3, 0, sxx * (W - 0.05) + 0.03, 0.3, 0.55), M['metal'], skip=('bottom',))
                g.box((W - 0.05, -D, 0.62, W, D, 0.9), M['wood'], skip=('bottom',))
            elif t == 'bins':
                g.box((-W, -D, 0, -0.02, D, h), M['bin_green'], skip=('bottom',))
                g.box((0.02, -D, 0, W, D, h), M['bin_blue'], skip=('bottom',))
            elif t == 'solar_rack':
                for xx in (-W + 0.1, W - 0.1):
                    g.box((xx - 0.03, -D + 0.1, 0, xx + 0.03, -D + 0.16, 0.45), M['steel'], skip=('bottom',))
                    g.box((xx - 0.03, D - 0.16, 0, xx + 0.03, D - 0.1, h - 0.05), M['steel'], skip=('bottom',))
                g.face([(-W, -D, 0.45), (W, -D, 0.45), (W, D, h), (-W, D, h)], M['solar'])
                g.face([(-W, D, h - 0.03), (W, D, h - 0.03), (W, -D, 0.42), (-W, -D, 0.42)], M['steel'])
            elif t == 'bicycle':
                for yy in (-W + 0.33, W - 0.33):
                    g.prism([(-0.02, yy - 0.33), (0.02, yy - 0.33), (0.02, yy + 0.33), (-0.02, yy + 0.33)], 0, 0.66, M['metal'], caps=False)
                g.box((-0.02, -W + 0.33, 0.55, 0.02, W - 0.33, 0.6), M['accent'])
                g.box((-0.12, -W + 0.4, 0.88, 0.12, -W + 0.6, 0.93), M['fabric'])
            elif t == 'column':                                   # arcade column: square pier, base and cap
                g.box((-W, -D, 0, W, D, 0.12), M['plinth'], skip=('bottom',))
                g.box((-W + 0.03, -D + 0.03, 0.12, W - 0.03, D - 0.03, h - 0.15), M['plaster_ext'], skip=('bottom', 'top'))
                g.box((-W - 0.03, -D - 0.03, h - 0.15, W + 0.03, D + 0.03, h), M['plaster_ext'], skip=('bottom',))
            elif t == 'hand_pump':
                g.box((-0.12, -0.12, 0, 0.12, 0.12, 0.08), M['stone'], skip=('bottom',))
                g.box((-0.05, -0.05, 0.08, 0.05, 0.05, 0.85), M['metal'], skip=('bottom',))
                g.box((-0.04, -D, 0.78, 0.04, 0.05, 0.84), M['metal'])          # spout and handle
                g.box((-0.02, 0.0, 0.84, 0.02, D, 0.88), M['metal'])
            elif t == 'chabutro':                                 # bird feeder: plinth, post, little roofed house
                g.box((-W, -D, 0, W, D, 0.45), M['stone'], skip=('bottom',))
                g.box((-0.08, -0.08, 0.45, 0.08, 0.08, h - 0.55), M['plaster_ext'], skip=('bottom',))
                g.box((-0.45, -0.45, h - 0.55, 0.45, 0.45, h - 0.4), M['stone'])
                g.prism([(-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)], h - 0.4, h - 0.1, M['brick'], caps=True)
            elif t == 'tap_stand':
                g.box((-W, -D, 0, W, D, 0.15), M['stone'], skip=('bottom',))
                g.box((-W, D - 0.08, 0.15, W, D, h), M['plaster_ext'], skip=('bottom',))
                for i in range(3):
                    x = -W + (i + 0.5) * 2 * W / 3
                    g.box((x - 0.02, D - 0.14, h - 0.2, x + 0.02, D - 0.08, h - 0.16), M['steel'])
            elif t == 'mat_bed':
                g.box((-W, -D, 0, W, D, h), M['mattress'], skip=('bottom',))
            elif t == 'stove_platform':
                g.box((-W, -D, 0, W, D, h), M['stone'], skip=('bottom',))
                g.box((-W + 0.1, -D + 0.1, h, -W + 0.7, D - 0.1, h + 0.1), M['metal'], skip=('bottom',))
            elif t == 'voice_box':
                g.box((-W, -D, 0, W, D, h), M['steel'])
                g.box((-W + 0.03, -D - 0.005, h * 0.4, W - 0.03, -D, h * 0.8), M['sign_edge'], skip=('+y',))
            else:
                g.box((-W, -D, 0, W, D, h), m, skip=('bottom',))
        return self.module(f'MOD_{t}' + (f'_{tag}' if tag else ''), b)


class Geo:
    """Accumulates boxes and prisms into one mesh; drops faces completely hidden inside another solid box."""

    def __init__(self):
        self.v, self.f, self.m, self.mats, self.idx = [], [], [], [], {}

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def face(self, pts, m):
        ids = []
        for p in pts:
            k = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
            if k not in self.idx:
                self.idx[k] = len(self.v); self.v.append(tuple(p))
            ids.append(self.idx[k])
        if len(set(ids)) < 3:
            return
        self.f.append(tuple(ids)); self.m.append(self.mi(m))

    def box(self, b, m, cull=None, own=None, skip=(), mtop=None, keep_top=False):
        x0, y0, z0, x1, y1, z1 = b
        if x1 - x0 < 1e-5 or y1 - y0 < 1e-5 or z1 - z0 < 1e-5:
            return
        faces = {
            'bottom': [(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)],
            'top': [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
            '-y': [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)],
            '+y': [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
            '-x': [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)],
            '+x': [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)]}
        for k, pts in faces.items():
            if k in skip:
                continue
            if cull is not None and not (keep_top and k == 'top') and hidden(pts, cull, own):
                continue
            self.face(pts, mtop if (k == 'top' and mtop) else m)

    def prism(self, poly, z0, z1, m, caps=True):
        n = len(poly)
        if caps:
            self.face([(x, y, z0) for x, y in reversed(poly)], m)
            self.face([(x, y, z1) for x, y in poly], m)
        for i in range(n):
            (ax, ay), (bx, by) = poly[i], poly[(i + 1) % n]
            self.face([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], m)

    def profile_x(self, poly, x0, x1, m):
        """Prism along x over a (y, z) polygon given counter-clockwise when seen from +x."""
        self.face([(x1, y, z) for y, z in poly], m)
        self.face([(x0, y, z) for y, z in reversed(poly)], m)
        n = len(poly)
        for i in range(n):
            (ay, az), (by, bz) = poly[i], poly[(i + 1) % n]
            self.face([(x0, ay, az), (x0, by, bz), (x1, by, bz), (x1, ay, az)], m)

    def blob(self, cx, cy, cz, r, h, m):
        t = (1 + 5 ** 0.5) / 2
        vs = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
        fs = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
              (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        k = 1 / math.sqrt(1 + t * t)
        for a, b, c in fs:
            self.face([(cx + vs[i][0] * k * r, cy + vs[i][2] * k * r, cz + vs[i][1] * k * h) for i in (a, c, b)], m)

    def rod(self, x, y, z0, z1, r, m, sides=6):
        poly = [(x + r * math.cos(2 * math.pi * i / sides), y + r * math.sin(2 * math.pi * i / sides)) for i in range(sides)]
        self.prism(poly, z0, z1, m, caps=False)

    def mesh(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for mm in self.mats:
            me.materials.append(mm)
        me.polygons.foreach_set('material_index', self.m)
        me.validate(); me.update()
        return me

    def build(self, kit, name, coll, level=None, parent=None, loc=(0, 0, 0), rot=0.0):
        return kit.obj(name, self.mesh(name), coll, level, parent, loc, rot)


def hidden(pts, boxes, own):
    c = [sum(p[i] for p in pts) / len(pts) for i in range(3)]
    probes = list(pts) + [tuple(c)]
    for b in boxes:
        if b is own:
            continue
        if all(b[0] - EPS <= p[0] <= b[3] + EPS and b[1] - EPS <= p[1] <= b[4] + EPS and b[2] - EPS <= p[2] <= b[5] + EPS for p in probes):
            return True
    return False
