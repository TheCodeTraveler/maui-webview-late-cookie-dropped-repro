#!/usr/bin/env bash
# Runs one case on the booted emulator: Android sends and keeps the new cookie in every case
set -u -o pipefail

case="${1:?usage: run-android.sh <case>}"
package="com.example.latecookierepro"
log="results/android-$case.log"
mkdir -p results

apk=$(find bin/Release -name "$package-Signed.apk" | head -1)
[ -n "$apk" ] || { echo "No signed APK found."; exit 1; }
# Every case starts without stored cookies
adb uninstall "$package" > /dev/null 2>&1
adb install "$apk" || { sleep 10; adb install -r "$apk"; } || exit 1

{ echo "API $(adb shell getprop ro.build.version.sdk | tr -d '\r')"; adb shell getprop ro.build.fingerprint | tr -d '\r'; adb shell dumpsys webviewupdate | grep -m1 "Current WebView package" | tr -d '\r'; } | tee results/device.txt
adb logcat -c
adb logcat -v threadtime -s COOKIEREPRO:I AndroidRuntime:E > "$log" &
logcat=$!
trap 'kill "$logcat" 2> /dev/null' EXIT
adb shell am start -W -n "$package/.MainActivity" -e case "$case"

for _ in $(seq 1 60); do
    sleep 2
    if grep -aq "case=$case DONE" "$log"; then break; fi
done
sleep 3
adb exec-out screencap -p > "results/android-$case.png"

grep -a "COOKIEREPRO\|AndroidRuntime" "$log"

grep -aq "case=$case DONE sent=yes inContainer=yes" "$log" &&
    grep -a "case=$case REQUEST GET /account " "$log" | grep -q "token=fresh" || {
    echo "NOT AS EXPECTED: expected the new cookie to be sent and kept"
    exit 1
}
echo "AS EXPECTED: the new cookie was sent and kept"
