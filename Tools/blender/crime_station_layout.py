"""Kesar Crime-Data Station, Phase 1 layout (BuildingApproval/KesarCrimeDataStation_v1/PLANS/layout.json).

    python3 -I Tools/blender/crime_station_layout.py
    python3 -I Tools/blender/building_check.py BuildingApproval/KesarCrimeDataStation_v1      # plans + checks (read-only tool)

A year-2300 Kesar police station built round a district crime-data node: the public front (reception, women's desk,
complaints, fines and records kiosks), the secure middle (lock-ups, interview, interrogation, evidence store), the data
floor above (the listening-and-surveillance control room, the data vault, records, the video court link), staff spaces,
an impound and vehicle yard at the back and a drone deck on the roof. Programme from the real Indian model-station guidance
(BPR&D draft standards, MHA smart-station concept, BPR&D accessibility guidance) and Gujarat's NETRAM district command
rooms; everything original. Schema: the bungalow / building-set layout (BuildingApproval/CONVENTIONS.md), read by
Tools/blender/building_layout.py. Metres; x across the plot, y away from the street (street toward -y), z up.
"""
import json
from pathlib import Path

OUT = Path(__file__).resolve().parents[2] / 'BuildingApproval' / 'KesarCrimeDataStation_v1' / 'PLANS'
OUT.mkdir(parents=True, exist_ok=True)

PLINTH, STOREY, SLAB = 0.45, 3.6, 0.15
GF, FF, ROOF = PLINTH, PLINTH + STOREY, PLINTH + 2 * STOREY


def room(i, kind, rect, label=None):
    return dict(id=i, kind=kind, rect=rect, label=label or i.replace('_', ' ').capitalize())


def door(a, b, at, d, w=1.0, label=None, leaves=1, hinge='min', swing='b', **kw):
    o = dict(a=a, b=b, at=at, w=w, dir=d, kind='door', leaves=leaves, swing=swing, head=2.1, hinge=hinge)
    if label: o['label'] = label
    o.update(kw)
    return o


def gap(a, b, at, d, w, kind='open', **kw):
    o = dict(a=a, b=b, at=at, w=w, dir=d, kind=kind); o.update(kw)
    return o


def win(at, d, w, sill=0.9, head=2.4, kind='window'):
    return dict(at=at, dir=d, w=w, sill=sill, head=head, kind=kind)


def f(t, at, rot=0, **kw):
    o = dict(type=t, at=at, rot=rot); o.update(kw)
    return o


