#!/usr/bin/env bash
# Isolated test of the sync protection (Docs/CLOUD_DEVELOPMENT.md "Sync protection"). Touches neither the real Studio nor
# this project: it builds a small scratch project and a scratch "Studio" folder in a temporary directory, and puts a
# stand-in `ssh` first on PATH that runs the remote side locally (rsync's remote shell included). The real cloud-sync.sh,
# common.sh, sync-exclude.txt and sync-rollback.sh are copied in and run unchanged; the pre-protection versions come from
# git (8bc0d386) for the before/after comparison.
#
#   Tools/Cloud/test-sync-protection.sh [workdir]      prints PASS/FAIL per test, exits 0 only if all pass
#
# Light: a few hundred small files, a few seconds; no Unity, no network.
set -uo pipefail
REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
W="${1:-$(mktemp -d "${TMPDIR:-/tmp}/sync-protection-test.XXXXXX")}"
rm -rf "$W"; mkdir -p "$W"
P="$W/proj"; R="$W/studio"; FB="$W/fakebin"
PRE_COMMIT=8bc0d386   # the last commit before the protection
pass=0; fail=0
ok() { echo "PASS $*"; pass=$((pass + 1)); }
no() { echo "FAIL $*"; fail=$((fail + 1)); }
check() { local name="$1"; shift; if eval "$*"; then ok "$name"; else no "$name"; fi; }   # the rest is one shell condition

# ---- the stand-in ssh: drop options and the host, run the command here
mkdir -p "$FB"
cat > "$FB/ssh" <<'EOF'
#!/usr/bin/env bash
while [ $# -gt 0 ]; do
  case "$1" in
    -o|-p|-i|-l|-F|-E|-c|-m|-J|-b|-D|-L|-R|-W|-S) shift 2;;
    -*) shift;;
    *) shift; break;;   # the host
  esac
done
exec bash -c "$*"
EOF
chmod +x "$FB/ssh"
export PATH="$FB:$PATH" FPSKIT_CLOUD_HOST=fake FPSKIT_CLOUD_ROOT="$R"
unset FPSKIT_SYNC_ALLOW_DELETES FPSKIT_SYNC_ALLOW_GUID_CHANGE FPSKIT_SYNC_ALLOW_MISSING_META FPSKIT_SYNC_MAX_DELETES

# ---- the scratch project
meta() { printf 'fileFormatVersion: 2\nguid: %s\n' "$2" > "$1.meta"; }
mk() { mkdir -p "$(dirname "$P/$1")"; printf '%s\n' "${2:-x}" > "$P/$1"; }
mkdir -p "$P/Tools/Cloud" "$P/Tools/CloudOld"
for f in cloud-sync.sh common.sh sync-exclude.txt sync-rollback.sh; do cp "$REPO/Tools/Cloud/$f" "$P/Tools/Cloud/"; done
cp -r "$REPO/Tools/Cloud/remote" "$P/Tools/Cloud/"
git -C "$REPO" show "$PRE_COMMIT:Tools/Cloud/cloud-sync.sh" > "$P/Tools/CloudOld/cloud-sync.sh"
git -C "$REPO" show "$PRE_COMMIT:Tools/Cloud/sync-exclude.txt" > "$P/Tools/CloudOld/sync-exclude.txt"
cp "$REPO/Tools/Cloud/common.sh" "$P/Tools/CloudOld/"
mk Assets/Scripts/A.cs "class A {}"; meta "$P/Assets/Scripts/A.cs" aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa
mk Assets/Scripts/B.cs "class B {}"; meta "$P/Assets/Scripts/B.cs" bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb
meta "$P/Assets/Scripts" 11111111111111111111111111111111
mk Assets/Data/keep.txt k; meta "$P/Assets/Data/keep.txt" 22222222222222222222222222222222
mk Assets/Data/drop.txt d; meta "$P/Assets/Data/drop.txt" 33333333333333333333333333333333
meta "$P/Assets/Data" 44444444444444444444444444444444
for i in $(seq 1 60); do mk "Assets/Bulk/f$i.txt" "$i"; meta "$P/Assets/Bulk/f$i.txt" "$(printf '%032d' "$i")"; done
meta "$P/Assets/Bulk" 55555555555555555555555555555555
mk Assets/FPSKit_Generated/Arenas.asset arenas; meta "$P/Assets/FPSKit_Generated/Arenas.asset" 66666666666666666666666666666666
meta "$P/Assets/FPSKit_Generated" 77777777777777777777777777777777
# stale laptop copies of Studio-generated output (the real laptop has old Inspection/ and WorldG1/)
mk Assets/FPSKit_Generated/Inspection/report.asset "stale laptop copy"; meta "$P/Assets/FPSKit_Generated/Inspection/report.asset" 88888888888888888888888888888888
mk Assets/FPSKit_Generated/WorldG2/T_031_052_ground.asset "stale laptop copy"
mk Packages/manifest.json '{"dependencies":{}}'
mk ProjectSettings/ProjectVersion.txt "m_EditorVersion: 6000.6.0f1"
mk WorldPlan/export/m4_map.json '{"v":1}'
sync() { (cd "$P" && bash "Tools/$1/cloud-sync.sh" "${@:2}"); }
rlist() { (cd "$R/Project" && find . -type f | sort); }
# a dry-run's itemised transfer list, without the tooling folders (they differ between the two versions by construction)
items() { grep -E '^(<|\*deleting|cd|\.d)' "$1" | grep -vE ' Tools/Cloud(Old)?/|^\*deleting +Tools/Cloud' | sort; }
newest_list() { ls -t "$P/Build/Cloud"/sync-*.txt 2>/dev/null | grep -v guard | head -1; }

