#!/usr/bin/env bash
# Runs every case on a new simulator: following a link loses the new cookie or value, the other cases send and keep it
set -u -o pipefail

bundle="com.example.latecookierepro"
mkdir -p results
rm -f results/ios-results.txt
app=$(find bin/Release/net11.0-ios/iossimulator-arm64 -maxdepth 1 -name "*.app" | head -1)
[ -n "$app" ] || { echo "No app found."; exit 1; }

runtime="com.apple.CoreSimulator.SimRuntime.iOS-27-2"
device=$(xcrun simctl create "${DEVICE_NAME:-late-cookie-repro}" com.apple.CoreSimulator.SimDeviceType.iPhone-17-Pro "$runtime") || exit 1
trap 'xcrun simctl shutdown "$device"; xcrun simctl delete "$device"' EXIT
xcrun simctl bootstatus "$device" -b

failed=0
for case in link changed source workaround; do
    log="results/ios-$case.log"
    # Every case starts without stored cookies
    xcrun simctl uninstall "$device" "$bundle" > /dev/null 2>&1
    xcrun simctl install "$device" "$app" || exit 1
    SIMCTL_CHILD_REPRO_CASE="$case" xcrun simctl launch --console --terminate-running-process "$device" "$bundle" > "$log" 2>&1 &
    launch=$!
    for _ in $(seq 1 60); do
        sleep 2
        grep -aq "case=$case DONE" "$log" && break
        kill -0 "$launch" 2> /dev/null || break
    done
    sleep 3
    xcrun simctl io "$device" screenshot "results/ios-$case.png"

    echo "--- $case"
    grep -a "COOKIEREPRO" "$log"
    expected="sent=yes inContainer=yes"
    [[ $case != link && $case != changed ]] || expected="sent=no inContainer=no"
    actual=$(grep -a -o "case=$case DONE sent=[a-z]* inContainer=[a-z]*" "$log" | head -1 | sed "s/.* DONE //")
    echo "RESULT ios case=$case ${actual:-unknown}, expected $expected" | tee -a results/ios-results.txt
    [ "$actual" = "$expected" ] || failed=1
    xcrun simctl terminate "$device" "$bundle" > /dev/null 2>&1
    wait "$launch"
done

exit "$failed"
