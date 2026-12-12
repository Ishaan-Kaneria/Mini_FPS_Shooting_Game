"""Plan checks for the Crime-Data Station with the civic items' blocking boxes loaded (no other session's file edited).

    python3 -I Tools/blender/crime_station_check.py BuildingApproval/KesarCrimeDataStation_v1
"""
import runpy, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import civic_items  # noqa: F401  registers CIVIC_FURNITURE into building_layout.FURNITURE
runpy.run_path(str(Path(__file__).resolve().parent / 'building_check.py'), run_name='__main__')
