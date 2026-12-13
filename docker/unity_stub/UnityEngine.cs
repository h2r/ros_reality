// Minimal, headless stand-in for the parts of the UnityEngine API used by
// Assets/Scripts/{WebsocketClient,TFListener,URDFParser}.cs.
//
// It is NOT Unity: there is no rendering, physics or transform hierarchy math.
// Transform.position/rotation simply store the last value written, which is all
// TFListener needs (its pivots are children of an identity root).
// Used only by the headless ROS <-> C# demo in docker/run_demo.sh.
using System;
using System.Collections.Generic;
using System.IO;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 operator *(float s, Vector3 v) { return new Vector3(s * v.x, s * v.y, s * v.z); }
        public static Vector3 operator *(Vector3 v, float s) { return new Vector3(s * v.x, s * v.y, s * v.z); }
        public override string ToString() { return string.Format("({0:F3}, {1:F3}, {2:F3})", x, y, z); }
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity { get { return new Quaternion(0f, 0f, 0f, 1f); } }
    }

    public static class Mathf
    {
        public const float Rad2Deg = 57.29578f;
        public const float Deg2Rad = 0.01745329f;
    }

    public static class Debug
    {
        public static bool Quiet = false;
        public static void Log(object message) { if (!Quiet) Console.WriteLine("[unity] " + message); }
        public static void LogWarning(object message) { Console.WriteLine("[unity][warn] " + message); }
        public static void LogError(object message) { Console.WriteLine("[unity][error] " + message); }
    }

    public class Object
    {
        public string name;
        public static Object Instantiate(Object original)
        {
            GameObject src = original as GameObject;
            if (src == null) return null;
            return new GameObject(src.name + "(Clone)");
        }
    }

    public class Transform
    {
        public GameObject gameObject;
        public Transform parent;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 localScale = new Vector3(1f, 1f, 1f);
        public void SetParent(Transform p) { parent = p; }
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject == null ? null : gameObject.transform; } }
    }

    public class Behaviour : Component { }

    public class MonoBehaviour : Behaviour { }

    public sealed class GameObject : Object
    {
        static readonly List<GameObject> scene = new List<GameObject>();
        readonly List<Component> components = new List<Component>();
        public Transform transform;

        public GameObject() : this("New Game Object") { }
        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform();
            transform.gameObject = this;
            scene.Add(this);
        }

        public static GameObject Find(string name)
        {
            foreach (GameObject g in scene) if (g.name == name) return g;
            return null;
        }

        public static IList<GameObject> All { get { return scene.AsReadOnly(); } }

        public T AddComponent<T>() where T : Component, new()
        {
            T c = new T();
            c.gameObject = this;
            c.name = name;
            components.Add(c);
            return c;
        }

        public T GetComponent<T>() where T : Component
        {
            foreach (Component c in components) { T t = c as T; if (t != null) return t; }
            return null;
        }
    }

    // Resources.Load looks the asset up under Assets/Resources (any extension)
    // and records whether it exists; it returns a placeholder GameObject.
    public static class Resources
    {
        public static string Root = "Assets/Resources";
        public static int Found = 0;
        public static List<string> Missing = new List<string>();

        public static Object Load(string path, Type systemTypeInstance)
        {
            string dir = Path.Combine(Root, Path.GetDirectoryName(path) ?? "");
            string stem = Path.GetFileName(path);
            bool ok = Directory.Exists(dir) && Array.Exists(Directory.GetFiles(dir),
                f => Path.GetFileNameWithoutExtension(f) == stem && !f.EndsWith(".meta", StringComparison.Ordinal));
            if (ok) Found++; else Missing.Add(path);
            GameObject placeholder = new GameObject("asset:" + path);
            return placeholder;
        }
    }
}
