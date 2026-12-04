#!/usr/bin/env bash
# Ironclad for Google Play: builds the signed App Bundle android/ironclad.aab with Unity in batch mode
# (Ironclad.EditorTools.Shipyard.BuildPlayBundle). Batch mode, because the AdMob plugin resolves Android dependencies
# before every Android build and asks with a dialog that would stall an open Editor; batch mode takes the default.
# The project must not be open in an Editor: build from a second worktree so the main checkout stays on iOS:
#
#   git worktree add ../ironclad-android feat/android     # once; copying Library/ from the main checkout saves the import
#   ../ironclad-android/Tools/android-build.sh
#
# The upload key never enters the repo or the log: ~/.android-keys/ironclad-upload.properties (keystore=, alias=,
# password=, optional keypassword=; override with ANDROID_KEY_PROPERTIES) names ~/.android-keys/ironclad-upload.jks.
# Back both up: Play only takes bundles signed with that key (Play support can reset a lost upload key). The version
# code is the commit count, so it grows with every merge; override with ANDROID_VERSION_CODE. Set UNITY_LOCK to a lock
# file to wait for other batch Unity runs (flock). Exit status is 0 only when the bundle was built.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
KEYS="${ANDROID_KEY_PROPERTIES:-$HOME/.android-keys/ironclad-upload.properties}"
[ -r "$KEYS" ] || { echo "no upload key properties at $KEYS"; exit 1; }
if unity status 2>/dev/null | awk -v r="$ROOT" 'NF >= 5 && $3 == r' | grep -q .; then
  echo "an Editor has $ROOT open: close it (batch mode needs the project to itself)"; exit 1
fi
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")/Editor/Unity}"
[ -x "$UNITY" ] || { echo "no Unity at $UNITY"; exit 1; }

prop() { sed -n "s/^[[:space:]]*$1[[:space:]]*=[[:space:]]*//p" "$KEYS" | head -1; }
export ANDROID_KEYSTORE="$(prop keystore)" ANDROID_KEY_ALIAS="$(prop alias)"
export ANDROID_KEYSTORE_PASSWORD="$(prop password)" ANDROID_KEY_PASSWORD="$(prop keypassword)"
export ANDROID_VERSION_CODE="${ANDROID_VERSION_CODE:-$(git -C "$ROOT" rev-list --count HEAD)}"

BUNDLE="$ROOT/android/ironclad.aab" LOG="$ROOT/android/build.log"
mkdir -p "$ROOT/android"
rm -f "$ROOT/Temp/UnityLockfile"     # left behind by a killed Editor, it fails the batch run
started="$(date +%s)"
run=("$UNITY" -batchmode -quit -nographics -projectPath "$ROOT" -buildTarget Android
     -executeMethod Ironclad.EditorTools.Shipyard.BuildPlayBundle -logFile "$LOG")
set +e
if [ -n "${UNITY_LOCK:-}" ]; then flock "$UNITY_LOCK" "${run[@]}"; else "${run[@]}"; fi
code=$?
set -e
unset ANDROID_KEYSTORE_PASSWORD ANDROID_KEY_PASSWORD

grep -a "\[Ironclad\] Android build" "$LOG" | tail -1 || true
grep -aE "error CS|BUILD FAILED|What went wrong" -A3 "$LOG" | head -20 || true
[ "$code" -eq 0 ] || { echo "Unity exited $code (log: $LOG)"; exit "$code"; }
[ -f "$BUNDLE" ] && [ "$(stat -c %Y "$BUNDLE")" -ge "$started" ] || { echo "no new $BUNDLE"; exit 1; }
ls -lh "$BUNDLE"
echo "versionCode $ANDROID_VERSION_CODE: upload it to a Play Console testing track"
