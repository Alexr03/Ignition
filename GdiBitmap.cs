// A picture held as a Windows (GDI) bitmap, copied to the screen with BitBlt or AlphaBlend. That is many
// times faster than GDI+'s DrawImage, which is what lets the big background and the sliding pages animate
// smoothly.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LarpLauncher
{
    sealed class GdiBitmap : IDisposable
    {
        IntPtr dc, bitmap, old, bits;
        public int Width { get; }
        public int Height { get; }

        /// <summary>An empty picture to draw into (through <see cref="Hdc"/>).</summary>
        public GdiBitmap(int width, int height)
        {
            Width = width; Height = height;
            Create(out bits);
        }

        public IntPtr Hdc => dc;

        /// <summary>The pixels (top-down rows of 32-bit BGRA), once any drawing still queued is done.</summary>
        public IntPtr Bits { get { GdiFlush(); return bits; } }

        /// <summary>Copies <paramref name="source"/> (alpha premultiplied, as AlphaBlend wants it).</summary>
        public GdiBitmap(Bitmap source)
        {
            Width = source.Width; Height = source.Height;
            Create(out bits);
            var data = source.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                var row = new byte[Width * 4];
                for (int y = 0; y < Height; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    Marshal.Copy(row, 0, bits + y * Width * 4, row.Length);
                }
            }
            finally { source.UnlockBits(data); }
        }

        void Create(out IntPtr bits)
        {
            var info = new BITMAPINFO
            {
                biSize = Marshal.SizeOf(typeof(BITMAPINFO)), biWidth = Width, biHeight = -Height, // top-down
                biPlanes = 1, biBitCount = 32, biCompression = 0,
            };
            IntPtr screen = GetDC(IntPtr.Zero);
            dc = CreateCompatibleDC(screen);
            ReleaseDC(IntPtr.Zero, screen);
            bitmap = CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; throw new OutOfMemoryException("CreateDIBSection failed"); }
            old = SelectObject(dc, bitmap);
        }

        /// <summary>Copies the part (sx, sy, w, h) of this picture to (dx, dy) of <paramref name="hdc"/>.</summary>
        public void Blit(IntPtr hdc, int dx, int dy, int sx, int sy, int w, int h)
        {
            if (!Clamp(ref dx, ref dy, ref sx, ref sy, ref w, ref h)) return;
            BitBlt(hdc, dx, dy, w, h, dc, sx, sy, 0x00CC0020); // SRCCOPY
        }

        /// <summary>Like Blit, but blended by the picture's own alpha (for the shading).</summary>
        public void Blend(IntPtr hdc, int dx, int dy, int sx, int sy, int w, int h)
        {
            if (!Clamp(ref dx, ref dy, ref sx, ref sy, ref w, ref h)) return;
            var bf = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 }; // AC_SRC_ALPHA
            AlphaBlend(hdc, dx, dy, w, h, dc, sx, sy, w, h, bf);
        }

        /// <summary>Like Blit, faded to <paramref name="alpha"/> (0..255) over what is there.</summary>
        public void Fade(IntPtr hdc, int dx, int dy, int sx, int sy, int w, int h, byte alpha)
        {
            if (alpha == 0 || !Clamp(ref dx, ref dy, ref sx, ref sy, ref w, ref h)) return;
            if (alpha == 255) { BitBlt(hdc, dx, dy, w, h, dc, sx, sy, 0x00CC0020); return; }
            var bf = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 0 }; // an opaque picture
            AlphaBlend(hdc, dx, dy, w, h, dc, sx, sy, w, h, bf);
        }

        /// <summary>Like Blend, with the whole picture faded to <paramref name="alpha"/> as well.</summary>
        public void Blend(IntPtr hdc, int dx, int dy, int sx, int sy, int w, int h, byte alpha)
        {
            if (alpha == 0 || !Clamp(ref dx, ref dy, ref sx, ref sy, ref w, ref h)) return;
            var bf = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
            AlphaBlend(hdc, dx, dy, w, h, dc, sx, sy, w, h, bf);
        }

        /// <summary>Fills (x, y, w, h) of this picture with one colour.</summary>
        public void Fill(int x, int y, int w, int h, Color c)
        {
            if (dc == IntPtr.Zero || w <= 0 || h <= 0) return;
            var r = new RECT { L = x, T = y, R = x + w, B = y + h };
            IntPtr brush = CreateSolidBrush(c.R | (c.G << 8) | (c.B << 16));
            FillRect(dc, ref r, brush);
            DeleteObject(brush);
        }

        /// <summary>Copies the part (sx, sy, sw, sh) of this picture, scaled smoothly (halftone), to (dx, dy, dw, dh).</summary>
        public void StretchSmooth(IntPtr hdc, int dx, int dy, int dw, int dh, int sx, int sy, int sw, int sh)
        {
            if (dc == IntPtr.Zero) return;
            SetStretchBltMode(hdc, 4); // HALFTONE
            SetBrushOrgEx(hdc, 0, 0, IntPtr.Zero);
            StretchBlt(hdc, dx, dy, dw, dh, dc, sx, sy, sw, sh, 0x00CC0020);
        }

        /// <summary>Copies the part (sx, sy, sw, sh), scaled by nearest pixel (quick), to (dx, dy, dw, dh).</summary>
        public void StretchFast(IntPtr hdc, int dx, int dy, int dw, int dh, int sx, int sy, int sw, int sh)
        {
            if (dc == IntPtr.Zero) return;
            SetStretchBltMode(hdc, 3); // COLORONCOLOR
            StretchBlt(hdc, dx, dy, dw, dh, dc, sx, sy, sw, sh, 0x00CC0020);
        }

        /// <summary>Stretches the whole picture to (dx, dy, dw, dh): quick, for frames of a resize.</summary>
        public void Stretch(IntPtr hdc, int dx, int dy, int dw, int dh)
        {
            if (dc == IntPtr.Zero) return;
            SetStretchBltMode(hdc, 3); // COLORONCOLOR: fast; the proper redraw follows when the motion stops
            StretchBlt(hdc, dx, dy, dw, dh, dc, 0, 0, Width, Height, 0x00CC0020);
        }

        /// <summary>Like Stretch, blended by the picture's own alpha.</summary>
        public void StretchBlend(IntPtr hdc, int dx, int dy, int dw, int dh)
        {
            if (dc == IntPtr.Zero) return;
            var bf = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            AlphaBlend(hdc, dx, dy, dw, dh, dc, 0, 0, Width, Height, bf);
        }

        bool Clamp(ref int dx, ref int dy, ref int sx, ref int sy, ref int w, ref int h)
        {
            if (sx < 0) { dx -= sx; w += sx; sx = 0; }
            if (sy < 0) { dy -= sy; h += sy; sy = 0; }
            w = Math.Min(w, Width - sx); h = Math.Min(h, Height - sy);
            return w > 0 && h > 0 && dc != IntPtr.Zero;
        }

        /// <summary>Runs <paramref name="draw"/> with the HDC of <paramref name="g"/> and the offset its
        /// transform adds (WinForms shifts it when a see-through control asks its parent for its background).</summary>
        public static void WithHdc(Graphics g, Action<IntPtr, int, int> draw)
        {
            int ox, oy;
            using (Matrix m = g.Transform) { ox = (int)Math.Round(m.OffsetX); oy = (int)Math.Round(m.OffsetY); }
            IntPtr hdc = g.GetHdc();
            try { draw(hdc, ox, oy); }
            finally { g.ReleaseHdc(hdc); }
        }

        public void Dispose()
        {
            if (dc == IntPtr.Zero) return;
            SelectObject(dc, old);
            DeleteObject(bitmap);
            DeleteDC(dc);
            dc = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFO
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
            public int bmiColors;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int L, T, R, B; }

        [DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(int color);
        [DllImport("user32.dll")] static extern int FillRect(IntPtr hdc, ref RECT r, IntPtr brush);
        [DllImport("gdi32.dll")] static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr old);

        [StructLayout(LayoutKind.Sequential)]
        struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr hdc, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr hdc, int x, int y, int w, int h, IntPtr src, int sx, int sy, int sw, int sh, int rop);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("msimg32.dll")] static extern bool AlphaBlend(IntPtr hdc, int x, int y, int w, int h, IntPtr src, int sx, int sy, int sw, int sh, BLENDFUNCTION bf);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    }
}
