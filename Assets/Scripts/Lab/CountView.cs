using System.Collections.Generic;
using Traffic.Sim;
using UnityEngine;

namespace Traffic.Lab
{
    /// <summary>
    /// The count points on the ground: across the road at each, a line of white squares like
    /// the one a race finishes on, with a short white post at either end of it; and where no
    /// road runs through a point yet, a white ring on the grass to bring one to. The numbers
    /// over them are drawn by the interface (LabUi.DrawCounts). All of it is one mesh, made
    /// once for a world. Nothing here has been seen in Unity by its author.
    /// </summary>
    public sealed class CountView
    {
        private readonly GameObject go;
        private readonly Mesh mesh;
        private readonly Material paint;

        /// <summary>The side of one square of the line, how far the line lies above the road, and the posts.</summary>
        private const float Square = 1.2f, Lift = 0.07f, PostHigh = 2.4f, PostWide = 0.45f;

        public CountView(World world, Transform root)
        {
            if (world.Counts == null || world.Counts.Count == 0) return;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (CountGate gate in world.Counts)
            {
                if (!gate.OnRoad)
                {
                    Ring(verts, tris, gate.At, 7.5f, 1.1f);
                    Ring(verts, tris, gate.At, 2.2f, 2.2f);
                    continue;
                }
                float height = (float)gate.Height + Lift;
                // Along the line from one edge of the road to the other, and along the road.
                var across = new Vector2((float)(gate.B.X - gate.A.X), (float)(gate.B.Y - gate.A.Y));
                float wide = across.magnitude;
                if (wide < 0.5f) continue;
                across /= wide;
                var along = new Vector2((float)System.Math.Cos(gate.H), (float)System.Math.Sin(gate.H));
                var a = new Vector2((float)gate.A.X, (float)gate.A.Y);
                // Two rows of squares, white and bare road by turns.
                int n = Mathf.Max(2, Mathf.RoundToInt(wide / Square));
                float side = wide / n;
                for (int row = 0; row < 2; row++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        if ((i + row) % 2 != 0) continue;
                        Vector2 corner = a + across * (i * side) + along * ((row - 1) * side);
                        Flat(verts, tris, corner, corner + across * side, corner + across * side + along * side, corner + along * side, height);
                    }
                }
                // A post just beyond each end.
                Post(verts, tris, a - across * 0.7f, across, along, (float)gate.Height);
                Post(verts, tris, a + across * (wide + 0.7f), across, along, (float)gate.Height);
            }
            if (verts.Count == 0) return;
            mesh = new Mesh { name = "Count points" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            paint = MeshKit.Lit(MeshKit.Hex(0xF4F4F0));
            go = MeshKit.Spawn("Count points", mesh, paint, root, false);
        }

        /// <summary>A flat four-sided patch, seen from above.</summary>
        private static void Flat(List<Vector3> verts, List<int> tris, Vector2 p, Vector2 q, Vector2 r, Vector2 s, float height)
        {
            int at = verts.Count;
            verts.Add(MeshKit.ToWorld(p.x, p.y, height));
            verts.Add(MeshKit.ToWorld(q.x, q.y, height));
            verts.Add(MeshKit.ToWorld(r.x, r.y, height));
            verts.Add(MeshKit.ToWorld(s.x, s.y, height));
            // Both ways round, so that it shows whichever way the corners happen to run.
            tris.Add(at); tris.Add(at + 1); tris.Add(at + 2);
            tris.Add(at); tris.Add(at + 2); tris.Add(at + 3);
            tris.Add(at); tris.Add(at + 2); tris.Add(at + 1);
            tris.Add(at); tris.Add(at + 3); tris.Add(at + 2);
        }

        /// <summary>A square post standing on the ground.</summary>
        private static void Post(List<Vector3> verts, List<int> tris, Vector2 middle, Vector2 across, Vector2 along, float ground)
        {
            float h = PostWide / 2;
            Vector2[] foot = { middle - across * h - along * h, middle + across * h - along * h, middle + across * h + along * h, middle - across * h + along * h };
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = foot[i], q = foot[(i + 1) % 4];
                int at = verts.Count;
                verts.Add(MeshKit.ToWorld(p.x, p.y, ground));
                verts.Add(MeshKit.ToWorld(q.x, q.y, ground));
                verts.Add(MeshKit.ToWorld(q.x, q.y, ground + PostHigh));
                verts.Add(MeshKit.ToWorld(p.x, p.y, ground + PostHigh));
                tris.Add(at); tris.Add(at + 1); tris.Add(at + 2);
                tris.Add(at); tris.Add(at + 2); tris.Add(at + 3);
                tris.Add(at); tris.Add(at + 2); tris.Add(at + 1);
                tris.Add(at); tris.Add(at + 3); tris.Add(at + 2);
            }
            Flat(verts, tris, foot[0], foot[1], foot[2], foot[3], ground + PostHigh);
        }

        /// <summary>A flat ring on the ground.</summary>
        private static void Ring(List<Vector3> verts, List<int> tris, Vec middle, float radius, float wide)
        {
            const int Sides = 40;
            for (int i = 0; i < Sides; i++)
            {
                float a0 = i * 2 * Mathf.PI / Sides, a1 = (i + 1) * 2 * Mathf.PI / Sides;
                var m = new Vector2((float)middle.X, (float)middle.Y);
                var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Flat(verts, tris, m + d0 * (radius - wide), m + d0 * radius, m + d1 * radius, m + d1 * (radius - wide), Lift);
            }
        }

        public void Destroy()
        {
            if (go != null) Object.Destroy(go);
            if (mesh != null) Object.Destroy(mesh);
            if (paint != null) Object.Destroy(paint);
        }
    }
}