# ---- T0: a first sync of the scratch project, then the Studio generates its own output
sync Cloud > "$W/t0.out" 2>&1; rc=$?
check "T0 first sync of the scratch project" '[ "$rc" = 0 ] && [ -f "$R/Project/Assets/Scripts/A.cs" ]'
mkdir -p "$R/Project/Assets/FPSKit_Generated/"{WorldG2,WorldG3a,BuildingTypes/Kirana,Inspection,WorldG1}
echo "studio build 2" > "$R/Project/Assets/FPSKit_Generated/WorldG2/T_031_052_ground.asset"
echo g3a > "$R/Project/Assets/FPSKit_Generated/WorldG3a/T_031_052_streets.asset"
echo type > "$R/Project/Assets/FPSKit_Generated/BuildingTypes/Kirana/Kirana.prefab"
echo "studio report" > "$R/Project/Assets/FPSKit_Generated/Inspection/report.asset"
echo g1 > "$R/Project/Assets/FPSKit_Generated/WorldG1/T_031_052.asset"
for d in WorldG2 WorldG3a BuildingTypes Inspection WorldG1; do printf 'guid: %s\n' "$(printf '%032d' 9)" > "$R/Project/Assets/FPSKit_Generated/$d.meta"; done
mkdir -p "$R/Backups/sync-20200101-000000" "$R/Preserved/sync-20261213-142340"; echo old > "$R/Preserved/sync-20261213-142340/x"

# ---- T1: dry-run comparison before (pre-protection tooling) and after
sync CloudOld --dry-run > "$W/t1-old.out" 2>&1; cp "$(newest_list)" "$W/t1-old.list"
sleep 1
sync Cloud --dry-run > "$W/t1-new.out" 2>&1; cp "$(newest_list)" "$W/t1-new.list"
items "$W/t1-old.list" > "$W/t1-old.items"; items "$W/t1-new.list" > "$W/t1-new.items"
diff "$W/t1-old.items" "$W/t1-new.items" > "$W/t1.diff"
gen_only=1; while IFS= read -r l; do case "$l" in [\<\>]*) echo "$l" | grep -qE 'Assets/FPSKit_Generated/(BuildingTypes|Inspection|WorldG1|WorldG2|WorldG3a)' || gen_only=0;; esac; done < "$W/t1.diff"
check "T1a dry run before/after: the only differences are the protected generated folders" '[ "$gen_only" = 1 ] && [ -s "$W/t1.diff" ]'
check "T1b before: the old tooling would remove Studio output and send stale laptop copies" 'grep -qE "deleting .*Assets/FPSKit_Generated/WorldG3a/" "$W/t1-old.items" && grep -qE "^<f.* Assets/FPSKit_Generated/Inspection/report.asset" "$W/t1-old.items"'
check "T1c after: nothing in the protected folders is removed or sent" '! grep -qE "Assets/FPSKit_Generated/(BuildingTypes|Inspection|WorldG1|WorldG2|WorldG3a)" "$W/t1-new.items"'

