#!/usr/bin/env bash
# Play-tests one app file on the test phone (emulator) that is running, and fetches the pictures.
#   ./playtest.sh app/build/outputs/apk/debug/app-debug.apk pictures
# "adb -e" only ever talks to an emulator, never to a phone on a cable: this wipes Threeward on it first.
set -euo pipefail
app=$1 pictures=$2
adb -e install -r "$app"
adb -e install -r "$(dirname "$0")/playtest/build/outputs/apk/debug/playtest-debug.apk"
adb -e shell pm clear io.github.asseral1012.threeward
mkdir -p "$pictures"
adb -e shell am instrument -w io.github.asseral1012.threeward.playtest/androidx.test.runner.AndroidJUnitRunner | tee "$pictures/result.txt"
adb -e pull /sdcard/Download/playtest/. "$pictures"
grep -q '^OK (1 test)' "$pictures/result.txt"   # "am" itself says all is well, whatever the test said
