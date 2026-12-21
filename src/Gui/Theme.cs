using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Achunter.Gui
{
    /// <summary>Hafif, koyu/acik iki renk paletli tema.</summary>
    internal sealed class Theme
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subAppName, string subIdList);
        public bool IsDark;
        public Color Window;
        public Color Surface;
        public Color SurfaceAlt;
        public Color Border;
        public Color Text;
        public Color TextMuted;
        public Color Accent;
        public Color AccentText;
        public Color Selection;
        public Color GridRow;
        public Color GridAltRow;
        public Color GridHeader;
        public Color Success;
        public Color Danger;

        public static readonly Theme Dark = new Theme
        {
            IsDark = true,
            Window = Color.FromArgb(27, 40, 56),
            Surface = Color.FromArgb(23, 26, 33),
            SurfaceAlt = Color.FromArgb(42, 71, 94),
            Border = Color.FromArgb(42, 63, 90),
            Text = Color.FromArgb(199, 213, 224),
            TextMuted = Color.FromArgb(139, 166, 182),
            Accent = Color.FromArgb(102, 192, 244),
            AccentText = Color.FromArgb(16, 24, 32),
            Selection = Color.FromArgb(42, 71, 94),
            GridRow = Color.FromArgb(27, 40, 56),
            GridAltRow = Color.FromArgb(30, 44, 61),
            GridHeader = Color.FromArgb(42, 71, 94),
            Success = Color.FromArgb(164, 208, 7),
            Danger = Color.FromArgb(217, 65, 38)
        };

        public static readonly Theme Light = new Theme
        {
            IsDark = false,
            Window = Color.FromArgb(244, 245, 247),
            Surface = Color.White,
            SurfaceAlt = Color.FromArgb(233, 236, 241),
            Border = Color.FromArgb(213, 217, 224),
            Text = Color.FromArgb(31, 35, 40),
            TextMuted = Color.FromArgb(107, 114, 128),
            Accent = Color.FromArgb(26, 115, 232),
            AccentText = Color.White,
            Selection = Color.FromArgb(207, 224, 255),
            GridRow = Color.White,
            GridAltRow = Color.FromArgb(247, 248, 250),
            GridHeader = Color.FromArgb(237, 239, 243),
            Success = Color.FromArgb(27, 127, 59),
            Danger = Color.FromArgb(198, 40, 40)
        };

        public void Apply(Control root)
        {
            ApplyTo(root);
        }

        private void ApplyTo(Control c)
        {
            if (c is Form)
            {
                c.BackColor = Window;
                c.ForeColor = Text;
            }
            else if (c is TabPage)
            {
                c.BackColor = Window;
                c.ForeColor = Text;
            }
            else if (c is DataGridView)
            {
                StyleGrid((DataGridView)c);
            }
            else if (c is MenuStrip || c is StatusStrip)
            {
                c.BackColor = Surface;
                c.ForeColor = Text;
                ToolStrip strip = c as ToolStrip;
                if (strip != null)
                {
                    strip.Renderer = new ThemedToolStripRenderer(this);
                    ColorToolStripItems(strip.Items, Text);
                }
            }
            else if (c is ComboBox)
            {
                ComboBox combo = (ComboBox)c;
                combo.BackColor = Surface;
                combo.ForeColor = Text;
                if (combo.DropDownStyle == ComboBoxStyle.DropDownList &&
                    !(combo.Tag is string && (string)combo.Tag == "themed"))
                {
                    combo.Tag = "themed";
                    combo.DrawMode = DrawMode.OwnerDrawFixed;
                    combo.ItemHeight = 18;
                    combo.DrawItem += delegate(object sender, DrawItemEventArgs e)
                    {
                        ComboBox box = (ComboBox)sender;
                        bool selected = (e.State & DrawItemState.Selected) != 0;
                        using (SolidBrush brush = new SolidBrush(selected ? Selection : Surface))
                            e.Graphics.FillRectangle(brush, e.Bounds);
                        if (e.Index >= 0)
                        {
                            TextRenderer.DrawText(e.Graphics, Convert.ToString(box.Items[e.Index]), box.Font,
                                e.Bounds, Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                        }
                    };
                }
            }
            else if (c is TextBoxBase || c is ListBox || c is NumericUpDown)
            {
                c.BackColor = Surface;
                c.ForeColor = Text;
                if (c is NumericUpDown)
                {
                    foreach (Control child in c.Controls)
                    {
                        child.BackColor = Surface;
                        child.ForeColor = Text;
                    }
                }
            }
            else if (c is ProgressBar)
            {
                try
                {
                    SetWindowTheme(c.Handle, " ", " ");
                    c.ForeColor = Accent;
                    c.BackColor = SurfaceAlt;
                }
                catch { }
            }
            else if (c is Button)
            {
                Button b = (Button)c;
                bool primary = (b.Tag as string) == "primary";
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = primary ? 0 : 1;
                b.FlatAppearance.BorderColor = Border;
                b.FlatAppearance.MouseOverBackColor = primary ? Lighten(Accent) : SurfaceAlt;
                b.BackColor = primary ? Accent : Surface;
                b.ForeColor = primary ? AccentText : Text;
                b.UseVisualStyleBackColor = false;
                if ((b.Tag as string) != "caption")
                {
                    b.Cursor = Cursors.Hand;
                    b.MinimumSize = new Size(0, 28);
                    b.Padding = new Padding(8, 2, 8, 2);
                }
            }
            else if (c is Label || c is CheckBox || c is RadioButton)
            {
                c.ForeColor = Text;
                c.BackColor = Color.Transparent;
            }
            else if (c is ProgressBar)
            {
                c.BackColor = SurfaceAlt;
            }
            else if (c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel || c is GroupBox || c is SplitContainer || c is TabControl)
            {
                string tag = c.Tag as string;
                c.BackColor = tag == "card" ? Surface : Window;
                c.ForeColor = Text;
            }

            foreach (Control child in c.Controls)
                ApplyTo(child);
        }

        private void StyleGrid(DataGridView g)
        {
            g.BackgroundColor = Surface;
            g.GridColor = Border;
            g.BorderStyle = BorderStyle.None;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowHeadersVisible = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 32;
            g.RowTemplate.Height = 28;
            g.DefaultCellStyle.BackColor = GridRow;
            g.DefaultCellStyle.ForeColor = Text;
            g.DefaultCellStyle.SelectionBackColor = Selection;
            g.DefaultCellStyle.SelectionForeColor = Text;
            g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.AlternatingRowsDefaultCellStyle.BackColor = GridAltRow;
            g.AlternatingRowsDefaultCellStyle.ForeColor = Text;
            g.ColumnHeadersDefaultCellStyle.BackColor = GridHeader;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Text;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = GridHeader;
        }

        private static void ColorToolStripItems(ToolStripItemCollection items, Color fore)
        {
            foreach (ToolStripItem item in items)
            {
                item.ForeColor = fore;
                ToolStripMenuItem mi = item as ToolStripMenuItem;
                if (mi != null)
                    ColorToolStripItems(mi.DropDownItems, fore);
                ToolStripComboBox combo = item as ToolStripComboBox;
                if (combo != null)
                {
                    combo.ForeColor = fore;
                    combo.BackColor = Color.Empty;
                }
            }
        }

        private static Color Lighten(Color c)
        {
            return Color.FromArgb(
                Math.Min(255, c.R + 20),
                Math.Min(255, c.G + 20),
                Math.Min(255, c.B + 20));
        }
    }

    internal sealed class ThemedToolStripRenderer : ToolStripProfessionalRenderer
    {
        public ThemedToolStripRenderer(Theme theme) : base(new ThemedColorTable(theme))
        {
            RoundedEdges = false;
        }
    }

    internal sealed class ThemedColorTable : ProfessionalColorTable
    {
        private readonly Theme _t;

        public ThemedColorTable(Theme theme)
        {
            _t = theme;
        }

        public override Color ToolStripDropDownBackground { get { return _t.Surface; } }
        public override Color ImageMarginGradientBegin { get { return _t.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return _t.Surface; } }
        public override Color ImageMarginGradientEnd { get { return _t.Surface; } }
        public override Color MenuBorder { get { return _t.Border; } }
        public override Color MenuItemBorder { get { return _t.Border; } }
        public override Color MenuItemSelected { get { return _t.SurfaceAlt; } }
        public override Color MenuItemSelectedGradientBegin { get { return _t.SurfaceAlt; } }
        public override Color MenuItemSelectedGradientEnd { get { return _t.SurfaceAlt; } }
        public override Color MenuItemPressedGradientBegin { get { return _t.SurfaceAlt; } }
        public override Color MenuItemPressedGradientEnd { get { return _t.SurfaceAlt; } }
        public override Color ToolStripBorder { get { return _t.Border; } }
        public override Color StatusStripGradientBegin { get { return _t.Surface; } }
        public override Color StatusStripGradientEnd { get { return _t.Surface; } }
        public override Color SeparatorDark { get { return _t.Border; } }
        public override Color SeparatorLight { get { return _t.Border; } }
    }
}
