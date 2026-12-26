using System.Collections.Generic;
using Traffic.Sim;
using UnityEngine;

namespace Traffic.Lab
{
    /// <summary>
    /// What makes industry look like industry: the player asked for it to "look dirtier, like
    /// with smoke stacks or other things". Round every works stand a chimney stack or two and
    /// whatever its ground has room for (tanks, shipping containers, crates, drums, heaps of
    /// scrap: Yards.Works in the simulation says what and where); the ground has dark stains
    /// soaked into it; and a little smoke drifts from each stack. The smoke is kept thin, like
    /// the game's other effects. None of this has been seen in Unity by its author.
    /// </summary>
    public sealed class WorksView
    {
        private readonly List<Vector3> tops = new List<Vector3>();
        private readonly List<int> topSeeds = new List<int>();
        private readonly Mesh smoke;
        private readonly Vector3[] smokeVerts;
        private readonly Color32[] smokeColors;
        private float next;

        /// <summary>Puffs to a stack, corners round the rim of each of a puff's two patches, how long a puff lasts in seconds and how far it rises in meters.</summary>
        private const int Puffs = 4, Rim = 6;
        private const float Lasts = 7f, Rises = 9f;

        private static readonly int[] ContainerColors = { 0x9c4a32, 0x35618a, 0x4c7a55, 0x8a8f94, 0xb07a2e };
        private static readonly int[] DrumColors = { 0x2f4a6b, 0x7a2f2a, 0x2b2d30, 0x9a8a2e };