# ---- T2: required sources still sync; T3: Studio output survives; T6: stale laptop copies do not overwrite it
echo "class A { int x; }" > "$P/Assets/Scripts/A.cs"
mk WorldPlan/export/g3a_streets.json '{"streets":[]}'
mk Packages/packages-lock.json '{}'
before=$(cd "$R/Project/Assets/FPSKit_Generated" && find WorldG2 WorldG3a BuildingTypes Inspection WorldG1 -type f -exec md5sum {} + | sort)
sync Cloud > "$W/t2.out" 2>&1; rc=$?
check "T2 required sources still sync (script, WorldPlan, Packages)" '[ "$rc" = 0 ] && [ "$(cat "$R/Project/Assets/Scripts/A.cs")" = "class A { int x; }" ] && [ -f "$R/Project/WorldPlan/export/g3a_streets.json" ] && [ -f "$R/Project/Packages/packages-lock.json" ]'
after=$(cd "$R/Project/Assets/FPSKit_Generated" && find WorldG2 WorldG3a BuildingTypes Inspection WorldG1 -type f -exec md5sum {} + | sort)
check "T3 Studio-generated files survive a real sync (5 protected folders)" '[ "$before" = "$after" ] && [ "$(echo "$after" | wc -l)" = 5 ]'
check "T6 stale laptop copies do not overwrite generated assets" '[ "$(cat "$R/Project/Assets/FPSKit_Generated/WorldG2/T_031_052_ground.asset")" = "studio build 2" ] && [ "$(cat "$R/Project/Assets/FPSKit_Generated/Inspection/report.asset")" = "studio report" ]'

# ---- T4: the deletion guard
rm -rf "$P/Assets/Bulk" "$P/Assets/Bulk.meta"
sync Cloud > "$W/t4a.out" 2>&1; rc=$?
check "T4a a mass removal (122 files) is refused and nothing is sent" '[ "$rc" = 9 ] && [ -f "$R/Project/Assets/Bulk/f60.txt" ]'
FPSKIT_SYNC_ALLOW_DELETES=1 sync Cloud > "$W/t4b.out" 2>&1; rc=$?
bk=$(ls -1d "$R/Backups"/sync-* | sort | tail -1)
check "T4b with FPSKIT_SYNC_ALLOW_DELETES=1 it goes ahead and the files go to Backups/" '[ "$rc" = 0 ] && [ ! -e "$R/Project/Assets/Bulk/f60.txt" ] && [ -f "$bk/Assets/Bulk/f60.txt" ]'
echo "studio-only" > "$R/Project/Assets/FPSKit_Generated/Orphan.asset"
sync Cloud > "$W/t4c.out" 2>&1; rc=$?
check "T4c a removal under Assets/FPSKit_Generated/ is refused (even one file)" '[ "$rc" = 9 ] && [ -f "$R/Project/Assets/FPSKit_Generated/Orphan.asset" ]'
rm -f "$R/Project/Assets/FPSKit_Generated/Orphan.asset"

