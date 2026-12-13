#!/usr/bin/env python
"""Compare the Unity-frame link poses written by the C# harness with tf
(base -> link), applying the conversions used in TFListener.cs:
position (x, y, z)_ros -> (-x, z, -y)_unity, quaternion (x, y, z, w) -> (x, -z, y, w).
usage: check_poses.py <poses.txt> <min_links>"""
import sys

import rospy
import tf


def main():
    poses_file, min_links = sys.argv[1], int(sys.argv[2])
    rospy.init_node("osrr_check_poses")
    listener = tf.TransformListener()
    rospy.sleep(1.5)
    worst_p, worst_q, n, worst_link = 0.0, 0.0, 0, "-"
    with open(poses_file) as f:
        for line in f:
            parts = line.split()
            link, vals = parts[0], [float(v) for v in parts[1:]]
            try:
                (p, q) = listener.lookupTransform("base", link, rospy.Time(0))
            except (tf.LookupException, tf.ConnectivityException, tf.ExtrapolationException) as e:
                print("[check] no tf for %s: %s" % (link, e))
                continue
            exp_p = [-p[0], p[2], -p[1]]
            exp_q = [q[0], -q[2], q[1], q[3]]
            dp = max(abs(a - b) for a, b in zip(exp_p, vals[:3]))
            # q and -q are the same rotation
            dq = min(max(abs(a - b) for a, b in zip(exp_q, vals[3:])),
                     max(abs(a + b) for a, b in zip(exp_q, vals[3:])))
            if dp > worst_p:
                worst_p, worst_link = dp, link
            worst_q = max(worst_q, dq)
            n += 1
    print("[check] %d links compared with tf; max position error %.4f m (%s), max quaternion error %.4f"
          % (n, worst_p, worst_link, worst_q))
    ok = n >= min_links and worst_p < 0.002 and worst_q < 0.002
    print("[check] %s" % ("OK" if ok else "MISMATCH"))
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
