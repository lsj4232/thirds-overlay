using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ThirdsOverlay
{
    internal sealed class GridForm : LayeredForm
    {
        internal const int MinimumLength = 45;
        private const int HandleSize = 11;
        private static readonly Color Accent = Color.FromArgb(29, 115, 238);
        private bool locked;
        private Rectangle dragStart;
        private Point dragPointer;
        private Edges dragEdges;
        private bool dragging;
        internal event Action<Rectangle> AreaChanged;

        [Flags]
        private enum Edges { Move = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }

        private readonly Preferences preferences;

        internal GridForm(Preferences preferences)
        {
            this.preferences = preferences;
            Text = "삼분할 격자 표시";
            Cursor = Cursors.SizeAll;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                if (locked)
                    parameters.ExStyle |= Native.ExTransparent | Native.ExNoActivate;
                return parameters;
            }
        }

        internal void RefreshGrid(Rectangle area)
        {
            SetLocked(preferences.Locked);
            DrawGrid(area);
            if (!Visible)
                Show();
        }

        private void SetLocked(bool value)
        {
            if (locked == value)
                return;

            Capture = false;
            locked = value;
            if (IsHandleCreated)
            {
                int current = Native.GetWindowLong(Handle, Native.ExStyle);
                int lockStyles = Native.ExTransparent | Native.ExNoActivate;
                int updated = locked ? current | lockStyles : current & ~lockStyles;
                Native.SetWindowLong(Handle, Native.ExStyle, updated);
                Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0,
                    Native.NoMove | Native.NoSize | Native.NoActivate | Native.NoZOrder | Native.FrameChanged);
            }
        }

        private void DrawGrid(Rectangle area)
        {
            PaintLayer(area, delegate(Graphics graphics)
            {
                graphics.Clear(Color.FromArgb(0, 0, 0, 0));
                int width = area.Width;
                int height = area.Height;
                int alpha = (int)Math.Round(255 * preferences.Strength / 100.0);
                Color color = preferences.LineColor;
                Color contrast = color == Color.Black ? Color.White : Color.Black;
                int thickness = preferences.Thickness;
                int offset = thickness / 2;
                using (var outline = new SolidBrush(Color.FromArgb(alpha * 2 / 3, contrast)))
                using (var line = new SolidBrush(Color.FromArgb(alpha, color)))
                {
                    for (int i = 1; i < 3; i++)
                    {
                        int x = (int)Math.Round(width * i / 3.0) - offset;
                        int y = (int)Math.Round(height * i / 3.0) - offset;
                        graphics.FillRectangle(outline, x - 1, 0, thickness + 2, height);
                        graphics.FillRectangle(outline, 0, y - 1, width, thickness + 2);
                    }
                    for (int i = 1; i < 3; i++)
                    {
                        int x = (int)Math.Round(width * i / 3.0) - offset;
                        int y = (int)Math.Round(height * i / 3.0) - offset;
                        graphics.FillRectangle(line, x, 0, thickness, height);
                        graphics.FillRectangle(line, 0, y, width, thickness);
                    }
                }

                if (!locked)
                {
                    using (var border = new Pen(Color.FromArgb(230, Accent)))
                    using (var fill = new SolidBrush(Accent))
                    using (var handleBorder = new Pen(Color.White))
                    {
                        graphics.DrawRectangle(border, 0, 0, width - 1, height - 1);
                        int[] xs = { 0, (width - HandleSize) / 2, width - HandleSize };
                        int[] ys = { 0, (height - HandleSize) / 2, height - HandleSize };
                        for (int row = 0; row < 3; row++)
                        for (int column = 0; column < 3; column++)
                        {
                            if (row == 1 && column == 1)
                                continue;
                            graphics.FillRectangle(fill, xs[column], ys[row], HandleSize, HandleSize);
                            graphics.DrawRectangle(handleBorder, xs[column] + 1, ys[row] + 1,
                                HandleSize - 3, HandleSize - 3);
                        }
                    }
                }
            });
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (locked || e.Button != MouseButtons.Left)
                return;

            dragPointer = PointToScreen(e.Location);
            dragStart = Frame;
            dragEdges = GetEdges(e.Location);
            dragging = true;
            Activate();
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (locked)
                return;

            Edges edges = dragging ? dragEdges : GetEdges(e.Location);
            Cursor = GetCursor(edges);
            if (!dragging)
                return;

            ApplyDrag(PointToScreen(e.Location));
        }

        private void ApplyDrag(Point pointer)
        {
            Edges edges = dragEdges;
            int dx = pointer.X - dragPointer.X;
            int dy = pointer.Y - dragPointer.Y;
            Rectangle next = dragStart;
            if (edges == Edges.Move)
            {
                next.Offset(dx, dy);
                next = ScreenPlacement.KeepReachable(next);
                if (next != Frame)
                    MoveLayer(next);
                return;
            }

            Rectangle desktop = SystemInformation.VirtualScreen;
            int left = next.Left, top = next.Top, right = next.Right, bottom = next.Bottom;
            if ((edges & Edges.Left) != 0)
                left = Math.Max(desktop.Left, Math.Min(left + dx, right - MinimumLength));
            if ((edges & Edges.Top) != 0)
                top = Math.Max(desktop.Top, Math.Min(top + dy, bottom - MinimumLength));
            if ((edges & Edges.Right) != 0)
                right = Math.Min(desktop.Right, Math.Max(right + dx, left + MinimumLength));
            if ((edges & Edges.Bottom) != 0)
                bottom = Math.Min(desktop.Bottom, Math.Max(bottom + dy, top + MinimumLength));
            next = Rectangle.FromLTRB(left, top, right, bottom);
            if (next != Frame)
                DrawGrid(next);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && dragging)
            {
                ApplyDrag(PointToScreen(e.Location));
                Capture = false;
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && dragging)
            {
                dragging = false;
                if (Frame != dragStart && AreaChanged != null)
                    AreaChanged(Frame);
            }
        }

        private Edges GetEdges(Point p)
        {
            int width = Frame.Width, height = Frame.Height;
            Edges horizontal = p.X < HandleSize ? Edges.Left :
                p.X >= width - HandleSize ? Edges.Right : Edges.Move;
            Edges vertical = p.Y < HandleSize ? Edges.Top :
                p.Y >= height - HandleSize ? Edges.Bottom : Edges.Move;
            bool middleX = p.X >= (width - HandleSize) / 2 && p.X < (width - HandleSize) / 2 + HandleSize;
            bool middleY = p.Y >= (height - HandleSize) / 2 && p.Y < (height - HandleSize) / 2 + HandleSize;
            if (horizontal != Edges.Move && vertical != Edges.Move)
                return horizontal | vertical;
            if (middleX)
                return vertical;
            if (middleY)
                return horizontal;
            return Edges.Move;
        }

        private static Cursor GetCursor(Edges edges)
        {
            switch (edges)
            {
                case Edges.Left:
                case Edges.Right: return Cursors.SizeWE;
                case Edges.Top:
                case Edges.Bottom: return Cursors.SizeNS;
                case Edges.Left | Edges.Top:
                case Edges.Right | Edges.Bottom: return Cursors.SizeNWSE;
                case Edges.Left | Edges.Bottom:
                case Edges.Right | Edges.Top: return Cursors.SizeNESW;
                default: return Cursors.SizeAll;
            }
        }
    }

    internal sealed class SelectionForm : LayeredForm
    {
        private readonly Rectangle desktop = SystemInformation.VirtualScreen;
        private readonly Rectangle promptScreen;
        private bool selecting;
        private Point origin;
        private readonly Font promptFont = new Font("Malgun Gothic", 12, FontStyle.Bold, GraphicsUnit.Point);
        internal Rectangle SelectedArea { get; private set; }

        internal SelectionForm(Point toolbarLocation)
        {
            Text = "영상 영역 지정";
            Cursor = Cursors.Cross;
            promptScreen = Screen.FromPoint(toolbarLocation).WorkingArea;
            Bounds = desktop;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            DrawSelection(Rectangle.Empty);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (keyData != Keys.Escape)
                return base.ProcessCmdKey(ref message, keyData);
            DialogResult = DialogResult.Cancel;
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                return;
            }
            if (e.Button != MouseButtons.Left)
                return;

            origin = PointToScreen(e.Location);
            selecting = true;
            Capture = true;
            DrawSelection(Rectangle.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (selecting)
                DrawSelection(Normalize(PointToScreen(e.Location)));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !selecting)
                return;

            selecting = false;
            Capture = false;
            Rectangle area = Normalize(PointToScreen(e.Location));
            if (ScreenPlacement.CanUse(area))
            {
                SelectedArea = area;
                DialogResult = DialogResult.OK;
            }
            else
                DrawSelection(Rectangle.Empty);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (selecting && !Capture)
            {
                selecting = false;
                DrawSelection(Rectangle.Empty);
            }
        }

        private Rectangle Normalize(Point current)
        {
            return Rectangle.Intersect(desktop, Rectangle.FromLTRB(
                Math.Min(origin.X, current.X), Math.Min(origin.Y, current.Y),
                Math.Max(origin.X, current.X), Math.Max(origin.Y, current.Y)));
        }

        private void DrawSelection(Rectangle area)
        {
            PaintLayer(desktop, delegate(Graphics graphics)
            {
                graphics.Clear(Color.FromArgb(66, 0, 0, 0));
                if (area.Width > 0 && area.Height > 0)
                {
                    area.Offset(-desktop.X, -desktop.Y);
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    using (var clear = new SolidBrush(Color.FromArgb(1, 0, 0, 0)))
                        graphics.FillRectangle(clear, area);
                    graphics.CompositingMode = CompositingMode.SourceOver;
                    using (var pen = new Pen(Color.FromArgb(70, 170, 255), 2))
                        graphics.DrawRectangle(pen, area.X, area.Y, area.Width - 1, area.Height - 1);
                }

                if (!selecting)
                {
                    const string prompt = "영상이 보이는 영역을 드래그하세요   ·   Esc 취소";
                    SizeF size = graphics.MeasureString(prompt, promptFont);
                    float x = promptScreen.Left - desktop.X + (promptScreen.Width - size.Width) / 2;
                    int y = promptScreen.Top - desktop.Y + 30;
                    using (var panel = new SolidBrush(Color.FromArgb(238, 18, 28, 47)))
                        graphics.FillRectangle(panel, x - 16, y - 9, size.Width + 32, size.Height + 18);
                    graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    graphics.DrawString(prompt, promptFont, Brushes.White, x, y);
                }
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                promptFont.Dispose();
            base.Dispose(disposing);
        }
    }
}
