#!/bin/bash
# Headless ROS Reality demo (no Unity editor, no VR headset).
#  1. compile every runtime C# script of the Unity project (Assets/**/*.cs, Editor
#     folders excluded) with Mono against the Unity 2017.4 assemblies bundled in
#     ros_reality_Data/Managed (compile check only; Unity is not run);
#  2. compile WebsocketClient.cs, TFListener.cs and URDFParser.cs unchanged against a
#     small UnityEngine stub (docker/unity_stub) plus a driver (docker/harness);
#  3. start ROS (robot_state_publisher on the bundled Baxter URDF with moving joints,
#     rosbridge, and the upstream ros_reality_bridge unityNode.py);
#  4. run the C# client: it parses the URDF, connects to rosbridge, receives /ros_unity,
#     places every link, and publishes Ein commands back to ROS;
#  5. compare the Unity-frame link poses with tf and check the commands reached ROS.
# Ends with "[demo] RESULT: PASS" or "[demo] RESULT: FAIL".
set -u
REPO=${ROS_REALITY_DIR:-/opt/ros_reality}
BRIDGE=${ROS_REALITY_BRIDGE_DIR:-/opt/ros_reality_bridge}
OUT=${OSRR_OUT:-$(mktemp -d)}
SECONDS_RUN=${DEMO_SECONDS:-12}
PORT=${ROSBRIDGE_PORT:-9090}
URDF="$REPO/Assets/Resources/URDFs/Baxter/standard_baxter_urdf.xml"
mkdir -p "$OUT"
export ROS_MASTER_URI=http://localhost:11311 ROS_HOSTNAME=localhost
# shellcheck disable=SC1091
source /opt/ros/melodic/setup.bash
fail=0
pids=()
cleanup() {
  for p in "${pids[@]}"; do kill -INT "$p" 2>/dev/null; done
  sleep 2
  for p in "${pids[@]}"; do kill -9 "$p" 2>/dev/null; done
}
trap cleanup EXIT

echo "[demo] step 1: compile the Unity project's runtime scripts against the bundled Unity 2017.4 assemblies"
mapfile -t SRCS < <(find "$REPO/Assets" -name '*.cs' -not -path '*/Editor/*' | sort)
REFS=()
for d in "$REPO"/ros_reality_Data/Managed/UnityEngine*.dll; do REFS+=("-r:$d"); done
if mcs -langversion:4 -target:library -nowarn:0618,0414,0219,0169,0649,0109 \
     -out:"$OUT/Assembly-CSharp.dll" "${REFS[@]}" -r:"$REPO/Assets/Plugins/websocket-sharp.dll" \
     -r:System.Xml.dll "${SRCS[@]}" > "$OUT/compile_unity.log" 2>&1; then
  echo "[demo] compiled ${#SRCS[@]} C# files -> Assembly-CSharp.dll, 0 errors, $(grep -c 'warning CS' "$OUT/compile_unity.log") warnings"
else
  cat "$OUT/compile_unity.log"; echo "[demo] Unity script compile check failed"; fail=1
fi

echo "[demo] step 2: build the headless client (repo scripts + UnityEngine stub + driver)"
cp "$REPO/Assets/Plugins/websocket-sharp.dll" "$OUT/"
mcs -target:library -out:"$OUT/UnityEngine.dll" /opt/osrr/unity_stub/UnityEngine.cs || fail=1
mcs -langversion:4 -nowarn:0414,0219,0169,0649 -out:"$OUT/harness.exe" -r:"$OUT/UnityEngine.dll" \
    -r:"$OUT/websocket-sharp.dll" -r:System.Xml.dll /opt/osrr/harness/Harness.cs \
    "$REPO/Assets/Scripts/WebsocketClient.cs" "$REPO/Assets/Scripts/TFListener.cs" \
    "$REPO/Assets/Scripts/URDFParser.cs" || fail=1

echo "[demo] step 3: start ROS (robot_state_publisher, rosbridge on port $PORT, joint_wave, unityNode.py)"
roslaunch /opt/osrr/demo.launch urdf:="$URDF" port:="$PORT" > "$OUT/roslaunch.log" 2>&1 &
pids+=($!)
roscore_ok=0
for _ in $(seq 1 60); do rostopic list >/dev/null 2>&1 && roscore_ok=1 && break; sleep 0.5; done
[ "$roscore_ok" = 1 ] || { echo "[demo] roscore did not start"; cat "$OUT/roslaunch.log"; echo "[demo] RESULT: FAIL"; exit 1; }
sleep 2
python /opt/osrr/joint_wave.py _move_seconds:="$((SECONDS_RUN / 2))" > "$OUT/joint_wave.log" 2>&1 &
pids+=($!)
sleep 1
python "$BRIDGE/src/unityNode.py" > "$OUT/unityNode.log" 2>&1 &
pids+=($!)
rostopic echo -n 3 /ein/right/forth_commands > "$OUT/ein_commands.txt" 2>&1 &
pids+=($!)
for _ in $(seq 1 40); do
  timeout 2 rostopic echo -n 1 /ros_unity >/dev/null 2>&1 && break; sleep 0.5
done
echo "[demo] /ros_unity sample: $(timeout 3 rostopic echo -n 1 /ros_unity 2>/dev/null | head -c 160)..."

echo "[demo] step 4: run the C# client for ${SECONDS_RUN} s"
timeout $((SECONDS_RUN + 60)) mono "$OUT/harness.exe" "$URDF" "ws://localhost:$PORT" "$OUT/poses.txt" "$SECONDS_RUN" "$REPO/Assets/Resources" || fail=1

echo "[demo] step 5: compare Unity-frame poses with tf"
timeout 60 python /opt/osrr/check_poses.py "$OUT/poses.txt" 40 || fail=1
sleep 1
n_cmd=$(grep -c 'osrr_demo_ping' "$OUT/ein_commands.txt" || true)
echo "[demo] Ein commands received on /ein/right/forth_commands: ${n_cmd}"
[ "${n_cmd:-0}" -ge 1 ] || { fail=1; head -5 "$OUT/ein_commands.txt"; }
echo "[demo] outputs in $OUT"
if [ "$fail" = 0 ]; then echo "[demo] RESULT: PASS"; else echo "[demo] RESULT: FAIL"; fi
exit "$fail"