        public WorksView(World world, Transform root)
        {
            List<Yards.WorksThing> things = Yards.Works(world);
            var brick = new SolidBuilder();
            var steel = new SolidBuilder();
            var soot = new SolidBuilder();
            var rust = new SolidBuilder();
            var wood = new SolidBuilder();
            var concrete = new SolidBuilder();
            var boxes = new SolidBuilder[ContainerColors.Length];
            var drums = new SolidBuilder[DrumColors.Length];
            for (int i = 0; i < boxes.Length; i++) boxes[i] = new SolidBuilder();
            for (int i = 0; i < drums.Length; i++) drums[i] = new SolidBuilder();
            foreach (Yards.WorksThing t in things)
            {
                Vector3 at = MeshKit.ToWorld(t.At.X, t.At.Y, 0.03f);
                Quaternion turn = MeshKit.Heading(t.Heading);
                float k = (float)t.Size;
                int seed = t.Seed;
                switch (t.Kind)
                {
                    case Yards.WorksKind.Stack:
                    {
                        // A stack: a wide foot, a tall shaft a little narrower, and a ring of soot round its mouth.
                        float high = (float)t.Size, wide = 0.62f + 0.02f * high;
                        SolidBuilder shaft = (seed & 1) == 0 ? brick : steel;
                        concrete.Box(at + Vector3.up * 0.3f, new Vector3(wide * 3.2f, 0.6f, wide * 3.2f), Quaternion.identity);
                        shaft.Drum(at + Vector3.up * (0.6f + high * 0.2f), Vector3.up, wide * 1.25f, high * 0.4f, 10);
                        shaft.Drum(at + Vector3.up * (0.6f + high * 0.7f), Vector3.up, wide, high * 0.6f, 10);
                        soot.Drum(at + Vector3.up * (0.6f + high - 0.35f), Vector3.up, wide * 1.08f, 0.7f, 10);
                        steel.Drum(at + Vector3.up * (0.6f + high * 0.62f), Vector3.up, wide * 1.06f, 0.18f, 10);
                        tops.Add(at + Vector3.up * (0.6f + high + 0.3f));
                        topSeeds.Add(seed);
                        break;
                    }
                    case Yards.WorksKind.Tank:
                        if ((seed & 2) == 0)
                        {
                            // Lying on two saddles.
                            Vector3 along = turn * Vector3.right;
                            steel.Drum(at + Vector3.up * 1.55f * k, along, 1.05f * k, 3.4f * k, 12);
                            rust.Drum(at + Vector3.up * 1.55f * k, along, 1.08f * k, 0.25f * k, 12);
                            concrete.Box(at + along * 1.0f * k + Vector3.up * 0.3f * k, new Vector3(0.4f, 0.6f, 1.7f) * k, turn);
                            concrete.Box(at - along * 1.0f * k + Vector3.up * 0.3f * k, new Vector3(0.4f, 0.6f, 1.7f) * k, turn);
                        }
                        else
                        {
                            // Standing, with a rusty rim.
                            steel.Drum(at + Vector3.up * 1.7f * k, Vector3.up, 1.5f * k, 3.4f * k, 12);
                            rust.Drum(at + Vector3.up * 3.3f * k, Vector3.up, 1.54f * k, 0.3f * k, 12);
                            soot.Drum(at + Vector3.up * 0.12f, Vector3.up, 1.7f * k, 0.24f, 12);
                        }
                        break;
                    case Yards.WorksKind.Container:
                    {
                        var size = new Vector3(6.06f, 2.59f, 2.44f);
                        boxes[seed % boxes.Length].Box(at + Vector3.up * 1.3f, size, turn);
                        // Now and then another on top of it.
                        if ((seed >> 4) % 3 == 0) boxes[(seed >> 6) % boxes.Length].Box(at + Vector3.up * 3.9f, size, turn);
                        break;
                    }
                    case Yards.WorksKind.Crates:
                    {
                        // A few stacks of pallets and crates, of different heights.
                        int n = 2 + seed % 3;
                        for (int i = 0; i < n; i++)
                        {
                            float high = 0.5f + ((seed >> (3 * i)) & 7) * 0.16f;
                            Vector3 off = turn * new Vector3((i % 2 - 0.5f) * 1.25f, 0, (i / 2 - 0.4f) * 1.25f) * k;
                            wood.Box(at + off + Vector3.up * high / 2, new Vector3(1.1f, high, 1.1f) * k, turn * Quaternion.Euler(0, ((seed >> i) & 3) * 6f, 0));
                        }
                        break;
                    }
                    case Yards.WorksKind.Drums:
                    {
                        int n = 3 + seed % 3;
                        for (int i = 0; i < n; i++)
                        {
                            float a = i * 2.4f + (seed % 7), r = i == 0 ? 0 : 0.62f;
                            drums[(seed + i) % drums.Length].Drum(at + new Vector3(Mathf.Cos(a) * r, 0.45f, Mathf.Sin(a) * r), Vector3.up, 0.29f, 0.9f, 8);
                        }
                        break;
                    }
                    default:
                    {
                        // A heap of scrap: plates and beams lying across one another, rusty and dark.
                        int n = 5 + seed % 4;
                        for (int i = 0; i < n; i++)
                        {
                            int h = (seed >> i) * 31 + i * 17;
                            float a = h % 360, tilt = (h / 7 % 40) - 20f, far = (h / 3 % 100) * 0.011f;
                            Vector3 off = new Vector3(Mathf.Cos(a) * far, 0.18f + i * 0.11f, Mathf.Sin(a) * far) * k;
                            ((h & 1) == 0 ? rust : soot).Box(at + off, new Vector3(1.6f + (h % 5) * 0.25f, 0.14f + (h % 3) * 0.08f, 0.5f + (h % 4) * 0.22f) * k, Quaternion.Euler(tilt, a, tilt * 0.5f));
                        }
                        break;
                    }
                }
            }
            var parent = new GameObject("Works").transform;
            parent.SetParent(root, false);
            Spawn(parent, "Brick", brick, 0x8a5240, 0.04f);
            Spawn(parent, "Steel", steel, 0x7d8286, 0.3f);
            Spawn(parent, "Soot", soot, 0x2b2927, 0.05f);
            Spawn(parent, "Rust", rust, 0x8a4a2b, 0.05f);
            Spawn(parent, "Wood", wood, 0xa98455, 0.03f);
            Spawn(parent, "Concrete", concrete, 0x8f8c86, 0.03f);
            for (int i = 0; i < boxes.Length; i++) Spawn(parent, "Containers", boxes[i], ContainerColors[i], 0.12f);
            for (int i = 0; i < drums.Length; i++) Spawn(parent, "Drums", drums[i], DrumColors[i], 0.2f);

            // Stains soaked into the ground of each works: soft dark patches, here and there.
            var stains = new StainBuilder();
            foreach (Lot lot in world.Lots)
            {
                if (lot.Kind != ZoneKind.Industrial) continue;
                Vec low, high;
                lot.Ground(out low, out high);
                int n = 3 + lot.Size * 2 + lot.Deep * 2;
                for (int i = 0; i < n; i++)
                {
                    int h = unchecked((lot.Seed * 7919 + i * 104729) & 0x7fffffff);
                    double x = low.X + 1.5 + (h % 1000) / 1000.0 * (high.X - low.X - 3), y = low.Y + 1.5 + (h / 1000 % 1000) / 1000.0 * (high.Y - low.Y - 3);
                    stains.Patch(MeshKit.ToWorld(x, y, 0.05f), 1.4f + (h / 7 % 10) * 0.22f, 0.16f + (h / 3 % 10) * 0.012f, h);
                }
            }
            if (stains.Count > 0) MeshKit.Spawn("Stains", stains.Build(), MeshKit.Shade, parent, false).GetComponent<MeshRenderer>().receiveShadows = false;

            // The smoke: one mesh, moved a few times a second.
            if (tops.Count == 0) return;
            int per = Puffs * 2 * (Rim + 1);
            smokeVerts = new Vector3[tops.Count * per];
            smokeColors = new Color32[smokeVerts.Length];
            var tris = new int[tops.Count * Puffs * 2 * Rim * 3];
            int t3 = 0;
            for (int s = 0; s < tops.Count * Puffs * 2; s++)
            {
                int b = s * (Rim + 1);
                for (int i = 0; i < Rim; i++)
                {
                    tris[t3++] = b;
                    tris[t3++] = b + 1 + i;
                    tris[t3++] = b + 1 + (i + 1) % Rim;
                }
            }
            smoke = new Mesh { name = "Smoke" };
            if (smokeVerts.Length > 65000) smoke.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            smoke.MarkDynamic();
            smoke.vertices = smokeVerts;
            smoke.colors32 = smokeColors;
            smoke.triangles = tris;
            GameObject go = MeshKit.Spawn("Smoke", smoke, MeshKit.Shade, parent, false);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            Update(0, 0);
        }

