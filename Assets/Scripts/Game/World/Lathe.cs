using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ironclad.Game
{
    /// <summary>
    /// Turns out Ironclad's own shapes (platforms, gorges, lamps, the track bed) as one vertex-coloured mesh for the
    /// Frontier shader. Faces are flat-shaded unless normals are given; each vertex carries its finish in the second
    /// UV channel (x smoothness, y metallic).
    /// </summary>
    public sealed class Lathe
    {
        readonly List<Vector3> _points = new List<Vector3>(2048);
        readonly List<Vector3> _normals = new List<Vector3>(2048);
        readonly List<Color32> _colours = new List<Color32>(2048);
        readonly List<Vector2> _finish = new List<Vector2>(2048);
        readonly List<int> _triangles = new List<int>(4096);

        float _smooth = 0.15f, _metal;

        /// <summary>A dull, unpolished finish for what follows (timber, earth, rough iron).</summary>
        public Lathe Flat() { _smooth = 0.12f; _metal = 0; return this; }

        int Point(Vector3 p, Vector3 n, Color c)
        {
            _points.Add(p);
            _normals.Add(n);
            var c32 = (Color32)c;
            c32.a = 255;
            _colours.Add(c32);
            _finish.Add(new Vector2(_smooth, _metal));
            return _points.Count - 1;
        }

        void Fan(int first)
        {
            _triangles.Add(first); _triangles.Add(first + 1); _triangles.Add(first + 2);
            _triangles.Add(first); _triangles.Add(first + 2); _triangles.Add(first + 3);
        }

        /// <summary>A flat four-sided face, corners in clockwise order as seen from the front.</summary>
        public void Facet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - a, d - a);
            n.Normalize();
            int first = Point(a, n, colour);
            Point(b, n, colour); Point(c, n, colour); Point(d, n, colour);
            Fan(first);
        }

        /// <summary>A face with its own normal and colour at each corner (terrain, rails, rounded sides).</summary>
        public void FacetSoft(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color ca, Color cb, Color cc, Color cd)
        {
            int first = Point(a, na, ca);
            Point(b, nb, cb); Point(c, nc, cc); Point(d, nd, cd);
            Fan(first);
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color colour)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int first = Point(a, n, colour);
            Point(b, n, colour); Point(c, n, colour);
            _triangles.Add(first); _triangles.Add(first + 1); _triangles.Add(first + 2);
        }

        public void Box(Vector3 centre, Vector3 size, Color colour) { Box(centre, size, colour, colour); }

        /// <summary>A block centred on <paramref name="centre"/>; the top may be another colour, the underside is shaded.</summary>
        public void Box(Vector3 centre, Vector3 size, Color sides, Color top)
        {
            Vector3 lo = centre - size * 0.5f, hi = centre + size * 0.5f;
            Vector3 Corner(int x, int y, int z) => new Vector3(x == 0 ? lo.x : hi.x, y == 0 ? lo.y : hi.y, z == 0 ? lo.z : hi.z);
            var under = new Color(sides.r * 0.6f, sides.g * 0.6f, sides.b * 0.6f, sides.a);
            Facet(Corner(0, 0, 0), Corner(0, 1, 0), Corner(1, 1, 0), Corner(1, 0, 0), sides);   // front (-z)
            Facet(Corner(1, 0, 1), Corner(1, 1, 1), Corner(0, 1, 1), Corner(0, 0, 1), sides);   // back (+z)
            Facet(Corner(0, 0, 1), Corner(0, 1, 1), Corner(0, 1, 0), Corner(0, 0, 0), sides);   // left (-x)
            Facet(Corner(1, 0, 0), Corner(1, 1, 0), Corner(1, 1, 1), Corner(1, 0, 1), sides);   // right (+x)
            Facet(Corner(0, 1, 0), Corner(0, 1, 1), Corner(1, 1, 1), Corner(1, 1, 0), top);     // top
            Facet(Corner(0, 0, 1), Corner(0, 0, 0), Corner(1, 0, 0), Corner(1, 0, 1), under);   // underside
        }

        public void Drum(Vector3 from, Vector3 to, float radius, int sides, Color colour) { Drum(from, to, radius, radius, sides, colour); }

        /// <summary>A round post, pipe or disc from <paramref name="from"/> to <paramref name="to"/> (tapering when the radii
        /// differ), smooth-sided and capped at both ends.</summary>
        public void Drum(Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int sides, Color colour)
        {
            Vector3 axis = to - from;
            float length = axis.magnitude;
            if (length < 1e-5f || sides < 3) return;
            Vector3 along = axis / length;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.99f ? Vector3.right : Vector3.up).normalized;
            Vector3 other = Vector3.Cross(along, side);
            float lean = (radiusFrom - radiusTo) / length;

            Vector3 Rounded(int i)
            {
                float angle = 2 * Mathf.PI * i / sides;
                return side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
            }

            for (int i = 0; i < sides; i++)
            {
                Vector3 r0 = Rounded(i), r1 = Rounded(i + 1);
                Vector3 n0 = (r0 + along * lean).normalized, n1 = (r1 + along * lean).normalized;
                FacetSoft(from + r0 * radiusFrom, from + r1 * radiusFrom, to + r1 * radiusTo, to + r0 * radiusTo, n0, n1, n1, n0, colour, colour, colour, colour);
                if (radiusFrom > 0) Triangle(from, from + r1 * radiusFrom, from + r0 * radiusFrom, colour);
                if (radiusTo > 0) Triangle(to, to + r0 * radiusTo, to + r1 * radiusTo, colour);
            }
        }

        public Mesh Bake(string name)
        {
            var mesh = new Mesh { name = name };
            if (_points.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_points);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colours);
            mesh.SetUVs(1, _finish);
            mesh.SetTriangles(_triangles, 0, true);
            return mesh;
        }
    }
}
