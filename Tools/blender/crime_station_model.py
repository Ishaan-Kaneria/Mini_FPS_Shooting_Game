"""Blender model of the Crime-Data Station: the building-set session's building_model.py, run unchanged, with the civic items
(boxes and meshes) registered first. No other session's file is edited.

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/crime_station_model.py -- BuildingApproval/KesarCrimeDataStation_v1 --interior-lib [--no-render]
"""
import runpy, sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import interior_library  # noqa: F401
import civic_items  # noqa: F401  CIVIC_FURNITURE -> building_layout.FURNITURE, meshes -> interior_library.ITEMS
runpy.run_path(str(HERE / 'building_model.py'), run_name='__main__')