# ---------------------------------------------------------------------- site (street to the south, -y)
site = dict(id='site', name='Site', z=0.0, rooms=[
    room('carriageway', 'street', [-18, -7, 18, -2.0], 'Station Road'),
    room('footway', 'paving', [-18, -2.0, 18, 0.0], 'Footway from the bazaar (west), tactile line'),
    room('forecourt', 'paving', [-11, 0.0, 11, 5.6], 'Public forecourt'),
    dict(room('front_steps', 'paving', [-4.0, 5.6, 4.0, 6.8], 'Steps 3 x 0.15'), stepped=True),
    room('west_garden', 'garden', [-14, 0.0, -11, 26.8], 'West garden strip'),
    room('drive', 'paving', [11, 0.0, 14, 26.8], 'Vehicle drive (to the yard)'),
    room('yard_w', 'paving', [-14, 26.8, -6.0, 28.6], 'Yard (west)'),
    dict(room('bay_ramp', 'paving', [-6.0, 26.8, 4.3, 28.6], 'Bay ramp 1:4 (0.45 m)'), stepped=True),
    room('yard_e', 'paving', [4.3, 26.8, 14, 28.6], 'Yard (east)'),
    room('yard', 'paving', [-14, 28.6, 14, 34.0], 'Impound and vehicle yard'),
    room('service_lane', 'street', [-18, 34.0, 18, 37.0], 'Rear service lane (patrol access)'),
], openings=[
    gap('carriageway', 'footway', [0, -2.0], 'x', 36.0),
    gap('footway', 'forecourt', [0, 0.0], 'x', 22.0),
    gap('footway', 'drive', [12.5, 0.0], 'x', 3.0, kind='gate', label='Vehicle gate 3.0 (sliding, opens inward)'),
    gap('forecourt', 'front_steps', [0, 5.6], 'x', 8.0),
    gap('drive', 'yard_e', [12.5, 26.8], 'x', 3.0),
    gap('yard_w', 'bay_ramp', [-6.0, 27.7], 'y', 1.8), gap('bay_ramp', 'yard_e', [4.3, 27.7], 'y', 1.8),
    gap('bay_ramp', 'yard', [-0.85, 28.6], 'x', 10.3), gap('yard_w', 'yard', [-10.0, 28.6], 'x', 8.0),
    gap('yard_e', 'yard', [9.15, 28.6], 'x', 9.7),
    gap('west_garden', 'forecourt', [-11, 2.8], 'y', 5.6),
    gap('service_lane', 'yard', [6.0, 34.0], 'x', 4.0, kind='gate', leaves=2, label='Patrol gate 4.0 (two leaves, open inward)'),
], furniture=[
    f('voice_box', [-3.0, 0.6], 180), f('tactile_strip', [0.0, 3.0], 0), f('planter', [-9.5, 2.0]), f('planter', [9.5, 2.0]),
    f('charge_post', [12.5, 30.0], 90), f('charge_post', [12.5, 32.0], 90), f('bench', [-7.0, 1.2], 180),
    f('sign_board', [6.5, 0.6], 180, note='Station sign: English only'),
    f('cctv_pole', [-10.5, 4.8], 0, lib='cctv_pole'),
    f('sign_pylon', [-10.4, 0.6], 270, lib='sign_pylon', note='Blade sign at the footway edge, lettering 1.0-3.4 m, faces west (bazaar) and east'), f('barrier_gate', [6.0, 31.4], 0, lib='barrier_gate'),
], windows=[])

