using System;

namespace Traffic.Art
{
    /// <summary>
    /// Small pictures of the models, for menus: the building a lot could have, drawn from the
    /// same art file the game builds its meshes from. They are drawn here, a triangle at a time
    /// into a grid of dots, and not by Unity's cameras, so that the same picture can be made and
    /// looked at where there is no Unity (Tools/UiPreview draws the menu with them), and so that
    /// nothing depends on which render pipeline the project uses. It has no Unity references.
    /// </summary>
    public static class Thumbs
    {
        /// <summary>What a corner that takes a vehicle's own color is painted in a picture, and a leaf.</summary>
        private const int PaintColor = 0xC8CCD0, LeafColor = 0x5D9B4A;

        /// <summary>
        /// A picture of a model, so many dots a side: four bytes a dot (red, green, blue, and how
        /// much of the dot the model covers), rows from the top. It is seen from in front of it
        /// and a little to one side, from above, as a building is seen from across its road. A
        /// roof scheme other than 0 paints a kit house's roof as ArtFile.Reroof does; the tint
        /// multiplies every color (a works is drawn with soot on it).
        /// </summary>
        public static byte[] Render(ArtFile file, ArtModel model, int px, int roof = 0, double tintR = 1, double tintG = 1, double tintB = 1)
        {
            const int fine = 3;
            int n = px * fine;
            var color = new int[n * n];
            var depth = new float[n * n];
            var filled = new bool[n * n];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;

            // The eye: out in front (+x), off to one side, and up. What it sees to its right, and what is up to it.
            const double yaw = 0.66, pitch = 0.60;
            double ex = Math.Cos(yaw) * Math.Cos(pitch), ey = Math.Sin(pitch), ez = -Math.Sin(yaw) * Math.Cos(pitch);
            double fx = -ex, fy = -ey, fz = -ez;
            // Right is up crossed with forward, and up is forward crossed with right: the game's axes are left-handed.
            double rx = fz, ry = 0, rz = -fx;
            double rl = Math.Sqrt(rx * rx + rz * rz);
            rx /= rl;
            rz /= rl;
            double ux = fy * rz - fz * ry, uy = fz * rx - fx * rz, uz = fx * ry - fy * rx;
            // Where the light comes from: above, and from the eye's left.
            double lx = 0.42, ly = 0.86, lz = 0.30;
            double ll = Math.Sqrt(lx * lx + ly * ly + lz * lz);
            lx /= ll;
            ly /= ll;
            lz /= ll;

            int count = model.Count;
            var sx = new double[count];
            var sy = new double[count];
            var sd = new double[count];
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            for (int i = 0; i < count; i++)
            {
                double x = model.Positions[i * 3], y = model.Positions[i * 3 + 1], z = model.Positions[i * 3 + 2];
                sx[i] = x * rx + y * ry + z * rz;
                sy[i] = x * ux + y * uy + z * uz;
                sd[i] = x * fx + y * fy + z * fz;
                minX = Math.Min(minX, sx[i]);
                maxX = Math.Max(maxX, sx[i]);
                minY = Math.Min(minY, sy[i]);
                maxY = Math.Max(maxY, sy[i]);
            }
            if (count == 0) return new byte[px * px * 4];
            double scale = n * 0.94 / Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6);
            double offX = n / 2.0 - (minX + maxX) / 2 * scale, offY = n / 2.0 + (minY + maxY) / 2 * scale;
            for (int i = 0; i < count; i++)
            {
                sx[i] = sx[i] * scale + offX;
                sy[i] = offY - sy[i] * scale;
            }

