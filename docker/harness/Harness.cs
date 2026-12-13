// Headless driver for the ROS Reality Unity scripts (no Unity, no VR headset).
//
// It builds the same objects the Unity scenes build (URDFParser on the bundled
// Baxter URDF, a WebsocketClient, a TFListener), calls their Awake/Start/Update
// methods the way the Unity player loop would, and talks to a real rosbridge
// server. At the end it writes the Unity-frame pose of every link pivot that
// TFListener moved, one per line:  <link> px py pz qx qy qz qw
//
// usage: mono harness.exe <urdf.xml> <ws://host:port> <out.txt> <seconds> [<Assets/Resources dir>]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using UnityEngine;

public static class Harness
{
    static void Call(object target, string method)
    {
        MethodInfo m = target.GetType().GetMethod(method,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (m == null) throw new MissingMethodException(target.GetType().Name, method);
        m.Invoke(target, null);
    }

    static string Fmt(float v) { return v.ToString("F4", CultureInfo.InvariantCulture); }

    public static int Main(string[] args)
    {
        if (args.Length < 4)
        {
            Console.WriteLine("usage: harness.exe <urdf.xml> <ws_url> <out.txt> <seconds>");
            return 2;
        }
        string urdf = args[0], url = args[1], outFile = args[2];
        double seconds = double.Parse(args[3], CultureInfo.InvariantCulture);
        if (args.Length > 4) Resources.Root = args[4];
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

        // 1. URDF -> scene objects (URDFParser.Awake)
        Debug.Quiet = true;
        GameObject root = new GameObject("Root");
        URDFParser parser = new GameObject("URDFParser").AddComponent<URDFParser>();
        parser.xmlPath = urdf;
        parser.root = root;
        Call(parser, "Awake");
        Debug.Quiet = false;
        List<GameObject> pivots = new List<GameObject>();
        foreach (GameObject g in GameObject.All)
            if (g.name.EndsWith("Pivot", StringComparison.Ordinal)) pivots.Add(g);
        Console.WriteLine("[harness] URDFParser: {0} link pivots created, {1} meshes found in Assets/Resources, {2} missing",
            pivots.Count, Resources.Found, Resources.Missing.Count);
        foreach (string m in Resources.Missing) Console.WriteLine("[harness]   missing mesh: " + m);

        // 2. WebsocketClient.Awake connects to rosbridge
        WebsocketClient wsc = new GameObject("WebsocketClient").AddComponent<WebsocketClient>();
        wsc.ip_address = url;
        Call(wsc, "Awake");
        DateTime t0 = DateTime.UtcNow;
        while (!wsc.IsConnected() && (DateTime.UtcNow - t0).TotalSeconds < 20) Thread.Sleep(100);
        if (!wsc.IsConnected()) { Console.WriteLine("[harness] could not connect to " + url); return 1; }
        Console.WriteLine("[harness] connected to rosbridge at " + url);

        // 3. TFListener.Start subscribes to /ros_unity; Update runs every frame
        TFListener tfl = new GameObject("TFListener").AddComponent<TFListener>();
        Call(tfl, "Start");

        // Unity -> ROS direction: the Ein command topic used by ArmController/TrajectoryController
        wsc.Advertise("ein/right/forth_commands", "std_msgs/String");

        GameObject hand = GameObject.Find("right_handPivot");
        float minX = float.MaxValue, maxX = float.MinValue;
        int frames = 0, sent = 0;
        t0 = DateTime.UtcNow;
        while ((DateTime.UtcNow - t0).TotalSeconds < seconds)
        {
            if (wsc.messages.ContainsKey(tfl.topic))
            {
                Call(tfl, "Update");
                frames++;
                if (hand != null)
                {
                    minX = Math.Min(minX, hand.transform.position.x);
                    maxX = Math.Max(maxX, hand.transform.position.x);
                }
            }
            if (frames > 0 && frames % 60 == 0)
            {
                wsc.SendEinMessage("osrr_demo_ping_" + sent, "right");
                sent++;
            }
            Thread.Sleep(16); // ~60 fps, as in the Unity player loop
        }
        Console.WriteLine("[harness] TFListener.Update ran {0} frames; sent {1} Ein command messages", frames, sent);
        if (hand != null && frames > 0)
            Console.WriteLine("[harness] right_hand pivot x range while the arm moved: {0} .. {1} (Unity frame)", Fmt(minX), Fmt(maxX));

        // 4. dump the final Unity-frame poses of the pivots TFListener moved
        int moved = 0;
        using (StreamWriter w = new StreamWriter(outFile))
        {
            foreach (GameObject p in pivots)
            {
                Transform t = p.transform;
                bool touched = t.position.x != 0f || t.position.y != 0f || t.position.z != 0f
                    || t.rotation.x != 0f || t.rotation.y != 0f || t.rotation.z != 0f || t.rotation.w != 1f;
                if (!touched) continue;
                moved++;
                string link = p.name.Substring(0, p.name.Length - "Pivot".Length);
                w.WriteLine(string.Join(" ", new string[] { link,
                    Fmt(t.position.x), Fmt(t.position.y), Fmt(t.position.z),
                    Fmt(t.rotation.x), Fmt(t.rotation.y), Fmt(t.rotation.z), Fmt(t.rotation.w) }));
            }
        }
        Console.WriteLine("[harness] {0} of {1} pivots were placed by TFListener; poses written to {2}", moved, pivots.Count, outFile);
        Call(wsc, "OnApplicationQuit");
        Thread.Sleep(300);
        return frames > 0 ? 0 : 1;
    }
}