# ---------------------------------------------------------------------- ground floor: public front, secure middle, service back
gf = dict(id='gf', name='Ground floor', z=GF, rooms=[
    room('portico', 'covered', [-5.0, 6.8, 5.0, 8.8], 'Entrance portico (canopy, audible beacon)'),
    room('public_hall', 'room', [-5.0, 8.8, 5.0, 15.8], 'Public hall: reception, fines and records kiosks, waiting'),
    room('womens_desk', 'room', [-11.0, 8.8, -5.0, 12.8], "Women's help desk"),
    room('complaints', 'room', [-11.0, 12.8, -5.0, 15.8], 'Duty officer and complaints'),
    room('sho_room', 'room', [5.0, 8.8, 11.0, 12.8], 'Officer in charge'),
    room('statement', 'room', [5.0, 12.8, 11.0, 15.8], 'Statement room (recorded)'),
    room('corridor', 'circulation', [-11.0, 15.8, 11.0, 17.8], 'Secure corridor'),
    room('lockup_m', 'room', [-11.0, 17.8, -7.5, 22.3], 'Lock-up (men)'),
    room('lockup_w', 'room', [-7.5, 17.8, -4.0, 22.3], 'Lock-up (women)'),
    room('interrogation', 'room', [-4.0, 17.8, 0.0, 22.3], 'Interview room (observed)'),
    room('custody_entry', 'circulation', [0.0, 17.8, 1.5, 22.3], 'Custody entry (from the patrol bay)'),
    room('evidence', 'service', [1.5, 17.8, 4.3, 22.3], 'Evidence store (malkhana)'),
    room('stair', 'stair', [4.3, 17.8, 7.3, 22.3], 'Stair (civic width, 1.4 m flights)'),
    room('wc_public', 'wet', [7.3, 17.8, 11.0, 22.3], 'Washrooms (one accessible)'),
    room('armoury', 'service', [-11.0, 22.3, -6.0, 26.8], 'Armoury'),
    room('vehicle_bay', 'room', [-6.0, 22.3, 4.3, 26.8], 'Patrol vehicle bay'),
    room('plant', 'service', [4.3, 22.3, 11.0, 26.8], 'Power, cooling and backup'),
], openings=[
    gap('front_steps', 'portico', [0, 6.8], 'x', 8.0, kind='steps', level_a='site'),
    door('portico', 'public_hall', [0, 8.8], 'x', 2.0, 'Main doors 2.0 (glass, two leaves)', leaves=2),
    door('public_hall', 'womens_desk', [-5.0, 10.8], 'y', 1.0, "Women's desk 1.0"),
    door('public_hall', 'complaints', [-5.0, 14.3], 'y', 1.0),
    door('public_hall', 'sho_room', [5.0, 12.2], 'y', 1.0, restricted=True),
    door('public_hall', 'statement', [5.0, 14.3], 'y', 1.0),
    door('public_hall', 'corridor', [-2.6, 15.8], 'x', 1.2, 'Secure door 1.2 (staff card, beside the counter; opens into the hall)', swing='a', restricted=True),
    door('complaints', 'corridor', [-6.2, 15.8], 'x', 1.0, 'Duty door (swings into the room, never the corridor)', swing='a'),
    door('statement', 'corridor', [6.2, 15.8], 'x', 1.0, 'Statement door (swings into the room)', swing='a', restricted=True),
    door('corridor', 'lockup_m', [-9.25, 17.8], 'x', 1.2, 'Lock-up door 1.2 (barred, wide for an escort)', restricted=True),
    door('corridor', 'lockup_w', [-5.75, 17.8], 'x', 1.2, 'Lock-up door 1.2 (barred, wide for an escort)', restricted=True),
    door('corridor', 'interrogation', [-2.0, 17.8], 'x', 1.0, restricted=True),
    door('corridor', 'evidence', [2.9, 17.8], 'x', 1.0, 'Evidence store 1.0 (logged access)', restricted=True),
    door('custody_entry', 'corridor', [0.75, 17.8], 'x', 1.2, 'Custody door 1.2 (opens into the custody entry)', swing='a', restricted=True),
    gap('corridor', 'stair', [5.8, 17.8], 'x', 3.0),
    door('corridor', 'wc_public', [9.15, 17.8], 'x', 1.0, 'Washrooms 1.0'),
    door('vehicle_bay', 'armoury', [-6.0, 24.5], 'y', 1.0, 'Armoury 1.0 (logged)', restricted=True),
    door('evidence', 'vehicle_bay', [2.9, 22.3], 'x', 1.0, 'Evidence intake from the bay 1.0', restricted=True),
    door('vehicle_bay', 'custody_entry', [0.75, 22.3], 'x', 1.2, 'Custody entry 1.2 (prisoners from the patrol bay)', restricted=True),
    door('vehicle_bay', 'plant', [4.3, 24.5], 'y', 1.0),
    gap('vehicle_bay', 'bay_ramp', [-0.85, 26.8], 'x', 4.0, kind='shutter', label='Bay shutter 4.0', head=3.0, level_a='site'),
], windows=[
    win([-8.0, 8.8], 'x', 1.8), win([8.0, 8.8], 'x', 1.8), win([-11.0, 10.8], 'y', 1.5), win([-11.0, 14.3], 'y', 1.5),
    win([11.0, 10.8], 'y', 1.5), win([11.0, 14.3], 'y', 1.5), win([-11.0, 20.0], 'y', 0.9, sill=2.1, head=2.7, kind='vent'),
    win([-2.0, 22.3], 'x', 0.9, sill=2.1, head=2.7, kind='vent'),
], furniture=[
    f('reception_counter', [0.0, 13.6], 0, lib='reception_counter', note='Reception and enquiry counter, straight ahead of the main doors'),
    f('voice_box', [-1.6, 9.2], 180, note='Audible beacon: "Reception ahead, fines and records to your right"'),
    f('fines_kiosk', [4.65, 9.6], 270, lib='fines_kiosk', note='Fines and records kiosk 1 (first thing on the right)'),
    f('fines_kiosk', [4.65, 10.6], 270, lib='fines_kiosk', note='Fines and records kiosk 2'),
    f('photocopier', [3.6, 14.9], 0), f('bench', [-3.4, 11.5], 90), f('bench', [-3.4, 13.35], 90),
    f('tactile_strip', [0.0, 10.5], 0),
    f('desk', [-8.0, 10.8], 180), f('chair', [-8.0, 10.1], 0), f('chair', [-8.0, 11.6], 180),
    f('desk', [-8.0, 14.6], 180), f('chair', [-8.0, 13.9], 0),
    f('desk', [8.0, 10.8], 180), f('chair', [8.0, 11.5], 180), f('almirah_steel', [10.6, 12.2], 270),
    f('desk', [8.0, 14.3], 180), f('chair', [8.0, 13.6], 0), f('chair', [8.0, 15.0], 180),
    f('lockup_bunk', [-9.22, 21.88], 0, lib='lockup_bunk', note='0.71 m clear at the foot and the side'),
    f('lockup_bunk', [-5.75, 21.88], 0, lib='lockup_bunk', note='0.74 m clear at the foot and the side'),
    f('interview_table', [-2.0, 20.0], 0, lib='interview_table'), f('chair', [-2.0, 19.2], 0), f('chair', [-2.0, 20.8], 180),
    f('evidence_shelving', [1.85, 20.0], 270, lib='evidence_shelving'), f('evidence_shelving', [3.98, 20.0], 90, lib='evidence_shelving'),
    f('sample_freezer', [3.86, 18.6], 90, lib='sample_freezer'),
    f('wc', [10.5, 19.4], 270), f('basin', [7.65, 18.6], 90), f('wc', [10.5, 21.4], 270), f('basin', [7.65, 21.6], 90),
    f('almirah_steel', [-8.5, 26.4], 0, note='Weapons locker'), f('almirah_steel', [-10.6, 24.5], 270),
    f('charge_post', [-5.6, 23.0], 270),
], columns=[[-5.0, 6.8], [5.0, 6.8]])

