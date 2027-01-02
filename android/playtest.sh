#!/usr/bin/env bash
# Play-tests one app file on the test phone (emulator) that is running, and fetches the pictures.
#   ./playtest.sh app/build/outputs/apk/debug/app-debug.apk pictures
set -euo pipefail
# This wipes Threeward on the phone, so it must be an emulator. "adb -e" alone would also take a real phone on the Wi-Fi.
export ANDROID_SERIAL=$(adb -e get-serialno)
[[ $ANDROID_SERIAL == emulator-* ]] || { echo "Start the test phone first."; exit 1; }

app=$1 pictures=$2 here=$(dirname "$0")
tests=$here/../tests
mkdir -p "$pictures"

adb install -r "$app"
adb install -r "$here/playtest/build/outputs/apk/debug/playtest-debug.apk"
adb shell pm clear io.github.asseral1012.threeward
adb shell settings put global hide_error_dialogs 1           # a phone that has just started is slow, and says so in a box over the app
adb shell settings put secure show_ime_with_hard_keyboard 1   # the keyboard on the screen, although the computer has one too

# The files that PlayTest.kt hands to the phone one by one. Two slashes, or Git Bash on Windows changes the path.
files=$(mktemp -d)
cp "$tests/vectors.json" "$files"
cp "$tests/fixture-vault.pv" "$files/vault.pv"
cp "$tests/fixture-vault-2.pv" "$files/another-vault.pv"
head -c -50 "$tests/fixture-vault.pv" > "$files/cut-off.pv"
LC_ALL=C sed 's/"revision":2/"revision":1/' "$tests/fixture-vault.pv" > "$files/older.pv"
adb shell rm -rf //sdcard/playtest
adb shell mkdir -p //sdcard/playtest/pictures
adb push "$files"/* //sdcard/playtest/
rm -r "$files"

adb shell am instrument -w io.github.asseral1012.threeward.playtest/androidx.test.runner.AndroidJUnitRunner | tee "$pictures/result.txt"
adb pull //sdcard/playtest/pictures/. "$pictures"
grep -q '^OK (1 test)' "$pictures/result.txt"   # "am" itself says all is well, whatever the test said
