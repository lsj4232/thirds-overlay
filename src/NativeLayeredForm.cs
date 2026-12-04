using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ThirdsOverlay
{
    internal static class Native
    {
        internal const int ExStyle = -20;
        internal const int ExLayered = 0x80000;
        internal const int ExToolWindow = 0x80;
        internal const int ExTransparent = 0x20;
        internal const int ExNoActivate = 0x08000000;
        internal const uint NoSize = 0x0001;
        internal const uint NoMove = 0x0002;
        internal const uint NoZOrder = 0x0004;
        internal const uint NoActivate = 0x0010;
        internal const uint FrameChanged = 0x0020;
        internal static readonly IntPtr Topmost = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapInfo
        {
            internal uint HeaderSize;
            internal int Width;
            internal int Height;
            internal ushort Planes;
            internal ushort BitCount;
            internal uint Compression;
            internal uint SizeImage;
            internal int XPixelsPerMeter;
            internal int YPixelsPerMeter;
            internal uint ClrUsed;
            internal uint ClrImportant;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct BlendFunction
        {
            internal byte Operation;
            internal byte Flags;
            internal byte Opacity;
            internal byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destinationDc,
            ref Point destination, ref Size size, IntPtr sourceDc, ref Point source,
            uint colorKey, ref BlendFunction blend, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SetWindowPos(IntPtr window, IntPtr after,
            int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
        internal static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        internal static extern int SetWindowLong(IntPtr window, int index, int value);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateCompatibleDC(IntPtr dc);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage,
            out IntPtr pixels, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr SelectObject(IntPtr dc, IntPtr value);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteObject(IntPtr value);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteDC(IntPtr dc);
    }

    internal sealed class LayeredSurface : IDisposable
    {
        private IntPtr dc;
        private IntPtr dib;
        private IntPtr original;
        private Bitmap bitmap;
        internal readonly Size Size;

        internal LayeredSurface(Size size)
        {
            Size = size;
            try
            {
                dc = Native.CreateCompatibleDC(IntPtr.Zero);
                if (dc == IntPtr.Zero)
                    throw new Win32Exception();

                var info = new Native.BitmapInfo
                {
                    HeaderSize = (uint)Marshal.SizeOf(typeof(Native.BitmapInfo)),
                    Width = size.Width,
                    Height = -size.Height,
                    Planes = 1,
                    BitCount = 32
                };
                IntPtr pixels;
                dib = Native.CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero)
                    throw new Win32Exception();

                original = Native.SelectObject(dc, dib);
                if (original == IntPtr.Zero || original == new IntPtr(-1))
                    throw new Win32Exception();

                bitmap = new Bitmap(size.Width, size.Height, size.Width * 4,
                    PixelFormat.Format32bppPArgb, pixels);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Draw(Action<Graphics> paint)
        {
            using (var graphics = Graphics.FromImage(bitmap))
            {
                paint(graphics);
                graphics.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            }
        }

        internal void Present(IntPtr window, Point destination)
        {
            Point source = Point.Empty;
            Size size = Size;
            var blend = new Native.BlendFunction { Opacity = 255, AlphaFormat = 1 };
            if (!Native.UpdateLayeredWindow(window, IntPtr.Zero, ref destination, ref size, dc,
                ref source, 0, ref blend, 2))
                throw new Win32Exception();
        }

        public void Dispose()
        {
            if (bitmap != null)
                bitmap.Dispose();
            if (original != IntPtr.Zero && original != new IntPtr(-1))
                Native.SelectObject(dc, original);
            if (dib != IntPtr.Zero)
                Native.DeleteObject(dib);
            if (dc != IntPtr.Zero)
                Native.DeleteDC(dc);
            bitmap = null;
            original = dib = dc = IntPtr.Zero;
        }
    }

    internal abstract class LayeredForm : Form
    {
        private LayeredSurface surface;
        protected Rectangle Frame { get; private set; }

        protected LayeredForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= Native.ExLayered | Native.ExToolWindow;
                return parameters;
            }
        }

        protected void PaintLayer(Rectangle frame, Action<Graphics> paint)
        {
            if (surface == null || surface.Size != frame.Size)
            {
                var replacement = new LayeredSurface(frame.Size);
                if (surface != null)
                    surface.Dispose();
                surface = replacement;
            }

            surface.Draw(paint);
            Frame = frame;
            surface.Present(Handle, frame.Location);
        }

        protected void MoveLayer(Rectangle frame)
        {
            Frame = frame;
            Native.SetWindowPos(Handle, IntPtr.Zero, frame.X, frame.Y, 0, 0,
                Native.NoSize | Native.NoActivate | Native.NoZOrder);
        }

        // The overlay uses physical screen coordinates supplied by the application.
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x02E0)
                return;
            base.WndProc(ref message);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && surface != null)
            {
                surface.Dispose();
                surface = null;
            }
            base.Dispose(disposing);
        }
    }
}
