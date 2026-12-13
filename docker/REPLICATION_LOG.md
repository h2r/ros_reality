---
venue: IROS
year: 2018
repo: h2r__ros_reality
url: https://github.com/h2r/ros_reality
commit: 03f5550
paper: "ROS Reality: A Virtual Reality Framework Using Consumer-Grade Hardware for ROS-Enabled Robots"
languages: C# (Unity 2017.4 scripts), Python (companion repo ros_reality_bridge)
ros: ROS 1 Melodic (upstream used Indigo/Kinetic with a Baxter)
upstream_docker: none
replication_files: Dockerfile, .dockerignore, docker/run_demo.sh, docker/demo.launch, docker/joint_wave.py, docker/check_poses.py, docker/unity_stub/UnityEngine.cs, docker/harness/Harness.cs
base_image: ros:melodic-ros-base-bionic
gpu_required: "no"
data: bundled (Baxter URDF in Assets/Resources); synthetic joint states
demo: compile all 115 runtime C# scripts against the bundled Unity 2017.4 assemblies; run the repo's WebsocketClient/TFListener/URDFParser on Mono (UnityEngine stub) against rosbridge + upstream ros_reality_bridge unityNode.py with a moving simulated Baxter; check poses against tf and Unity-to-ROS commands
run_command: docker build --progress=plain -t osrr/h2r__ros_reality:demo . && docker run --rm --cpus=3 --network none -e NVIDIA_VISIBLE_DEVICES=void osrr/h2r__ros_reality:demo
result: partial
result_detail: 115 C# files compile (0 errors); URDF to 61 pivots with 28/28 meshes found; 729 TFListener frames over rosbridge, 58 links match tf within 0.0005 m / 0.0005 quat; Ein commands reach ROS; Unity rendering, VR teleoperation and user study not run
fixes: no Unity editor, so a headless UnityEngine stub and driver run the repo scripts unchanged on Mono; Baxter replaced by robot_state_publisher with synthetic joint states; companion ros_reality_bridge cloned at 4b78e8c and run without Baxter SDK/Kinect; mesh lookup root made configurable for the stub
image_size: 1.63 GB
build_minutes: 2
work_minutes: 45
date: "2026-12-13"
---

## Summary

ROS Reality is a Unity 2017.4 + SteamVR project (Windows, HTC Vive) that shows a ROS robot
(Baxter) in VR over rosbridge websockets and sends teleoperation commands back. Unity, SteamVR
and VR headsets are proprietary/hardware and were not installed or used. What was replicated
headlessly in Docker (`--cpus=3`, CPU only, `--network none`):

1. all 115 runtime C# scripts of the Unity project (own scripts + SteamVR plugin, Editor folders
   excluded) compile with Mono `mcs` against the Unity 2017.4 assemblies committed in
   `ros_reality_Data/Managed`: 0 errors, 0 warnings;
2. the ROS-to-Unity data path ran end to end: the repo's own `WebsocketClient.cs`, `TFListener.cs`
   and `URDFParser.cs`, compiled unchanged against a small UnityEngine stub, talk to a real
   rosbridge server fed by the upstream companion node `unityNode.py` (h2r/ros_reality_bridge)
   with a simulated, moving Baxter (robot_state_publisher on the bundled URDF). After 12 s the 58
   moving link pivots placed by TFListener match tf after ROS-to-Unity axis conversion within
   0.0005 (the 3-decimal rounding of the wire format); the Unity-to-ROS direction (Ein commands
   on `/ein/right/forth_commands`) also works.

The paper's contribution (VR visualisation and teleoperation, and the user study comparing VR with
keyboard and monitor) could not be run, so the result is **partial**.

### Paper identification

The index had no title, URL or DOI. The repo README asks citers to use Whitney et al., *"Comparing
Robot Grasping Teleoperation across Desktop and Virtual Reality with ROS Reality"*, ISRR 2017, which
is not an IROS paper. The IROS 2018 paper from the same lab and code base is *"ROS Reality: A Virtual
Reality Framework Using Consumer-Grade Hardware for ROS-Enabled Robots"* by D. Whitney, E. Rosen,
D. Ullman, E. Phillips and S. Tellex (IROS 2018, Madrid), found by web search (researchr.org entry
WhitneyRUPT18; PDF at cs.brown.edu/people/er35/publications/rosreality.pdf). Its description
(Vive/Rift, ROS over the internet, URDF import, Baxter) matches this repository exactly. Confidence:
high. The ISRR 2017 paper uses the same software.

## Repository

- One commit (03f5550, 2019-04-23); a Unity project: `Assets/Scripts` (12 MonoBehaviours, ~1200
  lines), `Assets/SteamVR` (Valve plugin), `Assets/Plugins/websocket-sharp.dll`, scenes with
  hard-coded robot IPs, the Baxter URDF and meshes in `Assets/Resources/URDFs/Baxter` (meshes are
  git-LFS; the local clone only has pointer files, which is enough for existence checks), and a
  committed Windows build (`ros_reality.exe`, `UnityPlayer.dll`, `ros_reality_Data/`).
- The ROS side is the separate repo h2r/ros_reality_bridge (`unityNode.py` publishes all tf link
  poses relative to `base` as a string on `/ros_unity`; the launch file needs Baxter SDK, Kinect2,
  Ein). The README says it was only tested on Windows 10.
- No tests, no Docker files. No neural networks.

## Steps

1. Read README, scripts, scenes. `WebsocketClient.cs` implements the rosbridge JSON protocol by
   hand; `TFListener.cs` parses `link:[x,y,z]^[qx,qy,qz,qw];...`; `URDFParser.cs` builds
   `<link>Origin/<link>Pivot` objects from the URDF.
