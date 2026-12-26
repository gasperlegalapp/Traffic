using System.Collections.Generic;
using Traffic.Sim;
using UnityEngine;

namespace Traffic.Lab
{
    /// <summary>
    /// The traffic map: a band of color laid along every lane, green where traffic is going
    /// freely through yellow and orange to red and dark red where it stands, slate where
    /// nobody has been lately and purple where a wreck is in the way. The player asked for it
    /// ("a traffic heat map overlay"). The bands are one mesh, made once for a world; only
    /// its colors change, a few times a second, from the simulation's own record (Heat).
    /// Nothing here has been seen in Unity by its author.
    /// </summary>
    public sealed class HeatView
    {
        private readonly GameObject go;
        private readonly Mesh mesh;
        private readonly Color32[] colors;
        /// <summary>For each pair of corners across a lane, the cells either side of it along the lane (the same cell twice at a lane's ends).</summary>
        private readonly List<int> before = new List<int>(), after = new List<int>();
        private float next;

        /// <summary>How wide a band is, a little less than its lane so that the paint between lanes still shows, and how far above the road it lies.</summary>
        private const float HalfWide = 1.42f, Lift = 0.09f;

        public HeatView(World world, Transform root)
        {
            var heat = new Heat(world);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int id = 0; id < world.Lanes.Count; id++)
            {
                Lane lane = world.Lanes[id];
                // Not the ways through an intersection with a light or signs: they lie across one another, and the roads
                // either side say what there is to say. The way round a bend or through a merge is part of its road.
                if (lane.Kind == LaneKind.Connector && lane.Node >= 0 && world.Nodes[lane.Node].Controlled) continue;
                int cells = heat.Cells[id], first = heat.First[id];
                // A few corners to a cell, so that a band follows a curve.
                int per = Mathf.Max(1, Mathf.CeilToInt((float)(lane.Length / cells) / 4f)), steps = cells * per;
                int start = verts.Count;
                for (int i = 0; i <= steps; i++)
                {
                    double s = lane.Length * i / steps;
                    PathPose p = lane.Path.At(s);
                    float height = (float)lane.HeightAt(s) + Lift;
                    float sx = -Mathf.Sin((float)p.H) * HalfWide, sy = Mathf.Cos((float)p.H) * HalfWide;
                    verts.Add(MeshKit.ToWorld(p.X + sx, p.Y + sy, height));
                    verts.Add(MeshKit.ToWorld(p.X - sx, p.Y - sy, height));
                    // The color at a corner is its own cell's, and halfway to the next cell's where two cells meet.
                    int cell = Mathf.Min(cells - 1, i / per), other = cell;
                    if (i % per == 0 && i > 0 && i < steps) other = cell - 1;
                    before.Add(first + other);
                    after.Add(first + cell);
                    if (i == 0) continue;
                    // Deep in a tunnel there is nothing to lay it on.
                    if (lane.HeightAt(s) < -2.4 && lane.HeightAt(lane.Length * (i - 1) / steps) < -2.4) continue;
                    int a = start + (i - 1) * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }
            mesh = new Mesh { name = "Traffic map" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            colors = new Color32[verts.Count];
            mesh.colors32 = colors;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.MarkDynamic();
            go = MeshKit.Spawn("Traffic map", mesh, MeshKit.Shade, root, false);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            go.SetActive(false);
        }

        public bool Shown => go != null && go.activeSelf;

        public void Show(bool on)
        {
            if (go != null) go.SetActive(on);
            next = 0;
        }

        /// <summary>Bring the colors up to date with the traffic, a few times a second.</summary>
        public void Sync(Heat heat, float now)
        {
            if (!Shown || heat == null || now < next) return;
            next = now + 0.2f;
            for (int i = 0; i < before.Count; i++)
            {
                double solidA, solidB;
                uint a = heat.ColorOf(before[i], out solidA), b = a;
                solidB = solidA;
                if (before[i] != after[i]) b = heat.ColorOf(after[i], out solidB);
                uint c = Heat.Mix(a, b, 0.5);
                var color = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)Mathf.RoundToInt((float)((solidA + solidB) / 2) * 255));
                colors[i * 2] = colors[i * 2 + 1] = color;
            }
            mesh.colors32 = colors;
        }

        public void Destroy()
        {
            if (go != null) Object.Destroy(go);
            if (mesh != null) Object.Destroy(mesh);
        }
    }
}
