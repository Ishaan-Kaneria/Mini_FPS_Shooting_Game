"""Civic and security library items (Kesar Crime-Data Station; owned by the bungalow session, agreed with the Unity
walkthrough session 2026-12-10, BuildingApproval/KesarCrimeDataStation_v1/REPORTS/PHASE1_PROPOSAL.md section 9).

    import civic_items          # registers CIVIC_FURNITURE into building_layout.FURNITURE and the meshes into IL.ITEMS

- CIVIC_FURNITURE: blocking boxes (size x, size y, height, blocks) in BL.FURNITURE's format; every blocking item 0.4 m
  tall or more has one, and the walkthrough's collider export reads this dict beside BL.FURNITURE.
- Meshes: one function per item, built with the shared library's helpers (interior_library: block, slab, lathe, quad,
  materials and the palette), registered under the same id. Pivot at the floor centre of the footprint, back toward +y,
  the mesh inside its box. Lockers that open with E reuse the steel almirah (cabinet-kit hinges HINGE_cab_*, 0.85 m
  approach); lock-up bunks keep 0.71 m clear on one side and at the foot (placed by the layout).
Never edits another session's file: registration happens at import, in memory.
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import building_layout as BL  # noqa: E402

CIVIC_FURNITURE = {
    # type: (size x, size y, height, blocks)
    'reception_counter': (3.0, 0.8, 1.05, True),
    'fines_kiosk': (0.6, 0.5, 1.6, True),
    'lockup_bunk': (1.9, 0.7, 0.45, True),
    'interview_table': (1.4, 0.8, 0.75, True),
    'evidence_shelving': (1.0, 0.5, 2.2, True),
    'sample_freezer': (0.9, 0.7, 0.9, True),
    'server_rack': (0.6, 1.0, 2.0, True),
    'listening_wall': (3.4, 0.3, 2.4, True),
    'operator_desk': (1.6, 0.8, 1.2, True),
    'drone_pad': (4.0, 4.0, 0.12, False),
    'patrol_drone': (0.9, 0.9, 0.3, False),
    'barrier_gate': (4.0, 0.4, 1.1, True),
    'cctv_pole': (0.3, 0.3, 4.0, True),
    'sign_pylon': (0.95, 0.3, 3.5, True),
}
for _k, _v in CIVIC_FURNITURE.items():
    BL.FURNITURE.setdefault(_k, _v)

try:                                    # meshes only inside Blender
    import bpy  # noqa: F401
    import interior_library as IL
except ImportError:                     # system Python (building_check): boxes only
    IL = None


if IL:
    block, slab, lathe, quad, Mesh, mat = IL.block, IL.slab, IL.lathe, IL.quad, IL.Mesh, IL.material
    _PK = {}

    def fl(key):
        """A flat colour from the shared palette: FLAT keys through IL.fl, paint keys (stone, brass_trim...) folded the same way."""
        if key in IL.FLAT:
            return IL.fl(key)
        if key not in _PK:
            m = bpy.data.materials.new(f'LIB_flat_{key}'); m.diffuse_color = (*IL.PAINTS[key], 1); m['lib_flat_key'] = key
            _PK[key] = m
        return _PK[key]
    SQ = dict(seg=0, vseg=0, flat_bottom=True)
    HD = dict(seg=1, vseg=1, flat_bottom=True)

    def reception_counter(width=3.0, depth=0.8, height=1.05, lod='lod0'):
        """Reception and enquiry counter: a sheesham-faced front, a stone top, a low glass screen with a speaking slot and
        a hearing loop sign, two officer screens behind."""
        M = Mesh(); hx, hy = width / 2, depth / 2
        block(M, mat('wood', 'sheesham_walnut', 0.3), (0, 0, 0), (width, depth, height - 0.04), r=0.02, uv_axis='x', **HD)
        slab(M, fl('plaster_white'), (-hx - 0.02, -hy - 0.03, height - 0.04, hx + 0.02, hy, height))
        slab(M, fl('mirror'), (-hx + 0.1, -0.02, height, hx - 0.1, 0.0, height + 0.55), skip=('-z', '+z'))
        for x in (-0.7, 0.7):
            block(M, fl('black'), (x, hy - 0.2, height), (0.5, 0.04, 0.32), r=0.004, **SQ)
        return M

    def fines_kiosk(width=0.6, depth=0.5, height=1.6, lod='lod0'):
        """Free-standing fines and records kiosk: a rounded pillar, a tilted touch screen, a card slot, a speaker grille."""
        M = Mesh()
        block(M, fl('switch_white'), (0, 0, 0), (width, depth, height - 0.45), r=0.08, **HD)
        block(M, fl('switch_white'), (0, 0.02, height - 0.45), (width, depth - 0.04, 0.45), r=0.06,
              rot=(math.radians(-18), (0, 0, height - 0.45)), **HD)
        quad(M, fl('screen'), (-width / 2 + 0.06, -depth / 2 + 0.005, height - 0.4), (width / 2 - 0.06, -depth / 2 + 0.005, height - 0.4),
             (width / 2 - 0.06, -depth / 2 + 0.12, height - 0.06), (-width / 2 + 0.06, -depth / 2 + 0.12, height - 0.06))
        block(M, fl('brass_trim'), (0, -depth / 2 - 0.004, 0.95), (0.18, 0.01, 0.03), r=0.0, **SQ)
        return M

    def lockup_bunk(width=1.9, depth=0.7, height=0.45, lod='lod0'):
        """Cast concrete sleeping bench with a thin mattress and a folded blanket."""
        M = Mesh()
        block(M, fl('stone'), (0, 0, 0), (width, depth, height - 0.08), r=0.02, **HD)
        block(M, mat('fabric', 'cotton_grey', 0.6), (0, 0, height - 0.08), (width - 0.1, depth - 0.08, 0.06), r=0.025, puff=0.008, **HD)
        block(M, mat('fabric', 'cotton_indigo', 0.6), (width * 0.33, 0, height - 0.02), (0.45, depth - 0.15, 0.05), r=0.02, **HD)
        return M

    def interview_table(width=1.4, depth=0.8, height=0.75, lod='lod0'):
        """Steel interview table with a restraint bar and a desk microphone."""
        M = Mesh(); St = fl('steel')
        block(M, St, (0, 0, height - 0.04), (width, depth, 0.04), r=0.01, **HD)
        for sx in (-1, 1):
            block(M, St, (sx * (width / 2 - 0.08), 0, 0), (0.06, depth - 0.1, height - 0.04), r=0.0, **SQ)
        block(M, St, (0, -depth / 2 + 0.1, height), (0.4, 0.03, 0.05), r=0.0, **SQ)
        lathe(M, fl('black'), (0.3, 0.15, height), [(0.04, 0), (0.008, 0.02), (0.006, 0.18), (0.012, 0.2)], sides=6)
        return M

    def evidence_shelving(width=1.0, depth=0.5, height=2.2, lod='lod0'):
        """Grey steel shelving with sealed evidence boxes and bags (tagged)."""
        M = Mesh(); St = fl('steel_dark') if 'steel_dark' in IL.FLAT else fl('steel')
        for sx in (-1, 1):
            for sy in (-1, 1):
                block(M, St, (sx * (width / 2 - 0.02), sy * (depth / 2 - 0.02), 0), (0.035, 0.035, height), r=0.0, **SQ)
        for k in range(5):
            z = 0.1 + k * (height - 0.15) / 4
            block(M, St, (0, 0, z), (width, depth, 0.02), r=0.0, **SQ)
            if k < 4:
                for j, x in enumerate((-0.28, 0.02, 0.3)):
                    block(M, fl('paper') if (k + j) % 2 else fl('jute'), (x, 0.0, z + 0.02), (0.26, depth - 0.12, 0.22 + 0.06 * ((k + j) % 3)), r=0.0, **SQ)
        return M

    def sample_freezer(width=0.9, depth=0.7, height=0.9, lod='lod0'):
        """Upright sample freezer with a keypad and a status light."""
        M = Mesh()
        block(M, fl('enamel_white'), (0, 0, 0.03), (width, depth, height - 0.03), r=0.03, **HD)
        block(M, fl('black'), (width / 2 - 0.12, -depth / 2 - 0.006, height - 0.2), (0.12, 0.01, 0.1), r=0.0, **SQ)
        return M

    def server_rack(width=0.6, depth=1.0, height=2.0, lod='lod0'):
        """Records server rack: black frame, perforated door (vent stripes), status lights, a cable tray on top."""
        M = Mesh()
        block(M, fl('black'), (0, 0, 0), (width, depth, height), r=0.01, **SQ)
        for k in range(14):
            slab(M, fl('steel'), (-width / 2 + 0.05, -depth / 2 - 0.004, 0.15 + k * 0.12, width / 2 - 0.05, -depth / 2, 0.19 + k * 0.12),
                 skip=('-z', '+y'))
        slab(M, fl('brass_trim'), (-width / 2 + 0.06, -depth / 2 - 0.006, height - 0.12, -width / 2 + 0.12, -depth / 2 - 0.002, height - 0.1),
             skip=('-z', '+y'))
        return M

    def listening_wall(width=3.4, depth=0.3, height=2.4, lod='lod0'):
        """The listening wall: a band of acoustic panels, a city map screen and live waveform screens, mounted from 0.3 m."""
        M = Mesh(); hx = width / 2
        block(M, fl('black'), (0, 0, 0.3), (width, depth, height - 0.3), r=0.01, **SQ)
        for i in range(5):
            x0 = -hx + 0.1 + i * (width - 0.2) / 5
            quad(M, fl('screen'), (x0 + 0.04, -depth / 2 - 0.002, 1.0), (x0 + (width - 0.2) / 5 - 0.04, -depth / 2 - 0.002, 1.0),
                 (x0 + (width - 0.2) / 5 - 0.04, -depth / 2 - 0.002, 2.1), (x0 + 0.04, -depth / 2 - 0.002, 2.1))
        for i in range(12):                                       # acoustic panels below the screens
            x0 = -hx + 0.1 + i * (width - 0.2) / 12
            slab(M, mat('fabric', 'cotton_grey', 0.0), (x0 + 0.02, -depth / 2 - 0.03, 0.4, x0 + (width - 0.2) / 12 - 0.02, -depth / 2, 0.9),
                 skip=('-z', '+y'))
        return M

    def operator_desk(width=1.6, depth=0.8, height=1.2, lod='lod0'):
        """Control-room operator desk: rounded top, two screens, a headset hook (operators listen first)."""
        M = Mesh()
        block(M, mat('wood', 'sheesham_walnut', 0.3), (0, 0, 0.72), (width, depth, 0.04), r=0.04, **HD)
        block(M, fl('black'), (0, depth / 2 - 0.15, 0), (width - 0.1, 0.25, 0.72), r=0.0, **SQ)
        for x in (-0.38, 0.38):
            block(M, fl('black'), (x, depth / 2 - 0.15, 0.76), (0.62, 0.04, 0.42), r=0.004,
                  rot=(math.radians(-8), (0, depth / 2 - 0.15, 0.76)), **SQ)
        lathe(M, fl('steel'), (width / 2 - 0.1, depth / 2 - 0.2, 0.76), [(0.03, 0), (0.008, 0.02), (0.008, 0.3)], sides=5)
        return M

    def drone_pad(width=4.0, depth=4.0, height=0.12, lod='lod0'):
        """Rooftop drone pad: a raised deck with a marked circle and edge lights."""
        M = Mesh()
        block(M, fl('stone'), (0, 0, 0), (width, depth, height), r=0.02, **SQ)
        IL.disc(M, fl('brass_trim'), (0, 0, height + 0.002), min(width, depth) * 0.38, sides=16, facing='+z')
        IL.disc(M, fl('stone'), (0, 0, height + 0.003), min(width, depth) * 0.34, sides=16, facing='+z')
        return M

    def patrol_drone(width=0.9, depth=0.9, height=0.3, lod='lod0'):
        """Quad patrol drone: a body pod, four arms and rotor rings, a downward camera and speaker."""
        M = Mesh()
        block(M, fl('plastic_white'), (0, 0, 0.08), (0.3, 0.3, 0.12), r=0.05, **HD)
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            s0 = len(M.v)
            block(M, fl('black'), (0.2, 0, 0.14), (0.36, 0.04, 0.03), r=0.0, **SQ)
            lathe(M, fl('black'), (0.38, 0, 0.14), [(0.16, 0), (0.17, 0.02)], sides=10)
            IL.rot_z(M, s0, a)
        lathe(M, fl('screen'), (0, 0, 0.0), [(0.001, 0), (0.05, 0.03), (0.05, 0.08)], sides=8)
        return M

    def barrier_gate(width=4.0, depth=0.4, height=1.1, lod='lod0'):
        """Yard barrier arm: a post with a motor box and a striped boom (down)."""
        M = Mesh()
        block(M, fl('switch_white'), (-width / 2 + 0.2, 0, 0), (0.35, depth, height), r=0.03, **HD)
        for k in range(6):
            col = fl('red_kumkum') if k % 2 else fl('switch_white')
            x0 = -width / 2 + 0.38 + k * (width - 0.45) / 6
            block(M, col, (x0 + (width - 0.45) / 12, 0, height - 0.18), ((width - 0.45) / 6, 0.08, 0.08), r=0.0, **SQ)
        return M

    def cctv_pole(width=0.3, depth=0.3, height=4.0, lod='lod0'):
        """A street camera pole with a dome camera and a directional microphone."""
        M = Mesh()
        lathe(M, fl('steel'), (0, 0, 0), [(0.1, 0), (0.06, 0.1), (0.05, height)], sides=6)
        block(M, fl('switch_white'), (0, -0.25, height - 0.1), (0.08, 0.5, 0.06), r=0.0, **SQ)
        lathe(M, fl('black'), (0, -0.48, height - 0.1), [(0.08, 0), (0.06, -0.08), (0.001, -0.1)], sides=8)
        return M

    def sign_pylon(width=0.95, depth=0.3, height=3.5, lod='lod0'):
        """Blade sign: an indigo-black body on a plinth; the lettered faces (front -y, back +y) are added by the finish pass."""
        M = Mesh()
        block(M, fl('black'), (0, 0, 0), (width, depth - 0.06, height), r=0.03, seg=1, vseg=1, flat_bottom=True)
        block(M, fl('stone'), (0, 0, 0), (width + 0.1, depth, 0.3), r=0.02, **SQ)
        return M

    for _k in CIVIC_FURNITURE:
        IL.ITEMS[_k] = globals()[_k]