2. Compile check in `mono:6.12`: `mcs -langversion:4` over all 115 non-Editor `.cs` files with
   `-r:` every `ros_reality_Data/Managed/UnityEngine*.dll` + websocket-sharp: compiled
   (3 CS0109 warnings, suppressed in the demo). The 6 Editor scripts need `UnityEditor.dll`, which is
   not bundled, so they were skipped. The Unity assemblies are only referenced, never executed.
3. Headless runtime: Unity's runtime is native, so I wrote `docker/unity_stub/UnityEngine.cs`
   (Vector3/Quaternion/GameObject/Transform/Resources/Debug, no rendering, no hierarchy math) and
   `docker/harness/Harness.cs`, which builds the scene objects and calls `Awake/Start/Update` the way
   the player loop does. The three repo scripts are compiled unchanged.
4. ROS side on Melodic (Python 2, so upstream `unityNode.py` runs unchanged): `demo.launch` with
   robot_state_publisher on the bundled URDF + rosbridge_websocket; `joint_wave.py` waves all 19
   movable joints for 6 s and then holds a non-zero pose; `check_poses.py` compares the Unity-frame
   poses with `tf` base->link using the inverse of TFListener's axis conversion.
5. First run failed: `roslaunch --wait` waited for an external master ("roscore did not start"),
   and the stub's `Resources` root was relative to the working dir ("0 meshes found, 28 missing").
   Fixed (no `--wait`; Resources root passed to the harness); added timeouts around the client and
   the checker so a failure cannot hang.
6. Dropped an apt-key workaround: the `ros:melodic-ros-base-bionic` image already uses the frozen
   `snapshots.ros.org/melodic/final` repo, and it still works. Rebuilt (1.7 min), PASS twice (with
   and without an output volume), as non-root user `demo`.
7. Note: `WebsocketClient.OnMessageHandler` parses rosbridge JSON by fixed offsets
   (`Substring(12)`, keys in order `topic`, `msg`). This still works with rosbridge_server
   0.11.16 (Melodic). Newer rosbridge versions that emit `op` first would break it.

## Result

```
[demo] step 1: compile the Unity project's runtime scripts against the bundled Unity 2017.4 assemblies
[demo] compiled 115 C# files -> Assembly-CSharp.dll, 0 errors, 0 warnings
[demo] step 3: start ROS (robot_state_publisher, rosbridge on port 9090, joint_wave, unityNode.py)
[demo] /ros_unity sample: data: "left_torso_itb:[-0.089,0.156,0.389]^[-0.0,0.707,0.707,0.0];dummyhead1:[0.06,0.0,0.686]^[0.0,0.0,-0.185,0.983];...
[harness] URDFParser: 61 link pivots created, 28 meshes found in Assets/Resources, 0 missing
[unity] WebSocket connected!
[harness] TFListener.Update ran 729 frames; sent 12 Ein command messages
[harness] right_hand pivot x range while the arm moved: -1.0060 .. -0.2320 (Unity frame)
[harness] 58 of 61 pivots were placed by TFListener; poses written to /out/poses.txt
[check] 58 links compared with tf; max position error 0.0005 m (right_hand_accelerometer), max quaternion error 0.0005
[check] OK
[demo] Ein commands received on /ein/right/forth_commands: 3
[demo] RESULT: PASS
```
The 3 pivots that were not moved (`base`, `pedestal`, `torso`) are at the identity relative to `base`.

## How to reproduce

```
git clone -b osrr-replication https://github.com/OpenSourceRoboticsRepos/h2r__ros_reality.git
cd h2r__ros_reality
docker build --progress=plain -t osrr/h2r__ros_reality:demo .
docker run --rm --cpus=3 --network none -e NVIDIA_VISIBLE_DEVICES=void osrr/h2r__ros_reality:demo
# keep outputs (poses.txt, logs, Assembly-CSharp.dll):
docker run --rm --cpus=3 --network none -e NVIDIA_VISIBLE_DEVICES=void -v "$PWD/out:/out" -e OSRR_OUT=/out osrr/h2r__ros_reality:demo
```
No git LFS is needed. The build clones h2r/ros_reality_bridge at commit 4b78e8c. On hosts whose
default runtime is not nvidia, `-e NVIDIA_VISIBLE_DEVICES=void` does nothing.

## Limitations / notes

- **Not run:** the Unity editor/player, SteamVR, the HTC Vive/Oculus headset and controllers,
  rendering of the robot and meshes, the scenes (PositionControl, TrajectoryControl, web), the
  camera, depth and Kinect point-cloud listeners, Ein/Baxter execution of commands, and the paper's
  user study (cup stacking, VR vs keyboard). The committed Windows `ros_reality.exe` was not run
  (proprietary Unity player, Windows/VR).
- The UnityEngine stub is my own minimal stand-in, not Unity. It checks the repo's parsing, protocol
  and coordinate-conversion code, not Unity behaviour (no transform hierarchy; TFListener writes
  world poses of pivots under an identity root, so this is equivalent here).
- The robot is simulated by robot_state_publisher with synthetic joint states. The Baxter SDK,
  Kinect2 and Ein parts of `ros_reality_bridge.launch` were not used, only `unityNode.py`.
- Meshes are git-LFS. The check only confirms that every URDF mesh reference resolves to a file in
  `Assets/Resources` (28/28), not that the mesh contents load.
- ROS 1 ignores `ROS_DOMAIN_ID` (passed as 37 anyway). The container runs with `--network none`.
- Ran with `--cpus=3`, CPU only, no GPU used.