# ---- T5: missing .meta, including the 14:23 case (the Studio has the .meta, the laptop not)
mk Assets/Scripts/C.cs "class C {}"
printf 'fileFormatVersion: 2\nguid: cccccccccccccccccccccccccccccccc\n' > "$R/Project/Assets/Scripts/C.cs.meta"
sync Cloud > "$W/t5.out" 2>&1; rc=$?
check "T5a a script without a .meta is refused" '[ "$rc" = 7 ] && [ ! -f "$R/Project/Assets/Scripts/C.cs" ]'
check "T5b the refusal names the Studio's GUID for it" 'grep -q "guid: cccccccccccccccccccccccccccccccc" "$W/t5.out"'
meta "$P/Assets/Scripts/C.cs" cccccccccccccccccccccccccccccccc
sync Cloud > "$W/t5c.out" 2>&1; rc=$?
check "T5c with the Studio's .meta copied home it syncs" '[ "$rc" = 0 ] && [ -f "$R/Project/Assets/Scripts/C.cs" ]'
mkdir -p "$P/Assets/NewFolder"; mk Assets/NewFolder/n.txt n; meta "$P/Assets/NewFolder/n.txt" 99999999999999999999999999999998
sync Cloud > "$W/t5d.out" 2>&1; rc=$?
check "T5d a new folder without its folder .meta is refused" '[ "$rc" = 7 ] && grep -q "Assets/NewFolder\$" "$W/t5d.out"'
meta "$P/Assets/NewFolder" 99999999999999999999999999999997

# ---- GUID preservation
meta "$P/Assets/Scripts/A.cs" dddddddddddddddddddddddddddddddd
sync Cloud > "$W/tg.out" 2>&1; rc=$?
check "T6b a sync that would change a .meta's GUID on the Studio is refused" '[ "$rc" = 8 ] && grep -q aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa "$R/Project/Assets/Scripts/A.cs.meta"'
meta "$P/Assets/Scripts/A.cs" aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa

# ---- T7: backups and recovery kept
rm -f "$P/Assets/Data/drop.txt" "$P/Assets/Data/drop.txt.meta"
sync Cloud > "$W/t7.out" 2>&1; rc=$?
bk=$(ls -1d "$R/Backups"/sync-* | sort | tail -1)
check "T7a an ordinary removal passes and is moved to Backups/, not deleted" '[ "$rc" = 0 ] && [ ! -e "$R/Project/Assets/Data/drop.txt" ] && [ -f "$bk/Assets/Data/drop.txt" ]'
(cd "$P" && bash Tools/Cloud/sync-rollback.sh --restore "$(basename "$bk")") > "$W/t7b.out" 2>&1; rc=$?
check "T7b sync-rollback.sh --restore puts it back on the Studio from that backup" '[ "$rc" = 0 ] && [ -f "$R/Project/Assets/Data/drop.txt" ] && [ -f "$bk/Assets/Data/drop.txt" ]'
check "T7c Preserved/ is untouched" '[ "$(cat "$R/Preserved/sync-20261213-142340/x")" = old ]'
rm -f "$R/Project/Assets/Data/drop.txt" "$R/Project/Assets/Data/drop.txt.meta"

# ---- T8: one-command rollback = exactly the earlier behaviour; and back
(cd "$P" && bash Tools/Cloud/sync-rollback.sh) > "$W/t8a.out" 2>&1
sync CloudOld --dry-run > /dev/null 2>&1; cp "$(newest_list)" "$W/t8-old.list"; sleep 1
sync Cloud --dry-run > "$W/t8-off.out" 2>&1; cp "$(newest_list)" "$W/t8-off.list"
items "$W/t8-old.list" > "$W/t8-old.items"; items "$W/t8-off.list" > "$W/t8-off.items"
check "T8a rollback: with protection off the transfer list equals the pre-protection tooling's, line for line" '[ -s "$W/t8-old.items" ] && cmp -s "$W/t8-old.items" "$W/t8-off.items"'
check "T8b rollback: the protected folders are exposed again (proof it is really off)" 'grep -qE "deleting .*Assets/FPSKit_Generated/WorldG3a/" "$W/t8-off.items"'
(cd "$P" && bash Tools/Cloud/sync-rollback.sh --on) > /dev/null 2>&1
sync Cloud --dry-run > "$W/t8c.out" 2>&1; rc=$?
check "T8c --on restores the protection" '[ "$rc" = 0 ] && grep -q "guard passed" "$W/t8c.out"'

echo "sync protection test: $pass passed, $fail failed (work folder $W)"
[ "$fail" = 0 ]
