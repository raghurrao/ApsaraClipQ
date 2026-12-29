using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace ClipQueue
{
    public static class AppIcon
    {
        public static Icon CreateTrayIcon(bool active, QueueMode mode)
        {
            using (Bitmap bmp = RenderIconBitmap(32, active, mode, true))
            {
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        public static void SaveAppIco(string outputPath)
        {
            // Multi-size ICO containing 32x32 and 48x48 and 64x64 PNG frames (standard Vista+ ICO)
            int[] sizes = new int[] { 16, 32, 48, 64, 128 };
            byte[][] pngData = new byte[sizes.Length][];

            for (int i = 0; i < sizes.Length; i++)
            {
                using (Bitmap bmp = RenderIconBitmap(sizes[i], true, QueueMode.FIFO, false))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    pngData[i] = ms.ToArray();
                }
            }

            using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                // ICONDIR
                bw.Write((ushort)0); // reserved
                bw.Write((ushort)1); // type = icon
                bw.Write((ushort)sizes.Length);

                int offset = 6 + (16 * sizes.Length);
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte dim = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i];
                    bw.Write(dim); // width
                    bw.Write(dim); // height
                    bw.Write((byte)0); // color count
                    bw.Write((byte)0); // reserved
                    bw.Write((ushort)1); // planes
                    bw.Write((ushort)32); // bpp
                    bw.Write((uint)pngData[i].Length);
                    bw.Write((uint)offset);
                    offset += pngData[i].Length;
                }

                for (int i = 0; i < sizes.Length; i++)
                {
                    bw.Write(pngData[i]);
                }
            }
        }

        private static Bitmap RenderIconBitmap(int size, bool active, QueueMode mode, bool showStatusDot)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float pad = size * 0.06f;
                float rectSize = size - pad * 2f;
                float radius = size * 0.24f;

                Color bgTop = active
                    ? (mode == QueueMode.FIFO ? Color.FromArgb(37, 99, 235) : Color.FromArgb(124, 58, 237))
                    : Color.FromArgb(51, 65, 85);
                Color bgBot = active
                    ? (mode == QueueMode.FIFO ? Color.FromArgb(29, 78, 216) : Color.FromArgb(91, 33, 182))
                    : Color.FromArgb(30, 41, 59);

                using (GraphicsPath bgPath = RoundedRect(new RectangleF(pad, pad, rectSize, rectSize), radius))
                using (LinearGradientBrush bgBrush = new LinearGradientBrush(new PointF(0, pad), new PointF(0, pad + rectSize), bgTop, bgBot))
                {
                    g.FillPath(bgBrush, bgPath);
                }

                // Draw three stacked queue cards inside the icon
                float barLeft = size * 0.24f;
                float barWidth = size * 0.52f;
                float barHeight = Math.Max(1.8f, size * 0.115f);
                float barRadius = barHeight * 0.45f;

                Color c1 = active ? Color.FromArgb(255, 255, 255) : Color.FromArgb(148, 163, 184);
                Color c2 = active ? Color.FromArgb(205, 224, 255) : Color.FromArgb(100, 116, 139);
                Color c3 = active ? Color.FromArgb(147, 197, 253) : Color.FromArgb(71, 85, 105);

                if (active && mode == QueueMode.FILO)
                {
                    // Reverse highlight for FILO stack
                    c1 = Color.FromArgb(196, 181, 253);
                    c2 = Color.FromArgb(221, 214, 254);
                    c3 = Color.FromArgb(255, 255, 255);
                }

                using (GraphicsPath p1 = RoundedRect(new RectangleF(barLeft, size * 0.27f, barWidth, barHeight), barRadius))
                using (SolidBrush b1 = new SolidBrush(c1))
                    g.FillPath(b1, p1);

                using (GraphicsPath p2 = RoundedRect(new RectangleF(barLeft, size * 0.46f, barWidth * 0.86f, barHeight), barRadius))
                using (SolidBrush b2 = new SolidBrush(c2))
                    g.FillPath(b2, p2);

                using (GraphicsPath p3 = RoundedRect(new RectangleF(barLeft, size * 0.65f, barWidth * 0.72f, barHeight), barRadius))
                using (SolidBrush b3 = new SolidBrush(c3))
                    g.FillPath(b3, p3);

                if (showStatusDot)
                {
                    float dotSize = size * 0.30f;
                    float dotX = size - dotSize - size * 0.02f;
                    float dotY = size - dotSize - size * 0.02f;
                    Color dotColor = active
                        ? (mode == QueueMode.FIFO ? Color.FromArgb(34, 197, 94) : Color.FromArgb(245, 158, 11))
                        : Color.FromArgb(100, 116, 139);

                    using (SolidBrush ring = new SolidBrush(Color.FromArgb(15, 23, 42)))
                        g.FillEllipse(ring, dotX - 1.5f, dotY - 1.5f, dotSize + 3f, dotSize + 3f);

                    using (SolidBrush dot = new SolidBrush(dotColor))
                        g.FillEllipse(dot, dotX, dotY, dotSize, dotSize);
                }
            }
            return bmp;
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0.1f)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
