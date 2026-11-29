using System;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// Puts scenery into the world: free kit models from Resources/Models (laid along the track or stood upright at a
    /// height), and shapes the game turns out itself on a <see cref="Lathe"/>.
    /// </summary>
    public static class Lineside
    {
        static Material PaintFor(Color? tint, float hue)
        {
            return tint.HasValue || hue != 0 ? Paints.Dye(tint ?? Color.white, hue) : Paints.Lacquer;
        }

        /// <summary>An empty holder, and the kit mesh inside it (null when the model is missing).</summary>
        static Transform Holder(string id, Transform parent, out Mesh mesh, out Transform inner)
        {
            var holder = new GameObject(id).transform;
            holder.SetParent(parent, false);
            mesh = Resources.Load<Mesh>("Models/" + id);
            inner = null;
            if (mesh == null) return holder;
            inner = new GameObject("Mesh").transform;
            inner.SetParent(holder, false);
            return holder;
        }

        static void Dress(Transform inner, Mesh mesh, Color? tint, float hue)
        {
            inner.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            inner.gameObject.AddComponent<MeshRenderer>().sharedMaterial = PaintFor(tint, hue);
        }

        /// <summary>
        /// A kit model lying along the track: its long side turned onto x and scaled to <paramref name="length"/>,
        /// centred and resting on the holder's floor. <paramref name="flip"/> turns it end for end.
        /// </summary>
        public static Transform Along(string id, Transform parent, float length, bool flip = false, Color? tint = null, float hue = 0)
        {
            var holder = Holder(id, parent, out var mesh, out var inner);
            if (mesh == null) return holder;
            Bounds box = mesh.bounds;
            bool deep = box.size.z > box.size.x;
            float scale = length / Mathf.Max(1e-4f, deep ? box.size.z : box.size.x);
            var turn = Quaternion.Euler(0, (deep ? 90f : 0f) + (flip ? 180f : 0f), 0);
            inner.localRotation = turn;
            inner.localScale = new Vector3(scale, scale, scale);
            inner.localPosition = scale * (new Vector3(0, box.extents.y, 0) - turn * box.center);
            Dress(inner, mesh, tint, hue);
            return holder;
        }

        /// <summary>A kit model stood upright, scaled to <paramref name="height"/>, centred on its holder and on the ground.</summary>
        public static Transform Tall(string id, Transform parent, float height, Color? tint = null, float hue = 0)
        {
            var holder = Holder(id, parent, out var mesh, out var inner);
            if (mesh == null) return holder;
            Bounds box = mesh.bounds;
            float scale = height / Mathf.Max(1e-4f, box.size.y);
            inner.localScale = new Vector3(scale, scale, scale);
            inner.localPosition = scale * new Vector3(-box.center.x, -box.min.y, -box.center.z);
            Dress(inner, mesh, tint, hue);
            return holder;
        }

        /// <summary>A shape the game makes itself: <paramref name="shape"/> fills the lathe, the result goes on an object.</summary>
        public static GameObject Built(string name, Transform parent, Action<Lathe> shape)
        {
            var lathe = new Lathe();
            shape(lathe);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = lathe.Bake(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = Paints.Primer;
            return go;
        }
    }

    /// <summary>Walks a raider's figure: flicks through its baked stride meshes while it moves, the standing one when not.</summary>
    public sealed class Strider : MonoBehaviour
    {
        public Mesh[] Strides;
        public Mesh Still;
        public float Rate = 6;
        public bool Moving = true;

        MeshFilter _filter;
        float _step;

        void Awake() { _filter = GetComponentInChildren<MeshFilter>(); }

        void Update()
        {
            if (_filter == null || Strides == null || Strides.Length == 0) return;
            if (!Moving)
            {
                if (Still != null) _filter.sharedMesh = Still;
                return;
            }
            _step += Rate * Consist.Pace * Time.deltaTime;
            _filter.sharedMesh = Strides[(int)_step % Strides.Length];
        }
    }
}