# ---------------------------------------------------------------------- first floor: the crime-data floor
ff = dict(id='ff', name='First floor (crime-data floor)', z=FF, rooms=[
    room('balcony', 'covered', [-5.0, 6.8, 5.0, 8.8], 'Balcony over the portico'),
    room('control', 'room', [-5.0, 8.8, 5.0, 15.8], 'Crime-data control room (listening wall, city feeds)'),
    room('vault', 'service', [-11.0, 8.8, -5.0, 15.8], 'Data vault (records servers)'),
    room('records', 'room', [5.0, 8.8, 11.0, 12.8], 'Records and criminal history'),
    room('court_link', 'room', [5.0, 12.8, 11.0, 15.8], 'Video court link'),
    room('corridor_ff', 'circulation', [-11.0, 15.8, 11.0, 17.8], 'Corridor'),
    room('barracks', 'room', [-11.0, 17.8, -5.0, 22.3], 'Rest room (men)'),
    room('women_staff', 'room', [-5.0, 17.8, -1.0, 22.3], "Women's staff room"),
    room('gym', 'room', [-1.0, 17.8, 4.3, 22.3], 'Gym'),
    room('stair_ff', 'stair', [4.3, 17.8, 7.3, 22.3], 'Stair'),
    room('wc_ff', 'wet', [7.3, 17.8, 11.0, 22.3], 'Washrooms'),
    room('mess', 'room', [-11.0, 22.3, 0.0, 26.8], 'Mess and pantry'),
    room('investigation', 'room', [0.0, 22.3, 11.0, 26.8], 'Investigation team'),
], openings=[
    gap('stair', 'stair_ff', [5.8, 20.05], 'x', 3.0, kind='stairlink', level_a='gf'),
    gap('stair_ff', 'corridor_ff', [5.8, 17.8], 'x', 3.0),
    door('control', 'balcony', [0, 8.8], 'x', 1.2, 'Balcony door 1.2'),
    door('corridor_ff', 'control', [0, 15.8], 'x', 1.2, 'Control room 1.2 (staff card)', restricted=True),
    door('control', 'vault', [-5.0, 12.3], 'y', 1.0, 'Vault 1.0 (two-person rule)', restricted=True),
    door('control', 'records', [5.0, 10.8], 'y', 1.0),
    door('corridor_ff', 'court_link', [6.0, 15.8], 'x', 1.0),
    door('corridor_ff', 'barracks', [-8.0, 17.8], 'x', 1.0),
    door('corridor_ff', 'women_staff', [-3.0, 17.8], 'x', 1.0),
    door('corridor_ff', 'gym', [1.65, 17.8], 'x', 1.2),
    door('corridor_ff', 'wc_ff', [9.15, 17.8], 'x', 1.0),
    door('barracks', 'mess', [-8.0, 22.3], 'x', 1.0),
    door('gym', 'investigation', [1.65, 22.3], 'x', 1.0),
    door('mess', 'investigation', [0.0, 24.5], 'y', 1.0),
], windows=[
    win([-8.0, 8.8], 'x', 1.8), win([8.0, 8.8], 'x', 1.8), win([11.0, 10.8], 'y', 1.5), win([11.0, 14.3], 'y', 1.5),
    win([-5.5, 26.8], 'x', 2.0), win([5.5, 26.8], 'x', 2.0), win([-11.0, 20.0], 'y', 1.5), win([-11.0, 24.5], 'y', 1.5),
    win([11.0, 24.5], 'y', 1.5),
], furniture=[
    f('operator_desk', [-2.6, 11.0], 0, lib='operator_desk'), f('operator_desk', [0.0, 11.0], 0, lib='operator_desk'),
    f('operator_desk', [2.6, 11.0], 0, lib='operator_desk'),
    f('chair', [-2.6, 10.2], 0), f('chair', [0.0, 10.2], 0), f('chair', [2.6, 10.2], 0),
    f('operator_desk', [-2.6, 13.3], 0, lib='operator_desk'), f('operator_desk', [2.6, 13.3], 0, lib='operator_desk'),
    f('chair', [-2.6, 12.5], 0), f('chair', [2.6, 12.5], 0),
    f('listening_wall', [-2.8, 15.57], 0, lib='listening_wall', note='Listening wall, west of the door'),
    f('listening_wall', [2.8, 15.57], 0, lib='listening_wall', note='Listening wall, east of the door'),
    *[f('server_rack', [x, y], 0, lib='server_rack') for y in (10.2, 13.4) for x in (-10.4, -9.7, -9.0, -8.3, -7.6)],
    f('shelves', [10.6, 10.0], 270), f('shelves', [10.6, 11.6], 270), f('desk', [7.5, 10.8], 0), f('chair', [7.5, 10.1], 0),
    f('wall_screen', [10.95, 14.3], 270, z=1.0, note='Court screen'), f('desk', [8.0, 14.3], 90), f('chair', [7.2, 14.3], 270),
    f('mat_bed', [-9.5, 19.5], 0), f('mat_bed', [-7.5, 19.5], 0), f('almirah_steel', [-10.6, 21.4], 270),
    f('sofa3', [-3.0, 21.8], 0), f('almirah_steel', [-4.6, 18.4], 90),
    f('mat_bed', [0.5, 20.0], 0, note='Exercise mats'),
    f('wc', [10.5, 19.0], 270), f('wc', [10.5, 21.2], 270), f('basin', [7.65, 18.4], 90), f('shower', [9.9, 20.1]),
    f('dining_table', [-6.0, 24.6], 0), f('chair', [-6.6, 23.8], 180), f('chair', [-5.4, 23.8], 180),
    f('chair', [-6.6, 25.4], 0), f('chair', [-5.4, 25.4], 0), f('counter_n', [-9.0, 26.4], 0),
    f('desk', [3.0, 24.5], 0), f('desk', [6.5, 24.5], 0), f('chair', [3.0, 23.8], 0), f('chair', [6.5, 23.8], 0),
    f('bookshelf', [10.6, 24.5], 270),
])

