#!/usr/bin/env python
"""Publish Baxter joint states: wave every movable joint for a few seconds,
then hold the final (non-zero) pose so the Unity-side poses can be checked
against tf. Replaces the real robot's joint encoders in the headless demo."""
import math
import re

import rospy
from sensor_msgs.msg import JointState


def main():
    rospy.init_node("osrr_joint_wave")
    move_s = rospy.get_param("~move_seconds", 6.0)
    urdf = rospy.get_param("robot_description")
    joints = re.findall(r'<joint\s+name="([^"]+)"\s+type="(?:revolute|continuous|prismatic)"', urdf)
    pub = rospy.Publisher("joint_states", JointState, queue_size=10)
    rate = rospy.Rate(50)
    start = rospy.get_time()
    while not rospy.is_shutdown():
        t = min(rospy.get_time() - start, move_s)
        msg = JointState()
        msg.header.stamp = rospy.Time.now()
        msg.name = joints
        msg.position = [0.01 * math.sin(t) if "finger" in n
                        else 0.6 * math.sin(1.5 * t + 0.4 * i)
                        for i, n in enumerate(joints)]
        pub.publish(msg)
        rate.sleep()


if __name__ == "__main__":
    main()
