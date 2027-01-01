#!/usr/bin/env bash
# Play-tests one app file on the test phone (emulator) that is running, and fetches the pictures.
#   ./playtest.sh app/build/outputs/apk/debug/app-debug.apk pictures
# "adb -e" only ever talks to an emulator, never to a phone on a cable: this wipes Threeward on it first.
set -euo pipefail
app=$1 pictures=$2 here=$(dirname "$0")
tests=$here/../tests

adb -e install -r "$app"
adb -e install -r "$here/playtest/build/outputs/apk/debug/playtest-debug.apk"
adb -e shell pm clear io.github.asseral1012.threeward
adb -e shell settings put global hide_error_dialogs 1           # a phone that has just started is slow, and says so in a box over the app
adb -e shell settings put secure show_ime_with_hard_keyboard 1   # the keyboard on the screen, although the computer has one too

# The files that PlayTest.kt brings over. Two slashes, or Git Bash on Windows changes the phone's paths.
files=$(mktemp -d)
cp "$tests/vectors.json" "$files"
cp "$tests/fixture-vault.pv" "$files/vault.pv"
cp "$tests/fixture-vault-2.pv" "$files/another-vault.pv"
head -c -50 "$tests/fixture-vault.pv" > "$files/cut-off.pv"
LC_ALL=C sed 's/"revision":2/"revision":1/' "$tests/fixture-vault.pv" > "$files/older.pv"
adb -e push "$files"/* //sdcard/Download/
rm -r "$files"

mkdir -p "$pictures"
adb -e shell am instrument -w io.github.asseral1012.threeward.playtest/androidx.test.runner.AndroidJUnitRunner | tee "$pictures/result.txt"
adb -e pull //sdcard/Download/playtest/. "$pictures"
grep -q '^OK (1 test)' "$pictures/result.txt"   # "am" itself says all is well, whatever the test said