        private static void Spawn(Transform parent, string name, SolidBuilder builder, int color, float smoothness)
        {
            if (!builder.Empty) MeshKit.Spawn(name, builder.Build(), MeshKit.Lit(MeshKit.Hex(color), smoothness), parent, true);
        }

        /// <summary>Let the smoke drift: called every frame, it does its work a dozen times a second. Night is 0 by day and 1 after dark, when smoke is only a darker shape against the dark.</summary>
        public void Update(float now, float night)
        {
            if (smoke == null || (now < next && now > 0)) return;
            next = now + 0.08f;
            byte gray = (byte)Mathf.RoundToInt(Mathf.Lerp(92, 34, night));
            int v = 0;
            for (int s = 0; s < tops.Count; s++)
            {
                Vector3 top = tops[s];
                float phase = (topSeeds[s] % 1000) * 0.007f;
                for (int p = 0; p < Puffs; p++)
                {
                    // Each puff rises, spreads and thins, leaning with a light wind; then it starts again at the mouth.
                    float age = Mathf.Repeat(now / Lasts + phase + p / (float)Puffs, 1);
                    Vector3 middle = top + new Vector3(age * age * 4.5f + Mathf.Sin(now * 0.7f + p + phase * 9) * 0.25f * age, age * Rises, age * 1.2f);
                    float radius = 0.7f + age * 2.6f;
                    byte thick = (byte)Mathf.RoundToInt(255 * 0.34f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(age)) * (1 - 0.35f * age));
                    for (int patch = 0; patch < 2; patch++)
                    {
                        // Two upright patches at right angles, so it reads as a round puff from any side.
                        Vector3 across = patch == 0 ? Vector3.right : Vector3.forward;
                        smokeVerts[v] = middle;
                        smokeColors[v++] = new Color32(gray, gray, gray, thick);
                        for (int i = 0; i < Rim; i++)
                        {
                            float a = Mathf.PI * 2 * i / Rim;
                            smokeVerts[v] = middle + (across * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) * 0.8f) * radius;
                            smokeColors[v++] = new Color32(gray, gray, gray, 0);
                        }
                    }
                }
            }
            smoke.vertices = smokeVerts;
            smoke.colors32 = smokeColors;
            smoke.RecalculateBounds();
        }

        /// <summary>Soft round patches that darken the ground: thickest in the middle, nothing at the edge.</summary>
        private sealed class StainBuilder
        {
            private readonly List<Vector3> verts = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> tris = new List<int>();

            public int Count => verts.Count;

            public void Patch(Vector3 middle, float radius, float dark, int seed)
            {
                const int rim = 9;
                int b = verts.Count;
                verts.Add(middle);
                colors.Add(new Color(0.09f, 0.08f, 0.07f, dark));
                for (int i = 0; i < rim; i++)
                {
                    float a = Mathf.PI * 2 * i / rim, r = radius * (0.75f + ((seed >> i) & 3) * 0.12f);
                    verts.Add(middle + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                    colors.Add(new Color(0.09f, 0.08f, 0.07f, 0));
                    tris.Add(b);
                    tris.Add(b + 1 + (i + 1) % rim);
                    tris.Add(b + 1 + i);
                }
            }

            public Mesh Build()
            {
                var mesh = new Mesh { name = "Stains" };
                if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