# ---------------------------------------------------------------------- roof: drone deck, mast, solar
roof = dict(id='roof', name='Roof (drone deck)', z=ROOF, rooms=[
    room('mumty', 'stair', [4.3, 17.8, 7.3, 22.3], 'Stair cabin'),
    room('roof_front', 'terrace', [-11.0, 6.8, 11.0, 17.8], 'Drone deck'),
    room('roof_back', 'terrace', [-11.0, 17.8, 4.3, 26.8], 'Roof (solar)'),
    room('roof_east', 'terrace', [7.3, 17.8, 11.0, 26.8], 'Roof (mast)'),
    room('roof_link', 'terrace', [4.3, 22.3, 7.3, 26.8], 'Roof'),
], openings=[
    gap('stair_ff', 'mumty', [5.8, 20.05], 'x', 3.0, kind='stairlink', level_a='ff'),
    door('mumty', 'roof_front', [5.05, 17.8], 'x', 1.2, 'Roof door 1.2 (over the west flight)', restricted=True),
    gap('roof_front', 'roof_back', [-3.0, 17.8], 'x', 14.0),
    gap('roof_front', 'roof_east', [9.15, 17.8], 'x', 3.7),
    gap('roof_back', 'roof_link', [4.3, 24.5], 'y', 4.5),
    gap('roof_link', 'roof_east', [7.3, 24.5], 'y', 4.5),
], windows=[], furniture=[
    f('solar_canopy', [-3.5, 22.3], 0),
    f('drone_pad', [-3.0, 11.0], 0, lib='drone_pad'), f('patrol_drone', [-3.0, 11.0], 0, lib='patrol_drone', z=0.12), f('water_tank', [9.0, 24.0], 0), f('ac_unit', [9.5, 20.0], 270),
    f('ac_unit', [9.5, 21.3], 270),
])

