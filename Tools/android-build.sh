#!/usr/bin/env bash
# Ironclad for Google Play: builds the signed App Bundle android/ironclad.aab in the Unity Editor that has this
# project open (the local-only `unity` tool, as Tools/yard.py uses), the same way `yard.py ship` exports for iOS.
#
#   Tools/android-build.sh            then upload android/ironclad.aab in Play Console (or with the Play API)
#
# It switches the Editor to Android (a long reimport the first time; `yard.py ship` switches back to iOS), recompiles,
# and calls Ironclad.EditorTools.Shipyard.BuildPlayBundle. The upload key never enters the repo or the log:
# ~/.android-keys/ironclad-upload.properties (keystore=, alias=, password=; override with ANDROID_KEY_PROPERTIES)
# names ~/.android-keys/ironclad-upload.jks. Back both up: Play only takes bundles signed with that key (Play support
# can reset a lost upload key). The version code is the commit count, so it grows with every merge; override with
# ANDROID_VERSION_CODE. Exit status is 0 only when the bundle was built.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
KEYS="${ANDROID_KEY_PROPERTIES:-$HOME/.android-keys/ironclad-upload.properties}"
BUNDLE="$ROOT/android/ironclad.aab"
[ -r "$KEYS" ] || { echo "no upload key properties at $KEYS"; exit 1; }
CODE="${ANDROID_VERSION_CODE:-$(git -C "$ROOT" rev-list --count HEAD)}"

# The Editor's own stdout is its log; fall back to the shared Editor.log.
LOG="$HOME/.config/unity3d/Editor.log"
PID="$(unity status 2>/dev/null | awk -v r="$ROOT" 'NF >= 5 && $3 == r { print $5; exit }')"
[ -n "$PID" ] || { echo "no Editor has $ROOT open: unity open $ROOT --until-ready"; exit 1; }
[ -r "/proc/$PID/fd/1" ] && LOG="/proc/$PID/fd/1"

say() { unity command --project-path "$ROOT" "$@" >/dev/null 2>&1 || true; }
settle() { unity status --until-ready --project-path "$ROOT" >/dev/null 2>&1 || true; }
lines() { grep -ac "\[Ironclad\] Android build" "$LOG" 2>/dev/null || true; }

say editor.playmode stop
settle
say script eval --timeout 1800 --code \
  "if (UnityEditor.EditorUserBuildSettings.activeBuildTarget != UnityEditor.BuildTarget.Android) UnityEditor.EditorUserBuildSettings.SwitchActiveBuildTarget(UnityEditor.BuildTargetGroup.Android, UnityEditor.BuildTarget.Android); return 0;"
sleep 5
settle
unity recompile --project-path "$ROOT" >/dev/null 2>&1 || true
settle

before="$(lines)"
started="$(date +%s)"
say script eval --timeout 5400 --code "Ironclad.EditorTools.Shipyard.BuildPlayBundle(\"$KEYS\", $CODE); return 0;"
# The build can carry on after the eval returns: wait for its report line.
for _ in $(seq 1 720); do
  [ "$(lines)" -gt "$before" ] && break
  sleep 5
done
result="$(grep -a "\[Ironclad\] Android build" "$LOG" 2>/dev/null | tail -1 || true)"
echo "${result:-no Android build report in $LOG}"

# The build rewrites these settings; the project's own copies are the ones to keep (as after yard.py ship).
git -C "$ROOT" checkout -q -- Assets/Settings ProjectSettings/ProjectSettings.asset ProjectSettings/TimeManager.asset 2>/dev/null || true

case "$result" in *Succeeded*) ;; *) exit 1 ;; esac
[ -f "$BUNDLE" ] && [ "$(stat -c %Y "$BUNDLE")" -ge "$started" ] || { echo "no new $BUNDLE"; exit 1; }
ls -lh "$BUNDLE"
echo "versionCode $CODE: upload it to a Play Console testing track"
