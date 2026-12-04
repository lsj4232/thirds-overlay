using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;

namespace ThirdsOverlay
{
    internal sealed class Preferences
    {
        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ThirdsOverlay", "settings.xml");

        internal Rectangle Area = Rectangle.Empty;
        internal Point? ToolbarLocation;
        internal bool Locked;
        internal bool GridVisible = true;
        internal int ColorIndex;
        internal int Strength = 75;
        internal int Thickness = 1;

        internal Color LineColor
        {
            get
            {
                switch (ColorIndex)
                {
                    case 1: return Color.FromArgb(255, 217, 64);
                    case 2: return Color.Black;
                    default: return Color.White;
                }
            }
        }

        internal static Preferences Load()
        {
            var result = new Preferences();
            try
            {
                XElement root = XElement.Load(FilePath);
                if (root.Name != "ThirdsOverlay")
                    return result;

                Rectangle desktop = SystemInformation.VirtualScreen;
                int width = ReadInt(root, "width", 0, 0, desktop.Width);
                int height = ReadInt(root, "height", 0, 0, desktop.Height);
                int x = ReadInt(root, "x", int.MinValue, desktop.Left - width, desktop.Right);
                int y = ReadInt(root, "y", int.MinValue, desktop.Top - height, desktop.Bottom);
                if (x != int.MinValue && y != int.MinValue)
                {
                    Rectangle area = new Rectangle(x, y, width, height);
                    if (ScreenPlacement.CanUse(area))
                        result.Area = area;
                }

                int toolbarX = ReadInt(root, "toolbarX", int.MinValue, desktop.Left, desktop.Right);
                int toolbarY = ReadInt(root, "toolbarY", int.MinValue, desktop.Top, desktop.Bottom);
                if (toolbarX != int.MinValue && toolbarY != int.MinValue)
                    result.ToolbarLocation = new Point(toolbarX, toolbarY);

                result.Locked = (string)root.Attribute("locked") == "true";
                result.GridVisible = (string)root.Attribute("visible") != "false";
                result.ColorIndex = ReadInt(root, "color", 0, 0, 2);
                result.Strength = ReadInt(root, "strength", 75, 40, 100);
                result.Thickness = ReadInt(root, "thickness", 1, 1, 3);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (XmlException) { }
            return result;
        }

        internal bool Save()
        {
            string pending = FilePath + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var root = new XElement("ThirdsOverlay",
                    new XAttribute("x", Area.X), new XAttribute("y", Area.Y),
                    new XAttribute("width", Area.Width), new XAttribute("height", Area.Height),
                    new XAttribute("locked", Locked), new XAttribute("visible", GridVisible),
                    new XAttribute("color", ColorIndex), new XAttribute("strength", Strength),
                    new XAttribute("thickness", Thickness));
                if (ToolbarLocation.HasValue)
                {
                    root.SetAttributeValue("toolbarX", ToolbarLocation.Value.X);
                    root.SetAttributeValue("toolbarY", ToolbarLocation.Value.Y);
                }
                root.Save(pending);
                if (File.Exists(FilePath))
                    File.Replace(pending, FilePath, null);
                else
                    File.Move(pending, FilePath);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static int ReadInt(XElement root, string field, int fallback, int minimum, int maximum)
        {
            int value;
            return int.TryParse((string)root.Attribute(field), out value) &&
                value >= minimum && value <= maximum ? value : fallback;
        }
    }

    internal static class ScreenPlacement
    {
        internal static bool CanUse(Rectangle area)
        {
            if (area.Width < GridForm.MinimumLength || area.Height < GridForm.MinimumLength)
                return false;

            foreach (Screen screen in Screen.AllScreens)
            {
                Rectangle visible = Rectangle.Intersect(area, screen.Bounds);
                if (visible.Width >= 24 && visible.Height >= 24)
                    return true;
            }
            return false;
        }

        internal static Rectangle KeepReachable(Rectangle area)
        {
            if (CanUse(area))
                return area;

            const int visible = 32;
            Rectangle work = Screen.FromRectangle(area).Bounds;
            area.X = Math.Min(work.Right - visible, Math.Max(work.Left - area.Width + visible, area.X));
            area.Y = Math.Min(work.Bottom - visible, Math.Max(work.Top - area.Height + visible, area.Y));
            return area;
        }

        internal static Point PlaceToolbar(Point? saved, Size size)
        {
            if (saved.HasValue)
            {
                foreach (Screen screen in Screen.AllScreens)
                {
                    Rectangle work = screen.WorkingArea;
                    if (work.Contains(saved.Value))
                        return new Point(Math.Min(saved.Value.X, Math.Max(work.Left, work.Right - size.Width)),
                            Math.Min(saved.Value.Y, Math.Max(work.Top, work.Bottom - size.Height)));
                }
            }
            Rectangle primary = Screen.PrimaryScreen.WorkingArea;
            return new Point(Math.Max(primary.Left, primary.Right - size.Width - 24), primary.Top + 24);
        }
    }
}