layout = dict(
    name='Kesar Crime-Data Station', short='crime_station', phase=2,
    version='v1 Phase 2 (detailed layout; checkpoint 1 approved 2026-12-10)', units='m',
    plot=[-14.0, 0.0, 14.0, 34.0], code_class='public building (police station)', district='Kesar',
    purpose='Police station and district crime-data node: law and order, records, fines, custody, evidence, '
            'surveillance by sound and camera, drone patrols',
    explore='fully explorable (public front open to all; secure parts by role, by force or by stealth)',
    heights=dict(plinth=PLINTH, slab=SLAB, parapet=1.15, lintel=2.1, window_sill=0.9, mumty_clear=2.4, water_tank=1.2,
                 public_storey=STOREY),
    walls=dict(ext=0.23, int=0.115),
    player=dict(height=1.63, radius=0.3, step=0.35, eye=1.48, jump=1.5, max_jumps=2),
    npc_agent=dict(height=2.0, radius=0.3),
    navigation=dict(resident=dict(radius=0.3, height=2.0, status='prototype'),
                    humanoid=dict(radius=0.5, height=2.0, status='existing agent type 0')),
    barriers=dict(parapet=1.15, rail=1.15, verandah_balustrade=0.9, fence_solid=0.9, fence_total=1.5, side_rear_wall=1.8,
                  note='Real heights only, no invisible caps (CONVENTIONS.md).'),
    frontage=dict(street='south (-y)', note='Detached civic building; the yard behind is walled 1.8 m.'),
    level_z=dict(site=0.0, gf=GF, ff=FF, roof=ROOF),
    levels=[site, gf, ff, roof],
    stairs=[dict(id='main_stair', rooms=['stair', 'stair_ff', 'mumty'], levels=['gf', 'ff', 'roof'], box=[4.3, 17.8, 7.3, 22.3],
                 mid_wall=[5.75, 5.85], landing=[20.9, 22.3], tread=0.27, first_flight='east', climb='+y',
                 note='Dog-leg from the secure corridor: east flight climbs north, half landing at the back, west flight returns.')],
    canopies=[],
    compound=[dict(**{'from': [-14.0, 0.0], 'to': [-14.0, 34.0]}, kind='compound', h=1.8),
              dict(**{'from': [14.0, 0.0], 'to': [14.0, 34.0]}, kind='compound', h=1.8),
              dict(**{'from': [-14.0, 34.0], 'to': [14.0, 34.0]}, kind='compound', h=1.8),
              dict(**{'from': [-14.0, 0.0], 'to': [-11.0, 0.0]}, kind='compound', h=1.5),
              dict(**{'from': [11.0, 0.0], 'to': [11.0, 6.8]}, kind='compound', h=1.5)],
    anchors=[
        dict(id='reception_officer', level='gf', at=[0.0, 14.4], label='Reception officer'),
        dict(id='womens_desk_officer', level='gf', at=[-8.0, 11.6], label="Women's desk officer"),
        dict(id='visitor_wait', level='gf', at=[-3.2, 11.0], label='Visitors wait'),
        dict(id='fines_kiosk', level='gf', at=[3.9, 10.1], label='Pay a fine, see your record'),
        dict(id='lockup', level='gf', at=[-9.25, 20.0], label='Held in custody'),
        dict(id='control_operator', level='ff', at=[0.0, 10.2], label='Control-room listener'),
        dict(id='vault_tech', level='ff', at=[-8.0, 12.3], label='Vault technician'),
        dict(id='drone_pilot', level='roof', at=[-3.0, 11.0], label='Drone deck'),
        dict(id='bay_officer', level='gf', at=[-1.0, 24.5], label='Patrol vehicle bay'),
        dict(id='coop_arrival', level='site', at=[0.0, 2.5], label='Co-op arrival'),
    ],
    routes=[
        dict(agent='player', label='R1 player: street -> forecourt -> main doors -> reception desk',
             **{'from': ['site', [-8.0, -1.0]], 'via': [['site', [0.0, 4.0]], ['gf', [0.0, 10.0]]], 'to': ['gf', [0.0, 12.6]]}),
        dict(agent='npc', label='R1 civilian: street (from the bazaar) -> main doors -> reception desk',
             **{'from': ['site', [-8.0, -1.0]], 'via': [['site', [0.0, 4.0]], ['gf', [0.0, 10.0]]], 'to': ['gf', [0.0, 12.6]]}),
        dict(agent='npc', label='R2 custody: patrol yard -> bay -> custody entry -> corridor -> lock-up (men)',
             **{'from': ['site', [-0.85, 31.0]], 'via': [['gf', [-0.85, 24.5]], ['gf', [0.75, 20.0]], ['gf', [-4.0, 16.8]]],
                'to': ['gf', [-9.25, 20.0]]}),
        dict(agent='npc', label='R3 staff: patrol bay -> custody entry -> corridor -> stair -> control room',
             **{'from': ['gf', [-3.0, 24.5]], 'via': [['gf', [0.75, 20.0]], ['gf', [5.0, 16.8]], ['ff', [3.0, 16.8]]],
                'to': ['ff', [0.0, 12.0]]}),
    ],
)
# v6 (his brief 2026-12-12: every blockout becomes a library model): the work and waiting chairs are the library's office
# (study) chair; the mess keeps the dining chair the shared generator gives a plain chair; the mess counter is the
# library kitchen platform at its own length
MESS_Y = 23.0
for lv in layout['levels']:
    for p_ in lv.get('furniture', []):
        if p_['type'] == 'chair' and not p_.get('lib') and not (lv['id'] == 'ff' and p_['at'][1] > MESS_Y and p_['at'][0] < 0):
            p_['lib'] = 'study_chair'
        if p_['type'] == 'counter_n' and not p_.get('lib'):
            p_['lib'], p_['lib_params'] = 'kitchen_platform_a', dict(width=2.14)
(OUT / 'layout.json').write_text(json.dumps(layout, indent=1))
print('wrote', OUT / 'layout.json')
