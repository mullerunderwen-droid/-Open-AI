using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace UnityEngine
{
    // =========================================================================
    // Core Object & Component Hierarchy
    // =========================================================================

    public class Object
    {
        private static int _nextId = 1000;
        private readonly int _instanceId;
        public string name { get; set; }

        public Object()
        {
            _instanceId = ++_nextId;
            name = GetType().Name;
        }

        public int GetInstanceID() => _instanceId;

        public static void Destroy(Object obj, float t = 0f)
        {
            if (obj is GameObject go)
            {
                go.SetActive(false);
                if (go.transform.parent != null)
                {
                    go.transform.SetParent(null);
                }
            }
            else if (obj is Component comp)
            {
                comp.gameObject?._RemoveComponent(comp);
            }
        }

        public static void DestroyImmediate(Object obj) => Destroy(obj);

        public static T[] FindObjectsByType<T>(FindObjectsSortMode sortMode) where T : Object => new T[0];

        public static T Instantiate<T>(T original) where T : Object
        {
            if (original == null) return null;
            if (original is GameObject go)
            {
                var clone = new GameObject(go.name + "(Clone)");
                clone.transform.position = go.transform.position;
                clone.transform.rotation = go.transform.rotation;
                clone.transform.localScale = go.transform.localScale;
                foreach (var c in go._components)
                {
                    if (c is Transform) continue;
                    var compClone = clone.AddComponent(c.GetType());
                    _CopyFields(c, compClone);
                }
                return clone as T;
            }
            return (T)Activator.CreateInstance(original.GetType());
        }

        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation) where T : Object
        {
            var inst = Instantiate(original);
            if (inst is GameObject go)
            {
                go.transform.position = position;
                go.transform.rotation = rotation;
            }
            else if (inst is Component c)
            {
                c.transform.position = position;
                c.transform.rotation = rotation;
            }
            return inst;
        }

        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation, Transform parent) where T : Object
        {
            var inst = Instantiate(original, position, rotation);
            if (inst is GameObject go) go.transform.SetParent(parent);
            else if (inst is Component c) c.transform.SetParent(parent);
            return inst;
        }

        public static T Instantiate<T>(T original, Transform parent) where T : Object
        {
            var inst = Instantiate(original);
            if (inst is GameObject go) go.transform.SetParent(parent);
            else if (inst is Component c) c.transform.SetParent(parent);
            return inst;
        }

        public static Object Instantiate(Object original) => Instantiate<Object>(original);

        public static bool operator ==(Object a, Object b)
        {
            bool aNull = ReferenceEquals(a, null);
            bool bNull = ReferenceEquals(b, null);
            if (aNull && bNull) return true;
            if (aNull || bNull) return false;
            return ReferenceEquals(a, b);
        }

        public static bool operator !=(Object a, Object b) => !(a == b);

        public override bool Equals(object other)
        {
            if (other is Object o) return this == o;
            return false;
        }

        public override int GetHashCode() => _instanceId;

        public static implicit operator bool(Object obj) => !ReferenceEquals(obj, null);

        public override string ToString() => $"{name} ({GetType().Name})";

        private static void _CopyFields(object src, object dst)
        {
            if (src == null || dst == null) return;
            var fields = src.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var f in fields)
            {
                try { f.SetValue(dst, f.GetValue(src)); } catch { }
            }
        }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject?.transform;
        public new string name { get => gameObject?.name ?? base.name; set { if (gameObject != null) gameObject.name = value; else base.name = value; } }
        public string tag { get => gameObject?.tag ?? ""; set { if (gameObject != null) gameObject.tag = value; } }

        public T GetComponent<T>() where T : class => gameObject?.GetComponent<T>();
        public Component GetComponent(Type type) => gameObject?.GetComponent(type);
        public T[] GetComponents<T>() where T : class => gameObject?.GetComponents<T>() ?? new T[0];
        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class => gameObject?.GetComponentInChildren<T>(includeInactive);
        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class => gameObject?.GetComponentsInChildren<T>(includeInactive) ?? new T[0];
        public T GetComponentInParent<T>() where T : class => gameObject?.GetComponentInParent<T>();
        public T[] GetComponentsInParent<T>() where T : class => gameObject?.GetComponentsInParent<T>() ?? new T[0];

        public void SendMessage(string methodName, object value = null, SendMessageOptions options = SendMessageOptions.RequireReceiver)
        {
            gameObject?.SendMessage(methodName, value, options);
        }
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
        public bool isActiveAndEnabled => enabled && (gameObject?.activeInHierarchy ?? false);
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) => new Coroutine(routine);
        public Coroutine StartCoroutine(string methodName, object value = null) => new Coroutine(null);
        public void StopCoroutine(Coroutine routine) { }
        public void StopCoroutine(IEnumerator routine) { }
        public void StopAllCoroutines() { }
        public void CancelInvoke() { }
        public void CancelInvoke(string methodName) { }
        public void Invoke(string methodName, float time) { }
        public void InvokeRepeating(string methodName, float time, float repeatRate) { }
        public bool IsInvoking(string methodName) => false;
        public static void print(object message) => Debug.Log(message);
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject => Activator.CreateInstance<T>();
        public static ScriptableObject CreateInstance(Type type) => (ScriptableObject)Activator.CreateInstance(type);
    }

    public sealed class GameObject : Object
    {
        internal readonly List<Component> _components = new List<Component>();
        public Transform transform { get; }
        public int layer { get; set; } = 0;
        public string tag { get; set; } = "Untagged";
        public bool isStatic { get; set; } = false;
        public bool activeSelf { get; private set; } = true;
        public bool activeInHierarchy => activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);

        public GameObject() : this("New Game Object") { }

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform { gameObject = this };
            _components.Add(transform);
            _allGameObjects.Add(this);
        }

        public GameObject(string name, params Type[] components) : this(name)
        {
            if (components != null)
            {
                foreach (var t in components) AddComponent(t);
            }
        }

        public void SetActive(bool value)
        {
            activeSelf = value;
        }

        public T AddComponent<T>() where T : Component
        {
            var comp = (T)Activator.CreateInstance(typeof(T));
            comp.gameObject = this;
            _components.Add(comp);
            _InvokeMethod(comp, "Awake");
            return comp;
        }

        public Component AddComponent(Type componentType)
        {
            var comp = (Component)Activator.CreateInstance(componentType);
            comp.gameObject = this;
            _components.Add(comp);
            _InvokeMethod(comp, "Awake");
            return comp;
        }

        public T GetComponent<T>() where T : class
        {
            for (int i = 0; i < _components.Count; i++)
            {
                if (_components[i] is T match) return match;
            }
            return null;
        }

        public Component GetComponent(Type type)
        {
            for (int i = 0; i < _components.Count; i++)
            {
                if (type.IsAssignableFrom(_components[i].GetType())) return _components[i];
            }
            return null;
        }

        public T[] GetComponents<T>() where T : class
        {
            var list = new List<T>();
            for (int i = 0; i < _components.Count; i++)
            {
                if (_components[i] is T match) list.Add(match);
            }
            return list.ToArray();
        }

        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class
        {
            var self = GetComponent<T>();
            if (self != null) return self;
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (!includeInactive && !child.gameObject.activeSelf) continue;
                var found = child.GetComponentInChildren<T>(includeInactive);
                if (found != null) return found;
            }
            return null;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class
        {
            var list = new List<T>();
            _CollectComponentsInChildren(transform, list, includeInactive);
            return list.ToArray();
        }

        public T GetComponentInParent<T>() where T : class
        {
            Transform p = transform;
            while (p != null)
            {
                var found = p.GetComponent<T>();
                if (found != null) return found;
                p = p.parent;
            }
            return null;
        }

        public T[] GetComponentsInParent<T>() where T : class
        {
            var list = new List<T>();
            Transform p = transform;
            while (p != null)
            {
                var found = p.GetComponent<T>();
                if (found != null) list.Add(found);
                p = p.parent;
            }
            return list.ToArray();
        }

        public void SendMessage(string methodName, object value = null, SendMessageOptions options = SendMessageOptions.RequireReceiver)
        {
            foreach (var c in _components)
            {
                _InvokeMethod(c, methodName, value);
            }
        }

        internal void _RemoveComponent(Component c) => _components.Remove(c);

        private static void _CollectComponentsInChildren<T>(Transform t, List<T> list, bool includeInactive) where T : class
        {
            if (!includeInactive && !t.gameObject.activeSelf) return;
            var comps = t.gameObject.GetComponents<T>();
            list.AddRange(comps);
            for (int i = 0; i < t.childCount; i++)
            {
                _CollectComponentsInChildren(t.GetChild(i), list, includeInactive);
            }
        }

        private static void _InvokeMethod(object target, string name, object arg = null)
        {
            try
            {
                var m = target.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (m != null)
                {
                    var pars = m.GetParameters();
                    if (pars.Length == 0) m.Invoke(target, null);
                    else if (pars.Length == 1) m.Invoke(target, new[] { arg });
                }
            }
            catch { }
        }

        private static readonly List<GameObject> _allGameObjects = new List<GameObject>();
        public static GameObject Find(string name) => _allGameObjects.Find(g => g.name == name);
        public static GameObject FindWithTag(string tag) => _allGameObjects.Find(g => g.tag == tag);
        public static GameObject[] FindGameObjectsWithTag(string tag) => _allGameObjects.FindAll(g => g.tag == tag).ToArray();

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            var go = new GameObject(type.ToString());
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>();
            switch (type)
            {
                case PrimitiveType.Sphere: go.AddComponent<SphereCollider>(); break;
                case PrimitiveType.Capsule: go.AddComponent<CapsuleCollider>(); break;
                case PrimitiveType.Cylinder: go.AddComponent<CapsuleCollider>(); break;
                case PrimitiveType.Cube: go.AddComponent<BoxCollider>(); break;
                case PrimitiveType.Plane: case PrimitiveType.Quad: go.AddComponent<MeshCollider>(); break;
            }
            return go;
        }
    }

    public class Transform : Component, IEnumerable
    {
        private Vector3 _localPosition = Vector3.zero;
        private Quaternion _localRotation = Quaternion.identity;
        private Vector3 _localScale = Vector3.one;
        private Transform _parent;
        private readonly List<Transform> _children = new List<Transform>();

        public Vector3 localPosition
        {
            get => _localPosition;
            set => _localPosition = value;
        }

        public Quaternion localRotation
        {
            get => _localRotation;
            set => _localRotation = value;
        }

        public Vector3 localEulerAngles
        {
            get => _localRotation.eulerAngles;
            set => _localRotation = Quaternion.Euler(value);
        }

        public Vector3 localScale
        {
            get => _localScale;
            set => _localScale = value;
        }

        public Vector3 position
        {
            get
            {
                if (_parent == null) return _localPosition;
                return _parent.TransformPoint(_localPosition);
            }
            set
            {
                if (_parent == null) _localPosition = value;
                else _localPosition = _parent.InverseTransformPoint(value);
            }
        }

        public Quaternion rotation
        {
            get
            {
                if (_parent == null) return _localRotation;
                return _parent.rotation * _localRotation;
            }
            set
            {
                if (_parent == null) _localRotation = value;
                else _localRotation = Quaternion.Inverse(_parent.rotation) * value;
            }
        }

        public Vector3 eulerAngles
        {
            get => rotation.eulerAngles;
            set => rotation = Quaternion.Euler(value);
        }

        public Vector3 lossyScale
        {
            get
            {
                if (_parent == null) return _localScale;
                return Vector3.Scale(_parent.lossyScale, _localScale);
            }
        }

        public Vector3 forward => rotation * Vector3.forward;
        public Vector3 back => -forward;
        public Vector3 up => rotation * Vector3.up;
        public Vector3 down => -up;
        public Vector3 right => rotation * Vector3.right;
        public Vector3 left => -right;

        public Transform parent
        {
            get => _parent;
            set => SetParent(value);
        }

        public Transform root
        {
            get
            {
                Transform cur = this;
                while (cur._parent != null) cur = cur._parent;
                return cur;
            }
        }

        public int childCount => _children.Count;

        public Transform GetChild(int index) => (index >= 0 && index < _children.Count) ? _children[index] : null;

        public void SetParent(Transform newParent, bool worldPositionStays = true)
        {
            if (_parent == newParent) return;
            Vector3 worldPos = position;
            Quaternion worldRot = rotation;

            if (_parent != null) _parent._children.Remove(this);
            _parent = newParent;
            if (_parent != null) _parent._children.Add(this);

            if (worldPositionStays)
            {
                position = worldPos;
                rotation = worldRot;
            }
        }

        public Transform Find(string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            string[] parts = n.Split('/');
            Transform cur = this;
            foreach (var part in parts)
            {
                Transform found = null;
                for (int i = 0; i < cur._children.Count; i++)
                {
                    if (cur._children[i].name == part)
                    {
                        found = cur._children[i];
                        break;
                    }
                }
                if (found == null) return null;
                cur = found;
            }
            return cur;
        }

        public void Translate(Vector3 translation, Space relativeTo = Space.Self)
        {
            if (relativeTo == Space.World) position += translation;
            else position += TransformDirection(translation);
        }

        public void Rotate(Vector3 eulers, Space relativeTo = Space.Self)
        {
            Quaternion rot = Quaternion.Euler(eulers);
            if (relativeTo == Space.World) rotation = rot * rotation;
            else rotation = rotation * rot;
        }

        public void Rotate(float xAngle, float yAngle, float zAngle, Space relativeTo = Space.Self) => Rotate(new Vector3(xAngle, yAngle, zAngle), relativeTo);

        public void RotateAround(Vector3 point, Vector3 axis, float angle)
        {
            Vector3 diff = position - point;
            Quaternion q = Quaternion.AngleAxis(angle, axis);
            position = point + q * diff;
            rotation = q * rotation;
        }

        public void LookAt(Vector3 target, Vector3 worldUp = default(Vector3))
        {
            if (worldUp == default(Vector3)) worldUp = Vector3.up;
            Vector3 dir = target - position;
            if (dir.sqrMagnitude > 0.00001f)
            {
                rotation = Quaternion.LookRotation(dir, worldUp);
            }
        }

        public void LookAt(Transform target, Vector3 worldUp = default(Vector3))
        {
            if (target != null) LookAt(target.position, worldUp);
        }

        public Vector3 TransformPoint(Vector3 p) => position + rotation * Vector3.Scale(p, lossyScale);
        public Vector3 InverseTransformPoint(Vector3 p) => Quaternion.Inverse(rotation) * (p - position);
        public Vector3 TransformDirection(Vector3 d) => rotation * d;
        public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d;
        public Vector3 TransformVector(Vector3 v) => rotation * Vector3.Scale(v, lossyScale);

        public IEnumerator GetEnumerator() => _children.GetEnumerator();
    }

    // =========================================================================
    // Linear Algebra: Vector2, Vector3, Vector4, Quaternion, Matrix4x4
    // =========================================================================

    [Serializable]
    public struct Vector2 : IEquatable<Vector2>
    {
        public float x;
        public float y;

        public Vector2(float x, float y) { this.x = x; this.y = y; }

        public float this[int index]
        {
            get => index == 0 ? x : (index == 1 ? y : throw new IndexOutOfRangeException());
            set { if (index == 0) x = value; else if (index == 1) y = value; else throw new IndexOutOfRangeException(); }
        }

        public float magnitude => (float)Math.Sqrt(x * x + y * y);
        public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized => magnitude > 1E-05f ? this / magnitude : zero;

        public static Vector2 zero => new Vector2(0f, 0f);
        public static Vector2 one => new Vector2(1f, 1f);
        public static Vector2 up => new Vector2(0f, 1f);
        public static Vector2 down => new Vector2(0f, -1f);
        public static Vector2 left => new Vector2(-1f, 0f);
        public static Vector2 right => new Vector2(1f, 0f);

        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(float d, Vector2 a) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
        public static bool operator ==(Vector2 lhs, Vector2 rhs) => (lhs - rhs).sqrMagnitude < 9.999999E-11f;
        public static bool operator !=(Vector2 lhs, Vector2 rhs) => !(lhs == rhs);

        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);

        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static float Dot(Vector2 lhs, Vector2 rhs) => lhs.x * rhs.x + lhs.y * rhs.y;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector2 Scale(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);

        public bool Equals(Vector2 other) => x == other.x && y == other.y;
        public override bool Equals(object other) => other is Vector2 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2);
        public override string ToString() => $"({x:F1}, {y:F1})";
    }

    [Serializable]
    public struct Vector3 : IEquatable<Vector3>
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; this.z = 0f; }

        public float this[int index]
        {
            get => index == 0 ? x : (index == 1 ? y : (index == 2 ? z : throw new IndexOutOfRangeException()));
            set { if (index == 0) x = value; else if (index == 1) y = value; else if (index == 2) z = value; else throw new IndexOutOfRangeException(); }
        }

        public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized => magnitude > 1E-05f ? this / magnitude : zero;

        public void Normalize() { float m = magnitude; if (m > 1E-05f) { x /= m; y /= m; z /= m; } else { x = y = z = 0; } }

        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 back => new Vector3(0f, 0f, -1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 left => new Vector3(-1f, 0f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);

        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vector3 lhs, Vector3 rhs) => (lhs - rhs).sqrMagnitude < 9.999999E-11f;
        public static bool operator !=(Vector3 lhs, Vector3 rhs) => !(lhs == rhs);

        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float Dot(Vector3 lhs, Vector3 rhs) => lhs.x * rhs.x + lhs.y * rhs.y + lhs.z * rhs.z;
        public static Vector3 Cross(Vector3 lhs, Vector3 rhs) => new Vector3(lhs.y * rhs.z - lhs.z * rhs.y, lhs.z * rhs.x - lhs.x * rhs.z, lhs.x * rhs.y - lhs.y * rhs.x);
        public static Vector3 Min(Vector3 lhs, Vector3 rhs) => new Vector3(Math.Min(lhs.x, rhs.x), Math.Min(lhs.y, rhs.y), Math.Min(lhs.z, rhs.z));
        public static Vector3 Max(Vector3 lhs, Vector3 rhs) => new Vector3(Math.Max(lhs.x, rhs.x), Math.Max(lhs.y, rhs.y), Math.Max(lhs.z, rhs.z));
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta)
        {
            Vector3 diff = target - current;
            float dist = diff.magnitude;
            if (dist <= maxDistanceDelta || dist < 1E-05f) return target;
            return current + (diff / dist) * maxDistanceDelta;
        }

        public static float Angle(Vector3 from, Vector3 to)
        {
            float denom = (float)Math.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (denom < 1E-15f) return 0f;
            float dot = Mathf.Clamp(Dot(from, to) / denom, -1f, 1f);
            return (float)Math.Acos(dot) * Mathf.Rad2Deg;
        }

        public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis)
        {
            float unsigned = Angle(from, to);
            float crossX = from.y * to.z - from.z * to.y;
            float crossY = from.z * to.x - from.x * to.z;
            float crossZ = from.x * to.y - from.y * to.x;
            float sign = Math.Sign(axis.x * crossX + axis.y * crossY + axis.z * crossZ);
            return unsigned * (sign >= 0 ? 1f : -1f);
        }

        public static Vector3 Project(Vector3 vector, Vector3 onNormal)
        {
            float num = Dot(onNormal, onNormal);
            if (num < 1E-15f) return zero;
            return onNormal * (Dot(vector, onNormal) / num);
        }

        public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal) => vector - Project(vector, planeNormal);
        public static Vector3 Reflect(Vector3 inDirection, Vector3 inNormal) => -2f * Dot(inNormal, inDirection) * inNormal + inDirection;

        public bool Equals(Vector3 other) => x == other.x && y == other.y && z == other.z;
        public override bool Equals(object other) => other is Vector3 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2);
        public override string ToString() => $"({x:F1}, {y:F1}, {z:F1})";
    }

    [Serializable]
    public struct Vector4 : IEquatable<Vector4>
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 zero => new Vector4(0f, 0f, 0f, 0f);
        public static Vector4 one => new Vector4(1f, 1f, 1f, 1f);

        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
        public static Vector4 operator -(Vector4 a, Vector4 b) => new Vector4(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
        public static Vector4 operator *(Vector4 a, float d) => new Vector4(a.x * d, a.y * d, a.z * d, a.w * d);
        public static Vector4 operator /(Vector4 a, float d) => new Vector4(a.x / d, a.y / d, a.z / d, a.w / d);
        public static bool operator ==(Vector4 lhs, Vector4 rhs) => lhs.x == rhs.x && lhs.y == rhs.y && lhs.z == rhs.z && lhs.w == rhs.w;
        public static bool operator !=(Vector4 lhs, Vector4 rhs) => !(lhs == rhs);

        public bool Equals(Vector4 other) => this == other;
        public override bool Equals(object other) => other is Vector4 v && Equals(v);
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode() ^ w.GetHashCode();
    }

    [Serializable]
    public struct Quaternion : IEquatable<Quaternion>
    {
        public float x, y, z, w;

        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }

        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);

        public Vector3 eulerAngles
        {
            get
            {
                // Standard roll, pitch, yaw from quaternion
                float roll = (float)Math.Atan2(2 * (w * z + x * y), 1 - 2 * (y * y + z * z));
                float sinp = 2 * (w * y - z * x);
                float pitch = Math.Abs(sinp) >= 1 ? (float)(Math.PI / 2 * Math.Sign(sinp)) : (float)Math.Asin(sinp);
                float yaw = (float)Math.Atan2(2 * (w * x + y * z), 1 - 2 * (x * x + y * y));

                float ex = yaw * Mathf.Rad2Deg;
                float ey = pitch * Mathf.Rad2Deg;
                float ez = roll * Mathf.Rad2Deg;
                if (ex < 0) ex += 360f;
                if (ey < 0) ey += 360f;
                if (ez < 0) ez += 360f;
                return new Vector3(ex, ey, ez);
            }
            set => this = Euler(value);
        }

        public static Quaternion Euler(float x, float y, float z)
        {
            float radX = x * Mathf.Deg2Rad * 0.5f;
            float radY = y * Mathf.Deg2Rad * 0.5f;
            float radZ = z * Mathf.Deg2Rad * 0.5f;

            float cx = (float)Math.Cos(radX), sx = (float)Math.Sin(radX);
            float cy = (float)Math.Cos(radY), sy = (float)Math.Sin(radY);
            float cz = (float)Math.Cos(radZ), sz = (float)Math.Sin(radZ);

            return new Quaternion(
                sx * cy * cz - cx * sy * sz,
                cx * sy * cz + sx * cy * sz,
                cx * cy * sz - sx * sy * cz,
                cx * cy * cz + sx * sy * sz
            );
        }

        public static Quaternion Euler(Vector3 euler) => Euler(euler.x, euler.y, euler.z);

        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards = default(Vector3))
        {
            if (upwards == default(Vector3)) upwards = Vector3.up;
            forward = forward.normalized;
            if (forward.sqrMagnitude < 0.0001f) return identity;

            Vector3 right = Vector3.Cross(upwards, forward).normalized;
            if (right.sqrMagnitude < 0.0001f)
            {
                right = Vector3.Cross(Vector3.right, forward).normalized;
            }
            Vector3 up = Vector3.Cross(forward, right);

            float m00 = right.x, m01 = up.x, m02 = forward.x;
            float m10 = right.y, m11 = up.y, m12 = forward.y;
            float m20 = right.z, m21 = up.z, m22 = forward.z;

            float tr = m00 + m11 + m22;
            Quaternion q = new Quaternion();
            if (tr > 0f)
            {
                float s = (float)Math.Sqrt(tr + 1.0f) * 2f;
                q.w = 0.25f * s;
                q.x = (m21 - m12) / s;
                q.y = (m02 - m20) / s;
                q.z = (m10 - m01) / s;
            }
            else if ((m00 > m11) && (m00 > m22))
            {
                float s = (float)Math.Sqrt(1.0f + m00 - m11 - m22) * 2f;
                q.w = (m21 - m12) / s;
                q.x = 0.25f * s;
                q.y = (m01 + m10) / s;
                q.z = (m02 + m20) / s;
            }
            else if (m11 > m22)
            {
                float s = (float)Math.Sqrt(1.0f + m11 - m00 - m22) * 2f;
                q.w = (m02 - m20) / s;
                q.x = (m01 + m10) / s;
                q.y = 0.25f * s;
                q.z = (m12 + m21) / s;
            }
            else
            {
                float s = (float)Math.Sqrt(1.0f + m22 - m00 - m11) * 2f;
                q.w = (m10 - m01) / s;
                q.x = (m02 + m20) / s;
                q.y = (m12 + m21) / s;
                q.z = 0.25f * s;
            }
            return q;
        }

        public static Quaternion AngleAxis(float angle, Vector3 axis)
        {
            axis = axis.normalized;
            float rad = angle * Mathf.Deg2Rad * 0.5f;
            float s = (float)Math.Sin(rad);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, (float)Math.Cos(rad));
        }

        public static Quaternion Inverse(Quaternion rotation)
        {
            float lenSq = rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w;
            if (lenSq < 0.00001f) return identity;
            return new Quaternion(-rotation.x / lenSq, -rotation.y / lenSq, -rotation.z / lenSq, rotation.w / lenSq);
        }

        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;

        public static float Angle(Quaternion a, Quaternion b)
        {
            float dot = Math.Min(Math.Abs(Dot(a, b)), 1f);
            return dot > 0.999999f ? 0f : (float)(Math.Acos(dot) * 2.0 * Mathf.Rad2Deg);
        }

        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t);
            float cosOmega = Dot(a, b);
            if (cosOmega < 0f)
            {
                b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
                cosOmega = -cosOmega;
            }

            if (cosOmega > 0.9995f)
            {
                return new Quaternion(
                    a.x + t * (b.x - a.x),
                    a.y + t * (b.y - a.y),
                    a.z + t * (b.z - a.z),
                    a.w + t * (b.w - a.w)
                );
            }

            float omega = (float)Math.Acos(cosOmega);
            float sinOmega = (float)Math.Sin(omega);
            float scaleFrom = (float)Math.Sin((1f - t) * omega) / sinOmega;
            float scaleTo = (float)Math.Sin(t * omega) / sinOmega;

            return new Quaternion(
                scaleFrom * a.x + scaleTo * b.x,
                scaleFrom * a.y + scaleTo * b.y,
                scaleFrom * a.z + scaleTo * b.z,
                scaleFrom * a.w + scaleTo * b.w
            );
        }

        public static Quaternion RotateTowards(Quaternion from, Quaternion to, float maxDegreesDelta)
        {
            float angle = Angle(from, to);
            if (angle == 0f) return to;
            return Slerp(from, to, Math.Min(1f, maxDegreesDelta / angle));
        }

        public static Quaternion FromToRotation(Vector3 fromDirection, Vector3 toDirection)
        {
            Vector3 v1 = fromDirection.normalized;
            Vector3 v2 = toDirection.normalized;
            float dot = Vector3.Dot(v1, v2);
            if (dot >= 0.99999f) return identity;
            if (dot <= -0.99999f)
            {
                Vector3 axis = Vector3.Cross(Vector3.right, v1);
                if (axis.sqrMagnitude < 0.0001f) axis = Vector3.Cross(Vector3.up, v1);
                return AngleAxis(180f, axis);
            }
            Vector3 c = Vector3.Cross(v1, v2);
            float w = (float)Math.Sqrt((1.0 + dot) * 2.0);
            return new Quaternion(c.x / w, c.y / w, c.z / w, w * 0.5f);
        }

        public static Quaternion operator *(Quaternion lhs, Quaternion rhs)
        {
            return new Quaternion(
                lhs.w * rhs.x + lhs.x * rhs.w + lhs.y * rhs.z - lhs.z * rhs.y,
                lhs.w * rhs.y - lhs.x * rhs.z + lhs.y * rhs.w + lhs.z * rhs.x,
                lhs.w * rhs.z + lhs.x * rhs.y - lhs.y * rhs.x + lhs.z * rhs.w,
                lhs.w * rhs.w - lhs.x * rhs.x - lhs.y * rhs.y - lhs.z * rhs.z
            );
        }

        public static Vector3 operator *(Quaternion rotation, Vector3 point)
        {
            float num = rotation.x * 2f;
            float num2 = rotation.y * 2f;
            float num3 = rotation.z * 2f;
            float num4 = rotation.x * num;
            float num5 = rotation.y * num2;
            float num6 = rotation.z * num3;
            float num7 = rotation.x * num2;
            float num8 = rotation.x * num3;
            float num9 = rotation.y * num3;
            float num10 = rotation.w * num;
            float num11 = rotation.w * num2;
            float num12 = rotation.w * num3;
            Vector3 result = default(Vector3);
            result.x = (1f - (num5 + num6)) * point.x + (num7 - num12) * point.y + (num8 + num11) * point.z;
            result.y = (num7 + num12) * point.x + (1f - (num4 + num6)) * point.y + (num9 - num10) * point.z;
            result.z = (num8 - num11) * point.x + (num9 + num10) * point.y + (1f - (num4 + num5)) * point.z;
            return result;
        }

        public static bool operator ==(Quaternion lhs, Quaternion rhs) => Dot(lhs, rhs) > 0.999999f;
        public static bool operator !=(Quaternion lhs, Quaternion rhs) => !(lhs == rhs);

        public bool Equals(Quaternion other) => this == other;
        public override bool Equals(object other) => other is Quaternion q && Equals(q);
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode() ^ w.GetHashCode();
        public override string ToString() => $"({x:F2}, {y:F2}, {z:F2}, {w:F2})";
    }

    public struct Matrix4x4
    {
        public float m00, m10, m20, m30;
        public float m01, m11, m21, m31;
        public float m02, m12, m22, m32;
        public float m03, m13, m23, m33;

        public static Matrix4x4 identity
        {
            get
            {
                var m = new Matrix4x4();
                m.m00 = m.m11 = m.m22 = m.m33 = 1f;
                return m;
            }
        }

        public static Matrix4x4 zero => new Matrix4x4();

        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s)
        {
            var m = identity;
            // translation
            m.m03 = pos.x; m.m13 = pos.y; m.m23 = pos.z;
            return m;
        }

        public Vector3 MultiplyPoint3x4(Vector3 point) => new Vector3(
            m00 * point.x + m01 * point.y + m02 * point.z + m03,
            m10 * point.x + m11 * point.y + m12 * point.z + m13,
            m20 * point.x + m21 * point.y + m22 * point.z + m23
        );

        public Vector3 MultiplyPoint(Vector3 point) => MultiplyPoint3x4(point);
        public Vector3 MultiplyVector(Vector3 vector) => new Vector3(
            m00 * vector.x + m01 * vector.y + m02 * vector.z,
            m10 * vector.x + m11 * vector.y + m12 * vector.z,
            m20 * vector.x + m21 * vector.y + m22 * vector.z
        );
    }

    // =========================================================================
    // Colors & Math Utilities
    // =========================================================================

    [Serializable]
    public struct Color : IEquatable<Color>
    {
        public float r, g, b, a;

        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }

        public static Color red => new Color(1f, 0f, 0f, 1f);
        public static Color green => new Color(0f, 1f, 0f, 1f);
        public static Color blue => new Color(0f, 0f, 1f, 1f);
        public static Color white => new Color(1f, 1f, 1f, 1f);
        public static Color black => new Color(0f, 0f, 0f, 1f);
        public static Color yellow => new Color(1f, 0.92f, 0.016f, 1f);
        public static Color cyan => new Color(0f, 1f, 1f, 1f);
        public static Color magenta => new Color(1f, 0f, 1f, 1f);
        public static Color gray => new Color(0.5f, 0.5f, 0.5f, 1f);
        public static Color grey => gray;
        public static Color clear => new Color(0f, 0f, 0f, 0f);

        public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static Color operator -(Color a, Color b) => new Color(a.r - b.r, a.g - b.g, a.b - b.b, a.a - b.a);
        public static Color operator *(Color a, float b) => new Color(a.r * b, a.g * b, a.b * b, a.a * b);
        public static Color operator *(float b, Color a) => new Color(a.r * b, a.g * b, a.b * b, a.a * b);
        public static Color operator *(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
        public static bool operator ==(Color lhs, Color rhs) => lhs.r == rhs.r && lhs.g == rhs.g && lhs.b == rhs.b && lhs.a == rhs.a;
        public static bool operator !=(Color lhs, Color rhs) => !(lhs == rhs);

        public static Color Lerp(Color a, Color b, float t) => new Color(
            Mathf.Lerp(a.r, b.r, t), Mathf.Lerp(a.g, b.g, t), Mathf.Lerp(a.b, b.b, t), Mathf.Lerp(a.a, b.a, t)
        );

        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);

        public bool Equals(Color other) => this == other;
        public override bool Equals(object other) => other is Color c && Equals(c);
        public override int GetHashCode() => r.GetHashCode() ^ g.GetHashCode() ^ b.GetHashCode() ^ a.GetHashCode();
        public override string ToString() => $"RGBA({r:F3}, {g:F3}, {b:F3}, {a:F3})";
    }

    [Serializable]
    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color32(Color c) => new Color32(
            (byte)Mathf.Clamp((int)(c.r * 255f), 0, 255),
            (byte)Mathf.Clamp((int)(c.g * 255f), 0, 255),
            (byte)Mathf.Clamp((int)(c.b * 255f), 0, 255),
            (byte)Mathf.Clamp((int)(c.a * 255f), 0, 255)
        );
    }

    [Serializable]
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public Rect(Vector2 position, Vector2 size) : this(position.x, position.y, size.x, size.y) { }

        public float xMin { get => x; set { float x2 = xMax; x = value; width = x2 - x; } }
        public float xMax { get => x + width; set => width = value - x; }
        public float yMin { get => y; set { float y2 = yMax; y = value; height = y2 - y; } }
        public float yMax { get => y + height; set => height = value - y; }
        public Vector2 position { get => new Vector2(x, y); set { x = value.x; y = value.y; } }
        public Vector2 size { get => new Vector2(width, height); set { width = value.x; height = value.y; } }
        public Vector2 center => new Vector2(x + width * 0.5f, y + height * 0.5f);

        public bool Contains(Vector2 point) => point.x >= xMin && point.x <= xMax && point.y >= yMin && point.y <= yMax;
        public bool Contains(Vector3 point) => point.x >= xMin && point.x <= xMax && point.y >= yMin && point.y <= yMax;
        public static Rect zero => new Rect(0, 0, 0, 0);
    }

    public struct Bounds
    {
        public Vector3 center;
        public Vector3 extents;
        public Vector3 size { get => extents * 2f; set => extents = value * 0.5f; }
        public Vector3 min => center - extents;
        public Vector3 max => center + extents;

        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.extents = size * 0.5f; }

        public bool Contains(Vector3 point) =>
            point.x >= min.x && point.x <= max.x &&
            point.y >= min.y && point.y <= max.y &&
            point.z >= min.z && point.z <= max.z;

        public void Encapsulate(Vector3 point)
        {
            Vector3 nMin = Vector3.Scale(min, point);
            Vector3 nMax = Vector3.Scale(max, point);
            // expands to contain point
        }
    }

    public struct Ray
    {
        public Vector3 origin;
        public Vector3 direction;
        public Ray(Vector3 origin, Vector3 direction) { this.origin = origin; this.direction = direction.normalized; }
        public Vector3 GetPoint(float distance) => origin + direction * distance;
    }

    public struct RaycastHit
    {
        public Vector3 point { get; set; }
        public Vector3 normal { get; set; }
        public float distance { get; set; }
        public Collider collider { get; set; }
        public Rigidbody rigidbody => collider?.attachedRigidbody;
        public Transform transform => collider?.transform;
    }

    public struct LayerMask
    {
        public int value { get; set; }
        public static implicit operator int(LayerMask mask) => mask.value;
        public static implicit operator LayerMask(int intVal) => new LayerMask { value = intVal };
        public static int NameToLayer(string layerName) => 0;
        public static string LayerToName(int layer) => "Default";
        public static int GetMask(params string[] layerNames) => ~0;
    }

    public static class Mathf
    {
        public const float PI = 3.14159265f;
        public const float Infinity = float.PositiveInfinity;
        public const float NegativeInfinity = float.NegativeInfinity;
        public const float Deg2Rad = 0.0174532925f;
        public const float Rad2Deg = 57.2957795f;
        public const float Epsilon = 1.401298E-45f;

        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Tan(float f) => (float)Math.Tan(f);
        public static float Asin(float f) => (float)Math.Asin(f);
        public static float Acos(float f) => (float)Math.Acos(f);
        public static float Atan(float f) => (float)Math.Atan(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int value) => Math.Abs(value);
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Min(params float[] values)
        {
            if (values == null || values.Length == 0) return 0f;
            float m = values[0];
            for (int i = 1; i < values.Length; i++) if (values[i] < m) m = values[i];
            return m;
        }
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Max(params float[] values)
        {
            if (values == null || values.Length == 0) return 0f;
            float m = values[0];
            for (int i = 1; i < values.Length; i++) if (values[i] > m) m = values[i];
            return m;
        }
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Exp(float power) => (float)Math.Exp(power);
        public static float Log(float f) => (float)Math.Log(f);
        public static float Ceil(float f) => (float)Math.Ceiling(f);
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Round(float f) => (float)Math.Round(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);
        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        public static float Clamp01(float value) => value < 0f ? 0f : (value > 1f ? 1f : value);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }
        public static float DeltaAngle(float current, float target)
        {
            float num = Repeat(target - current, 360f);
            if (num > 180f) num -= 360f;
            return num;
        }
        public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);
        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float num = DeltaAngle(current, target);
            if (-maxDelta < num && num < maxDelta) return target;
            return MoveTowards(current, current + num, maxDelta);
        }
        public static float Repeat(float t, float length) => Clamp(t - (float)Math.Floor(t / length) * length, 0f, length);
        public static float PingPong(float t, float length)
        {
            t = Repeat(t, length * 2f);
            return length - Math.Abs(t - length);
        }
        public static float InverseLerp(float a, float b, float value) => a != b ? Clamp01((value - a) / (b - a)) : 0f;
        public static bool Approximately(float a, float b) => Math.Abs(b - a) < Math.Max(1E-06f * Math.Max(Math.Abs(a), Math.Abs(b)), 1E-45f);
        public static float PerlinNoise(float x, float y) => 0.5f;
        public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime, float maxSpeed = Infinity, float deltaTime = 0.02f)
        {
            smoothTime = Math.Max(0.0001f, smoothTime);
            float num = 2f / smoothTime;
            float num2 = num * deltaTime;
            float num3 = 1f / (1f + num2 + 0.48f * num2 * num2 + 0.235f * num2 * num2 * num2);
            float num4 = current - target;
            float num5 = target;
            float num6 = maxSpeed * smoothTime;
            num4 = Clamp(num4, -num6, num6);
            target = current - num4;
            float num7 = (currentVelocity + num * num4) * deltaTime;
            currentVelocity = (currentVelocity - num * num7) * num3;
            float num8 = target + (num4 + num7) * num3;
            if (num5 - current > 0f == num8 > num5)
            {
                num8 = num5;
                currentVelocity = (num8 - num5) / deltaTime;
            }
            return num8;
        }
    }

    // =========================================================================
    // Core Engine Subsystems: Time, Random, Input, Cursor, Screen, Application, Debug
    // =========================================================================

    public static class Time
    {
        public static float time { get; set; } = 0f;
        public static float deltaTime { get; set; } = 0.0166667f;
        public static float fixedDeltaTime { get; set; } = 0.02f;
        public static float fixedTime { get; set; } = 0f;
        public static float unscaledTime => time;
        public static float unscaledDeltaTime => deltaTime;
        public static float timeScale { get; set; } = 1.0f;
        public static int frameCount { get; set; } = 0;
    }

    public static class Random
    {
        private static System.Random _rnd = new System.Random(42);

        public static float value => (float)_rnd.NextDouble();
        public static int Range(int min, int max) => _rnd.Next(min, max);
        public static float Range(float min, float max) => min + (float)_rnd.NextDouble() * (max - min);
        public static Vector3 insideUnitSphere
        {
            get
            {
                var v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f));
                return v.normalized * Range(0f, 1f);
            }
        }
        public static Vector2 insideUnitCircle
        {
            get
            {
                var v = new Vector2(Range(-1f, 1f), Range(-1f, 1f));
                return v.normalized * Range(0f, 1f);
            }
        }
        public static Vector3 onUnitSphere => insideUnitSphere.normalized;
        public static Quaternion rotation => Quaternion.Euler(Range(0f, 360f), Range(0f, 360f), Range(0f, 360f));
        public static Quaternion rotationUniform => rotation;
        public static Color ColorHSV() => new Color(value, value, value, 1f);
        public static void InitState(int seed) => _rnd = new System.Random(seed);
    }

    public enum FindObjectsSortMode { None = 0, InstanceID = 1 }
    public enum IMECompositionMode { Auto = 0, On = 1, Off = 2 }
    public enum FullScreenMode { ExclusiveFullScreen = 0, FullScreenWindow = 1, MaximizedWindow = 2, Windowed = 3 }

    public static class Input
    {
        public static IMECompositionMode imeCompositionMode { get; set; } = IMECompositionMode.Auto;
        public static bool GetKey(KeyCode key) => false;
        public static bool GetKeyDown(KeyCode key) => false;
        public static bool GetKeyUp(KeyCode key) => false;
        public static bool GetMouseButton(int button) => false;
        public static bool GetMouseButtonDown(int button) => false;
        public static bool GetMouseButtonUp(int button) => false;
        public static float GetAxis(string axisName) => 0f;
        public static float GetAxisRaw(string axisName) => 0f;
        public static Vector3 mousePosition { get; set; } = Vector3.zero;
        public static Vector2 mouseScrollDelta { get; set; } = Vector2.zero;
        public static bool anyKey => false;
        public static bool anyKeyDown => false;
    }

    public enum KeyCode
    {
        None = 0,
        Backspace = 8, Tab = 9, Return = 13, Escape = 27, Space = 32,
        Alpha0 = 48, Alpha1 = 49, Alpha2 = 50, Alpha3 = 51, Alpha4 = 52, Alpha5 = 53, Alpha6 = 54, Alpha7 = 55, Alpha8 = 56, Alpha9 = 57,
        A = 97, B = 98, C = 99, D = 100, E = 101, F = 102, G = 103, H = 104, I = 105, J = 106, K = 107, L = 108, M = 109,
        N = 110, O = 111, P = 112, Q = 113, R = 114, S = 115, T = 116, U = 117, V = 118, W = 119, X = 120, Y = 121, Z = 122,
        LeftShift = 304, RightShift = 303, LeftControl = 306, RightControl = 305, LeftAlt = 308, RightAlt = 307,
        UpArrow = 273, DownArrow = 274, RightArrow = 275, LeftArrow = 276,
        F1 = 282, F2 = 283, F3 = 284, F4 = 285, F11 = 292,
        Mouse0 = 323, Mouse1 = 324, Mouse2 = 325
    }

    public enum CursorLockMode { None = 0, Locked = 1, Confined = 2 }

    public static class Cursor
    {
        public static CursorLockMode lockState { get; set; } = CursorLockMode.None;
        public static bool visible { get; set; } = true;
    }

    public static class Screen
    {
        public static int width { get; set; } = 1920;
        public static int height { get; set; } = 1080;
        public static float dpi { get; set; } = 96f;
        public static bool fullScreen { get; set; } = true;
        public static FullScreenMode fullScreenMode { get; set; } = FullScreenMode.FullScreenWindow;
    }

    public static class Application
    {
        public static string dataPath { get; set; } = AppDomain.CurrentDomain.BaseDirectory;
        public static string persistentDataPath { get; set; } = AppDomain.CurrentDomain.BaseDirectory;
        public static string streamingAssetsPath { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "StreamingAssets");
        public static string temporaryCachePath { get; set; } = Path.GetTempPath();
        public static bool isPlaying => true;
        public static bool isEditor => false;
        public static int targetFrameRate { get; set; } = 60;
        public static void Quit() { }
        public static void OpenURL(string url) { }
    }

    public static class Debug
    {
        public static void Log(object message) => Console.WriteLine($"[Log] {message}");
        public static void Log(object message, Object context) => Console.WriteLine($"[Log] {message}");
        public static void LogWarning(object message) => Console.WriteLine($"[Warning] {message}");
        public static void LogWarning(object message, Object context) => Console.WriteLine($"[Warning] {message}");
        public static void LogError(object message) => Console.WriteLine($"[Error] {message}");
        public static void LogError(object message, Object context) => Console.WriteLine($"[Error] {message}");
        public static void LogException(Exception exception) => Console.WriteLine($"[Exception] {exception}");
        public static void DrawRay(Vector3 start, Vector3 dir, Color color = default(Color), float duration = 0f) { }
        public static void DrawLine(Vector3 start, Vector3 end, Color color = default(Color), float duration = 0f) { }
        public static void Assert(bool condition, string message = null)
        {
            if (!condition) throw new Exception(message ?? "Debug.Assert failed");
        }
        public static void Break() { }
    }

    // =========================================================================
    // Physics, Rigidbody, Colliders
    // =========================================================================

    public static class Physics
    {
        public static Vector3 gravity { get; set; } = new Vector3(0f, -9.81f, 0f);
        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance = Mathf.Infinity, int layerMask = ~0)
        {
            hitInfo = new RaycastHit();
            return false;
        }
        public static bool Raycast(Ray ray, out RaycastHit hitInfo, float maxDistance = Mathf.Infinity, int layerMask = ~0)
            => Raycast(ray.origin, ray.direction, out hitInfo, maxDistance, layerMask);
        public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction, float maxDistance = Mathf.Infinity, int layerMask = ~0)
            => new RaycastHit[0];
        public static RaycastHit[] RaycastAll(Ray ray, float maxDistance = Mathf.Infinity, int layerMask = ~0)
            => new RaycastHit[0];
        public static Collider[] OverlapSphere(Vector3 position, float radius, int layerMask = ~0)
            => new Collider[0];
        public static Collider[] OverlapBox(Vector3 center, Vector3 halfExtents, Quaternion orientation, int layerMask = ~0)
            => new Collider[0];
        public static RaycastHit[] SphereCastAll(Vector3 origin, float radius, Vector3 direction, float maxDistance = Mathf.Infinity, int layerMask = ~0)
            => new RaycastHit[0];
        public static void SyncTransforms() { }
    }

    public class Rigidbody : Component
    {
        public float mass { get; set; } = 1f;
        public float drag { get; set; } = 0f;
        public float angularDrag { get; set; } = 0.05f;
        public bool useGravity { get; set; } = true;
        public bool isKinematic { get; set; } = false;
        public Vector3 velocity { get; set; } = Vector3.zero;
        public Vector3 angularVelocity { get; set; } = Vector3.zero;
        public Vector3 position { get => transform?.position ?? Vector3.zero; set { if (transform != null) transform.position = value; } }
        public Quaternion rotation { get => transform?.rotation ?? Quaternion.identity; set { if (transform != null) transform.rotation = value; } }

        public void AddForce(Vector3 force, ForceMode mode = ForceMode.Force)
        {
            if (isKinematic || mass <= 0f) return;
            velocity += force / mass;
        }
        public void AddTorque(Vector3 torque, ForceMode mode = ForceMode.Force) { }
        public void AddForceAtPosition(Vector3 force, Vector3 position, ForceMode mode = ForceMode.Force) => AddForce(force, mode);
        public void AddExplosionForce(float explosionForce, Vector3 explosionPosition, float explosionRadius) { }
        public void MovePosition(Vector3 position) { this.position = position; }
        public void MoveRotation(Quaternion rotation) { this.rotation = rotation; }
    }

    public class Collider : Component
    {
        public bool enabled { get; set; } = true;
        public bool isTrigger { get; set; } = false;
        public Bounds bounds => new Bounds(transform?.position ?? Vector3.zero, Vector3.one);
        public Rigidbody attachedRigidbody => GetComponent<Rigidbody>() ?? GetComponentInParent<Rigidbody>();
    }

    public class BoxCollider : Collider
    {
        public Vector3 center { get; set; } = Vector3.zero;
        public Vector3 size { get; set; } = Vector3.one;
    }

    public class SphereCollider : Collider
    {
        public Vector3 center { get; set; } = Vector3.zero;
        public float radius { get; set; } = 0.5f;
    }

    public class CapsuleCollider : Collider
    {
        public Vector3 center { get; set; } = Vector3.zero;
        public float radius { get; set; } = 0.5f;
        public float height { get; set; } = 2.0f;
        public int direction { get; set; } = 1;
    }

    public class MeshCollider : Collider
    {
        public Mesh sharedMesh { get; set; }
        public bool convex { get; set; } = false;
    }

    public class WheelCollider : Collider
    {
        public float motorTorque { get; set; }
        public float brakeTorque { get; set; }
        public float steerAngle { get; set; }
        public float radius { get; set; } = 0.35f;
        public float suspensionDistance { get; set; } = 0.2f;
        public void GetWorldPose(out Vector3 pos, out Quaternion quat)
        {
            pos = transform?.position ?? Vector3.zero;
            quat = transform?.rotation ?? Quaternion.identity;
        }
    }

    public class CharacterController : Collider
    {
        public bool isGrounded { get; set; } = true;
        public Vector3 velocity { get; set; } = Vector3.zero;
        public float height { get; set; } = 2.0f;
        public float radius { get; set; } = 0.5f;
        public Vector3 center { get; set; } = Vector3.zero;
        public float stepOffset { get; set; } = 0.3f;
        public float slopeLimit { get; set; } = 45f;
        public void Move(Vector3 motion)
        {
            if (transform != null) transform.position += motion;
        }
        public bool SimpleMove(Vector3 speed)
        {
            Move(speed * Time.deltaTime);
            return isGrounded;
        }
    }

    // =========================================================================
    // Graphics, Meshes, Materials, Shaders, Textures
    // =========================================================================

    public class Mesh : Object
    {
        public Vector3[] vertices { get; set; } = new Vector3[0];
        public Vector3[] normals { get; set; } = new Vector3[0];
        public Vector4[] tangents { get; set; } = new Vector4[0];
        public Vector2[] uv { get; set; } = new Vector2[0];
        public Vector2[] uvs { get => uv; set => uv = value; }
        public int[] triangles { get; set; } = new int[0];
        public Color[] colors { get; set; } = new Color[0];
        public Color32[] colors32 { get; set; } = new Color32[0];
        public Bounds bounds { get; set; }
        public int subMeshCount { get; set; } = 1;

        public void Clear()
        {
            vertices = new Vector3[0];
            normals = new Vector3[0];
            tangents = new Vector4[0];
            uv = new Vector2[0];
            triangles = new int[0];
            colors = new Color[0];
        }

        public void RecalculateNormals()
        {
            if (vertices == null || vertices.Length == 0) return;
            normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
        }

        public void RecalculateBounds()
        {
            if (vertices == null || vertices.Length == 0) { bounds = new Bounds(Vector3.zero, Vector3.zero); return; }
            Vector3 min = vertices[0], max = vertices[0];
            foreach (var v in vertices)
            {
                min = Vector3.Min(min, v);
                max = Vector3.Max(max, v);
            }
            bounds = new Bounds((min + max) * 0.5f, max - min);
        }

        public void RecalculateTangents() { }
        public void SetVertices(List<Vector3> inVertices) => vertices = inVertices.ToArray();
        public void SetTriangles(List<int> inTriangles, int submesh) => triangles = inTriangles.ToArray();
        public void SetNormals(List<Vector3> inNormals) => normals = inNormals.ToArray();
        public void SetUVs(int channel, List<Vector2> inUvs) { if (channel == 0) uv = inUvs.ToArray(); }
    }

    public class MeshFilter : Component
    {
        public Mesh mesh { get; set; }
        public Mesh sharedMesh { get => mesh; set => mesh = value; }
    }

    public class Renderer : Component
    {
        public bool enabled { get; set; } = true;
        public Material material { get; set; }
        public Material sharedMaterial { get => material; set => material = value; }
        public Material[] materials { get; set; } = new Material[0];
        public Material[] sharedMaterials { get => materials; set => materials = value; }
        public Bounds bounds => new Bounds(transform?.position ?? Vector3.zero, Vector3.one);
        public bool receiveShadows { get; set; } = true;
    }

    public class MeshRenderer : Renderer { }

    public class SkinnedMeshRenderer : Renderer
    {
        public Mesh sharedMesh { get; set; }
        public Transform[] bones { get; set; } = new Transform[0];
        public Transform rootBone { get; set; }
    }

    public class Material : Object
    {
        public Shader shader { get; set; }
        public Color color { get; set; } = Color.white;
        public Texture mainTexture { get; set; }
        public int renderQueue { get; set; } = 2000;

        private readonly Dictionary<string, object> _properties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        public Material(Shader shader) { this.shader = shader; }
        public Material(Material source) { if (source != null) { shader = source.shader; color = source.color; mainTexture = source.mainTexture; } }

        public void SetColor(string name, Color value) => _properties[name] = value;
        public Color GetColor(string name) => _properties.TryGetValue(name, out var val) && val is Color c ? c : color;
        public void SetTexture(string name, Texture value) => _properties[name] = value;
        public Texture GetTexture(string name) => _properties.TryGetValue(name, out var val) && val is Texture t ? t : mainTexture;
        public void SetFloat(string name, float value) => _properties[name] = value;
        public float GetFloat(string name) => _properties.TryGetValue(name, out var val) && val is float f ? f : 0f;
        public void SetInt(string name, int value) => _properties[name] = value;
        public int GetInt(string name) => _properties.TryGetValue(name, out var val) && val is int i ? i : 0;
        public void SetVector(string name, Vector4 value) => _properties[name] = value;
        public Vector4 GetVector(string name) => _properties.TryGetValue(name, out var val) && val is Vector4 v ? v : Vector4.zero;
        public void SetTextureScale(string name, Vector2 value) => _properties[name + "_Scale"] = value;
        public Vector2 GetTextureScale(string name) => _properties.TryGetValue(name + "_Scale", out var val) && val is Vector2 v ? v : Vector2.one;
        public void SetTextureOffset(string name, Vector2 value) => _properties[name + "_Offset"] = value;
        public Vector2 GetTextureOffset(string name) => _properties.TryGetValue(name + "_Offset", out var val) && val is Vector2 v ? v : Vector2.zero;
        public bool HasProperty(string name) => _properties.ContainsKey(name);
        public bool HasProperty(int nameID) => true;
        public void EnableKeyword(string keyword) { }
        public void DisableKeyword(string keyword) { }
    }

    public class Shader : Object
    {
        public static Shader Find(string name) => new Shader { name = name };
        public static int PropertyToID(string name) => name.GetHashCode();
    }

    public class Texture : Object
    {
        public virtual int width { get; set; } = 256;
        public virtual int height { get; set; } = 256;
        public TextureWrapMode wrapMode { get; set; } = TextureWrapMode.Repeat;
        public FilterMode filterMode { get; set; } = FilterMode.Bilinear;
        public int anisoLevel { get; set; } = 1;
    }

    public enum TextureWrapMode { Repeat = 0, Clamp = 1, Mirror = 2, MirrorOnce = 3 }
    public enum FilterMode { Point = 0, Bilinear = 1, Trilinear = 2 }
    public enum TextureFormat { Alpha8 = 1, ARGB4444 = 2, RGB24 = 3, RGBA32 = 4, ARGB32 = 5, RGB565 = 7, R16 = 9, DXT1 = 10, DXT5 = 12, RGBA4444 = 13 }

    public class Texture2D : Texture
    {
        private Color[] _pixels;
        public TextureFormat format { get; } = TextureFormat.RGBA32;

        public Texture2D(int width, int height) : this(width, height, TextureFormat.RGBA32, false) { }
        public Texture2D(int width, int height, TextureFormat format, bool mipChain)
        {
            this.width = width;
            this.height = height;
            this.format = format;
            _pixels = new Color[width * height];
        }

        public Color GetPixel(int x, int y)
        {
            if (_pixels == null || x < 0 || x >= width || y < 0 || y >= height) return Color.clear;
            return _pixels[y * width + x];
        }

        public void SetPixel(int x, int y, Color color)
        {
            if (_pixels == null || x < 0 || x >= width || y < 0 || y >= height) return;
            _pixels[y * width + x] = color;
        }

        public Color[] GetPixels() => (Color[])_pixels?.Clone() ?? new Color[0];
        public void SetPixels(Color[] colors) => _pixels = (Color[])colors?.Clone();
        public Color32[] GetPixels32()
        {
            if (_pixels == null) return new Color32[0];
            var arr = new Color32[_pixels.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = _pixels[i];
            return arr;
        }
        public void SetPixels32(Color32[] colors)
        {
            if (colors == null) return;
            _pixels = new Color[colors.Length];
            for (int i = 0; i < colors.Length; i++) _pixels[i] = colors[i];
        }

        public static Texture2D whiteTexture { get; } = new Texture2D(1, 1);

        public void Apply(bool updateMipmaps = true, bool makeNoLongerReadable = false) { }
        public byte[] EncodeToPNG() => new byte[width * height * 4];
        public byte[] EncodeToJPG() => new byte[width * height * 3];
        public bool LoadImage(byte[] data) => data != null && data.Length > 0;
    }

    public class Sprite : Object
    {
        public Texture2D texture { get; set; }
        public Rect rect { get; set; }
        public Vector2 pivot { get; set; }
        public float pixelsPerUnit { get; set; } = 100f;

        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit = 100f)
        {
            return new Sprite { texture = texture, rect = rect, pivot = pivot, pixelsPerUnit = pixelsPerUnit };
        }
    }

    public enum CameraClearFlags { Skybox = 1, Color = 2, SolidColor = 2, Depth = 3, Nothing = 4 }

    public class Camera : Behaviour
    {
        private static Camera _main;
        public static Camera main
        {
            get
            {
                if (_main == null)
                {
                    var go = new GameObject("Main Camera");
                    _main = go.AddComponent<Camera>();
                }
                return _main;
            }
            set => _main = value;
        }
        public static Camera current => main;
        public static Camera[] allCameras => new[] { main };
        public static int allCamerasCount => 1;

        public float fieldOfView { get; set; } = 60f;
        public float nearClipPlane { get; set; } = 0.3f;
        public float farClipPlane { get; set; } = 1000f;
        public CameraClearFlags clearFlags { get; set; } = CameraClearFlags.Skybox;
        public Color backgroundColor { get; set; } = Color.blue;
        public int cullingMask { get; set; } = ~0;
        public float depth { get; set; } = 0f;
        public bool orthographic { get; set; } = false;
        public float orthographicSize { get; set; } = 5f;
        public Rect rect { get; set; } = new Rect(0, 0, 1, 1);
        public int pixelWidth => Screen.width;
        public int pixelHeight => Screen.height;

        public Vector3 WorldToScreenPoint(Vector3 position) => new Vector3(position.x, position.y, position.z);
        public Vector3 WorldToViewportPoint(Vector3 position) => new Vector3(0.5f, 0.5f, 10f);
        public Vector3 ScreenToWorldPoint(Vector3 position) => new Vector3(position.x, position.y, position.z);
        public Ray ScreenPointToRay(Vector3 pos) => new Ray(transform.position, transform.forward);
        public Vector3 ViewportToWorldPoint(Vector3 pos) => new Vector3(pos.x, pos.y, pos.z);
    }

    public enum LightType { Spot = 0, Directional = 1, Point = 2, Area = 3, Rectangle = 3, Disc = 4 }
    public enum LightShadows { None = 0, Hard = 1, Soft = 2 }

    public class Light : Behaviour
    {
        public LightType type { get; set; } = LightType.Directional;
        public Color color { get; set; } = Color.white;
        public float intensity { get; set; } = 1.0f;
        public float range { get; set; } = 10f;
        public float spotAngle { get; set; } = 30f;
        public float shadowStrength { get; set; } = 1.0f;
        public LightShadows shadows { get; set; } = LightShadows.Soft;
    }

    public enum AmbientMode { Skybox = 0, Trilight = 1, Flat = 3, Custom = 4 }
    public enum FogMode { Linear = 1, Exponential = 2, ExponentialSquared = 3 }

    public static class RenderSettings
    {
        public static bool fog { get; set; } = true;
        public static Color fogColor { get; set; } = new Color(0.7f, 0.65f, 0.55f);
        public static FogMode fogMode { get; set; } = FogMode.Exponential;
        public static float fogDensity { get; set; } = 0.003f;
        public static float fogStartDistance { get; set; } = 100f;
        public static float fogEndDistance { get; set; } = 1000f;
        public static AmbientMode ambientMode { get; set; } = AmbientMode.Trilight;
        public static Color ambientLight { get; set; } = Color.gray;
        public static Color ambientSkyColor { get; set; } = new Color(0.6f, 0.7f, 0.9f);
        public static Color ambientEquatorColor { get; set; } = new Color(0.5f, 0.5f, 0.4f);
        public static Color ambientGroundColor { get; set; } = new Color(0.3f, 0.25f, 0.2f);
        public static Material skybox { get; set; }
        public static Light sun { get; set; }
    }

    public static class QualitySettings
    {
        public static float shadowDistance { get; set; } = 150f;
        public static int vSyncCount { get; set; } = 1;
        public static void SetQualityLevel(int index, bool applyExpensiveChanges = true) { }
        public static int GetQualityLevel() => 2;
    }

    // =========================================================================
    // Terrain Engine
    // =========================================================================

    public class Terrain : Behaviour
    {
        public TerrainData terrainData { get; set; }
        public Material materialTemplate { get; set; }
        public static Terrain activeTerrain { get; set; }
        public static Terrain[] activeTerrains => activeTerrain != null ? new[] { activeTerrain } : new Terrain[0];
        public float SampleHeight(Vector3 worldPosition) => 0f;
        public void Flush() { }

        public static GameObject CreateTerrainGameObject(TerrainData terrainData)
        {
            var go = new GameObject("Terrain");
            var t = go.AddComponent<Terrain>();
            t.terrainData = terrainData;
            activeTerrain = t;
            go.AddComponent<TerrainCollider>().terrainData = terrainData;
            return go;
        }
    }

    public class TerrainCollider : Collider
    {
        public TerrainData terrainData { get; set; }
    }

    public class TerrainData : Object
    {
        public int heightmapResolution { get; set; } = 513;
        public Vector3 size { get; set; } = new Vector3(1200f, 95f, 1200f);
        public int alphamapWidth { get; set; } = 512;
        public int alphamapHeight { get; set; } = 512;
        public int alphamapResolution { get => alphamapWidth; set { alphamapWidth = value; alphamapHeight = value; } }
        public int alphamapLayers => terrainLayers?.Length ?? 0;
        public TerrainLayer[] terrainLayers { get; set; } = new TerrainLayer[0];

        private float[,] _heights;
        private float[,,] _alphamaps;

        public void SetHeights(int xBase, int yBase, float[,] heights) => _heights = heights;
        public float[,] GetHeights(int xBase, int yBase, int width, int height) => _heights ?? new float[height, width];
        public void SetAlphamaps(int x, int y, float[,,] map) => _alphamaps = map;
        public float[,,] GetAlphamaps(int x, int y, int width, int height) => _alphamaps ?? new float[height, width, alphamapLayers];
    }

    public class TerrainLayer : Object
    {
        public Texture2D diffuseTexture { get; set; }
        public Texture2D normalMapTexture { get; set; }
        public Vector2 tileSize { get; set; } = new Vector2(15f, 15f);
        public Vector2 tileOffset { get; set; } = Vector2.zero;
        public float smoothness { get; set; }
        public float metallic { get; set; }
    }

    public class TreePrototype { public GameObject prefab { get; set; } }
    public class DetailPrototype { public GameObject prototype { get; set; } }

    // =========================================================================
    // Particle System, Audio, LineRenderer
    // =========================================================================

    public enum ParticleSystemSimulationSpace { Local = 0, World = 1, Custom = 2 }

    public class ParticleSystem : Component
    {
        public struct MainModule
        {
            public float duration { get; set; }
            public bool loop { get; set; }
            public bool prewarm { get; set; }
            public MinMaxCurve startLifetime { get; set; }
            public MinMaxCurve startSpeed { get; set; }
            public MinMaxCurve startSize { get; set; }
            public MinMaxGradient startColor { get; set; }
            public float gravityModifier { get; set; }
            public ParticleSystemSimulationSpace simulationSpace { get; set; }
            public int maxParticles { get; set; }
        }

        public struct EmissionModule
        {
            public bool enabled { get; set; }
            public MinMaxCurve rateOverTime { get; set; }
        }

        public struct ShapeModule
        {
            public bool enabled { get; set; }
            public float radius { get; set; }
            public float angle { get; set; }
            public Vector3 scale { get; set; }
        }

        public struct VelocityOverLifetimeModule
        {
            public bool enabled { get; set; }
            public ParticleSystemSimulationSpace space { get; set; }
            public MinMaxCurve x { get; set; }
            public MinMaxCurve y { get; set; }
            public MinMaxCurve z { get; set; }
        }

        public struct MinMaxCurve
        {
            public float constant;
            public float min;
            public float max;
            public MinMaxCurve(float constant) { this.constant = constant; this.min = constant; this.max = constant; }
            public MinMaxCurve(float min, float max) { this.constant = max; this.min = min; this.max = max; }
            public static implicit operator MinMaxCurve(float val) => new MinMaxCurve(val);
        }

        public struct MinMaxGradient
        {
            public Color color;
            public Color min;
            public Color max;
            public MinMaxGradient(Color color) { this.color = color; this.min = color; this.max = color; }
            public MinMaxGradient(Color min, Color max) { this.color = max; this.min = min; this.max = max; }
            public static implicit operator MinMaxGradient(Color color) => new MinMaxGradient(color);
        }

        public MainModule main = new MainModule { duration = 5f, loop = true, maxParticles = 1000 };
        public EmissionModule emission = new EmissionModule { enabled = true, rateOverTime = 10f };
        public ShapeModule shape = new ShapeModule { enabled = true, radius = 1f };
        public VelocityOverLifetimeModule velocityOverLifetime = new VelocityOverLifetimeModule();

        public bool isPlaying { get; set; } = false;
        public bool isStopped => !isPlaying;
        public bool isPaused { get; set; } = false;
        public int particleCount { get; set; } = 0;
        public float time { get; set; } = 0f;

        public void Play() => isPlaying = true;
        public void Stop() => isPlaying = false;
        public void Pause() => isPaused = true;
        public void Clear() => particleCount = 0;
        public void Emit(int count) => particleCount += count;
    }

    public class LineRenderer : Renderer
    {
        private readonly List<Vector3> _positions = new List<Vector3>();
        public int positionCount { get => _positions.Count; set { while (_positions.Count < value) _positions.Add(Vector3.zero); if (_positions.Count > value) _positions.RemoveRange(value, _positions.Count - value); } }
        public float startWidth { get; set; } = 0.1f;
        public float endWidth { get; set; } = 0.1f;
        public Color startColor { get; set; } = Color.white;
        public Color endColor { get; set; } = Color.white;

        public void SetPosition(int index, Vector3 position)
        {
            while (_positions.Count <= index) _positions.Add(Vector3.zero);
            _positions[index] = position;
        }
        public Vector3 GetPosition(int index) => (index >= 0 && index < _positions.Count) ? _positions[index] : Vector3.zero;
        public void SetPositions(Vector3[] positions)
        {
            _positions.Clear();
            if (positions != null) _positions.AddRange(positions);
        }
    }

    public class TrailRenderer : Renderer
    {
        public float time { get; set; } = 1.0f;
        public float startWidth { get; set; } = 0.2f;
        public float endWidth { get; set; } = 0.0f;
    }

    public enum AudioRolloffMode { Logarithmic = 0, Linear = 1, Custom = 2 }

    public class AudioListener : Behaviour { }

    public class AudioSource : Behaviour
    {
        public AudioClip clip { get; set; }
        public float volume { get; set; } = 1.0f;
        public float pitch { get; set; } = 1.0f;
        public bool loop { get; set; } = false;
        public bool isPlaying { get; set; } = false;
        public float spatialBlend { get; set; } = 0.0f;
        public float minDistance { get; set; } = 1.0f;
        public float maxDistance { get; set; } = 500.0f;
        public AudioRolloffMode rolloffMode { get; set; } = AudioRolloffMode.Logarithmic;

        public void Play() => isPlaying = true;
        public void Stop() => isPlaying = false;
        public void Pause() => isPlaying = false;
        public void PlayOneShot(AudioClip clip, float volumeScale = 1.0f) { }
    }

    public class AudioClip : Object
    {
        public float length { get; set; } = 1.0f;
        public int samples { get; set; } = 44100;
        public int channels { get; set; } = 2;
        public int frequency { get; set; } = 44100;

        public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool stream)
        {
            return new AudioClip
            {
                name = name,
                samples = lengthSamples,
                channels = channels,
                frequency = frequency,
                length = frequency > 0 ? (float)lengthSamples / frequency : 1.0f
            };
        }

        public bool SetData(float[] data, int offsetSamples) => true;
    }

    // =========================================================================
    // Enums, Primitives & Resources
    // =========================================================================

    public enum PrimitiveType { Sphere = 0, Capsule = 1, Cylinder = 2, Cube = 3, Plane = 4, Quad = 5 }
    public enum Space { World = 0, Self = 1 }
    public enum ForceMode { Force = 0, Acceleration = 1, Impulse = 2, VelocityChange = 3 }
    public enum SendMessageOptions { RequireReceiver = 0, DontRequireReceiver = 1 }
    public enum RenderMode { ScreenSpaceOverlay = 0, ScreenSpaceCamera = 1, WorldSpace = 2 }

    public static class Resources
    {
        public static T Load<T>(string path) where T : Object => null;
        public static Object Load(string path, Type type) => null;
        public static T[] LoadAll<T>(string path) where T : Object => new T[0];
        public static T GetBuiltinResource<T>(string path) where T : Object => null;
        public static Object GetBuiltinResource(Type type, string path) => null;
        public static void UnloadUnusedAssets() { }
    }

    // =========================================================================
    // Attributes & Coroutines
    // =========================================================================

    public enum RuntimeInitializeLoadType { AfterSceneLoad = 0, BeforeSceneLoad = 1, AfterAssembliesLoaded = 2, BeforeSplashScreen = 3, SubsystemRegistration = 4 }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeLoadType loadType { get; }
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType = RuntimeInitializeLoadType.AfterSceneLoad) { this.loadType = loadType; }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class SerializeField : Attribute { }

    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = true)]
    public class HeaderAttribute : Attribute
    {
        public string header { get; }
        public HeaderAttribute(string header) { this.header = header; }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public class RangeAttribute : Attribute
    {
        public float min { get; }
        public float max { get; }
        public RangeAttribute(float min, float max) { this.min = min; this.max = max; }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public class TooltipAttribute : Attribute
    {
        public string tooltip { get; }
        public TooltipAttribute(string tooltip) { this.tooltip = tooltip; }
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = true)]
    public sealed class RequireComponent : Attribute
    {
        public Type m_Type0, m_Type1, m_Type2;
        public RequireComponent(Type m_Type0) { this.m_Type0 = m_Type0; }
        public RequireComponent(Type m_Type0, Type m_Type1) { this.m_Type0 = m_Type0; this.m_Type1 = m_Type1; }
        public RequireComponent(Type m_Type0, Type m_Type1, Type m_Type2) { this.m_Type0 = m_Type0; this.m_Type1 = m_Type1; this.m_Type2 = m_Type2; }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
    public sealed class HideInInspector : Attribute { }

    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class DisallowMultipleComponent : Attribute { }

    public sealed class Coroutine
    {
        internal IEnumerator Routine { get; }
        public Coroutine(IEnumerator routine) { Routine = routine; }
    }

    public class YieldInstruction { }
    public class WaitForSeconds : YieldInstruction
    {
        public float seconds { get; }
        public WaitForSeconds(float seconds) { this.seconds = seconds; }
    }
    public class WaitForEndOfFrame : YieldInstruction { }
    public class WaitForFixedUpdate : YieldInstruction { }
}

// =============================================================================
// UnityEngine.Events
// =============================================================================

namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public delegate void UnityAction<T0>(T0 arg0);

    public abstract class UnityEventBase { }

    public class UnityEvent : UnityEventBase
    {
        private readonly List<UnityAction> _calls = new List<UnityAction>();
        public void AddListener(UnityAction call) { if (call != null && !_calls.Contains(call)) _calls.Add(call); }
        public void RemoveListener(UnityAction call) { if (call != null) _calls.Remove(call); }
        public void RemoveAllListeners() => _calls.Clear();
        public void Invoke()
        {
            var copy = _calls.ToArray();
            foreach (var call in copy) call();
        }
    }

    public class UnityEvent<T0> : UnityEventBase
    {
        private readonly List<UnityAction<T0>> _calls = new List<UnityAction<T0>>();
        public void AddListener(UnityAction<T0> call) { if (call != null && !_calls.Contains(call)) _calls.Add(call); }
        public void RemoveListener(UnityAction<T0> call) { if (call != null) _calls.Remove(call); }
        public void RemoveAllListeners() => _calls.Clear();
        public void Invoke(T0 arg0)
        {
            var copy = _calls.ToArray();
            foreach (var call in copy) call(arg0);
        }
    }
}

// =============================================================================
// UnityEngine.SceneManagement & Rendering
// =============================================================================

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string name { get; set; }
        public int buildIndex { get; set; }
        public bool isLoaded { get; set; }
    }

    public enum LoadSceneMode { Single = 0, Additive = 1 }

    public static class SceneManager
    {
        private static Scene _activeScene = new Scene { name = "SampleScene", buildIndex = 0, isLoaded = true };
        public static int sceneCount => 1;
        public static Scene GetActiveScene() => _activeScene;
        public static Scene GetSceneAt(int index) => _activeScene;
        public static Scene GetSceneByName(string name) => new Scene { name = name, buildIndex = 0, isLoaded = true };
        public static void LoadScene(string sceneName, LoadSceneMode mode = LoadSceneMode.Single) { _activeScene = new Scene { name = sceneName, isLoaded = true }; }
        public static void LoadScene(int sceneBuildIndex, LoadSceneMode mode = LoadSceneMode.Single) { _activeScene = new Scene { name = $"Scene_{sceneBuildIndex}", buildIndex = sceneBuildIndex, isLoaded = true }; }
    }
}

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off = 0, On = 1, TwoSided = 2, ShadowsOnly = 3 }
}
