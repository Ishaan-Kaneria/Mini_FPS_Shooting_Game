#!/usr/bin/env bash
# Runs on the Studio. Checks an Android build artifact before anyone installs it, with the SDK tools of the installed Android
# module (build-tools 36.0.0): what it is, what it asks for, what it runs on, whether it is signed and aligned.
#
#   bash verify-apk.sh [path/to/FPSKit.apk]     (default: the cloud build's output)
#
# Exit 0 = installable as a side-loaded test build; 1 = a hard problem (listed). Read-only: never re-signs or rewrites the APK.
set -uo pipefail
APK="${1:-$HOME/FPSKitCloud/Project/Build/Cloud/Android/FPSKit.apk}"
ED="${FPSKIT_UNITY_DIR:-$HOME/UnityCloud/Editor}"
SDK="$ED/Data/PlaybackEngines/AndroidPlayer/SDK"
BT="$SDK/build-tools/36.0.0"
JAVA_HOME="$ED/Data/PlaybackEngines/AndroidPlayer/OpenJDK"; export JAVA_HOME PATH="$JAVA_HOME/bin:$PATH"
fail=0; bad() { echo "PROBLEM: $*"; fail=1; }

[ -f "$APK" ] || { echo "no APK at $APK"; exit 1; }
echo "apk: $APK"
echo "size: $(stat -c %s "$APK") bytes ($(( $(stat -c %s "$APK") / 1048576 )) MB), built $(date -u -r "$APK" +%F' '%H:%M) UTC"
unzip -tq "$APK" >/dev/null 2>&1 && echo "zip: intact" || bad "the zip is damaged"

# What the package says about itself.
B=$("$BT/aapt2" dump badging "$APK" 2>/dev/null) || bad "aapt2 cannot read the manifest"
echo "$B" | grep -E "^package:|^(min|target)SdkVersion|^native-code|^application-label:|^launchable-activity" | sed 's/^/  /'
perms=$(echo "$B" | sed -n "s/^uses-permission: name='\([^']*\)'.*/\1/p")
echo "permissions: ${perms:-none}" | tr '\n' ' '; echo
# Allowed (Docs/MULTIPLAYER.md "Network and privacy", 2026-12-07): INTERNET (loopback host, co-op), ACCESS_NETWORK_STATE
# (Unity's own network-state check) and the app's internal receiver permission. Anything else fails until reviewed and
# added here with its reason.
pkg=$(echo "$B" | sed -n "s/^package: name='\([^']*\)'.*/\1/p")
ALLOWED="android.permission.INTERNET android.permission.ACCESS_NETWORK_STATE $pkg.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"
for p in $perms; do
  case " $ALLOWED " in *" $p "*) ;; *) bad "unexpected permission $p (not in the allowed list)";; esac
done
tsdk=$(echo "$B" | sed -n "s/^targetSdkVersion:'\([0-9]*\)'/\1/p"); msdk=$(echo "$B" | sed -n "s/^minSdkVersion:'\([0-9]*\)'/\1/p")
echo "$B" | grep -q "^launchable-activity" || bad "no launchable activity (it would install but not open)"

# What it runs on: native libraries per ABI, and the size of each.
echo "native libraries:"
unzip -l "$APK" 'lib/*' 2>/dev/null | awk '$4 ~ /^lib\// {split($4,p,"/"); s[p[2]]+=$1; n[p[2]]++} END {for (a in s) printf "  %-12s %3d files %6.1f MB\n", a, n[a], s[a]/1048576}'
# Listing read first: `unzip | grep -q` fails under pipefail when grep stops early and unzip gets SIGPIPE (2026-12-07,
# a false "no libunity.so" on an APK that had it).
arm64=$(unzip -l "$APK" 'lib/arm64-v8a/*' 2>/dev/null)
grep -q 'lib/arm64-v8a/libunity.so' <<< "$arm64" || bad "no arm64-v8a libunity.so: it will not run on current 64-bit phones"

# Where the size goes.
echo "largest entries:"
unzip -lv "$APK" | awk 'NR>3 && $1 ~ /^[0-9]+$/ && NF>=8 {printf "  %7.1f MB stored %7.1f MB  %s\n", $1/1048576, $3/1048576, $8}' | sort -rn | head -6

# Signed and aligned (4-byte for resources; 16 KB pages for native libraries, required for Android 15+ devices).
if "$BT/apksigner" verify --print-certs "$APK" > /tmp/apksig.$$ 2>&1; then
  echo "signature: valid ($(grep -m1 'certificate DN' /tmp/apksig.$$ | sed 's/.*DN: //'))"
  grep -q "CN=Android Debug" /tmp/apksig.$$ && echo "  debug key: fine for side-loading tests; a store build needs the FPSKIT_* release key"
  "$BT/apksigner" verify -v "$APK" 2>/dev/null | grep -E "v[0-9].* scheme" | sed 's/^/  /'
else bad "signature does not verify: $(head -2 /tmp/apksig.$$ | tr '\n' ' ')"; fi
rm -f /tmp/apksig.$$
"$BT/zipalign" -c -P 16 4 "$APK" >/dev/null 2>&1 && echo "alignment: 4-byte + 16 KB pages OK" \
  || { "$BT/zipalign" -c 4 "$APK" >/dev/null 2>&1 && echo "alignment: 4-byte OK, NOT 16 KB page-aligned (Android 15+ devices with 16 KB pages may refuse native libraries)" || bad "not zip-aligned"; }

echo "install readiness: minSdk ${msdk:-?} (phones on Android $( case "${msdk:-0}" in 23) echo 6;; 24) echo 7;; 25) echo 7.1;; 26) echo 8;; 28) echo 9;; 29) echo 10;; 30) echo 11;; *) echo "API ${msdk:-?}";; esac ) and later), targetSdk ${tsdk:-?}"
[ $fail = 0 ] && echo "RESULT: installable as a side-loaded test build (adb install / file install); not tested on a device" || echo "RESULT: problems above"
exit $fail
