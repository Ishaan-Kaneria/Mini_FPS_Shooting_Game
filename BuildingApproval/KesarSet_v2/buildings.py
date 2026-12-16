"""The 22 buildings: where each comes from and what makes it itself (colours in sRGB 0-1). band 'red' = the approved red oxide with
its rust in the picture; any other colour gets cracks from the picture and rust from the decals. Order = order along the street."""
from pathlib import Path
R = Path(__file__).resolve().parent.parent; FP = R / 'KesarFinishPass_v1'
def B(id, title, wall, band, roof, cloth, tank, plinth='stone', bath=(.40, .68, .55), room=(.96, .93, .84), dado=(.40, .62, .52), door=(1, 1, 1), **k):
    if id.startswith('D_ShopHouse'): d = FP / 'SHOPS' / id
    elif '_home_' in id: d = FP / 'HOMES' / id
    else: d = None
    src = next((d / 'MODEL').glob('*.blend')) if d else FP / 'BUNGALOW/MODEL/KesarBungalow_finish.blend' if 'Bungalow' in id else R / 'KesarCrimeDataStation_v1/MODEL/v1.blend'
    plan = d or R / ('KesarBungalow_v7_baseline' if 'Bungalow' in id else 'KesarCrimeDataStation_v1')
    return dict(id=id, title=title, wall=wall, band=band, roof=roof, cloth=cloth, tank=tank, plinth=plinth, bath=bath, room=room, dado=dado, door=door, src=src, plan=plan, **k)
BLACK, WHITE, BLUE = (.12, .12, .13), (.90, .90, .87), (.22, .42, .66)
SET = [
 B('D_ShopHouse_closed_a', 'Closed shop (to let)', (.80, .71, .57), (.45, .27, .19), 'Limewash', (.42, .44, .46), BLACK, dado=(.52, .44, .36), bath=(.72, .70, .62)),
 B('D_ShopHouse_chai_a', 'Chai stall A', (.60, .70, .48), 'red', 'Terracotta', (.74, .50, .14), BLUE, dado=(.62, .40, .26), bath=(.80, .62, .36)),
 B('D_ShopHouse_chai_b', 'Chai stall B', (.43, .64, .61), (.82, .61, .25), 'Limewash', (.50, .13, .17), WHITE, dado=(.36, .52, .58)),
 B('D_ShopHouse_cloth_a', 'Cloth shop', (.80, .47, .45), (.93, .86, .72), 'Terracotta', (.20, .26, .50), BLACK, dado=(.66, .36, .38), bath=(.78, .52, .52)),
 B('D_home_ambika_cloth', 'Ambika cloth shop and home', (.70, .60, .75), (.26, .27, .48), 'Limewash', (.74, .50, .14), WHITE, dado=(.48, .42, .62), bath=(.60, .54, .74)),
 B('D_ShopHouse_electronics_a', 'Electronics shop', (.36, .50, .74), (.90, .88, .80), 'Terracotta', (.40, .42, .45), BLUE, dado=(.30, .42, .60), bath=(.46, .66, .74)),
 B('D_home_vani_electronics', 'Vani electronics shop and home', (.86, .64, .31), 'red', 'Limewash', (.18, .40, .34), BLACK, dado=(.70, .50, .26), bath=(.46, .66, .74)),
 B('D_ShopHouse_hardware_a', 'Hardware shop', (.60, .64, .65), (.70, .36, .17), 'Terracotta', (.22, .30, .52), BLACK, dado=(.42, .46, .50), bath=(.62, .66, .66)),
 B('D_ShopHouse_kirana_b', 'Kirana B', (.90, .81, .52), (.19, .41, .31), 'Terracotta', (.50, .13, .17), BLUE, dado=(.36, .56, .42)),
 B('D_ShopHouse_pharmacy_a', 'Pharmacy', (.46, .60, .80), (.86, .91, .88), 'Limewash', (.74, .50, .14), WHITE, dado=(.34, .56, .60), bath=(.46, .66, .74)),
 B('D_ShopHouse_stationery_a', 'Stationery shop', (.91, .68, .52), (.22, .36, .57), 'Terracotta', (.20, .26, .50), BLUE, dado=(.40, .50, .66), bath=(.46, .66, .74)),
 B('D_ShopHouse_sweets_a', 'Sweet mart', (.93, .70, .28), (.50, .13, .16), 'Limewash', (.50, .13, .17), BLACK, dado=(.76, .46, .30), bath=(.80, .62, .36)),
 B('D_ShopHouse_tailor_a', 'Tailor', (.62, .77, .84), 'red', 'Terracotta', (.18, .40, .34), WHITE, dado=(.40, .56, .62), bath=(.46, .66, .74)),
 B('G_home_chawl_three', 'Mill Chawl', (.85, .64, .34), (.46, .24, .17), 'Terracotta', (.50, .13, .17), BLACK, dado=(.50, .56, .44)),
 B('F_home_pol_house2', 'Pol Khadki', (.42, .54, .76), 'red', 'Terracotta', (.74, .50, .14), BLACK, plinth='brick', dado=(.34, .46, .60), bath=(.46, .66, .74)),
 B('E_home_arcade_flats', 'Arcade Block', (.66, .77, .52), (.91, .84, .66), 'Limewash', (.40, .42, .45), WHITE, dado=(.46, .60, .42)),
 B('C_home_rowhouse_pair', 'Row Houses', (.81, .52, .49), (.36, .42, .47), 'Terracotta', (.20, .26, .50), BLUE, plinth='brick', dado=(.62, .42, .42), bath=(.78, .52, .52)),
 B('B_home_teacher', 'Two-Bed House: the teacher', (.75, .80, .60), 'red', 'Limewash', (.18, .40, .34), WHITE, plinth='brick', dado=(.50, .62, .46)),
 B('B_home_it_couple', 'Two-Bed House: the IT couple', (.83, .83, .81), (.27, .29, .31), 'Limewash', (.40, .42, .45), BLACK, dado=(.46, .50, .54), bath=(.46, .66, .74)),
 B('KesarBungalow_finish', 'Kesar Bungalow', (.91, .85, .73), (.66, .35, .23), 'Terracotta', (.50, .13, .17), WHITE, plinth='brick', dado=(.62, .52, .36)),
 B('KesarCrimeDataStation', 'Crime-Data Station', (.90, .85, .72), (.17, .23, .40), 'Limewash', (.22, .30, .52), BLACK, dado=(.36, .42, .54), bath=(.46, .66, .74), civic=True)]
BY = {b['id']: b for b in SET}
