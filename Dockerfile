# ROS Reality (h2r/ros_reality, IROS 2018) - headless replication image.
#
# The project is a Unity 2017.4 + SteamVR scene (Windows, HTC Vive/Oculus); Unity and
# the VR runtime are proprietary and are NOT installed here. This image instead:
#   - compiles all runtime C# scripts of the Unity project with Mono against the
#     Unity 2017.4 assemblies already committed in ros_reality_Data/Managed;
#   - runs the ROS side (rosbridge + the upstream ros_reality_bridge unityNode.py on
#     ROS Melodic, robot_state_publisher on the bundled Baxter URDF, no robot);
#   - runs the repo's WebsocketClient.cs / TFListener.cs / URDFParser.cs unchanged on
#     Mono against a small UnityEngine stub and checks the link poses against tf.
#
# Build:  docker build --progress=plain -t osrr/h2r__ros_reality:demo .
# Run:    docker run --rm --cpus=3 --network none -e NVIDIA_VISIBLE_DEVICES=void \
#             osrr/h2r__ros_reality:demo            # ends with "[demo] RESULT: PASS|FAIL"
# Keep outputs: add  -v "$PWD/out:/out" -e OSRR_OUT=/out
# Longer run:   add  -e DEMO_SECONDS=30
# Shell:        docker run --rm -it osrr/h2r__ros_reality:demo bash
FROM ros:melodic-ros-base-bionic

SHELL ["/bin/bash", "-o", "pipefail", "-c"]
ENV DEBIAN_FRONTEND=noninteractive

# The base image already points apt at the frozen snapshots.ros.org/melodic/final repo.
RUN apt-get update && apt-get install -y --no-install-recommends \
        git \
        ros-melodic-rosbridge-server \
        ros-melodic-robot-state-publisher \
        ros-melodic-tf \
        mono-mcs mono-runtime libmono-system-xml4.0-cil libmono-system-core4.0-cil \
    && rm -rf /var/lib/apt/lists/*

# ROS-side companion package (not in this repo): h2r/ros_reality_bridge, pinned.
ARG BRIDGE_COMMIT=4b78e8c
RUN git clone https://github.com/h2r/ros_reality_bridge.git /opt/ros_reality_bridge \
    && git -C /opt/ros_reality_bridge checkout -q "${BRIDGE_COMMIT}"

COPY Assets /opt/ros_reality/Assets
COPY ros_reality_Data/Managed /opt/ros_reality/ros_reality_Data/Managed
COPY docker /opt/osrr

RUN useradd -m -s /bin/bash demo
USER demo
WORKDIR /home/demo
CMD ["/opt/osrr/run_demo.sh"]