            foreach (int[] list in new[] { model.Paint, model.Rest })
            {
                for (int t = 0; t + 2 < list.Length; t += 3)
                {
                    int a = list[t], b = list[t + 1], c = list[t + 2];
                    // The way the face looks, from the model's own word for it at its corners; one turned away from the eye is not drawn.
                    double nx = model.Normals[a * 3] + model.Normals[b * 3] + model.Normals[c * 3];
                    double ny = model.Normals[a * 3 + 1] + model.Normals[b * 3 + 1] + model.Normals[c * 3 + 1];
                    double nz = model.Normals[a * 3 + 2] + model.Normals[b * 3 + 2] + model.Normals[c * 3 + 2];
                    double nl = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (nl < 1e-9) continue;
                    nx /= nl;
                    ny /= nl;
                    nz /= nl;
                    if (nx * ex + ny * ey + nz * ez <= 0.01) continue;
                    double light = 0.56 + 0.46 * Math.Max(0, nx * lx + ny * ly + nz * lz);
                    int rgb = ColorOf(file, model, a, roof);
                    int r = (int)Math.Min(255, ((rgb >> 16) & 255) * light * tintR), g = (int)Math.Min(255, ((rgb >> 8) & 255) * light * tintG), bl = (int)Math.Min(255, (rgb & 255) * light * tintB);
                    int shade = (r << 16) | (g << 8) | bl;

                    double x0 = sx[a], y0 = sy[a], x1 = sx[b], y1 = sy[b], x2 = sx[c], y2 = sy[c];
                    double area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
                    if (Math.Abs(area) < 1e-9) continue;
                    int loX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2)))), hiX = Math.Min(n - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
                    int loY = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2)))), hiY = Math.Min(n - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2))));
                    for (int y = loY; y <= hiY; y++)
                    {
                        for (int x = loX; x <= hiX; x++)
                        {
                            double qx = x + 0.5, qy = y + 0.5;
                            double w0 = ((x1 - qx) * (y2 - qy) - (x2 - qx) * (y1 - qy)) / area;
                            double w1 = ((x2 - qx) * (y0 - qy) - (x0 - qx) * (y2 - qy)) / area;
                            double w2 = 1 - w0 - w1;
                            if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                            float d = (float)(w0 * sd[a] + w1 * sd[b] + w2 * sd[c]);
                            int at = y * n + x;
                            if (d >= depth[at]) continue;
                            depth[at] = d;
                            color[at] = shade;
                            filled[at] = true;
                        }
                    }
                }
            }

            // Each dot of the picture is the middle of the fine dots under it.
            var result = new byte[px * px * 4];
            for (int y = 0; y < px; y++)
            {
                for (int x = 0; x < px; x++)
                {
                    int r = 0, g = 0, b = 0, hit = 0;
                    for (int dy = 0; dy < fine; dy++)
                    {
                        for (int dx = 0; dx < fine; dx++)
                        {
                            int at = (y * fine + dy) * n + x * fine + dx;
                            if (!filled[at]) continue;
                            hit++;
                            r += (color[at] >> 16) & 255;
                            g += (color[at] >> 8) & 255;
                            b += color[at] & 255;
                        }
                    }
                    int o = (y * px + x) * 4;
                    if (hit == 0) continue;
                    result[o] = (byte)(r / hit);
                    result[o + 1] = (byte)(g / hit);
                    result[o + 2] = (byte)(b / hit);
                    result[o + 3] = (byte)(255 * hit / (fine * fine));
                }
            }
            return result;
        }

        private static int ColorOf(ArtFile file, ArtModel model, int corner, int roof)
        {
            ushort slot = model.Slots[corner];
            if (slot == ArtFile.Leaf) return LeafColor;
            if (slot == ArtFile.Paint)
            {
                int k = model.Shades[corner];
                return (((PaintColor >> 16) & 255) * k / 255 << 16) | (((PaintColor >> 8) & 255) * k / 255 << 8) | ((PaintColor & 255) * k / 255);
            }
            if (slot >= file.PaletteCount) return 0x808080;
            int r = file.Palette[slot * 3], g = file.Palette[slot * 3 + 1], b = file.Palette[slot * 3 + 2];
            return roof > 0 ? ArtFile.Reroof(r, g, b, roof) : (r << 16) | (g << 8) | b;
        }
    }
}
