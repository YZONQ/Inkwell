using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Inkwell
{
    internal static class P
    {
        public static readonly Color DefaultBg = Color.FromArgb(18, 18, 21);
        public static readonly Color DefaultAccent = Color.FromArgb(139, 123, 255);
        public static readonly Color DefaultText = Color.FromArgb(216, 216, 226);

        public static Color Bg = DefaultBg;
        public static Color Bar = Color.FromArgb(23, 23, 27);
        public static Color Editor = Color.FromArgb(24, 24, 29);
        public static Color Border = Color.FromArgb(38, 38, 45);
        public static Color Text = DefaultText;
        public static Color Muted = Color.FromArgb(122, 122, 138);
        public static Color Dim = Color.FromArgb(88, 88, 102);
        public static Color Accent = DefaultAccent;
        public static Color Hover = Color.FromArgb(41, 41, 51);
        public static Color CheckBg = Color.FromArgb(52, 46, 82);

        public static Color TabIdle = Color.FromArgb(20, 20, 24);
        public static Color TabHover = Color.FromArgb(30, 30, 37);
        public static Color TabActive = Color.FromArgb(32, 32, 39);

        // File name (inside %APPDATA%\Inkwell) of the user's icon, or "".
        public static string IconFile = "";

        // Update preferences, persisted in settings.txt.
        public static bool AutoUpdate = true;
        public static string SkippedUpdate = "";

        // Animated mouse-wheel scrolling in the editor.
        public static bool SmoothScroll = true;

        // Open documents scrolled to the top instead of the end.
        public static bool OpenAtTop = true;

        // Draw the optional slim editor scrollbar.
        public static bool ShowScrollbar = false;

        // Show line numbers in the left gutter.
        public static bool ShowLineNumbers = true;

        public static readonly string[] IconExtensions =
            new string[] { ".ico", ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

        public static readonly Color[] Inks = new Color[]
        {
            DefaultText,
            Color.FromArgb(255, 255, 255),
            Color.FromArgb(160, 160, 175),
            Color.FromArgb(255, 107, 107),
            Color.FromArgb(255, 169, 77),
            Color.FromArgb(255, 212, 59),
            Color.FromArgb(81, 207, 102),
            Color.FromArgb(56, 217, 169),
            Color.FromArgb(34, 184, 207),
            Color.FromArgb(77, 171, 247),
            Color.FromArgb(139, 123, 255),
            Color.FromArgb(177, 151, 252),
            Color.FromArgb(247, 131, 172)
        };

        public static readonly string[] InkNames = new string[]
        {
            "Default", "White", "Grey", "Red", "Orange", "Yellow", "Green",
            "Mint", "Cyan", "Blue", "Violet", "Purple", "Pink"
        };

        // Rebuild the whole dark (or light) palette around three user colours.
        public static void SetTheme(Color background, Color accent, Color text)
        {
            // Keep the text readable even if the chosen pair is low-contrast
            // (for example white text left over from the dark theme).
            if (Math.Abs(background.GetBrightness() - text.GetBrightness()) < 0.35f)
            {
                text = background.GetBrightness() < 0.5f
                    ? Color.FromArgb(232, 232, 240)
                    : Color.FromArgb(24, 24, 28);
            }

            Bg = background;
            Accent = accent;
            Text = text;

            int dir = background.GetBrightness() < 0.5f ? 1 : -1;
            Bar = Shade(background, 6 * dir);
            Editor = Shade(background, 5 * dir);
            Border = Shade(background, 20 * dir);
            Hover = Shade(background, 22 * dir);
            TabIdle = Shade(background, 2 * dir);
            TabHover = Shade(background, 12 * dir);
            TabActive = Shade(background, 15 * dir);
            Muted = Mix(text, background, 0.52f);
            Dim = Mix(text, background, 0.35f);
            CheckBg = Mix(accent, background, 0.30f);
            Inks[0] = text;
        }

        public static void ResetTheme()
        {
            SetTheme(DefaultBg, DefaultAccent, DefaultText);
        }

        public static Color Shade(Color c, int delta)
        {
            return Color.FromArgb(
                Math.Max(0, Math.Min(255, c.R + delta)),
                Math.Max(0, Math.Min(255, c.G + delta)),
                Math.Max(0, Math.Min(255, c.B + delta)));
        }

        // t = how much of a, the rest from b
        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                (int)Math.Round(a.R * t + b.R * (1f - t)),
                (int)Math.Round(a.G * t + b.G * (1f - t)),
                (int)Math.Round(a.B * t + b.B * (1f - t)));
        }

        public static string Hex(Color c)
        {
            return c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static bool TryHex(string hex, out Color c)
        {
            c = Color.Empty;
            if (string.IsNullOrEmpty(hex)) return false;
            hex = hex.Trim().TrimStart('#');
            if (hex.Length > 6) hex = hex.Substring(hex.Length - 6);
            int v;
            if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out v)) return false;
            c = Color.FromArgb((v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
            return true;
        }

        public static void Load(string dir)
        {
            ResetTheme();
            IconFile = "";
            AutoUpdate = true;
            SkippedUpdate = "";
            SmoothScroll = true;
            OpenAtTop = true;
            ShowScrollbar = false;
            ShowLineNumbers = true;

            try
            {
                string path = Path.Combine(dir, "settings.txt");
                if (!File.Exists(path)) return;

                Color bg = Bg, accent = Accent, text = Text;
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();

                    Color c;
                    if (key == "background" && TryHex(val, out c)) bg = c;
                    else if (key == "accent" && TryHex(val, out c)) accent = c;
                    else if (key == "text" && TryHex(val, out c)) text = c;
                    else if (key == "icon") IconFile = val;
                    else if (key == "autoupdate") AutoUpdate = val != "0";
                    else if (key == "skipped") SkippedUpdate = val;
                    else if (key == "smoothscroll") SmoothScroll = val != "0";
                    else if (key == "openattop") OpenAtTop = val != "0";
                    else if (key == "linenumbers") ShowLineNumbers = val != "0";
                }
                SetTheme(bg, accent, text);
            }
            catch { }
        }

        public static void Save(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllLines(Path.Combine(dir, "settings.txt"), new string[]
                {
                    "background=" + Hex(Bg),
                    "accent=" + Hex(Accent),
                    "text=" + Hex(Text),
                    "icon=" + IconFile,
                    "autoupdate=" + (AutoUpdate ? "1" : "0"),
                    "skipped=" + SkippedUpdate,
                    "smoothscroll=" + (SmoothScroll ? "1" : "0"),
                    "openattop=" + (OpenAtTop ? "1" : "0"),
                    "linenumbers=" + (ShowLineNumbers ? "1" : "0")
                });
            }
            catch { }
        }

        public static string IconPath(string dir)
        {
            if (string.IsNullOrEmpty(IconFile)) return null;
            return Path.Combine(dir, IconFile);
        }

        public static bool IsIconExtension(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.ToLowerInvariant();
            foreach (string e in IconExtensions)
                if (e == ext) return true;
            return false;
        }
    }

    internal sealed class DarkTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return P.Bar; } }
        public override Color ImageMarginGradientBegin { get { return P.Bar; } }
        public override Color ImageMarginGradientMiddle { get { return P.Bar; } }
        public override Color ImageMarginGradientEnd { get { return P.Bar; } }
        public override Color MenuBorder { get { return P.Border; } }
        public override Color MenuItemBorder { get { return P.Hover; } }
        public override Color MenuItemSelected { get { return P.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return P.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return P.Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return P.Hover; } }
        public override Color MenuItemPressedGradientEnd { get { return P.Hover; } }
        public override Color ToolStripGradientBegin { get { return P.Bar; } }
        public override Color ToolStripGradientMiddle { get { return P.Bar; } }
        public override Color ToolStripGradientEnd { get { return P.Bar; } }
        public override Color ToolStripBorder { get { return P.Border; } }
        public override Color SeparatorDark { get { return P.Border; } }
        public override Color SeparatorLight { get { return P.Border; } }
        public override Color ButtonSelectedGradientBegin { get { return P.Hover; } }
        public override Color ButtonSelectedGradientEnd { get { return P.Hover; } }
        public override Color ButtonSelectedBorder { get { return P.Hover; } }
        public override Color ButtonSelectedHighlight { get { return P.Hover; } }
        public override Color ButtonSelectedHighlightBorder { get { return P.Hover; } }
        public override Color ButtonPressedGradientBegin { get { return P.Hover; } }
        public override Color ButtonPressedGradientEnd { get { return P.Hover; } }
        public override Color ButtonCheckedGradientBegin { get { return P.CheckBg; } }
        public override Color ButtonCheckedGradientEnd { get { return P.CheckBg; } }
        public override Color ButtonCheckedHighlight { get { return P.CheckBg; } }
        public override Color ButtonCheckedHighlightBorder { get { return P.CheckBg; } }
        public override Color CheckBackground { get { return P.CheckBg; } }
        public override Color CheckSelectedBackground { get { return P.CheckBg; } }
        public override Color CheckPressedBackground { get { return P.CheckBg; } }
        public override Color ToolStripPanelGradientBegin { get { return P.Bar; } }
        public override Color ToolStripPanelGradientEnd { get { return P.Bar; } }
    }

    internal sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Color fore = e.Item.Enabled ? P.Text : P.Dim;

            ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
            if (mi != null && !string.IsNullOrEmpty(mi.ShortcutKeyDisplayString))
            {
                Rectangle tr = e.TextRectangle;
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, tr, fore, e.TextFormat);

                string sc = mi.ShortcutKeyDisplayString;
                Size size = TextRenderer.MeasureText(e.Graphics, sc, e.TextFont);
                Rectangle sr = new Rectangle(
                    e.Item.Bounds.Right - size.Width - 14,
                    tr.Y, size.Width, tr.Height);
                TextRenderer.DrawText(e.Graphics, sc, e.TextFont, sr,
                    e.Item.Enabled ? P.Muted : P.Dim);
                return;
            }

            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, fore, e.TextFormat);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            Rectangle r = e.ArrowRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = r.X + r.Width / 2;
            int cy = r.Y + r.Height / 2;
            using (Pen p = new Pen(e.Item.Enabled ? P.Muted : P.Dim, 1.6f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                e.Graphics.DrawLines(p, new Point[]
                {
                    new Point(cx - 2, cy - 4),
                    new Point(cx + 2, cy),
                    new Point(cx - 2, cy + 4)
                });
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = r.X + r.Width / 2;
            int cy = r.Y + r.Height / 2;
            using (Pen p = new Pen(P.Accent, 2f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                e.Graphics.DrawLines(p, new Point[]
                {
                    new Point(cx - 4, cy),
                    new Point(cx - 1, cy + 3),
                    new Point(cx + 4, cy - 4)
                });
            }
        }

        protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(P.Bar))
                e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = e.Item.Width / 2;
            int cy = e.Item.Height / 2;
            using (Pen p = new Pen(P.Muted, 1.6f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                e.Graphics.DrawLines(p, new Point[]
                {
                    new Point(cx - 4, cy - 2),
                    new Point(cx, cy + 2),
                    new Point(cx + 4, cy - 2)
                });
            }
        }
    }

    internal static class WindowChrome
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void Apply(Form form)
        {
            try
            {
                int on = P.Bg.GetBrightness() < 0.5f ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int));

                int caption = ColorTranslator.ToWin32(P.Bg);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));

                int text = ColorTranslator.ToWin32(P.Text);
                DwmSetWindowAttribute(form.Handle, 36, ref text, sizeof(int));

                int border = ColorTranslator.ToWin32(P.Border);
                DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
            }
            catch { }
        }
    }

    internal sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }
    }

    // Dark, in-app colour picker: saturation/value square, hue strip,
    // presets, hex and RGB readout.
    internal sealed class ColorPickerDialog : Form
    {
        private double hue, sat, val;
        private bool updating;

        private readonly BufferedPanel sv;
        private readonly BufferedPanel hueBar;
        private readonly BufferedPanel preview;
        private readonly BufferedPanel swatches;
        private readonly TextBox hex;
        private readonly Label rgb;

        private const int SwatchCols = 13;
        private const int SwatchCell = 24;
        private const int SwatchGap = 4;

        private static readonly Color[] Presets = new Color[]
        {
            Color.FromArgb(255,255,255), Color.FromArgb(216,216,226), Color.FromArgb(160,160,175),
            Color.FromArgb(255,107,107), Color.FromArgb(255,169,77), Color.FromArgb(255,212,59),
            Color.FromArgb(81,207,102), Color.FromArgb(56,217,169), Color.FromArgb(34,184,207),
            Color.FromArgb(77,171,247), Color.FromArgb(139,123,255), Color.FromArgb(177,151,252),
            Color.FromArgb(247,131,172),
            Color.FromArgb(0,0,0), Color.FromArgb(18,18,21), Color.FromArgb(27,27,31),
            Color.FromArgb(38,38,45), Color.FromArgb(58,58,70), Color.FromArgb(85,85,95),
            Color.FromArgb(128,128,140), Color.FromArgb(176,176,188), Color.FromArgb(224,224,234),
            Color.FromArgb(255,135,135), Color.FromArgb(255,192,120), Color.FromArgb(140,233,154),
            Color.FromArgb(102,217,232)
        };

        public Color Result { get; private set; }

        public ColorPickerDialog(Color initial, string title)
        {
            Text = string.IsNullOrEmpty(title) ? "Colour" : title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = P.Bg;
            ForeColor = P.Text;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            ClientSize = new Size(400, 352);

            Label heading = MakeLabel("Colour", 20, 14, 13f, FontStyle.Bold, P.Text);

            sv = new BufferedPanel();
            sv.Location = new Point(20, 44);
            sv.Size = new Size(248, 150);
            sv.Cursor = Cursors.Cross;
            sv.Paint += PaintSv;
            sv.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                sv.Capture = true;
                SetSv(e.X, e.Y);
            };
            sv.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (sv.Capture) SetSv(e.X, e.Y);
            };
            sv.MouseUp += delegate { sv.Capture = false; };
            Controls.Add(sv);

            hueBar = new BufferedPanel();
            hueBar.Location = new Point(20, 202);
            hueBar.Size = new Size(248, 16);
            hueBar.Cursor = Cursors.Hand;
            hueBar.Paint += PaintHue;
            hueBar.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                hueBar.Capture = true;
                SetHue(e.X);
            };
            hueBar.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (hueBar.Capture) SetHue(e.X);
            };
            hueBar.MouseUp += delegate { hueBar.Capture = false; };
            Controls.Add(hueBar);

            preview = new BufferedPanel();
            preview.Location = new Point(284, 44);
            preview.Size = new Size(96, 96);
            preview.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(P.Border))
                    e.Graphics.DrawRectangle(p, 0, 0, preview.Width - 1, preview.Height - 1);
            };
            Controls.Add(preview);

            MakeLabel("Hex", 284, 148, 9f, FontStyle.Regular, P.Muted);

            hex = new TextBox();
            hex.Location = new Point(284, 168);
            hex.Size = new Size(96, 24);
            hex.BorderStyle = BorderStyle.FixedSingle;
            hex.BackColor = P.Bar;
            hex.ForeColor = P.Text;
            hex.Font = new Font("Consolas", 10f, FontStyle.Regular, GraphicsUnit.Point);
            hex.MaxLength = 7;
            hex.TextChanged += delegate
            {
                if (updating) return;
                string t = hex.Text.Trim().TrimStart('#');
                if (t.Length != 6) return;
                Color c;
                if (P.TryHex(t, out c)) SetColor(c, false);
            };
            Controls.Add(hex);

            rgb = MakeLabel("", 284, 200, 9f, FontStyle.Regular, P.Muted);
            rgb.AutoSize = false;
            rgb.Size = new Size(100, 20);

            swatches = new BufferedPanel();
            swatches.Location = new Point(20, 228);
            swatches.Size = new Size(SwatchCols * (SwatchCell + SwatchGap) - SwatchGap,
                (Presets.Length / SwatchCols) * (SwatchCell + SwatchGap) - SwatchGap);
            swatches.Cursor = Cursors.Hand;
            swatches.Paint += PaintSwatches;
            swatches.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                int col = e.X / (SwatchCell + SwatchGap);
                int row = e.Y / (SwatchCell + SwatchGap);
                int index = row * SwatchCols + col;
                if (index >= 0 && index < Presets.Length) SetColor(Presets[index], true);
            };
            Controls.Add(swatches);

            Button ok = MakeButton("Use colour", 218, 306, 100, 30, true);
            ok.Click += delegate
            {
                Result = FromHsv(hue, sat, val);
                DialogResult = DialogResult.OK;
            };
            Controls.Add(ok);

            Button cancel = MakeButton("Cancel", 316, 306, 70, 30, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            HandleCreated += delegate { WindowChrome.Apply(this); };

            SetColor(initial, true);
        }

        private Label MakeLabel(string text, int x, int y, float size, FontStyle style, Color fore)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font("Segoe UI", size, style, GraphicsUnit.Point);
            l.ForeColor = fore;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            Controls.Add(l);
            return l;
        }

        private Button MakeButton(string text, int x, int y, int w, int h, bool accent)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = accent ? 0 : 1;
            b.FlatAppearance.BorderColor = P.Border;
            b.BackColor = accent ? P.Accent : P.Bar;
            b.ForeColor = accent ? P.Bg : P.Text;
            b.FlatAppearance.MouseOverBackColor = accent ? P.Mix(Color.White, P.Accent, 0.15f) : P.Hover;
            b.FlatAppearance.MouseDownBackColor = accent ? P.Mix(Color.Black, P.Accent, 0.15f) : P.Shade(P.Bar, 10);
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private void SetSv(int x, int y)
        {
            sat = Math.Max(0.0, Math.Min(1.0, (double)x / Math.Max(1, sv.Width - 1)));
            val = 1.0 - Math.Max(0.0, Math.Min(1.0, (double)y / Math.Max(1, sv.Height - 1)));
            RefreshColor();
        }

        private void SetHue(int x)
        {
            hue = 360.0 * Math.Max(0.0, Math.Min(1.0, (double)x / Math.Max(1, hueBar.Width - 1)));
            RefreshColor();
        }

        private void SetColor(Color c, bool setHex)
        {
            ColorToHsv(c, out hue, out sat, out val);

            preview.BackColor = c;
            rgb.Text = "R " + c.R + "   G " + c.G + "   B " + c.B;

            if (setHex)
            {
                updating = true;
                hex.Text = P.Hex(c);
                updating = false;
            }

            sv.Invalidate();
            hueBar.Invalidate();
        }

        private void RefreshColor()
        {
            Color c = FromHsv(hue, sat, val);
            preview.BackColor = c;
            rgb.Text = "R " + c.R + "   G " + c.G + "   B " + c.B;

            updating = true;
            hex.Text = P.Hex(c);
            updating = false;

            sv.Invalidate();
            hueBar.Invalidate();
        }

        private void PaintSv(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = sv.ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.White,
                FromHsv(hue, 1, 1), LinearGradientMode.Horizontal))
                g.FillRectangle(b, r);
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.Transparent,
                Color.Black, LinearGradientMode.Vertical))
                g.FillRectangle(b, r);

            float mx = (float)(sat * (r.Width - 1));
            float my = (float)((1.0 - val) * (r.Height - 1));
            using (Pen p = new Pen(Color.FromArgb(140, 0, 0, 0), 3f))
                g.DrawEllipse(p, mx - 5f, my - 5f, 10f, 10f);
            using (Pen p = new Pen(Color.White, 1.5f))
                g.DrawEllipse(p, mx - 5f, my - 5f, 10f, 10f);
        }

        private void PaintHue(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = hueBar.ClientRectangle;
            if (r.Width <= 0) return;

            Color[] stops = new Color[]
            {
                Color.FromArgb(255,0,0), Color.FromArgb(255,255,0),
                Color.FromArgb(0,255,0), Color.FromArgb(0,255,255),
                Color.FromArgb(0,0,255), Color.FromArgb(255,0,255),
                Color.FromArgb(255,0,0)
            };

            float step = (float)r.Width / (stops.Length - 1);
            for (int i = 0; i < stops.Length - 1; i++)
            {
                RectangleF seg = new RectangleF(i * step, 0, step + 1, r.Height);
                using (LinearGradientBrush b = new LinearGradientBrush(seg, stops[i], stops[i + 1],
                    LinearGradientMode.Horizontal))
                    g.FillRectangle(b, seg);
            }

            float x = (float)(hue / 360.0 * (r.Width - 1));
            using (Pen p = new Pen(Color.White, 2f))
                g.DrawLine(p, x, 0, x, r.Height);
            using (Pen p = new Pen(Color.FromArgb(120, 0, 0, 0)))
                g.DrawRectangle(p, 0, 0, r.Width - 1, r.Height - 1);
        }

        private void PaintSwatches(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < Presets.Length; i++)
            {
                int col = i % SwatchCols;
                int row = i / SwatchCols;
                Rectangle r = new Rectangle(col * (SwatchCell + SwatchGap),
                    row * (SwatchCell + SwatchGap), SwatchCell, SwatchCell);

                using (SolidBrush b = new SolidBrush(Presets[i]))
                    g.FillRectangle(b, r);
                using (Pen p = new Pen(P.Border))
                    g.DrawRectangle(p, r);
            }
        }

        private static Color FromHsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            if (s <= 0) { int q = (int)Math.Round(v * 255); return Color.FromArgb(q, q, q); }

            double c = v * s;
            double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
            double m = v - c;
            double r = 0, g = 0, b = 0;

            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }

            return Color.FromArgb(
                (int)Math.Round((r + m) * 255),
                (int)Math.Round((g + m) * 255),
                (int)Math.Round((b + m) * 255));
        }

        private static void ColorToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double d = max - min;

            h = 0; s = max <= 0 ? 0 : d / max; v = max;
            if (d <= 0) return;

            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }
    }

    internal sealed class MiniSlider : Control
    {
        private double value = 1.0;
        public event EventHandler ValueChanged;

        public double Value
        {
            get { return value; }
            set
            {
                double v = Math.Max(0.0, Math.Min(1.0, value));
                if (Math.Abs(v - this.value) < 0.0001) return;
                this.value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        public MiniSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 22;
            Cursor = Cursors.Hand;
            BackColor = P.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int y = Height / 2;
            int left = 6;
            int right = Width - 6;
            using (Pen p = new Pen(P.Border, 3f))
                g.DrawLine(p, left, y, right, y);

            float x = left + (float)(value * (right - left));
            using (Pen p = new Pen(P.Accent, 3f))
                g.DrawLine(p, left, y, x, y);

            using (SolidBrush b = new SolidBrush(P.Text))
                g.FillEllipse(b, x - 5f, y - 5f, 10f, 10f);
            using (Pen p = new Pen(P.Accent, 1.5f))
                g.DrawEllipse(p, x - 5f, y - 5f, 10f, 10f);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Capture = true;
            SetFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture) SetFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Capture = false;
        }

        private void SetFromX(int x)
        {
            int left = 6;
            int right = Width - 6;
            if (right <= left) return;
            Value = (double)(x - left) / (right - left);
        }
    }

    // Square-crop chooser for non-square app icon images.
    internal sealed class IconCropDialog : Form
    {
        private readonly Image source;
        private readonly BufferedPanel stage;
        private readonly BufferedPanel preview;
        private readonly MiniSlider slider;

        private double cropSize;
        private double cropLeft;
        private double cropTop;

        private bool dragging;
        private Point dragLast;

        public IconCropDialog(Image image)
        {
            source = image;

            Text = "Crop icon";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = P.Bg;
            ForeColor = P.Text;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            ClientSize = new Size(560, 430);

            double max = Math.Min(source.Width, source.Height);
            cropSize = max;
            cropLeft = (source.Width - max) / 2.0;
            cropTop = (source.Height - max) / 2.0;

            Label title = MakeLabel("Crop the icon to a square", 20, 18, 13f, FontStyle.Bold, P.Text);

            stage = new BufferedPanel();
            stage.Location = new Point(20, 46);
            stage.Size = new Size(360, 300);
            stage.BackColor = P.Bg;
            stage.Cursor = Cursors.SizeAll;
            stage.Paint += PaintStage;
            stage.MouseDown += StageDown;
            stage.MouseMove += StageMove;
            stage.MouseUp += delegate { dragging = false; };
            Controls.Add(stage);

            MakeLabel("Preview", 400, 46, 9f, FontStyle.Regular, P.Muted);

            preview = new BufferedPanel();
            preview.Location = new Point(400, 68);
            preview.Size = new Size(140, 140);
            preview.BackColor = P.Bg;
            preview.Paint += PaintPreview;
            Controls.Add(preview);

            MakeLabel("Crop size", 400, 222, 9f, FontStyle.Regular, P.Muted);

            slider = new MiniSlider();
            slider.Location = new Point(400, 244);
            slider.Size = new Size(140, 22);
            slider.Value = 1.0;
            slider.ValueChanged += delegate
            {
                double centerX = cropLeft + cropSize / 2.0;
                double centerY = cropTop + cropSize / 2.0;
                double minSize = Math.Min(source.Width, source.Height);

                cropSize = minSize * (0.10 + 0.90 * slider.Value);
                cropLeft = centerX - cropSize / 2.0;
                cropTop = centerY - cropSize / 2.0;
                ClampCrop();
                stage.Invalidate();
                preview.Invalidate();
            };
            Controls.Add(slider);

            Label hint = MakeLabel("Drag the square to choose which part of the image becomes the icon.",
                20, 358, 9f, FontStyle.Regular, P.Muted);
            hint.MaximumSize = new Size(320, 0);

            Button ok = MakeButton("Use icon", 348, 396, 96, 30, true);
            ok.Click += delegate { DialogResult = DialogResult.OK; };
            Controls.Add(ok);

            Button cancel = MakeButton("Cancel", 454, 396, 86, 30, false);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            HandleCreated += delegate { WindowChrome.Apply(this); };
        }

        private Label MakeLabel(string text, int x, int y, float size, FontStyle style, Color fore)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font("Segoe UI", size, style, GraphicsUnit.Point);
            l.ForeColor = fore;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            Controls.Add(l);
            return l;
        }

        private Button MakeButton(string text, int x, int y, int w, int h, bool accent)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = accent ? 0 : 1;
            b.FlatAppearance.BorderColor = P.Border;
            b.BackColor = accent ? P.Accent : P.Bar;
            b.ForeColor = accent ? P.Bg : P.Text;
            b.FlatAppearance.MouseOverBackColor = accent ? P.Mix(Color.White, P.Accent, 0.15f) : P.Hover;
            b.FlatAppearance.MouseDownBackColor = accent ? P.Mix(Color.Black, P.Accent, 0.15f) : P.Shade(P.Bar, 10);
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private RectangleF DisplayRect()
        {
            float pad = 14f;
            float availW = stage.Width - pad * 2f;
            float availH = stage.Height - pad * 2f;
            float scale = Math.Min(availW / source.Width, availH / source.Height);
            float w = source.Width * scale;
            float h = source.Height * scale;
            return new RectangleF((stage.Width - w) / 2f, (stage.Height - h) / 2f, w, h);
        }

        private RectangleF CropDisplayRect(RectangleF disp)
        {
            float scale = disp.Width / source.Width;
            return new RectangleF(disp.X + (float)(cropLeft * scale),
                disp.Y + (float)(cropTop * scale),
                (float)(cropSize * scale), (float)(cropSize * scale));
        }

        private void ClampCrop()
        {
            double max = Math.Min(source.Width, source.Height);
            cropSize = Math.Max(8.0, Math.Min(max, cropSize));
            cropLeft = Math.Max(0.0, Math.Min(source.Width - cropSize, cropLeft));
            cropTop = Math.Max(0.0, Math.Min(source.Height - cropSize, cropTop));
        }

        private void PaintStage(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            using (SolidBrush bg = new SolidBrush(P.Bg))
                g.FillRectangle(bg, stage.ClientRectangle);

            RectangleF disp = DisplayRect();
            g.DrawImage(source, disp);
            RectangleF crop = CropDisplayRect(disp);

            using (SolidBrush dim = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
            {
                g.FillRectangle(dim, 0, 0, stage.Width, crop.Top);
                g.FillRectangle(dim, 0, crop.Bottom, stage.Width, stage.Height - crop.Bottom);
                g.FillRectangle(dim, 0, crop.Top, crop.Left, crop.Height);
                g.FillRectangle(dim, crop.Right, crop.Top, stage.Width - crop.Right, crop.Height);
            }

            using (Pen p = new Pen(P.Accent, 2f))
                g.DrawRectangle(p, crop.X, crop.Y, crop.Width, crop.Height);

            using (SolidBrush b = new SolidBrush(P.Accent))
            {
                float s = 4f;
                g.FillRectangle(b, crop.X - s / 2, crop.Y - s / 2, s, s);
                g.FillRectangle(b, crop.Right - s / 2, crop.Y - s / 2, s, s);
                g.FillRectangle(b, crop.X - s / 2, crop.Bottom - s / 2, s, s);
                g.FillRectangle(b, crop.Right - s / 2, crop.Bottom - s / 2, s, s);
            }
        }

        private void PaintPreview(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            int s = preview.Width;
            g.DrawImage(source, new Rectangle(0, 0, s, s),
                new Rectangle((int)Math.Round(cropLeft), (int)Math.Round(cropTop),
                    Math.Max(1, (int)Math.Round(cropSize)),
                    Math.Max(1, (int)Math.Round(cropSize))),
                GraphicsUnit.Pixel);

            using (Pen p = new Pen(P.Border))
                g.DrawRectangle(p, 0, 0, s - 1, s - 1);
        }

        private void StageDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            RectangleF disp = DisplayRect();
            RectangleF crop = CropDisplayRect(disp);
            if (!crop.Contains(e.Location)) return;

            dragging = true;
            dragLast = e.Location;
            stage.Capture = true;
        }

        private void StageMove(object sender, MouseEventArgs e)
        {
            if (!dragging) return;

            RectangleF disp = DisplayRect();
            float scale = disp.Width / source.Width;
            if (scale <= 0) return;

            cropLeft += (e.X - dragLast.X) / scale;
            cropTop += (e.Y - dragLast.Y) / scale;
            dragLast = e.Location;

            ClampCrop();
            stage.Invalidate();
            preview.Invalidate();
        }

        public Bitmap CreateResult()
        {
            int s = Math.Max(1, (int)Math.Round(cropSize));
            Bitmap bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(source, new Rectangle(0, 0, s, s),
                    new Rectangle((int)Math.Round(cropLeft), (int)Math.Round(cropTop),
                        s, s), GraphicsUnit.Pixel);
            }
            return bmp;
        }
    }

    // Rounded card used to group the Settings page into clear sections.
    internal sealed class SettingsCard : Panel
    {
        public SettingsCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = P.Bar;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(P.Editor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            float rad = 10f;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
                path.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
                path.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
                path.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
                path.CloseFigure();

                using (SolidBrush b = new SolidBrush(P.Bar))
                    e.Graphics.FillPath(b, path);
                using (Pen p = new Pen(P.Border))
                    e.Graphics.DrawPath(p, path);
            }
        }
    }

    // Compact "sliders" icon for opening Settings from the toolbar.
    internal sealed class SettingsGlyphButton : ToolStripButton
    {
        public SettingsGlyphButton()
        {
            AutoSize = false;
            Size = new Size(34, 30);
            Margin = new Padding(6, 0, 2, 0);
            DisplayStyle = ToolStripItemDisplayStyle.None;
            Alignment = ToolStripItemAlignment.Right;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            float cx = Width / 2f;
            float cy = Height / 2f;
            Color c = !Enabled ? P.Dim : (Selected || Pressed ? P.Accent : P.Muted);

            float left = cx - 7f;
            float right = cx + 7f;
            float[] ys = new float[] { cy - 5f, cy, cy + 5f };
            float[] knobs = new float[] { cx - 2f, cx + 3f, cx - 4f };

            using (Pen p = new Pen(c, 1.5f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                for (int i = 0; i < 3; i++)
                {
                    e.Graphics.DrawLine(p, left, ys[i], right, ys[i]);
                    using (SolidBrush b = new SolidBrush(c))
                        e.Graphics.FillEllipse(b, knobs[i] - 2.2f, ys[i] - 2.2f, 4.4f, 4.4f);
                }
            }
        }
    }

    // Hand-drawn alignment icon: three lines, positioned for left/centre/right.
    internal sealed class AlignGlyphButton : ToolStripButton
    {
        public HorizontalAlignment Align = HorizontalAlignment.Left;

        public AlignGlyphButton()
        {
            AutoSize = false;
            Size = new Size(32, 30);
            Margin = new Padding(2, 0, 2, 0);
            DisplayStyle = ToolStripItemDisplayStyle.None;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            float cx = Width / 2f;
            float cy = Height / 2f;
            float full = 16f;
            float[] widths = new float[] { 16f, 10f, 13f };
            Color c = Enabled ? P.Text : P.Dim;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(c, 1.5f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;

                for (int i = 0; i < 3; i++)
                {
                    float w = widths[i];
                    float x;
                    if (Align == HorizontalAlignment.Center) x = cx - w / 2f;
                    else if (Align == HorizontalAlignment.Right) x = cx + full / 2f - w;
                    else x = cx - full / 2f;

                    float y = cy - 6f + i * 6f;
                    e.Graphics.DrawLine(p, x, y, x + w, y);
                }
            }
        }
    }

    internal enum ToolGlyph { Undo, Redo, Bullets, Indent, Outdent, Export }

    // Monochrome line icons, drawn in the current text colour so the whole
    // toolbar stays consistent when the theme changes.
    internal sealed class GlyphButton : ToolStripButton
    {
        public ToolGlyph Glyph;

        public GlyphButton()
        {
            AutoSize = false;
            Size = new Size(32, 30);
            Margin = new Padding(2, 0, 2, 0);
            DisplayStyle = ToolStripItemDisplayStyle.None;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float cx = Width / 2f;
            float cy = Height / 2f;
            Color ink = Enabled ? P.Text : P.Dim;

            using (Pen p = new Pen(ink, 1.5f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                switch (Glyph)
                {
                    case ToolGlyph.Undo:
                        DrawCurveArrow(g, ink, cx + 6f, cy + 5f, cx + 7f, cy - 3f,
                            cx + 2f, cy - 7f, cx - 5f, cy - 7f);
                        break;

                    case ToolGlyph.Redo:
                        DrawCurveArrow(g, ink, cx - 6f, cy + 5f, cx - 7f, cy - 3f,
                            cx - 2f, cy - 7f, cx + 5f, cy - 7f);
                        break;

                    case ToolGlyph.Bullets:
                        using (SolidBrush dot = new SolidBrush(ink))
                        {
                            g.FillEllipse(dot, cx - 8f, cy - 6.2f, 2.4f, 2.4f);
                            g.FillEllipse(dot, cx - 8f, cy - 1.2f, 2.4f, 2.4f);
                            g.FillEllipse(dot, cx - 8f, cy + 3.8f, 2.4f, 2.4f);
                        }
                        g.DrawLine(p, cx - 2.5f, cy - 5f, cx + 7f, cy - 5f);
                        g.DrawLine(p, cx - 2.5f, cy, cx + 7f, cy);
                        g.DrawLine(p, cx - 2.5f, cy + 5f, cx + 7f, cy + 5f);
                        break;

                    case ToolGlyph.Indent:
                        g.DrawLine(p, cx - 2f, cy - 6f, cx + 8f, cy - 6f);
                        g.DrawLine(p, cx - 2f, cy, cx + 8f, cy);
                        g.DrawLine(p, cx - 2f, cy + 6f, cx + 8f, cy + 6f);
                        g.DrawLine(p, cx - 9f, cy, cx - 1f, cy);
                        g.DrawLine(p, cx - 4f, cy - 3f, cx - 1f, cy);
                        g.DrawLine(p, cx - 4f, cy + 3f, cx - 1f, cy);
                        break;

                    case ToolGlyph.Outdent:
                        g.DrawLine(p, cx + 1f, cy - 6f, cx + 9f, cy - 6f);
                        g.DrawLine(p, cx + 1f, cy, cx + 9f, cy);
                        g.DrawLine(p, cx + 1f, cy + 6f, cx + 9f, cy + 6f);
                        g.DrawLine(p, cx - 1f, cy, cx - 9f, cy);
                        g.DrawLine(p, cx - 6f, cy - 3f, cx - 9f, cy);
                        g.DrawLine(p, cx - 6f, cy + 3f, cx - 9f, cy);
                        break;

                    case ToolGlyph.Export:
                        g.DrawLine(p, cx, cy - 8f, cx, cy + 1f);
                        g.DrawLine(p, cx - 3f, cy - 2f, cx, cy + 1f);
                        g.DrawLine(p, cx + 3f, cy - 2f, cx, cy + 1f);
                        g.DrawLine(p, cx - 6f, cy + 4f, cx - 6f, cy + 7f);
                        g.DrawLine(p, cx - 6f, cy + 7f, cx + 6f, cy + 7f);
                        g.DrawLine(p, cx + 6f, cy + 7f, cx + 6f, cy + 4f);
                        break;
                }
            }
        }

        private static void DrawCurveArrow(Graphics g, Color ink,
            float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddBezier(x1, y1, x2, y2, x3, y3, x4, y4);
                using (Pen a = new Pen(ink, 1.5f))
                {
                    a.StartCap = LineCap.Round;
                    a.EndCap = LineCap.Round;
                    using (AdjustableArrowCap cap = new AdjustableArrowCap(3f, 3f, true))
                    {
                        a.CustomEndCap = cap;
                        g.DrawPath(a, path);
                    }
                }
            }
        }
    }

    internal sealed class TabBar : Control
    {
        public readonly List<string> Titles = new List<string>();
        public int Selected = -1;
        public bool SettingsActive;

        public event EventHandler SelectionChanged;
        public event EventHandler<int> CloseRequested;
        public event EventHandler NewRequested;

        private int hoverTab = -1;
        private int hoverClose = -1;
        private bool hoverNew;

        private const float Pad = 12f;
        private const float Gap = 3f;
        private const float MinTab = 116f;
        private const float MaxTab = 240f;
        private const float CloseSize = 18f;
        private const float NewSize = 26f;

        private struct TabLayout
        {
            public List<RectangleF> Tabs;
            public List<RectangleF> Closes;
            public RectangleF NewButton;
        }

        public TabBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = P.Bar;
            Height = 46;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;
        }

        private static GraphicsPath TopRounded(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            rad = Math.Max(1f, Math.Min(rad, Math.Min(r.Width / 2f, r.Height)));
            p.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            p.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            p.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
            p.CloseFigure();
            return p;
        }

        private TabLayout Compute(float dpi)
        {
            TabLayout l = new TabLayout();
            l.Tabs = new List<RectangleF>();
            l.Closes = new List<RectangleF>();

            float pad = Pad * dpi;
            float gap = Gap * dpi;
            float minW = MinTab * dpi;
            float maxW = MaxTab * dpi;
            float top = 8f * dpi;
            float h = Height - top;

            List<float> widths = new List<float>();
            float total = 0f;
            using (Graphics g = CreateGraphics())
            {
                for (int i = 0; i < Titles.Count; i++)
                {
                    Size sz = TextRenderer.MeasureText(g, Titles[i], Font,
                        new Size(2000, 100), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    float w = sz.Width + (12f + CloseSize + 14f) * dpi;
                    w = Math.Max(minW, Math.Min(maxW, w));
                    widths.Add(w);
                    total += w + gap;
                }
            }

            float avail = Width - pad * 2f - (NewSize + 12f) * dpi;
            if (total > avail && total > 0f)
            {
                float k = Math.Max(0.42f, avail / total);
                for (int i = 0; i < widths.Count; i++) widths[i] *= k;
                total *= k;
            }

            float x = pad;
            for (int i = 0; i < widths.Count; i++)
            {
                RectangleF r = new RectangleF(x, top, widths[i], h);
                l.Tabs.Add(r);
                float cs = CloseSize * dpi;
                l.Closes.Add(new RectangleF(r.Right - cs - 7f * dpi,
                    r.Y + (r.Height - cs) / 2f, cs, cs));
                x += widths[i] + gap;
            }

            float nb = NewSize * dpi;
            float nx = x + 2f * dpi;
            if (nx + nb > Width - 6f * dpi) nx = Width - nb - 6f * dpi;
            if (nx < pad) nx = pad;
            l.NewButton = new RectangleF(nx, (Height - nb) / 2f, nb, nb);
            return l;
        }

        private static void DrawX(Graphics g, RectangleF r, Color c, float dpi)
        {
            float m = r.Width * 0.32f;
            using (Pen p = new Pen(c, 1.4f * dpi))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, r.X + m, r.Y + m, r.Right - m, r.Bottom - m);
                g.DrawLine(p, r.Right - m, r.Y + m, r.X + m, r.Bottom - m);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float dpi = g.DpiX / 96f;

            using (SolidBrush bg = new SolidBrush(P.Bar)) g.FillRectangle(bg, ClientRectangle);

            TabLayout l = Compute(dpi);

            for (int i = 0; i < l.Tabs.Count; i++)
            {
                RectangleF r = l.Tabs[i];
                bool sel = i == Selected && !SettingsActive;
                bool hov = i == hoverTab;
                Color fill = sel ? P.TabActive : (hov ? P.TabHover : P.TabIdle);

                using (GraphicsPath path = TopRounded(r, 8f * dpi))
                using (SolidBrush b = new SolidBrush(fill))
                    g.FillPath(b, path);

                if (sel)
                {
                    using (Pen p = new Pen(P.Accent, 2f * dpi))
                        g.DrawLine(p, r.X + 9f * dpi, r.Y + 1f * dpi, r.Right - 9f * dpi, r.Y + 1f * dpi);
                }

                Rectangle textRect = new Rectangle(
                    (int)(r.X + 12f * dpi),
                    (int)r.Y,
                    (int)Math.Max(8f, r.Width - (12f + CloseSize + 6f) * dpi),
                    (int)r.Height);

                TextRenderer.DrawText(g, Titles[i], Font, textRect,
                    sel ? P.Text : (hov ? Color.FromArgb(176, 176, 192) : P.Muted),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding);

                if (sel || hov)
                {
                    RectangleF cr = l.Closes[i];
                    if (i == hoverClose)
                    {
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                            g.FillEllipse(b, cr);
                    }
                    DrawX(g, cr, i == hoverClose ? P.Text : (sel ? Color.FromArgb(150, 150, 166) : P.Dim), dpi);
                }
            }

            // new tab button
            using (SolidBrush b = new SolidBrush(hoverNew ? P.Hover : P.Bar))
                g.FillEllipse(b, l.NewButton);
            using (Pen p = new Pen(hoverNew ? P.Text : P.Muted, 1.6f * dpi))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                float cx = l.NewButton.X + l.NewButton.Width / 2f;
                float cy = l.NewButton.Y + l.NewButton.Height / 2f;
                float s = 5f * dpi;
                g.DrawLine(p, cx - s, cy, cx + s, cy);
                g.DrawLine(p, cx, cy - s, cx, cy + s);
            }

            // bottom border, interrupted under the selected tab
            using (Pen p = new Pen(P.Border))
            {
                if (Selected >= 0 && Selected < l.Tabs.Count && !SettingsActive)
                {
                    RectangleF sel = l.Tabs[Selected];
                    g.DrawLine(p, 0, Height - 1, sel.X, Height - 1);
                    g.DrawLine(p, sel.Right, Height - 1, Width, Height - 1);
                }
                else
                {
                    g.DrawLine(p, 0, Height - 1, Width, Height - 1);
                }
            }
        }

        private float Dpi()
        {
            using (Graphics g = CreateGraphics()) return g.DpiX / 96f;
        }

        private int HitTab(Point p, TabLayout l)
        {
            for (int i = 0; i < l.Tabs.Count; i++)
                if (l.Tabs[i].Contains(p)) return i;
            return -1;
        }

        private int HitClose(Point p, TabLayout l)
        {
            for (int i = 0; i < l.Closes.Count; i++)
                if (l.Closes[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            TabLayout l = Compute(Dpi());

            if (e.Button == MouseButtons.Middle)
            {
                int mt = HitTab(e.Location, l);
                if (mt >= 0 && mt < Titles.Count && CloseRequested != null) CloseRequested(this, mt);
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            if (l.NewButton.Contains(e.Location))
            {
                if (NewRequested != null) NewRequested(this, EventArgs.Empty);
                return;
            }

            int ci = HitClose(e.Location, l);
            if (ci >= 0 && (ci == Selected || ci == hoverTab))
            {
                if (CloseRequested != null) CloseRequested(this, ci);
                return;
            }

            int t = HitTab(e.Location, l);
            if (t >= 0 && (t != Selected || SettingsActive))
            {
                SettingsActive = false;
                Selected = t;
                Invalidate();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            TabLayout l = Compute(Dpi());

            int t = HitTab(e.Location, l);
            int c = HitClose(e.Location, l);
            if (c >= 0 && !(c == Selected || c == t)) c = -1;
            bool n = l.NewButton.Contains(e.Location);

            if (t != hoverTab || c != hoverClose || n != hoverNew)
            {
                hoverTab = t;
                hoverClose = c;
                hoverNew = n;
                Cursor = (c >= 0 || n) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverTab != -1 || hoverClose != -1 || hoverNew)
            {
                hoverTab = -1;
                hoverClose = -1;
                hoverNew = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            TabLayout l = Compute(Dpi());
            if (HitTab(e.Location, l) < 0 && !l.NewButton.Contains(e.Location))
            {
                if (NewRequested != null) NewRequested(this, EventArgs.Empty);
            }
        }
    }

    // RichEdit quirks this box fixes:
    //  * its native control starts with automatic word selection on, so a drag
    //    that crossed a word edge grabbed the whole word;
    //  * its double-click word breaks treat '#' as a separator, so "#710" came
    //    back as "710 " (or the space before it).
    // It also adds a "pick" list: Ctrl+click several characters, keep them
    // highlighted, and apply formatting to all of them at once.
    internal sealed class InkBox : RichTextBox
    {
        public struct Span
        {
            public int Start;
            public int Length;

            public Span(int start, int length)
            {
                Start = start;
                Length = length;
            }
        }

        private const int WM_PAINT = 0x000F;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_CAPTURECHANGED = 0x0215;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_CHAR = 0x0102;
        private const int EM_GETSCROLLPOS = 0x04DD;
        private const int EM_SETSCROLLPOS = 0x04DE;
        private const int EM_SETMARGINS = 0x00D3;
        private const int EC_LEFTMARGIN = 0x0001;
        private const int EC_RIGHTMARGIN = 0x0002;
        private const int SB_VERT = 1;
        private const int MK_LBUTTON = 0x0001;
        private const int MK_CONTROL = 0x0008;

        [StructLayout(LayoutKind.Sequential)]
        private struct SCROLLINFO
        {
            public uint cbSize;
            public uint fMask;
            public int nMin;
            public int nMax;
            public uint nPage;
            public int nPos;
            public int nTrackPos;
        }

        private const int EM_SETOPTIONS = 0x044D;
        private const int ECOOP_AND = 0x0003;
        private const int ECO_AUTOWORDSELECTION = 0x0001;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetScrollInfo(IntPtr hWnd, int bar, ref SCROLLINFO info);

        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hWnd, int bar, bool show);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCapture(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        private readonly List<Span> extras = new List<Span>();

        public event EventHandler ExtrasChanged;

        private bool ctrlDrag;
        private bool ctrlMoved;
        private int ctrlAnchor;
        private Point ctrlDownPoint;

        private bool hasLive;
        private int liveStart;
        private int liveLen;

        private bool dblPending;
        private int dblAnchor;

        private double wheelTargetPx;
        private bool wheelAnimating;
        private bool sbHover;
        private bool sbDrag;
        private int sbDragOffset;
        private int gutterPx = 42;
        private int rightMarginPx = 14;
        private readonly Font lineFont = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly System.Windows.Forms.Timer wheelTimer = new System.Windows.Forms.Timer();

        public InkBox()
        {
            wheelTimer.Interval = 15;
            wheelTimer.Tick += delegate { StepWheelScroll(); };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                wheelTimer.Stop();
                wheelTimer.Dispose();
                lineFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private int GetScrollY()
        {
            IntPtr buf = Marshal.AllocHGlobal(8);
            try
            {
                Marshal.WriteInt32(buf, 0, 0);
                Marshal.WriteInt32(buf, 4, 0);
                SendMessage(Handle, EM_GETSCROLLPOS, IntPtr.Zero, buf);
                return Marshal.ReadInt32(buf, 4);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        private void SetScrollY(int y)
        {
            IntPtr buf = Marshal.AllocHGlobal(8);
            try
            {
                Marshal.WriteInt32(buf, 0, 0);
                Marshal.WriteInt32(buf, 4, y);
                SendMessage(Handle, EM_SETSCROLLPOS, IntPtr.Zero, buf);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        public void ScrollToTop()
        {
            if (!IsHandleCreated) return;
            SetScrollY(0);
        }

        private Rectangle ScrollbarZone()
        {
            return new Rectangle(Math.Max(0, Width - 20), 0, 20, Height);
        }

        private bool GetScroll(out SCROLLINFO info)
        {
            info = new SCROLLINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(SCROLLINFO));
            info.fMask = 7; // range, page, position
            return GetScrollInfo(Handle, SB_VERT, ref info) && info.nMax > 0;
        }

        private Rectangle ThumbRect(SCROLLINFO info)
        {
            int h = Height;
            double total = info.nMax + (double)info.nPage;
            if (h <= 0 || total <= 0) return Rectangle.Empty;

            int thumbH = (int)Math.Round(h * info.nPage / total);
            thumbH = Math.Max(32, Math.Min(h - 8, thumbH));

            int travel = h - thumbH - 8;
            double frac = info.nMax <= 0 ? 0 : (double)info.nPos / info.nMax;
            frac = Math.Max(0, Math.Min(1, frac));

            return new Rectangle(Width - 12, 4 + (int)Math.Round(travel * frac), 8, thumbH);
        }

        private static GraphicsPath RoundRectPath(Rectangle r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            rad = Math.Max(1f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2f));
            p.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            p.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            p.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
            p.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void PaintScrollbar()
        {
            if (!P.ShowScrollbar) return;

            try
            {
                SCROLLINFO info;
                if (!GetScroll(out info)) return;

                Rectangle t = ThumbRect(info);
                if (t.IsEmpty) return;

                using (Graphics g = Graphics.FromHwnd(Handle))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    using (SolidBrush track = new SolidBrush(Color.FromArgb(30, P.Text)))
                        g.FillRectangle(track, Width - 9, 4, 2, Height - 8);

                    Color c = sbDrag ? P.Accent : (sbHover ? P.Muted : Color.FromArgb(150, P.Muted));
                    using (GraphicsPath path = RoundRectPath(t, 4f))
                    using (SolidBrush b = new SolidBrush(c))
                        g.FillPath(b, path);
                }
            }
            catch { }
        }

        private void PaintLineNumbers()
        {
            if (!P.ShowLineNumbers || gutterPx <= 0 || !IsHandleCreated) return;

            try
            {
                string text = Text;
                using (Graphics g = Graphics.FromHwnd(Handle))
                {
                    // Clear the gutter so old numbers do not smear while scrolling.
                    using (SolidBrush bg = new SolidBrush(P.Editor))
                        g.FillRectangle(bg, 0, 0, gutterPx, ClientSize.Height);
                    using (Pen sep = new Pen(P.Border))
                        g.DrawLine(sep, gutterPx - 6, 0, gutterPx - 6, ClientSize.Height);

                    int firstChar = GetCharIndexFromPosition(new Point(gutterPx + 2, 2));
                    int firstDisplay = GetLineFromCharIndex(firstChar);
                    int firstIdx = GetFirstCharIndexFromLine(firstDisplay);
                    if (firstIdx < 0) firstIdx = 0;

                    int logical = 1;
                    int limit = Math.Min(firstIdx, text.Length);
                    for (int i = 0; i < limit; i++)
                        if (text[i] == '\n') logical++;

                    // If the top visible display line is a wrapped continuation,
                    // the next line start is one past its logical line number.
                    bool firstIsStart = firstIdx == 0
                        || (firstIdx > 0 && firstIdx <= text.Length && text[firstIdx - 1] == '\n');
                    if (!firstIsStart) logical++;

                    int caret = Math.Min(SelectionStart, text.Length);
                    int caretLogical = 1;
                    for (int i = 0; i < caret; i++)
                        if (text[i] == '\n') caretLogical++;

                    Color normal = Color.FromArgb(150, P.Muted);

                    for (int line = firstDisplay, guard = 0; guard < 500; line++, guard++)
                    {
                        int idx = GetFirstCharIndexFromLine(line);
                        if (idx < 0) break;

                        Point p = GetPositionFromCharIndex(idx);
                        if (p.Y > ClientSize.Height) break;

                        // Wrapped continuation lines share the number of the
                        // logical line above them.
                        bool startsLine = idx == 0
                            || (idx > 0 && idx <= text.Length && text[idx - 1] == '\n');
                        if (!startsLine) continue;

                        if (p.Y + lineFont.Height < 0) { logical++; continue; }

                        int y = p.Y + Math.Max(0, (Font.Height - lineFont.Height) / 2);
                        Rectangle r = new Rectangle(2, y, gutterPx - 16, lineFont.Height + 2);
                        TextRenderer.DrawText(g, logical.ToString(), lineFont, r,
                            logical == caretLogical ? P.Accent : normal,
                            TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.NoPadding);
                        logical++;
                    }
                }
            }
            catch { }
        }

        private void ScrollbarDown(int y)
        {
            SCROLLINFO info;
            if (!GetScroll(out info)) return;

            Rectangle t = ThumbRect(info);
            if (t.Contains(new Point(Width - 8, y)))
            {
                sbDragOffset = y - t.Top;
            }
            else
            {
                int travel = Height - t.Height - 8;
                double frac = travel <= 0 ? 0 : (double)(y - 4 - t.Height / 2) / travel;
                frac = Math.Max(0, Math.Min(1, frac));
                SetScrollY((int)Math.Round(frac * info.nMax));
                sbDragOffset = t.Height / 2;
            }

            sbDrag = true;
            SetCapture(Handle);
            Invalidate();
        }

        private void ScrollbarMove(int y)
        {
            SCROLLINFO info;
            if (!GetScroll(out info)) return;

            Rectangle t = ThumbRect(info);
            int travel = Height - t.Height - 8;
            int top = Math.Max(4, Math.Min(4 + travel, y - sbDragOffset));
            double frac = travel <= 0 ? 0 : (double)(top - 4) / travel;

            SetScrollY((int)Math.Round(frac * info.nMax));
            Invalidate();
        }

        private void StepWheelScroll()
        {
            if (!wheelAnimating)
            {
                wheelTimer.Stop();
                return;
            }

            int current = GetScrollY();
            double remaining = wheelTargetPx - current;
            if (Math.Abs(remaining) < 1.0)
            {
                wheelAnimating = false;
                wheelTimer.Stop();
                return;
            }

            int step = (int)Math.Round(remaining * 0.30);
            if (step == 0) step = remaining > 0 ? 1 : -1;
            SetScrollY(current + step);

            if (GetScrollY() == current)
            {
                wheelAnimating = false;
                wheelTimer.Stop();
            }
        }

        public bool HasExtras { get { return extras.Count > 0; } }
        public IList<Span> ExtraSpans { get { return extras; } }
        public int GutterWidth { get { return P.ShowLineNumbers ? gutterPx : 0; } }

        public void ApplyGutter()
        {
            if (!IsHandleCreated) return;

            int left = P.ShowLineNumbers ? gutterPx : 0;
            SendMessage(Handle, EM_SETMARGINS, (IntPtr)(EC_LEFTMARGIN | EC_RIGHTMARGIN),
                (IntPtr)((rightMarginPx << 16) | (left & 0xFFFF)));
            Invalidate();
        }

        // Number of distinct characters picked, not the number of runs.
        public int ExtraCharCount
        {
            get
            {
                if (extras.Count == 0) return 0;
                List<Span> sorted = new List<Span>(extras);
                sorted.Sort(delegate(Span a, Span b) { return a.Start.CompareTo(b.Start); });

                int total = 0;
                int start = sorted[0].Start;
                int end = sorted[0].Start + sorted[0].Length;
                for (int i = 1; i < sorted.Count; i++)
                {
                    int s = sorted[i].Start;
                    int e = s + sorted[i].Length;
                    if (s <= end)
                    {
                        if (e > end) end = e;
                    }
                    else
                    {
                        total += end - start;
                        start = s;
                        end = e;
                    }
                }
                total += end - start;
                return total;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            // Turn off the native auto-word-selection so dragging always selects
            // exactly the characters the pointer moves over.
            SendMessage(Handle, EM_SETOPTIONS, (IntPtr)ECOOP_AND,
                (IntPtr)(~ECO_AUTOWORDSELECTION));

            // Hide the stock scrollbar; a slim overlay one is painted instead.
            ShowScrollBar(Handle, SB_VERT, false);

            using (Graphics g = CreateGraphics())
            {
                float dpi = g.DpiX;
                gutterPx = (int)Math.Round(42 * dpi / 96.0);
                rightMarginPx = (int)Math.Round(14 * dpi / 96.0);
            }
            ApplyGutter();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (IsHandleCreated) ShowScrollBar(Handle, SB_VERT, false);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated) ShowScrollBar(Handle, SB_VERT, false);
        }

        public void ClearExtras()
        {
            if (extras.Count == 0) return;
            extras.Clear();
            Invalidate();
            RaiseExtras();
        }

        public void ToggleExtra(int index)
        {
            if (TextLength == 0) return;
            if (index < 0) index = 0;
            if (index >= TextLength) index = TextLength - 1;

            for (int i = 0; i < extras.Count; i++)
            {
                Span s = extras[i];
                int end = s.Start + s.Length;
                if (index >= s.Start && index < end)
                {
                    // Unpick exactly this character, keeping the rest of the run.
                    extras.RemoveAt(i);
                    int leftLen = index - s.Start;
                    int rightStart = index + 1;
                    int rightLen = end - rightStart;
                    if (leftLen > 0) extras.Add(new Span(s.Start, leftLen));
                    if (rightLen > 0) extras.Add(new Span(rightStart, rightLen));
                    Normalize();
                    Invalidate();
                    RaiseExtras();
                    return;
                }
            }

            AddSpan(index, 1);
        }

        public void AddSpan(int start, int length)
        {
            if (length <= 0 || TextLength == 0) return;
            if (start < 0) start = 0;
            if (start >= TextLength) start = TextLength - 1;
            if (start + length > TextLength) length = TextLength - start;
            if (length <= 0) return;

            extras.Add(new Span(start, length));
            Normalize();
            Invalidate();
            RaiseExtras();
        }

        private void Normalize()
        {
            if (extras.Count < 2) return;
            extras.Sort(delegate(Span a, Span b) { return a.Start.CompareTo(b.Start); });

            List<Span> merged = new List<Span>();
            Span cur = extras[0];
            for (int i = 1; i < extras.Count; i++)
            {
                Span next = extras[i];
                if (next.Start <= cur.Start + cur.Length)
                {
                    int end = Math.Max(cur.Start + cur.Length, next.Start + next.Length);
                    cur = new Span(cur.Start, end - cur.Start);
                }
                else
                {
                    merged.Add(cur);
                    cur = next;
                }
            }
            merged.Add(cur);

            extras.Clear();
            extras.AddRange(merged);
        }

        private void RaiseExtras()
        {
            if (ExtrasChanged != null) ExtrasChanged(this, EventArgs.Empty);
        }

        protected override void WndProc(ref Message m)
        {
            // Smooth wheel scrolling: animate the RichEdit scroll position a
            // few pixels at a time. With the setting off we fall through to the
            // native Windows wheel behaviour.
            if (m.Msg == WM_MOUSEWHEEL && P.SmoothScroll
                && (Control.ModifierKeys & (Keys.Control | Keys.Shift | Keys.Alt)) == 0)
            {
                int delta = unchecked((short)(m.WParam.ToInt64() >> 16));
                int lines = SystemInformation.MouseWheelScrollLines;
                int lineH = Math.Max(8, Font.Height + 1);
                if (lines < 0) lines = Math.Max(1, ClientSize.Height / lineH - 1);
                if (lines == 0) lines = 3;

                if (!wheelAnimating)
                {
                    wheelTargetPx = GetScrollY();
                    wheelAnimating = true;
                }

                wheelTargetPx -= (delta / 120.0) * lines * lineH;
                if (!wheelTimer.Enabled) wheelTimer.Start();

                m.Result = IntPtr.Zero;
                return;
            }

            // Plain typing always uses the theme text colour. Colour is only
            // applied when the user marks a selection and picks a colour.
            if (m.Msg == WM_CHAR)
            {
                int ch = unchecked((int)m.WParam.ToInt64());
                if (ch >= 32 || ch == 13 || ch == 9)
                {
                    try
                    {
                        if (SelectionColor.ToArgb() != P.Text.ToArgb())
                            SelectionColor = P.Text;
                    }
                    catch { }
                }
            }

            if (m.Msg == WM_PAINT)
            {
                base.WndProc(ref m);
                if (extras.Count > 0 || hasLive) PaintExtras();
                // RichEdit restores its stock scrollbar after content changes.
                ShowScrollBar(Handle, SB_VERT, false);
                PaintLineNumbers();
                return;
            }

            // slim overlay scrollbar
            if (m.Msg == WM_LBUTTONDOWN)
            {
                Point sp = PointFromLParam(m.LParam);
                if (P.ShowScrollbar && ScrollbarZone().Contains(sp))
                {
                    ScrollbarDown(sp.Y);
                    m.Result = IntPtr.Zero;
                    return;
                }
            }

            if (m.Msg == WM_MOUSEMOVE)
            {
                Point mp = PointFromLParam(m.LParam);
                if (sbDrag)
                {
                    ScrollbarMove(mp.Y);
                    m.Result = IntPtr.Zero;
                    return;
                }

                bool inZone = P.ShowScrollbar && ScrollbarZone().Contains(mp);
                if (inZone != sbHover)
                {
                    sbHover = inZone;
                    Cursor = inZone ? Cursors.Hand : Cursors.IBeam;
                    Invalidate();
                }
            }

            if (m.Msg == WM_LBUTTONUP && sbDrag)
            {
                sbDrag = false;
                ReleaseCapture();
                Invalidate();
                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_CAPTURECHANGED && sbDrag)
            {
                sbDrag = false;
                Invalidate();
            }

            // WParam is only a small key-state bitmask for the mouse messages we
            // care about; for other messages it can be a pointer or handle that
            // does not fit in 32 bits, so read it lazily.
            long keys = m.WParam.ToInt64();

            if (m.Msg == WM_LBUTTONDOWN)
            {
                if ((keys & MK_CONTROL) != 0)
                {
                    // Ctrl+click picks one character; Ctrl+drag picks a whole run.
                    if (!Focused) Focus();
                    Point p = PointFromLParam(m.LParam);
                    int idx = GetCharIndexFromPosition(p);
                    idx = Math.Max(0, Math.Min(idx, Math.Max(0, TextLength - 1)));

                    ctrlDrag = true;
                    ctrlMoved = false;
                    ctrlAnchor = idx;
                    ctrlDownPoint = p;
                    hasLive = false;
                    liveLen = 0;
                    SetCapture(Handle);
                    m.Result = IntPtr.Zero;
                    return;
                }

                ClearExtras();
            }

            if (m.Msg == WM_MOUSEMOVE && ctrlDrag)
            {
                Point p = PointFromLParam(m.LParam);
                if (!ctrlMoved &&
                    Math.Abs(p.X - ctrlDownPoint.X) + Math.Abs(p.Y - ctrlDownPoint.Y) >= 3)
                    ctrlMoved = true;

                if (ctrlMoved)
                {
                    int cur = GetCharIndexFromPosition(p);
                    cur = Math.Max(0, Math.Min(cur, Math.Max(0, TextLength - 1)));
                    int a = Math.Min(ctrlAnchor, cur);
                    int b = Math.Max(ctrlAnchor, cur) + 1;
                    if (b > TextLength) b = TextLength;
                    hasLive = b > a;
                    liveStart = a;
                    liveLen = b - a;
                    Invalidate();
                }

                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_LBUTTONUP && ctrlDrag)
            {
                ctrlDrag = false;
                ReleaseCapture();

                if (!ctrlMoved) ToggleExtra(ctrlAnchor);
                else if (hasLive && liveLen > 0) AddSpan(liveStart, liveLen);

                hasLive = false;
                liveLen = 0;
                Invalidate();
                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_CAPTURECHANGED && ctrlDrag)
            {
                ctrlDrag = false;
                hasLive = false;
                liveLen = 0;
                Invalidate();
            }

            if (m.Msg == WM_LBUTTONDBLCLK)
            {
                if ((keys & MK_CONTROL) != 0)
                {
                    // The Ctrl+click was already toggled on the first press;
                    // swallow the second one so a quick double press does not
                    // immediately undo it.
                    m.Result = IntPtr.Zero;
                    return;
                }

                int idx = GetCharIndexFromPosition(PointFromLParam(m.LParam));
                SelectToken(idx);
                dblAnchor = Math.Max(0, Math.Min(idx, TextLength));
                dblPending = true;
                SetCapture(Handle);
                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_MOUSEMOVE && dblPending && (keys & MK_LBUTTON) != 0)
            {
                int cur = GetCharIndexFromPosition(PointFromLParam(m.LParam));
                cur = Math.Max(0, Math.Min(cur, TextLength));
                int a = Math.Min(dblAnchor, cur);
                int b = Math.Max(dblAnchor, cur);
                Select(a, b - a);
                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_LBUTTONUP && dblPending)
            {
                dblPending = false;
                ReleaseCapture();
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }

        // Select the whole run of non-space characters around the click, so a
        // double-click anywhere inside "#710" (even between the 7 and the 1)
        // takes "#710" rather than the neighbouring word or space.
        private void SelectToken(int index)
        {
            string text = Text;
            if (text.Length == 0) return;

            int probe = index;
            if (probe >= text.Length) probe = text.Length - 1;
            while (probe > 0 && char.IsWhiteSpace(text[probe])) probe--;
            if (char.IsWhiteSpace(text[probe])) return;

            int start = probe;
            while (start > 0 && !char.IsWhiteSpace(text[start - 1])) start--;

            int end = probe + 1;
            while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;

            Select(start, end - start);
        }

        private void PaintExtras()
        {
            try
            {
                string text = Text;
                using (Graphics g = Graphics.FromHwnd(Handle))
                {
                    if (extras.Count > 0)
                    {
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(74, P.Accent)))
                        using (Pen edge = new Pen(Color.FromArgb(150, P.Accent)))
                        {
                            foreach (Span s in extras)
                                PaintSpan(g, fill, edge, text, s.Start, s.Length);
                        }
                    }

                    if (hasLive && liveLen > 0)
                    {
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(96, P.Accent)))
                        using (Pen edge = new Pen(Color.FromArgb(190, P.Accent)))
                        {
                            PaintSpan(g, fill, edge, text, liveStart, liveLen);
                        }
                    }
                }
            }
            catch { }
        }

        private void PaintSpan(Graphics g, SolidBrush fill, Pen edge, string text, int start, int length)
        {
            Rectangle client = ClientRectangle;
            int end = Math.Min(start + length, text.Length);
            for (int i = start; i < end; i++)
            {
                if (i < 0 || i >= text.Length) continue;
                if (text[i] == '\n' || text[i] == '\r') continue;

                Rectangle r = CharRect(i);
                r.Intersect(client);
                if (r.Width <= 0 || r.Height <= 0) continue;

                g.FillRectangle(fill, r);
                g.DrawRectangle(edge, r.X, r.Y, r.Width - 1, r.Height - 1);
            }
        }

        private Rectangle CharRect(int index)
        {
            Point a = GetPositionFromCharIndex(index);
            if (a.X < 0 || a.Y < 0) return Rectangle.Empty;

            int w;
            if (index < TextLength)
            {
                Point b = GetPositionFromCharIndex(index + 1);
                if (b.Y == a.Y && b.X > a.X) w = b.X - a.X;
                else w = ClientSize.Width - a.X;
            }
            else
            {
                w = ClientSize.Width - a.X;
            }

            if (w <= 0) w = 6;
            return new Rectangle(a.X, a.Y, w, Font.Height);
        }

        private static Point PointFromLParam(IntPtr l)
        {
            // Mouse coordinates live in the low 32 bits. On 64-bit Windows the
            // pointer is wider, so narrow it without throwing on overflow.
            int v = unchecked((int)l.ToInt64());
            return new Point((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF));
        }
    }

    // Talks to the public GitHub release so the app can update itself.
    internal static class Updater
    {
        public const string Repo = "YZONQ/Inkwell";
        private const string LatestApi =
            "https://api.github.com/repos/YZONQ/Inkwell/releases/latest";

        public sealed class ReleaseInfo
        {
            public Version Version;
            public string ExeUrl;
            public string PageUrl;
        }

        public static Version CurrentVersion
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v == null ? new Version(1, 0, 0, 0) : v;
            }
        }

        public static string CurrentText
        {
            get { return CurrentVersion.ToString(3); }
        }

        private static void PrepareTls()
        {
            // .NET 4.0 does not define Tls12, but the numeric value still works
            // on every newer runtime that Windows ships with.
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
            catch { }
        }

        private static HttpWebRequest Request(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Inkwell/" + CurrentText + " (Windows)";
            req.Accept = "application/vnd.github+json";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            return req;
        }

        private static string GetString(string url)
        {
            using (WebResponse resp = Request(url).GetResponse())
            using (StreamReader reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return reader.ReadToEnd();
        }

        public static ReleaseInfo FindLatest()
        {
            PrepareTls();
            string json = GetString(LatestApi);

            // The release tag carries the version (v1.0.42). Reading it from the
            // API avoids stale CDN copies of a shared version.txt asset.
            Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9]+(?:\\.[0-9]+){1,3})\"");
            if (!tag.Success)
                throw new Exception("Could not read the release version.");

            Version version;
            if (!Version.TryParse(tag.Groups[1].Value, out version))
                throw new Exception("Could not read the release version.");

            string exeUrl = AssetUrl(json, "Inkwell.exe");
            if (exeUrl == null)
                throw new Exception("The latest release is missing Inkwell.exe.");

            ReleaseInfo info = new ReleaseInfo();
            info.Version = version;
            info.ExeUrl = exeUrl;
            info.PageUrl = "https://github.com/" + Repo + "/releases/latest";
            return info;
        }

        private static string AssetUrl(string json, string name)
        {
            MatchCollection matches = Regex.Matches(json,
                "\"name\"\\s*:\\s*\"" + Regex.Escape(name) +
                "\"[\\s\\S]*?\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"");
            return matches.Count == 0 ? null : matches[0].Groups[1].Value;
        }

        public static string Download(string url, string target)
        {
            PrepareTls();
            string dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            string tmp = target + ".part";
            using (WebResponse resp = Request(url).GetResponse())
            using (Stream source = resp.GetResponseStream())
            using (FileStream dest = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                source.CopyTo(dest);

            // Make sure we downloaded a real program and not an error page.
            FileInfo info = new FileInfo(tmp);
            bool valid = info.Length > 20000;
            if (valid)
            {
                using (FileStream check = File.OpenRead(tmp))
                {
                    int a = check.ReadByte();
                    int b = check.ReadByte();
                    valid = a == 'M' && b == 'Z';
                }
            }
            if (!valid)
            {
                try { File.Delete(tmp); } catch { }
                throw new Exception("The downloaded update is not a valid program.");
            }

            if (File.Exists(target)) File.Delete(target);
            File.Move(tmp, target);
            return target;
        }

        // The running exe cannot replace itself, so hand that job to a tiny
        // hidden batch file that waits for us to exit, swaps the file and
        // starts the new build.
        public static void ApplyAndRestart(string newExe)
        {
            string current = Application.ExecutablePath;
            string bat = Path.Combine(Path.GetTempPath(),
                "inkwell-update-" + Guid.NewGuid().ToString("N") + ".cmd");

            string lines =
                "@echo off\r\n" +
                "set n=0\r\n" +
                ":retry\r\n" +
                "copy /y \"" + newExe + "\" \"" + current + "\" >nul 2>&1\r\n" +
                "if not errorlevel 1 goto done\r\n" +
                "set /a n+=1\r\n" +
                "if %n% geq 60 goto fail\r\n" +
                "ping -n 2 127.0.0.1 >nul\r\n" +
                "goto retry\r\n" +
                ":done\r\n" +
                "start \"\" \"" + current + "\"\r\n" +
                ":fail\r\n" +
                "del \"%~f0\"\r\n";

            File.WriteAllText(bat, lines, Encoding.Default);

            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"");
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            Process.Start(psi);
        }
    }

    internal sealed class Doc
    {
        public string Id;
        public string FilePath;
        public RichTextBox Box;
        public bool Dirty;
        public string Title = "Untitled";
    }

    internal sealed class EditorForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string sub, string list);

        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hWnd, int bar, bool show);

        private const int SB_VERT = 1;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr BeginUpdateResource(string fileName, bool deleteExisting);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool UpdateResource(IntPtr update, IntPtr type, IntPtr name, ushort language, byte[] data, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool EndUpdateResource(IntPtr update, bool discard);

        private const int WM_SETREDRAW = 0x000B;
        private const int SHCNE_ASSOCCHANGED = 0x08000000;
        private const int RT_ICON = 3;
        private const int RT_GROUP_ICON = 14;
        private const int MAIN_ICON_GROUP = 32512;

        private struct IcoEntry
        {
            public int Width;
            public int Height;
            public int Planes;
            public int BitCount;
            public byte[] Data;
        }

        private readonly List<Doc> docs = new List<Doc>();
        private Doc active;

        private readonly Panel editorHost = new Panel();
        private readonly Label hint = new Label();
        private readonly ToolStrip bar = new ToolStrip();
        private readonly TabBar tabs = new TabBar();
        private readonly Panel statusPanel = new Panel();
        private readonly Label statusLeft = new Label();
        private readonly Label statusRight = new Label();
        private readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer();

        private readonly ToolStripButton bBold = new ToolStripButton();
        private readonly ToolStripButton bItalic = new ToolStripButton();
        private readonly ToolStripButton bUnderline = new ToolStripButton();
        private readonly ToolStripButton bStrike = new ToolStripButton();
        private readonly ToolStripDropDownButton bColor = new ToolStripDropDownButton();
        private readonly ToolStripDropDownButton bHighlight = new ToolStripDropDownButton();
        private readonly ToolStripDropDownButton bSize = new ToolStripDropDownButton();
        private readonly ToolStripButton bAlignL = new AlignGlyphButton();
        private readonly ToolStripButton bAlignC = new AlignGlyphButton();
        private readonly ToolStripButton bAlignR = new AlignGlyphButton();
        private readonly GlyphButton bBullet = new GlyphButton();
        private readonly GlyphButton bIndent = new GlyphButton();
        private readonly GlyphButton bOutdent = new GlyphButton();
        private readonly GlyphButton bUndo = new GlyphButton();
        private readonly GlyphButton bRedo = new GlyphButton();
        private readonly GlyphButton bExport = new GlyphButton();
        private readonly SettingsGlyphButton bSettings = new SettingsGlyphButton();
        private readonly ToolStripButton bCut = new ToolStripButton();
        private readonly ToolStripButton bCopy = new ToolStripButton();
        private readonly ToolStripButton bPaste = new ToolStripButton();

        private ContextMenuStrip menu;
        private ContextMenuStrip colorDrop;
        private ContextMenuStrip highlightDrop;
        private ContextMenuStrip sizeDrop;

        private readonly string dataDir;
        private readonly string docsDir;
        private readonly string sessionPath;
        private readonly string boundsPath;
        private readonly string settingsPath;

        private readonly Panel settingsPanel = new Panel();
        private readonly Label setStatus = new Label();
        private Button bAccent;
        private Button bBg;
        private Button bText;
        private Button bResetTheme;
        private Button bPickIcon;
        private Button bResetIcon;
        private Button bDefaultApp;
        private Button bOpenWith;
        private Button bCheckUpdate;
        private CheckBox chkAutoUpdate;
        private CheckBox chkSmoothScroll;
        private CheckBox chkOpenTop;
        private CheckBox chkLineNumbers;
        private Label updateStatus;
        private bool updateBusy;
        private PictureBox iconPreview;

        private static bool hasLight = false;
        private bool loading = true;
        private bool updatingState = false;
        private Color appliedText;
        private string pendingOpen;
        private bool openListenerStarted;

        // The editor of the currently selected tab.
        private RichTextBox rtf
        {
            get { return active == null ? null : active.Box; }
        }

        public EditorForm()
        {
            dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inkwell");
            docsDir = Path.Combine(dataDir, "docs");
            sessionPath = Path.Combine(dataDir, "session.txt");
            boundsPath = Path.Combine(dataDir, "window.txt");
            settingsPath = Path.Combine(dataDir, "settings.txt");
            try { Directory.CreateDirectory(docsDir); } catch { }

            P.Load(dataDir);
            appliedText = P.Text;

            DetectFonts();
            BuildWindow();
            BuildToolbar();
            BuildStatus();
            BuildMenus();
            BuildTabs();
            BuildSettings();
            ApplyIcon();
            CleanupIconSwap();
            EnsureExeIcon();

            LoadBounds();
            LoadSession();

            loading = false;
            UpdateCounts();
            UpdateHint();
            UpdateToolbarState();

            saveTimer.Interval = 900;
            saveTimer.Tick += delegate
            {
                saveTimer.Stop();
                SaveAll(false);
            };

            EnableFileDrop(this);
        }

        // ---------- drag & drop ----------

        private static readonly string[] DropTextExtensions = new string[]
        {
            ".txt", ".md", ".markdown", ".log", ".ini", ".csv",
            ".json", ".xml", ".html", ".htm", ".css", ".js", ".ts",
            ".cs", ".py", ".yaml", ".yml", ".rtf", ".inkwell"
        };

        private static bool IsDroppableText(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.ToLowerInvariant();
            foreach (string e in DropTextExtensions)
                if (e == ext) return true;
            return false;
        }

        private void EnableFileDrop(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += FileDragEnter;
            c.DragOver += FileDragEnter;
            c.DragDrop += FileDragDrop;
            foreach (Control child in c.Controls) EnableFileDrop(child);
        }

        private static void FileDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }

        private void FileDragDrop(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            List<string> paths = new List<string>();
            foreach (string path in files)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                if (!IsDroppableText(Path.GetExtension(path))) continue;
                paths.Add(path);
            }
            if (paths.Count == 0) return;

            // Ctrl+drop inserts the file's contents into the current tab, even
            // when it already has text. A plain drop reuses an empty tab and
            // opens new tabs for everything else.
            bool insert = (Control.ModifierKeys & Keys.Control) != 0
                || (e.KeyState & 8) != 0;

            try
            {
                if (insert)
                {
                    InsertIntoActive(paths);
                }
                else
                {
                    bool reused = false;
                    foreach (string path in paths)
                    {
                        if (!reused && active != null && active.Box.TextLength == 0)
                        {
                            LoadFileIntoActive(path);
                            reused = true;
                        }
                        else
                        {
                            OpenExternal(path);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                statusLeft.Text = "Could not open that file: " + ex.Message;
                statusLeft.ForeColor = Color.FromArgb(255, 120, 120);
            }

            ShowSelf();
            if (active != null) active.Box.Focus();
        }

        private static bool IsRichPath(string path)
        {
            return path.EndsWith(".rtf", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".inkwell", StringComparison.OrdinalIgnoreCase);
        }

        private static void LoadContent(RichTextBox box, string path)
        {
            if (IsRichPath(path)) box.LoadFile(path, RichTextBoxStreamType.RichText);
            else box.Text = File.ReadAllText(path);

            PositionAfterLoad(box);
            box.SelectionColor = P.Text;
        }

        private static void PositionAfterLoad(RichTextBox box)
        {
            if (P.OpenAtTop)
            {
                box.SelectionStart = 0;
                box.SelectionLength = 0;
                InkBox ink = box as InkBox;
                if (ink != null) ink.ScrollToTop();
            }
            else
            {
                box.SelectionStart = box.TextLength;
                box.SelectionLength = 0;
            }
        }

        private void LoadFileIntoActive(string path)
        {
            Doc d = active;
            if (d == null) { OpenExternal(path); return; }

            LoadContent(d.Box, path);
            d.Box.ClearUndo();
            d.Dirty = true;
            UpdateTitle(d);
            Activate(d);
            SaveDoc(d);
            SaveSession();
        }

        private void InsertIntoActive(List<string> paths)
        {
            if (active == null) return;
            RichTextBox box = active.Box;

            updatingState = true;
            try
            {
                bool first = true;
                foreach (string path in paths)
                {
                    if (!first && !IsRichPath(path)) box.SelectedText = "\r\n";
                    first = false;

                    if (IsRichPath(path)) box.SelectedRtf = File.ReadAllText(path);
                    else box.SelectedText = File.ReadAllText(path);
                }
            }
            finally { updatingState = false; }

            active.Dirty = true;
            UpdateTitle(active);
            SaveDoc(active);
            SaveSession();
        }

        private static void DetectFonts()
        {
            try
            {
                using (InstalledFontCollection fonts = new InstalledFontCollection())
                {
                    foreach (FontFamily f in fonts.Families)
                    {
                        if (string.Equals(f.Name, "Segoe UI Light", StringComparison.OrdinalIgnoreCase))
                        {
                            hasLight = true;
                            break;
                        }
                    }
                }
            }
            catch { hasLight = false; }
        }

        private void BuildWindow()
        {
            Text = "Inkwell";
            BackColor = P.Bg;
            ForeColor = P.Text;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            ClientSize = new Size(1000, 690);
            MinimumSize = new Size(560, 420);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            editorHost.Dock = DockStyle.Fill;
            editorHost.BackColor = P.Editor;
            editorHost.Padding = new Padding(12, 24, 24, 18);

            hint.AutoSize = true;
            hint.BackColor = P.Editor;
            hint.ForeColor = P.Muted;
            hint.Font = new Font("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Point);
            hint.Text = "Start typing…";
            hint.Location = new Point(14, 25);
            hint.Cursor = Cursors.IBeam;
            hint.Click += delegate { if (rtf != null) rtf.Focus(); };

            editorHost.Controls.Add(hint);

            Controls.Add(editorHost);
            Controls.Add(bar);
            Controls.Add(statusPanel);

            FormClosing += delegate { SaveAll(false); SaveBounds(); };
            Deactivate += delegate { SaveAll(false); };
            Shown += delegate
            {
                if (rtf != null) rtf.Focus();
                StartOpenListener();
                if (pendingOpen != null)
                {
                    string p = pendingOpen;
                    pendingOpen = null;
                    OpenExternal(p);
                }
                if (P.AutoUpdate) BeginUpdateCheck(false);
            };
            KeyDown += FormKeyDown;
        }

        private void BuildTabs()
        {
            tabs.Dock = DockStyle.Top;
            tabs.SelectionChanged += delegate { ShowSelectedTab(); };
            tabs.CloseRequested += delegate(object s, int index) { CloseDoc(index); };
            tabs.NewRequested += delegate { NewDoc(); };
            Controls.Add(tabs);
        }

        private void ShowSelectedTab()
        {
            if (tabs.SettingsActive)
            {
                ShowSettings();
                return;
            }
            if (tabs.Selected >= 0 && tabs.Selected < docs.Count) Activate(docs[tabs.Selected]);
        }

        private void ShowSettings()
        {
            if (active != null) active.Box.Visible = false;
            hint.Visible = false;
            bar.Visible = false;

            tabs.SettingsActive = true;
            tabs.Invalidate();

            settingsPanel.Visible = true;
            settingsPanel.BringToFront();
            HideSettingsScrollbar();

            Text = "Inkwell — Settings";
            statusLeft.Text = "Settings";
            statusLeft.ForeColor = P.Muted;
            statusRight.Text = "";

            UpdateSettingsControls();
        }

        private void HideSettingsScrollbar()
        {
            try
            {
                if (settingsPanel.IsHandleCreated)
                    ShowScrollBar(settingsPanel.Handle, SB_VERT, false);
            }
            catch { }
        }

        private Label SettingsLabel(Control parent, string text, int x, int y, float size, FontStyle style, bool muted)
        {
            Label l = new Label();
            l.AutoSize = true;
            l.Text = text;
            l.Font = new Font("Segoe UI", size, style, GraphicsUnit.Point);
            l.ForeColor = muted ? P.Muted : P.Text;
            l.BackColor = Color.Transparent;
            if (muted)
            {
                l.Tag = "muted";
                int maxW = (parent is SettingsCard) ? parent.Width - x - 22 : 820;
                l.MaximumSize = new Size(Math.Max(120, maxW), 0);
            }
            l.Location = new Point(x, y);
            parent.Controls.Add(l);
            return l;
        }

        private CheckBox SettingsCheck(Control parent, string text, int x, int y)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            c.ForeColor = P.Text;
            c.BackColor = P.Bar;
            c.Cursor = Cursors.Hand;
            c.Location = new Point(x, y);
            parent.Controls.Add(c);
            return c;
        }

        private Button SettingsButton(Control parent, string text, int x, int y, int w, int h, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = P.Border;
            b.FlatAppearance.MouseOverBackColor = P.Hover;
            b.FlatAppearance.MouseDownBackColor = P.Shade(P.Bar, 10);
            b.BackColor = P.Bar;
            b.ForeColor = P.Text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.Click += click;
            parent.Controls.Add(b);
            return b;
        }

        private SettingsCard SettingsSection(string title, int y, int h)
        {
            SettingsCard card = new SettingsCard();
            card.Location = new Point(34, y);
            card.Size = new Size(760, h);
            settingsPanel.Controls.Add(card);
            SettingsLabel(card, title, 18, 14, 11.5f, FontStyle.Bold, false);
            return card;
        }

        private void BuildSettings()
        {
            settingsPanel.Dock = DockStyle.Fill;
            settingsPanel.BackColor = P.Editor;
            settingsPanel.Visible = false;
            settingsPanel.AutoScroll = true;
            settingsPanel.HandleCreated += delegate
            {
                try { SetWindowTheme(settingsPanel.Handle, "DarkMode_Explorer", null); }
                catch { }
                HideSettingsScrollbar();
            };
            settingsPanel.Layout += delegate { HideSettingsScrollbar(); };
            settingsPanel.Scroll += delegate { HideSettingsScrollbar(); };

            SettingsLabel(settingsPanel, "Settings", 34, 24, 24f, FontStyle.Bold, false);
            SettingsLabel(settingsPanel, "Appearance, behaviour and updates. Press Esc or click a tab to go back.",
                36, 70, 9.75f, FontStyle.Regular, true);

            SettingsCard appearance = SettingsSection("Appearance", 104, 208);
            SettingsLabel(appearance, "Accent colour", 18, 52, 9.75f, FontStyle.Regular, false);
            bAccent = SettingsButton(appearance, "", 220, 44, 120, 32, delegate { PickThemeColor(0); });

            SettingsLabel(appearance, "Background colour", 18, 90, 9.75f, FontStyle.Regular, false);
            bBg = SettingsButton(appearance, "", 220, 82, 120, 32, delegate { PickThemeColor(1); });

            SettingsLabel(appearance, "Text colour", 18, 128, 9.75f, FontStyle.Regular, false);
            bText = SettingsButton(appearance, "", 220, 120, 120, 32, delegate { PickThemeColor(2); });

            bResetTheme = SettingsButton(appearance, "Reset colours", 18, 160, 140, 32,
                delegate { P.ResetTheme(); AfterThemeChange(); });

            SettingsCard icon = SettingsSection("App icon", 328, 150);

            iconPreview = new PictureBox();
            iconPreview.Location = new Point(18, 48);
            iconPreview.Size = new Size(56, 56);
            iconPreview.SizeMode = PictureBoxSizeMode.Zoom;
            iconPreview.BackColor = P.Bar;
            iconPreview.BorderStyle = BorderStyle.FixedSingle;
            icon.Controls.Add(iconPreview);

            bPickIcon = SettingsButton(icon, "Choose icon…", 88, 48, 132, 32,
                delegate { PickIcon(); });
            bResetIcon = SettingsButton(icon, "Reset icon", 228, 48, 108, 32,
                delegate { ResetIcon(); });

            SettingsLabel(icon, "Shown in the title bar and taskbar, and on shortcuts that point at Inkwell.exe. Non-square images can be cropped.",
                18, 114, 9f, FontStyle.Regular, true);

            SettingsCard behaviour = SettingsSection("Behaviour", 494, 210);

            chkOpenTop = SettingsCheck(behaviour, "Open files at the top", 18, 46);
            chkOpenTop.Checked = P.OpenAtTop;
            chkOpenTop.CheckedChanged += delegate
            {
                P.OpenAtTop = chkOpenTop.Checked;
                P.Save(dataDir);
            };
            SettingsLabel(behaviour, "When off, files open scrolled to the end.",
                18, 72, 9f, FontStyle.Regular, true);

            chkSmoothScroll = SettingsCheck(behaviour, "Smooth scrolling with the mouse wheel", 18, 100);
            chkSmoothScroll.Checked = P.SmoothScroll;
            chkSmoothScroll.CheckedChanged += delegate
            {
                P.SmoothScroll = chkSmoothScroll.Checked;
                P.Save(dataDir);
            };
            SettingsLabel(behaviour, "Turn off for the standard Windows wheel behaviour.",
                18, 126, 9f, FontStyle.Regular, true);

            chkLineNumbers = SettingsCheck(behaviour, "Show line numbers", 18, 154);
            chkLineNumbers.Checked = P.ShowLineNumbers;
            chkLineNumbers.CheckedChanged += delegate
            {
                P.ShowLineNumbers = chkLineNumbers.Checked;
                P.Save(dataDir);
                foreach (Doc d in docs)
                {
                    InkBox ib = d.Box as InkBox;
                    if (ib != null) ib.ApplyGutter();
                }
                UpdateHint();
            };
            SettingsLabel(behaviour, "Off reclaims the left margin; on gives every line a number and a divider.",
                18, 180, 9f, FontStyle.Regular, true);

            SettingsCard def = SettingsSection("Default app", 720, 162);
            SettingsLabel(def, "Adds Inkwell to the “Open with” menu for text files and registers it with Windows Default apps.",
                18, 46, 9f, FontStyle.Regular, true);

            bDefaultApp = SettingsButton(def, "Make default editor", 18, 80, 160, 32,
                delegate { SetAsDefaultEditor(); });
            bOpenWith = SettingsButton(def, "Open with…", 186, 80, 110, 32,
                delegate { ShowOpenWith(); });

            setStatus.AutoSize = true;
            setStatus.MaximumSize = new Size(724, 0);
            setStatus.Text = "";
            setStatus.Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            setStatus.ForeColor = P.Muted;
            setStatus.BackColor = Color.Transparent;
            setStatus.Tag = "muted";
            setStatus.Location = new Point(18, 120);
            def.Controls.Add(setStatus);

            SettingsCard updates = SettingsSection("Updates", 898, 178);
            SettingsLabel(updates, "Inkwell v" + Updater.CurrentText + "  ·  github.com/" + Updater.Repo,
                18, 46, 9f, FontStyle.Regular, true);

            chkAutoUpdate = SettingsCheck(updates, "Check GitHub and install updates automatically", 18, 72);
            chkAutoUpdate.Checked = P.AutoUpdate;
            chkAutoUpdate.CheckedChanged += delegate
            {
                P.AutoUpdate = chkAutoUpdate.Checked;
                P.Save(dataDir);
                if (P.AutoUpdate) BeginUpdateCheck(false);
            };

            bCheckUpdate = SettingsButton(updates, "Check now", 18, 102, 120, 32,
                delegate { BeginUpdateCheck(true); });

            updateStatus = new Label();
            updateStatus.AutoSize = true;
            updateStatus.MaximumSize = new Size(724, 0);
            updateStatus.Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            updateStatus.ForeColor = P.Muted;
            updateStatus.BackColor = Color.Transparent;
            updateStatus.Tag = "keep";
            updateStatus.Location = new Point(18, 142);
            updateStatus.Text = "";
            updates.Controls.Add(updateStatus);

            editorHost.Controls.Add(settingsPanel);
        }

        // ---------- updates ----------

        private void BeginUpdateCheck(bool manual)
        {
            if (updateBusy) return;
            updateBusy = true;

            if (updateStatus != null)
            {
                updateStatus.Text = "Checking GitHub for updates…";
                updateStatus.ForeColor = P.Muted;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                Updater.ReleaseInfo info = null;
                string error = null;
                try { info = Updater.FindLatest(); }
                catch (Exception ex) { error = ex.Message; }

                try
                {
                    BeginInvoke((Action)delegate { AfterUpdateCheck(manual, info, error); });
                }
                catch { }
            });
        }

        private void AfterUpdateCheck(bool manual, Updater.ReleaseInfo info, string error)
        {
            updateBusy = false;

            if (error != null)
            {
                if (updateStatus != null)
                {
                    updateStatus.Text = "Could not check for updates: " + error;
                    updateStatus.ForeColor = Color.FromArgb(255, 120, 120);
                }
                if (manual)
                    MessageBox.Show(this,
                        "Could not check for updates.\n\n" + error,
                        "Check for updates", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool newer = info.Version.CompareTo(Updater.CurrentVersion) > 0;

            if (!newer)
            {
                if (updateStatus != null)
                {
                    updateStatus.Text = "You're up to date — v" + Updater.CurrentText + ".";
                    updateStatus.ForeColor = P.Muted;
                }
                if (manual)
                    MessageBox.Show(this,
                        "Inkwell is up to date.\n\nInstalled: v" + Updater.CurrentText +
                        "\nLatest: v" + info.Version.ToString(3),
                        "Check for updates", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!manual && !string.IsNullOrEmpty(P.SkippedUpdate)
                && P.SkippedUpdate == info.Version.ToString(3))
            {
                if (updateStatus != null)
                {
                    updateStatus.Text = "Update v" + info.Version.ToString(3) + " is available.";
                    updateStatus.ForeColor = P.Muted;
                }
                return;
            }

            if (updateStatus != null)
            {
                updateStatus.Text = "Downloading v" + info.Version.ToString(3) + "…";
                updateStatus.ForeColor = P.Accent;
            }
            DownloadUpdate(info);
        }

        private void DownloadUpdate(Updater.ReleaseInfo info)
        {
            string dir = Path.Combine(dataDir, "update");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string file = null;
                string error = null;
                try
                {
                    Directory.CreateDirectory(dir);
                    file = Updater.Download(info.ExeUrl, Path.Combine(dir, "Inkwell.exe"));
                }
                catch (Exception ex) { error = ex.Message; }

                try
                {
                    BeginInvoke((Action)delegate { AfterUpdateDownload(info, file, error); });
                }
                catch { }
            });
        }

        private void AfterUpdateDownload(Updater.ReleaseInfo info, string file, string error)
        {
            if (error != null)
            {
                if (updateStatus != null)
                {
                    updateStatus.Text = "Update download failed: " + error;
                    updateStatus.ForeColor = Color.FromArgb(255, 120, 120);
                }
                return;
            }

            if (updateStatus != null)
            {
                updateStatus.Text = "v" + info.Version.ToString(3) + " downloaded — restart to finish.";
                updateStatus.ForeColor = P.Accent;
            }

            DialogResult answer = MessageBox.Show(this,
                "Inkwell v" + info.Version.ToString(3) + " has been downloaded.\n\n" +
                "Restart now to update? Your notes are saved first.",
                "Update Inkwell", MessageBoxButtons.YesNo, MessageBoxIcon.Information);

            if (answer != DialogResult.Yes)
            {
                P.SkippedUpdate = info.Version.ToString(3);
                P.Save(dataDir);
                return;
            }

            SaveAll(false);
            Updater.ApplyAndRestart(file);
            Application.Exit();
        }


        private void PickThemeColor(int which)
        {
            Color initial = which == 0 ? P.Accent : (which == 1 ? P.Bg : P.Text);
            string title = which == 0 ? "Accent colour" : (which == 1 ? "Background colour" : "Text colour");

            using (ColorPickerDialog dlg = new ColorPickerDialog(initial, title))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                Color bg = P.Bg;
                Color accent = P.Accent;
                Color text = P.Text;

                if (which == 0) accent = dlg.Result;
                else if (which == 1)
                {
                    bg = dlg.Result;

                    // Keep the text readable against the new background.
                    float diff = Math.Abs(text.GetBrightness() - bg.GetBrightness());
                    if (diff < 0.35f)
                    {
                        text = bg.GetBrightness() < 0.5f
                            ? Color.FromArgb(232, 232, 240)
                            : Color.FromArgb(24, 24, 28);
                    }
                }
                else text = dlg.Result;

                P.SetTheme(bg, accent, text);
                AfterThemeChange();
            }
        }

        private void AfterThemeChange()
        {
            P.Save(dataDir);

            if (appliedText.ToArgb() != P.Text.ToArgb())
            {
                RecolorDefaultText(appliedText, P.Text);
                appliedText = P.Text;
            }

            UpdateThemeVisuals();
            setStatus.Text = "";
        }

        // Text that still uses the old default colour follows the new one, so
        // switching to a light background does not leave pale text on white.
        private void RecolorDefaultText(Color oldColor, Color newColor)
        {
            int oldArgb = oldColor.ToArgb();
            bool lightBg = P.Bg.GetBrightness() > 0.55f;
            bool prev = updatingState;
            updatingState = true;

            try
            {
                foreach (Doc d in docs)
                {
                    InkBox box = d.Box as InkBox;
                    if (box == null || box.TextLength == 0) continue;

                    int saveStart = box.SelectionStart;
                    int saveLen = box.SelectionLength;
                    int changed = 0;

                    SendMessage(box.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
                    try
                    {
                        int i = 0;
                        while (i < box.TextLength)
                        {
                            box.Select(i, 1);
                            if (!NeedsRecolor(box.SelectionColor, oldArgb, lightBg))
                            {
                                i++;
                                continue;
                            }

                            // Recolour whole contiguous runs in one go instead of
                            // touching every character separately.
                            int start = i;
                            int end = i + 1;
                            while (end < box.TextLength)
                            {
                                box.Select(end, 1);
                                if (!NeedsRecolor(box.SelectionColor, oldArgb, lightBg)) break;
                                end++;
                            }

                            box.Select(start, end - start);
                            box.SelectionColor = newColor;
                            changed += end - start;
                            i = end;
                        }
                    }
                    finally
                    {
                        box.Select(saveStart, Math.Min(saveLen, Math.Max(0, box.TextLength - saveStart)));
                        SendMessage(box.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                        box.Invalidate();
                    }

                    if (changed > 0)
                    {
                        d.Dirty = true;
                        SaveDoc(d);
                    }
                }
            }
            catch { }
            finally
            {
                updatingState = prev;
            }
        }

        private static bool NeedsRecolor(Color c, int oldArgb, bool lightBg)
        {
            if (c.ToArgb() == oldArgb) return true;

            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            int min = Math.Min(c.R, Math.Min(c.G, c.B));
            if (max - min > 24) return false;

            float b = c.GetBrightness();
            float bg = P.Bg.GetBrightness();
            return Math.Abs(b - bg) < 0.25f
                || (lightBg && b > 0.78f)
                || (!lightBg && b < 0.22f);
        }

        private void UpdateThemeVisuals()
        {
            BackColor = P.Bg;
            ForeColor = P.Text;

            editorHost.BackColor = P.Editor;
            hint.BackColor = P.Editor;
            hint.ForeColor = P.Muted;

            bar.BackColor = P.Bar;
            bar.ForeColor = P.Text;
            foreach (ToolStripItem it in bar.Items) it.ForeColor = P.Text;
            bHighlight.Image = HighlighterIcon(Color.Yellow);
            bColor.Image = InkIcon(P.Text);

            statusPanel.BackColor = P.Bg;
            statusLeft.ForeColor = P.Muted;
            statusRight.ForeColor = P.Dim;

            tabs.BackColor = P.Bar;
            tabs.Invalidate();

            if (menu != null)
            {
                StyleMenu(menu);
                ThemeMenuItems(menu.Items);
            }
            if (colorDrop != null)
            {
                StyleMenu(colorDrop);
                ThemeMenuItems(colorDrop.Items);
            }
            if (highlightDrop != null)
            {
                StyleMenu(highlightDrop);
                ThemeMenuItems(highlightDrop.Items);
            }
            if (sizeDrop != null)
            {
                StyleMenu(sizeDrop);
                ThemeMenuItems(sizeDrop.Items);
            }

            settingsPanel.BackColor = P.Editor;
            ThemeSettings(settingsPanel);

            iconPreview.BackColor = P.Bar;

            foreach (Doc d in docs)
            {
                d.Box.BackColor = P.Editor;
                if (d.Box.TextLength == 0) d.Box.ForeColor = P.Text;
            }

            ApplyDarkChrome();
            UpdateSettingsControls();
            Invalidate(true);
            settingsPanel.Invalidate(true);
            tabs.Invalidate();
        }

        private void ThemeMenuItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem it in items)
            {
                it.ForeColor = P.Text;

                ToolStripMenuItem mi = it as ToolStripMenuItem;
                if (mi == null) continue;

                if ((mi.Tag as string) == "default")
                {
                    Image old = mi.Image;
                    mi.Image = Swatch(P.Text);
                    if (old != null) old.Dispose();
                }

                if (mi.DropDown == null) continue;

                ContextMenuStrip cms = mi.DropDown as ContextMenuStrip;
                if (cms != null)
                {
                    StyleMenu(cms);
                    ThemeMenuItems(cms.Items);
                }
            }
        }

        private void ThemeSettings(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                SettingsCard card = c as SettingsCard;
                if (card != null)
                {
                    card.BackColor = P.Bar;
                    card.Invalidate();
                }

                Label l = c as Label;
                if (l != null)
                {
                    string tag = l.Tag as string;
                    if (tag != "keep")
                        l.ForeColor = tag == "muted" ? P.Muted : P.Text;
                    continue;
                }

                Button b = c as Button;
                if (b != null)
                {
                    b.BackColor = P.Bar;
                    b.ForeColor = P.Text;
                    b.FlatAppearance.BorderColor = P.Border;
                    b.FlatAppearance.MouseOverBackColor = P.Hover;
                    b.FlatAppearance.MouseDownBackColor = P.Shade(P.Bar, 10);
                    continue;
                }

                CheckBox cb = c as CheckBox;
                if (cb != null)
                {
                    cb.BackColor = P.Bar;
                    cb.ForeColor = P.Text;
                    continue;
                }

                Panel rule = c as Panel;
                if (rule != null && (rule.Tag as string) == "rule")
                    rule.BackColor = P.Border;

                if (c.HasChildren) ThemeSettings(c);
            }
        }

        private void UpdateSettingsControls()
        {
            ThemeColorButton(bAccent, P.Accent);
            ThemeColorButton(bBg, P.Bg);
            ThemeColorButton(bText, P.Text);

            if (chkAutoUpdate != null) chkAutoUpdate.Checked = P.AutoUpdate;
            if (chkSmoothScroll != null) chkSmoothScroll.Checked = P.SmoothScroll;
            if (chkOpenTop != null) chkOpenTop.Checked = P.OpenAtTop;
            if (chkLineNumbers != null) chkLineNumbers.Checked = P.ShowLineNumbers;
            if (updateStatus != null) updateStatus.ForeColor = P.Muted;

            if (iconPreview != null)
            {
                Image old = iconPreview.Image;
                Image fresh = null;

                string path = P.IconPath(dataDir);
                if (path != null && File.Exists(path) && !path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using (Image img = Image.FromFile(path))
                            fresh = new Bitmap(img);
                    }
                    catch { }
                }
                if (fresh == null) fresh = Icon == null ? null : Icon.ToBitmap();

                iconPreview.Image = fresh;
                if (old != null) old.Dispose();
            }

            setStatus.ForeColor = P.Muted;
        }

        private void ThemeColorButton(Button b, Color c)
        {
            if (b == null) return;
            b.BackColor = c;
            b.Text = "#" + P.Hex(c);
            b.ForeColor = c.GetBrightness() < 0.55f ? Color.White : Color.Black;
            b.FlatAppearance.BorderColor = P.Border;
            b.FlatAppearance.MouseOverBackColor = P.Mix(Color.White, c, 0.14f);
            b.FlatAppearance.MouseDownBackColor = P.Mix(Color.Black, c, 0.14f);
        }

        private void ApplyIcon()
        {
            try
            {
                string path = P.IconPath(dataDir);
                if (path != null && File.Exists(path))
                {
                    if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                        Icon = new Icon(path);
                    else
                    {
                        using (Bitmap bmp = new Bitmap(path))
                        using (Bitmap square = SquareThumb(bmp, 256))
                            Icon = Icon.FromHandle(square.GetHicon());
                    }
                }
                else
                {
                    try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                }
            }
            catch
            {
                try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            }

            UpdateSettingsControls();
        }

        private void PickIcon()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Choose an app icon";
                dlg.Filter = "Icon or image|*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.gif" +
                             "|Icon|*.ico|Image|*.png;*.jpg;*.jpeg;*.bmp;*.gif";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                SetCustomIcon(dlg.FileName);
            }
        }

        private void SetCustomIcon(string source)
        {
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (!P.IsIconExtension(ext))
            {
                setStatus.Text = "That file type is not supported.";
                return;
            }

            try
            {
                Image image = null;
                Bitmap final = null;
                try
                {
                    // Load before touching old icon files, otherwise choosing the
                    // icon that is already in use would delete the source.
                    if (ext == ".ico") image = LoadIcoImage(source);
                    if (image == null)
                    {
                        using (Image raw = Image.FromFile(source))
                            image = new Bitmap(raw);
                    }

                    if (image.Width != image.Height)
                    {
                        using (IconCropDialog dlg = new IconCropDialog(image))
                        {
                            if (dlg.ShowDialog(this) != DialogResult.OK) return;
                            final = dlg.CreateResult();
                        }
                    }
                    else
                    {
                        final = new Bitmap(image);
                    }

                    string pngPath = Path.Combine(dataDir, "icon.png");
                    string icoPath = Path.Combine(dataDir, "icon.ico");

                    foreach (string e in P.IconExtensions)
                    {
                        string old = Path.Combine(dataDir, "icon" + e);
                        if (File.Exists(old)) File.Delete(old);
                    }

                    // Keep the full-resolution square crop as the source, and
                    // pack the standard icon sizes for Windows.
                    final.Save(pngPath, ImageFormat.Png);
                    File.WriteAllBytes(icoPath, BuildIco(final));

                    P.IconFile = "icon.png";
                    P.Save(dataDir);
                    ApplyIcon();

                    string error;
                    bool patched = ApplyExeIcon(icoPath, out error);
                    UpdateShortcuts(icoPath);
                    NotifyShell();

                    if (patched)
                    {
                        try
                        {
                            File.WriteAllText(Path.Combine(dataDir, "icon.applied"),
                                new FileInfo(icoPath).Length + ":" +
                                File.GetLastWriteTimeUtc(icoPath).Ticks.ToString());
                        }
                        catch { }
                    }

                    setStatus.Text = patched
                        ? "Icon updated in the title bar, exe and shortcuts."
                        : "Icon updated in the app, but the exe icon could not be changed: " + error;
                }
                finally
                {
                    if (final != null) final.Dispose();
                    if (image != null) image.Dispose();
                }
            }
            catch (Exception ex)
            {
                setStatus.Text = "Could not use that icon: " + ex.Message;
            }
        }

        private void ResetIcon()
        {
            try
            {
                foreach (string e in P.IconExtensions)
                {
                    string old = Path.Combine(dataDir, "icon" + e);
                    if (File.Exists(old)) File.Delete(old);
                }
            }
            catch { }

            P.IconFile = "";
            P.Save(dataDir);
            try { File.Delete(Path.Combine(dataDir, "icon.applied")); } catch { }

            RestoreExeIcon();
            UpdateShortcuts(null);
            NotifyShell();
            ApplyIcon();

            setStatus.Text = "Icon reset.";
        }

        // Make sure a custom icon chosen in an older version also reaches the
        // exe and shortcuts once, without patching on every launch.
        private void EnsureExeIcon()
        {
            try
            {
                string exe = Application.ExecutablePath;
                string marker = Path.Combine(dataDir, "icon.applied");
                string path = P.IconPath(dataDir);

                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    if (File.Exists(exe + ".orig"))
                    {
                        RestoreExeIcon();
                        UpdateShortcuts(null);
                        NotifyShell();
                    }
                    try { File.Delete(marker); } catch { }
                    return;
                }

                string ico = Path.Combine(dataDir, "icon.ico");
                if (!path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    if (!File.Exists(ico) ||
                        File.GetLastWriteTimeUtc(ico) < File.GetLastWriteTimeUtc(path))
                    {
                        Image source = null;
                        try
                        {
                            using (Image raw = Image.FromFile(path))
                                source = new Bitmap(raw);
                            File.WriteAllBytes(ico, BuildIco(source));
                        }
                        finally
                        {
                            if (source != null) source.Dispose();
                        }
                    }
                }
                else ico = path;

                string stamp = new FileInfo(ico).Length + ":" +
                    File.GetLastWriteTimeUtc(ico).Ticks.ToString();

                string previous = "";
                try { previous = File.ReadAllText(marker).Trim(); } catch { }
                if (previous == stamp) return;

                string error;
                if (ApplyExeIcon(ico, out error))
                {
                    try { File.WriteAllText(marker, stamp); } catch { }
                    UpdateShortcuts(ico);
                    NotifyShell();
                }
            }
            catch { }
        }

        // ---------- default app registration ----------

        private void SetAsDefaultEditor()
        {
            string error = Associations.Register(Application.ExecutablePath);
            if (error == null)
            {
                setStatus.Text = "Registered. Choose Inkwell under “Default apps” → “.txt”.";
                try { Process.Start("ms-settings:defaultapps?registeredAppUser=Inkwell"); }
                catch
                {
                    try { Process.Start("ms-settings:defaultapps"); } catch { }
                }
            }
            else
            {
                setStatus.Text = "Could not register Inkwell: " + error;
            }
        }

        private void ShowOpenWith()
        {
            string sample = Path.Combine(dataDir, "Open with Inkwell.txt");
            try
            {
                if (!File.Exists(sample)) File.WriteAllText(sample, "Open with Inkwell");
                Process.Start("rundll32.exe", "shell32.dll,OpenAs_RunDLL \"" + sample + "\"");
                setStatus.Text = "Tick “Always use this app” to make Inkwell the default.";
            }
            catch (Exception ex)
            {
                setStatus.Text = "Could not open the chooser: " + ex.Message;
            }
        }

        // ---------- icon: packing, exe resources, shortcuts ----------

        private static Bitmap SquareThumb(Image src, int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;

                float k = Math.Min((float)size / src.Width, (float)size / src.Height);
                int w = Math.Max(1, (int)Math.Round(src.Width * k));
                int h = Math.Max(1, (int)Math.Round(src.Height * k));
                g.DrawImage(src, new Rectangle((size - w) / 2, (size - h) / 2, w, h));
            }
            return bmp;
        }

        private static byte[] BuildIco(Image source)
        {
            int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };
            List<byte[]> images = new List<byte[]>();

            foreach (int size in sizes)
            {
                using (Bitmap bmp = SquareThumb(source, size))
                    images.Add(IcoImage(bmp));
            }

            int offset = 6 + 16 * images.Count;
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write((ushort)0);
                w.Write((ushort)1);
                w.Write((ushort)images.Count);

                for (int i = 0; i < images.Count; i++)
                {
                    int size = sizes[i];
                    w.Write((byte)(size >= 256 ? 0 : size));
                    w.Write((byte)(size >= 256 ? 0 : size));
                    w.Write((byte)0);
                    w.Write((byte)0);
                    w.Write((ushort)1);
                    w.Write((ushort)32);
                    w.Write((uint)images[i].Length);
                    w.Write((uint)offset);
                    offset += images[i].Length;
                }

                foreach (byte[] img in images) w.Write(img);
                return ms.ToArray();
            }
        }

        private static byte[] IcoImage(Bitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            int xorStride = w * 4;
            int xorSize = xorStride * h;
            int maskStride = ((w + 31) / 32) * 4;
            int maskSize = maskStride * h;

            byte[] data = new byte[40 + xorSize + maskSize];
            using (MemoryStream ms = new MemoryStream(data))
            using (BinaryWriter wtr = new BinaryWriter(ms))
            {
                wtr.Write(40);
                wtr.Write(w);
                wtr.Write(h * 2);
                wtr.Write((ushort)1);
                wtr.Write((ushort)32);
                wtr.Write(0);
                wtr.Write(xorSize + maskSize);
                wtr.Write(0);
                wtr.Write(0);
                wtr.Write(0);
                wtr.Write(0);
            }

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int maskBase = 40 + xorSize;
                byte[] row = new byte[xorStride];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(bd.Scan0, y * bd.Stride), row, 0, xorStride);
                    Array.Copy(row, 0, data, 40 + (h - 1 - y) * xorStride, xorStride);

                    int maskRow = maskBase + (h - 1 - y) * maskStride;
                    for (int x = 0; x < w; x++)
                    {
                        if (row[x * 4 + 3] != 0) continue;
                        data[maskRow + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(bd);
            }

            return data;
        }

        private static List<IcoEntry> ParseIco(byte[] b)
        {
            List<IcoEntry> list = new List<IcoEntry>();
            if (b == null || b.Length < 6) return list;

            int count = BitConverter.ToUInt16(b, 4);
            for (int i = 0; i < count; i++)
            {
                int p = 6 + i * 16;
                if (p + 16 > b.Length) break;

                int w = b[p];
                int h = b[p + 1];
                if (w == 0) w = 256;
                if (h == 0) h = 256;

                int planes = BitConverter.ToUInt16(b, p + 4);
                int bits = BitConverter.ToUInt16(b, p + 6);
                int size = (int)BitConverter.ToUInt32(b, p + 8);
                int off = (int)BitConverter.ToUInt32(b, p + 12);

                if (size <= 0 || off <= 0 || off + size > b.Length) continue;

                IcoEntry e = new IcoEntry();
                e.Width = w;
                e.Height = h;
                e.Planes = planes;
                e.BitCount = bits;
                e.Data = new byte[size];
                Array.Copy(b, off, e.Data, 0, size);
                list.Add(e);
            }
            return list;
        }

        private static Image LoadIcoImage(string path)
        {
            try
            {
                List<IcoEntry> entries = ParseIco(File.ReadAllBytes(path));
                if (entries.Count == 0) return null;

                IcoEntry best = entries[0];
                foreach (IcoEntry e in entries)
                    if (e.Width * e.Height > best.Width * best.Height) best = e;

                // PNG-compressed frame.
                if (best.Data.Length > 8 &&
                    best.Data[0] == 0x89 && best.Data[1] == 0x50 &&
                    best.Data[2] == 0x4E && best.Data[3] == 0x47)
                {
                    return Image.FromStream(new MemoryStream(best.Data));
                }

                // 32-bit DIB frame.
                if (best.BitCount == 32 && best.Data.Length >= 40)
                {
                    int w = BitConverter.ToInt32(best.Data, 4);
                    int h = Math.Abs(BitConverter.ToInt32(best.Data, 8)) / 2;
                    if (w > 0 && h > 0)
                    {
                        int xorStride = w * 4;
                        int start = 40;
                        if (best.Data.Length >= start + xorStride * h)
                        {
                            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h),
                                ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                            try
                            {
                                byte[] row = new byte[xorStride];
                                for (int y = 0; y < h; y++)
                                {
                                    Array.Copy(best.Data, start + (h - 1 - y) * xorStride,
                                        row, 0, xorStride);
                                    Marshal.Copy(row, 0, IntPtr.Add(bd.Scan0, y * bd.Stride), xorStride);
                                }
                            }
                            finally
                            {
                                bmp.UnlockBits(bd);
                            }
                            return bmp;
                        }
                    }
                }

                using (Icon icon = new Icon(path))
                    return icon.ToBitmap();
            }
            catch { return null; }
        }

        private static bool PatchResources(string path, List<IcoEntry> entries)
        {
            if (entries.Count == 0) return false;

            IntPtr update = BeginUpdateResource(path, false);
            if (update == IntPtr.Zero) return false;

            bool ok = true;
            try
            {
                using (MemoryStream ms = new MemoryStream())
                using (BinaryWriter w = new BinaryWriter(ms))
                {
                    w.Write((ushort)0);
                    w.Write((ushort)1);
                    w.Write((ushort)entries.Count);

                    for (int i = 0; i < entries.Count; i++)
                    {
                        IcoEntry e = entries[i];
                        int id = 2 + i;

                        if (!UpdateResource(update, (IntPtr)RT_ICON, (IntPtr)id, 0,
                            e.Data, (uint)e.Data.Length))
                            ok = false;

                        w.Write((byte)(e.Width >= 256 ? 0 : e.Width));
                        w.Write((byte)(e.Height >= 256 ? 0 : e.Height));
                        w.Write((byte)0);
                        w.Write((byte)0);
                        w.Write((ushort)(e.Planes <= 0 ? 1 : e.Planes));
                        w.Write((ushort)(e.BitCount <= 0 ? 32 : e.BitCount));
                        w.Write((uint)e.Data.Length);
                        w.Write((ushort)id);
                    }

                    byte[] group = ms.ToArray();
                    if (!UpdateResource(update, (IntPtr)RT_GROUP_ICON, (IntPtr)MAIN_ICON_GROUP, 0,
                        group, (uint)group.Length))
                        ok = false;
                }
            }
            catch { ok = false; }

            if (!EndUpdateResource(update, !ok)) ok = false;
            return ok;
        }

        private bool ApplyExeIcon(string icoPath, out string error)
        {
            error = "";
            string exe = Application.ExecutablePath;

            List<IcoEntry> entries = ParseIco(File.ReadAllBytes(icoPath));
            if (entries.Count == 0)
            {
                error = "the icon file has no images";
                return false;
            }

            string stamp = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tmp = exe + "." + stamp + ".new";
            string old = exe + "." + stamp + ".old";
            string original = exe + ".orig";

            try
            {
                try { File.Delete(tmp); } catch { }

                File.Copy(exe, tmp, true);
                if (!PatchResources(tmp, entries))
                {
                    error = "the resource update failed";
                    try { File.Delete(tmp); } catch { }
                    return false;
                }

                // Make sure the patched file is a loadable image with an icon.
                bool valid = false;
                try
                {
                    using (Icon probe = Icon.ExtractAssociatedIcon(tmp))
                        valid = probe != null;
                }
                catch { valid = false; }

                if (!valid)
                {
                    error = "the patched copy was not valid";
                    try { File.Delete(tmp); } catch { }
                    return false;
                }

                if (!File.Exists(original)) File.Copy(exe, original, true);

                File.Move(exe, old);
                try
                {
                    File.Move(tmp, exe);
                }
                catch
                {
                    File.Move(old, exe);
                    throw;
                }

                // The renamed old copy is the running image and may stay locked
                // until the app exits; the next start removes it.
                try { File.Delete(old); } catch { }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try { File.Delete(tmp); } catch { }
                return false;
            }
        }

        private void RestoreExeIcon()
        {
            string exe = Application.ExecutablePath;
            string original = exe + ".orig";

            if (!File.Exists(original)) return;

            try
            {
                string stamp = Guid.NewGuid().ToString("N").Substring(0, 8);
                string tmp = exe + "." + stamp + ".restore";
                string old = exe + "." + stamp + ".old";

                File.Copy(original, tmp, true);
                File.Move(exe, old);
                try
                {
                    File.Move(tmp, exe);
                }
                catch
                {
                    File.Move(old, exe);
                    throw;
                }

                try { File.Delete(old); } catch { }
                try { File.Delete(original); } catch { }
            }
            catch { }
        }

        private void UpdateShortcuts(string iconPath)
        {
            try
            {
                string exe = Application.ExecutablePath;
                string iconLocation = iconPath == null ? exe + ",0" : iconPath + ",0";

                List<string> dirs = new List<string>();
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
                dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"));

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);

                foreach (string dir in dirs)
                {
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;

                    string[] files;
                    try { files = Directory.GetFiles(dir, "*.lnk", SearchOption.AllDirectories); }
                    catch { continue; }

                    foreach (string lnk in files)
                    {
                        try
                        {
                            object sc = shellType.InvokeMember("CreateShortcut",
                                BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                            Type sct = sc.GetType();

                            string target = sct.InvokeMember("TargetPath",
                                BindingFlags.GetProperty, null, sc, null) as string;
                            if (!string.Equals(target, exe, StringComparison.OrdinalIgnoreCase)) continue;

                            sct.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc,
                                new object[] { iconLocation });
                            sct.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static void NotifyShell()
        {
            try { SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero); }
            catch { }
        }

        private void CleanupIconSwap()
        {
            string exe = Application.ExecutablePath;
            try
            {
                string dir = Path.GetDirectoryName(exe);
                string name = Path.GetFileName(exe);
                foreach (string f in Directory.GetFiles(dir, name + ".*"))
                {
                    int dot = f.LastIndexOf('.');
                    if (dot < 0) continue;
                    string ext = f.Substring(dot + 1).ToLowerInvariant();
                    if (ext != "old" && ext != "new" && ext != "restore") continue;
                    try { File.Delete(f); } catch { }
                }
            }
            catch { }
        }

        private void BuildToolbar()
        {
            bar.Dock = DockStyle.Top;
            bar.GripStyle = ToolStripGripStyle.Hidden;
            bar.CanOverflow = false;
            bar.BackColor = P.Bar;
            bar.ForeColor = P.Text;
            bar.Padding = new Padding(14, 8, 14, 8);
            bar.Renderer = new DarkRenderer();
            bar.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            bar.AutoSize = true;

            ConfigureToggle(bBold, "B", new Font("Segoe UI", 10f, FontStyle.Bold), "Bold  (Ctrl+B)");
            bBold.Click += delegate { ToggleStyle(FontStyle.Bold); };

            ConfigureToggle(bItalic, "I", new Font("Segoe UI", 10f, FontStyle.Italic), "Italic  (Ctrl+I)");
            bItalic.Click += delegate { ToggleStyle(FontStyle.Italic); };

            ConfigureToggle(bUnderline, "U", new Font("Segoe UI", 10f, FontStyle.Underline), "Underline  (Ctrl+U)");
            bUnderline.Click += delegate { ToggleStyle(FontStyle.Underline); };

            ConfigureToggle(bStrike, "S", new Font("Segoe UI", 10f, FontStyle.Strikeout), "Strikethrough");
            bStrike.Click += delegate { ToggleStyle(FontStyle.Strikeout); };

            ConfigureGlyphButton(bUndo, ToolGlyph.Undo, "Undo  (Ctrl+Z)");
            bUndo.Click += delegate { UndoEdit(); };
            ConfigureGlyphButton(bRedo, ToolGlyph.Redo, "Redo  (Ctrl+Y)");
            bRedo.Click += delegate { RedoEdit(); };

            sizeDrop = new ContextMenuStrip();
            StyleMenu(sizeDrop);
            string[] sizes = new string[] { "9", "10", "11", "12", "14", "16", "18", "20", "24", "28", "32", "36", "48" };
            foreach (string s in sizes)
            {
                string val = s;
                ToolStripMenuItem mi = new ToolStripMenuItem(val + " pt");
                mi.ForeColor = P.Text;
                mi.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
                mi.Click += delegate { ApplyFontSize(val); };
                sizeDrop.Items.Add(mi);
            }

            bSize.AutoSize = false;
            bSize.Size = new Size(58, 30);
            bSize.Margin = new Padding(4, 0, 4, 0);
            bSize.Text = "12";
            bSize.ToolTipText = "Font size";
            bSize.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
            bSize.ShowDropDownArrow = true;
            bSize.DropDown = sizeDrop;

            ((AlignGlyphButton)bAlignL).Align = HorizontalAlignment.Left;
            bAlignL.ToolTipText = "Align left";
            bAlignL.Click += delegate { SetAlign(HorizontalAlignment.Left); };

            ((AlignGlyphButton)bAlignC).Align = HorizontalAlignment.Center;
            bAlignC.ToolTipText = "Align centre";
            bAlignC.Click += delegate { SetAlign(HorizontalAlignment.Center); };

            ((AlignGlyphButton)bAlignR).Align = HorizontalAlignment.Right;
            bAlignR.ToolTipText = "Align right";
            bAlignR.Click += delegate { SetAlign(HorizontalAlignment.Right); };

            ConfigureGlyphButton(bBullet, ToolGlyph.Bullets, "Bulleted list");
            bBullet.Click += delegate { ToggleBullet(); };

            ConfigureGlyphButton(bIndent, ToolGlyph.Indent, "Increase indent");
            bIndent.Click += delegate { ChangeIndent(24); };
            ConfigureGlyphButton(bOutdent, ToolGlyph.Outdent, "Decrease indent");
            bOutdent.Click += delegate { ChangeIndent(-24); };

            ConfigureGlyphButton(bExport, ToolGlyph.Export, "Export a copy  (Ctrl+E)");
            bExport.Click += delegate { ExportAs(); };

            bColor.AutoSize = false;
            bColor.Size = new Size(42, 30);
            bColor.Margin = new Padding(2, 0, 2, 0);
            bColor.Image = InkIcon(P.Text);
            bColor.ImageAlign = ContentAlignment.MiddleCenter;
            bColor.ToolTipText = "Text colour";
            bColor.ForeColor = P.Text;
            bColor.ShowDropDownArrow = true;
            colorDrop = new ContextMenuStrip();
            StyleMenu(colorDrop);
            FillColors(colorDrop.Items);
            colorDrop.Opening += delegate { UpdateColorChecks(colorDrop.Items); };
            bColor.DropDown = colorDrop;

            bHighlight.AutoSize = false;
            bHighlight.Size = new Size(46, 30);
            bHighlight.Margin = new Padding(2, 0, 2, 0);
            bHighlight.Image = HighlighterIcon(Color.Yellow);
            bHighlight.ImageAlign = ContentAlignment.MiddleCenter;
            bHighlight.ToolTipText = "Highlight";
            bHighlight.ForeColor = P.Text;
            bHighlight.ShowDropDownArrow = true;
            highlightDrop = new ContextMenuStrip();
            StyleMenu(highlightDrop);
            FillHighlights(highlightDrop.Items);
            bHighlight.DropDown = highlightDrop;

            ToolStripButton bClear = new ToolStripButton();
            bClear.AutoSize = false;
            bClear.Size = new Size(74, 30);
            bClear.Margin = new Padding(2, 0, 2, 0);
            bClear.Text = "Clear";
            bClear.ToolTipText = "Clear formatting";
            bClear.ForeColor = P.Muted;
            bClear.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            bClear.Click += delegate { ClearFormatting(); };

            bar.CanOverflow = true;

            bar.Items.Add(bUndo);
            bar.Items.Add(bRedo);
            bar.Items.Add(ToolSeparator());
            bar.Items.Add(bBold);
            bar.Items.Add(bItalic);
            bar.Items.Add(bUnderline);
            bar.Items.Add(bStrike);
            bar.Items.Add(bSize);
            bar.Items.Add(ToolSeparator());
            bar.Items.Add(bAlignL);
            bar.Items.Add(bAlignC);
            bar.Items.Add(bAlignR);
            bar.Items.Add(bBullet);
            bar.Items.Add(bIndent);
            bar.Items.Add(bOutdent);
            bar.Items.Add(ToolSeparator());
            bar.Items.Add(bColor);
            bar.Items.Add(bHighlight);
            bar.Items.Add(ToolSeparator());
            bar.Items.Add(bExport);
            bar.Items.Add(bClear);

            bSettings.ToolTipText = "Settings  (Esc to close)";
            bSettings.Click += delegate { ShowSettings(); };
            bar.Items.Add(bSettings);
        }

        private static ToolStripSeparator ToolSeparator()
        {
            ToolStripSeparator s = new ToolStripSeparator();
            s.Margin = new Padding(8, 6, 8, 6);
            return s;
        }

        private void ConfigureGlyphButton(GlyphButton b, ToolGlyph glyph, string tip)
        {
            b.Glyph = glyph;
            b.AutoSize = false;
            b.Size = new Size(32, 30);
            b.Margin = new Padding(2, 0, 2, 0);
            b.ToolTipText = tip;
            b.CheckOnClick = false;
            b.AutoToolTip = true;
            b.DisplayStyle = ToolStripItemDisplayStyle.None;
        }

        private void UndoEdit()
        {
            if (rtf == null || !rtf.CanUndo) return;
            rtf.Undo();
            MarkDirty();
            UpdateToolbarState();
        }

        private void RedoEdit()
        {
            if (rtf == null || !rtf.CanRedo) return;
            rtf.Redo();
            MarkDirty();
            UpdateToolbarState();
        }

        private void ApplyFontSize(string text)
        {
            if (!HasFormatTarget()) return;

            float size;
            if (!float.TryParse(text, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out size)) return;
            if (size < 6f || size > 96f) size = Math.Max(6f, Math.Min(96f, size));

            InkBox box = (InkBox)rtf;
            ForEachSpan(delegate
            {
                TransformFonts(delegate(Font cur)
                {
                    return new Font(cur.FontFamily, size, cur.Style, GraphicsUnit.Point);
                });
            });

            MarkDirty();
            UpdateToolbarState();
        }

        private void SetAlign(HorizontalAlignment align)
        {
            if (!HasFormatTarget()) return;
            InkBox box = (InkBox)rtf;
            ForEachSpan(delegate { box.SelectionAlignment = align; });
            MarkDirty();
            UpdateToolbarState();
        }

        private void ToggleBullet()
        {
            if (!HasFormatTarget()) return;

            InkBox box = (InkBox)rtf;
            bool allBullets = true;
            List<int[]> spans = SelectionSpans();
            foreach (int[] span in spans)
            {
                int len = Math.Min(span[1], box.TextLength - span[0]);
                if (len <= 0) continue;
                box.Select(span[0], len);
                if (!box.SelectionBullet) { allBullets = false; break; }
            }

            bool turnOn = !allBullets;
            ForEachSpan(delegate
            {
                try { box.SelectionBullet = turnOn; } catch { }
            });

            MarkDirty();
            UpdateToolbarState();
        }

        private void ChangeIndent(int delta)
        {
            if (!HasFormatTarget()) return;
            InkBox box = (InkBox)rtf;
            ForEachSpan(delegate
            {
                int v = box.SelectionIndent + delta;
                box.SelectionIndent = Math.Max(0, Math.Min(720, v));
            });
            MarkDirty();
            UpdateToolbarState();
        }

        private void ConfigureToggle(ToolStripButton b, string text, Font font, string tip)
        {
            b.AutoSize = false;
            b.Size = new Size(34, 30);
            b.Margin = new Padding(2, 0, 2, 0);
            b.Text = text;
            b.Font = font;
            b.ForeColor = P.Text;
            b.ToolTipText = tip;
            b.CheckOnClick = false;
            b.DisplayStyle = ToolStripItemDisplayStyle.Text;
        }

        private void BuildStatus()
        {
            statusPanel.Dock = DockStyle.Bottom;
            statusPanel.Height = 32;
            statusPanel.BackColor = P.Bg;

            statusLeft.Dock = DockStyle.Left;
            statusLeft.Width = 320;
            statusLeft.AutoSize = false;
            statusLeft.TextAlign = ContentAlignment.MiddleLeft;
            statusLeft.Padding = new Padding(20, 0, 0, 0);
            statusLeft.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            statusLeft.ForeColor = P.Muted;
            statusLeft.Text = "Saved";

            statusRight.Dock = DockStyle.Right;
            statusRight.Width = 300;
            statusRight.AutoSize = false;
            statusRight.TextAlign = ContentAlignment.MiddleRight;
            statusRight.Padding = new Padding(0, 0, 20, 0);
            statusRight.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            statusRight.ForeColor = P.Dim;
            statusRight.Text = "";

            statusPanel.Controls.Add(statusLeft);
            statusPanel.Controls.Add(statusRight);
        }

        private void BuildMenus()
        {
            menu = new ContextMenuStrip();
            StyleMenu(menu);

            ToolStripMenuItem miUndo = MenuItem("Undo", "Ctrl+Z");
            miUndo.Click += delegate { UndoEdit(); };
            ToolStripMenuItem miRedo = MenuItem("Redo", "Ctrl+Y");
            miRedo.Click += delegate { RedoEdit(); };

            ToolStripMenuItem miBold = MenuItem("Bold", "Ctrl+B");
            miBold.Click += delegate { ToggleStyle(FontStyle.Bold); };
            ToolStripMenuItem miItalic = MenuItem("Italic", "Ctrl+I");
            miItalic.Click += delegate { ToggleStyle(FontStyle.Italic); };
            ToolStripMenuItem miUnder = MenuItem("Underline", "Ctrl+U");
            miUnder.Click += delegate { ToggleStyle(FontStyle.Underline); };
            ToolStripMenuItem miStrike = MenuItem("Strikethrough", "");
            miStrike.Click += delegate { ToggleStyle(FontStyle.Strikeout); };

            ToolStripMenuItem miWeight = MenuItem("Weight", "");
            miWeight.DropDown = new ContextMenuStrip();
            StyleMenu((ContextMenuStrip)miWeight.DropDown);
            AddWeightItems(((ContextMenuStrip)miWeight.DropDown).Items);

            ToolStripMenuItem miColor = MenuItem("Colour", "");
            miColor.DropDown = new ContextMenuStrip();
            StyleMenu((ContextMenuStrip)miColor.DropDown);
            FillColors(((ContextMenuStrip)miColor.DropDown).Items);

            ToolStripMenuItem miClear = MenuItem("Clear formatting", "");
            miClear.Click += delegate { ClearFormatting(); };

            ToolStripMenuItem miCut = MenuItem("Cut", "Ctrl+X");
            miCut.Click += delegate { if (rtf != null && rtf.SelectionLength > 0) rtf.Cut(); };
            ToolStripMenuItem miCopy = MenuItem("Copy", "Ctrl+C");
            miCopy.Click += delegate { if (rtf != null && rtf.SelectionLength > 0) rtf.Copy(); };
            ToolStripMenuItem miPaste = MenuItem("Paste", "Ctrl+V");
            miPaste.Click += delegate { PastePlainOrRich(); };
            ToolStripMenuItem miAll = MenuItem("Select all", "Ctrl+A");
            miAll.Click += delegate { if (rtf != null) rtf.SelectAll(); };

            ToolStripMenuItem miExport = MenuItem("Export a copy…", "Ctrl+E");
            miExport.Click += delegate { ExportAs(); };

            menu.Items.Add(miUndo);
            menu.Items.Add(miRedo);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miBold);
            menu.Items.Add(miItalic);
            menu.Items.Add(miUnder);
            menu.Items.Add(miStrike);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miWeight);
            menu.Items.Add(miColor);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miClear);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miCut);
            menu.Items.Add(miCopy);
            menu.Items.Add(miPaste);
            menu.Items.Add(miAll);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExport);

            menu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (rtf == null) { e.Cancel = true; return; }
                InkBox box = rtf as InkBox;
                bool hasSel = rtf.SelectionLength > 0;
                bool canFormat = hasSel || (box != null && box.HasExtras);
                miUndo.Enabled = rtf.CanUndo;
                miRedo.Enabled = rtf.CanRedo;
                miBold.Enabled = canFormat;
                miItalic.Enabled = canFormat;
                miUnder.Enabled = canFormat;
                miStrike.Enabled = canFormat;
                miWeight.Enabled = canFormat;
                miColor.Enabled = canFormat;
                miClear.Enabled = canFormat;
                miCut.Enabled = hasSel;
                miCopy.Enabled = hasSel;
                try { miPaste.Enabled = Clipboard.ContainsText() || Clipboard.ContainsData(DataFormats.Rtf); }
                catch { miPaste.Enabled = false; }
                UpdateChecks();
            };
        }

        private ToolStripMenuItem MenuItem(string text, string shortcut)
        {
            ToolStripMenuItem mi = new ToolStripMenuItem(text);
            mi.ForeColor = P.Text;
            mi.ShortcutKeyDisplayString = shortcut;
            mi.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
            return mi;
        }

        private void StyleMenu(ContextMenuStrip m)
        {
            m.BackColor = P.Bar;
            m.ForeColor = P.Text;
            m.Renderer = new DarkRenderer();
            m.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
            m.ShowImageMargin = true;
            m.Padding = new Padding(2, 4, 2, 4);
        }

        private void AddWeightItems(ToolStripItemCollection items)
        {
            string[] names = new string[] { "Thin", "Normal", "Bold" };
            for (int i = 0; i < names.Length; i++)
            {
                int w = i;
                ToolStripMenuItem mi = new ToolStripMenuItem(names[i]);
                mi.Tag = "weight:" + i;
                mi.ForeColor = P.Text;
                mi.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
                mi.Click += delegate { SetWeight(w); };
                items.Add(mi);
            }
        }

        private static Color HighlightTone(Color paint)
        {
            float t = P.Bg.GetBrightness() < 0.5f ? 0.30f : 0.58f;
            return P.Mix(P.Editor, paint, t);
        }

        // A monochrome "A" sitting on a solid highlight bar. The thicker bar is
        // what distinguishes it from the text-colour button.
        private static Image HighlighterIcon(Color paint)
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.Clear(Color.Transparent);

                using (Font f = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                using (SolidBrush br = new SolidBrush(P.Text))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("A", f, br, new RectangleF(0, -3, 16, 11), sf);
                }

                using (GraphicsPath bar = RoundRect(new Rectangle(2, 10, 12, 5), 1.5f))
                using (SolidBrush br = new SolidBrush(P.Text))
                    g.FillPath(br, bar);
            }
            return bmp;
        }

        private void FillHighlights(ToolStripItemCollection items)
        {
            ToolStripMenuItem none = new ToolStripMenuItem("No highlight");
            none.Tag = "none";
            none.ForeColor = P.Text;
            none.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
            none.Click += delegate { ApplyHighlight(Color.Empty); };
            items.Add(none);
            items.Add(new ToolStripSeparator());

            string[] names = new string[] { "Yellow", "Green", "Blue", "Pink", "Orange" };
            Color[] paints = new Color[]
            {
                Color.Yellow, Color.LimeGreen, Color.DodgerBlue, Color.HotPink, Color.DarkOrange
            };

            for (int i = 0; i < names.Length; i++)
            {
                Color c = HighlightTone(paints[i]);
                ToolStripMenuItem mi = new ToolStripMenuItem(names[i], Swatch(c));
                mi.Tag = paints[i];
                mi.ForeColor = P.Text;
                mi.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
                mi.Click += delegate { ApplyHighlight(c); };
                items.Add(mi);
            }
        }

        private void ApplyHighlight(Color c)
        {
            if (!HasFormatTarget()) return;
            InkBox box = (InkBox)rtf;
            Color fill = c == Color.Empty ? P.Editor : c;
            ForEachSpan(delegate { box.SelectionBackColor = fill; });
            MarkDirty();
            UpdateToolbarState();
        }

        private void FillColors(ToolStripItemCollection items)
        {
            for (int i = 0; i < P.Inks.Length; i++)
            {
                int which = i;
                Color c = i == 0 ? P.Text : P.Inks[i];
                ToolStripMenuItem mi = new ToolStripMenuItem(P.InkNames[i], Swatch(c));
                mi.Tag = i == 0 ? (object)"default" : c;
                mi.ForeColor = P.Text;
                mi.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
                mi.Click += delegate { ApplyColor(which == 0 ? P.Text : c); };
                items.Add(mi);
            }
            items.Add(new ToolStripSeparator());
            ToolStripMenuItem custom = new ToolStripMenuItem("Custom…");
            custom.ForeColor = P.Text;
            custom.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
            custom.Click += delegate { PickCustomColor(); };
            items.Add(custom);
        }

        private void UpdateChecks()
        {
            if (rtf == null) return;
            Font f = rtf.SelectionFont;
            bool bold = false, italic = false, under = false, strike = false, thin = false;
            if (f != null)
            {
                bold = (f.Style & FontStyle.Bold) == FontStyle.Bold;
                italic = (f.Style & FontStyle.Italic) == FontStyle.Italic;
                under = (f.Style & FontStyle.Underline) == FontStyle.Underline;
                strike = (f.Style & FontStyle.Strikeout) == FontStyle.Strikeout;
                thin = f.FontFamily.Name.EndsWith(" Light", StringComparison.OrdinalIgnoreCase) && !bold;
            }

            foreach (ToolStripItem it in menu.Items)
            {
                ToolStripMenuItem mi = it as ToolStripMenuItem;
                if (mi == null) continue;
                if (mi.Text == "Bold") mi.Checked = bold;
                else if (mi.Text == "Italic") mi.Checked = italic;
                else if (mi.Text == "Underline") mi.Checked = under;
                else if (mi.Text == "Strikethrough") mi.Checked = strike;
                else if (mi.Text == "Weight" && mi.DropDown != null)
                {
                    foreach (ToolStripItem w in mi.DropDown.Items)
                    {
                        ToolStripMenuItem wm = w as ToolStripMenuItem;
                        if (wm == null) continue;
                        string tag = wm.Tag as string;
                        if (tag == "weight:0") wm.Checked = thin;
                        else if (tag == "weight:1") wm.Checked = !bold && !thin;
                        else if (tag == "weight:2") wm.Checked = bold;
                    }
                }
                else if (mi.Text == "Colour" && mi.DropDown != null)
                {
                    UpdateColorChecks(mi.DropDown.Items);
                }
            }
        }

        private void UpdateColorChecks(ToolStripItemCollection items)
        {
            if (rtf == null) return;
            Color cur = rtf.SelectionColor;
            foreach (ToolStripItem it in items)
            {
                ToolStripMenuItem mi = it as ToolStripMenuItem;
                if (mi == null) continue;

                if (mi.Tag is Color)
                {
                    Color c = (Color)mi.Tag;
                    mi.Checked = c.ToArgb() == cur.ToArgb();
                }
                else if ((mi.Tag as string) == "default")
                {
                    mi.Checked = P.Text.ToArgb() == cur.ToArgb();
                }
            }
        }

        private void UpdateToolbarState()
        {
            Font f = rtf == null ? null : rtf.SelectionFont;
            bBold.Checked = f != null && (f.Style & FontStyle.Bold) == FontStyle.Bold;
            bItalic.Checked = f != null && (f.Style & FontStyle.Italic) == FontStyle.Italic;
            bUnderline.Checked = f != null && (f.Style & FontStyle.Underline) == FontStyle.Underline;
            bStrike.Checked = f != null && (f.Style & FontStyle.Strikeout) == FontStyle.Strikeout;
            bColor.Image = InkIcon(rtf == null ? P.Text : rtf.SelectionColor);

            if (rtf == null) return;

            bUndo.Enabled = rtf.CanUndo;
            bRedo.Enabled = rtf.CanRedo;

            float size = f != null ? f.Size : 12f;
            bSize.Text = ((int)Math.Round(size)).ToString();

            bAlignL.Checked = rtf.SelectionAlignment == HorizontalAlignment.Left;
            bAlignC.Checked = rtf.SelectionAlignment == HorizontalAlignment.Center;
            bAlignR.Checked = rtf.SelectionAlignment == HorizontalAlignment.Right;
            bBullet.Checked = rtf.SelectionBullet;
            bIndent.Enabled = rtf.SelectionIndent < 720;
            bOutdent.Enabled = rtf.SelectionIndent > 0;
        }

        // ---------- documents & tabs ----------

        // Called before the window is shown, for "open with Inkwell" launches.
        public void OpenPathLater(string path)
        {
            pendingOpen = path;
        }

        private void StartOpenListener()
        {
            if (openListenerStarted) return;
            openListenerStarted = true;

            Thread t = new Thread(delegate()
            {
                string name = "Inkwell.Open." + Environment.UserName;

                while (true)
                {
                    try
                    {
                        using (NamedPipeServerStream srv = new NamedPipeServerStream(
                            name, PipeDirection.In, 1))
                        {
                            srv.WaitForConnection();

                            string line;
                            using (StreamReader r = new StreamReader(srv))
                                line = r.ReadLine();

                            if (string.IsNullOrEmpty(line)) continue;

                            string message = line;
                            BeginInvoke((Action)delegate
                            {
                                if (message == "__show__") ShowSelf();
                                else OpenExternal(message);
                            });
                        }
                    }
                    catch
                    {
                        Thread.Sleep(800);
                    }
                }
            });

            t.IsBackground = true;
            t.Name = "Inkwell open listener";
            t.Start();
        }

        private void ShowSelf()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
            BringToFront();
        }

        internal void OpenExternal(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                Doc d = CreateDoc(NewId());
                ApplyInkDefaults(d.Box);
                LoadContent(d.Box, path);
                UpdateTitle(d);
                Activate(d);
                d.Box.Focus();
                SaveDoc(d);
                SaveSession();
            }
            catch (Exception ex)
            {
                setStatus.Text = "Could not open that file: " + ex.Message;
            }
        }

        private static string NewId()
        {
            return DateTime.UtcNow.Ticks.ToString("x") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        private Doc CreateDoc(string id)
        {
            Doc d = new Doc();
            d.Id = id;
            d.FilePath = Path.Combine(docsDir, id + ".rtf");

            InkBox box = new InkBox();
            box.Dock = DockStyle.Fill;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = P.Editor;
            box.ForeColor = P.Text;
            box.Font = new Font("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Point);
            box.WordWrap = true;
            box.ScrollBars = RichTextBoxScrollBars.Vertical;
            box.AcceptsTab = true;
            box.DetectUrls = false;
            box.HideSelection = false;
            box.ShortcutsEnabled = true;
            box.Visible = false;
            box.Tag = d;
            box.TextChanged += BoxTextChanged;
            box.SelectionChanged += BoxSelectionChanged;
            box.MouseDown += BoxMouseDown;
            box.ExtrasChanged += BoxExtrasChanged;
            box.ContextMenuStrip = menu;
            box.HandleCreated += delegate { ApplyBoxTheme(box); };

            d.Box = box;
            docs.Add(d);
            editorHost.Controls.Add(box);
            if (!loading) EnableFileDrop(box);
            if (box.IsHandleCreated) ApplyBoxTheme(box);

            tabs.Titles.Add(d.Title);
            tabs.Invalidate();
            return d;
        }

        private static void ApplyBoxTheme(RichTextBox box)
        {
            try { SetWindowTheme(box.Handle, "DarkMode_Explorer", null); }
            catch { }
        }

        private void BoxTextChanged(object sender, EventArgs e)
        {
            if (loading) return;

            InkBox box = sender as InkBox;
            if (box != null && !updatingState) box.ClearExtras();

            Doc d = (Doc)((RichTextBox)sender).Tag;
            d.Dirty = true;
            UpdateTitle(d);
            if (d == active)
            {
                UpdateCounts();
                UpdateHint();
                MarkDirty();
            }
        }

        private void BoxSelectionChanged(object sender, EventArgs e)
        {
            if (updatingState || active == null) return;
            if (sender != active.Box) return;
            UpdateToolbarState();
        }

        private void BoxExtrasChanged(object sender, EventArgs e)
        {
            if (active == null || sender != active.Box) return;
            UpdateCounts();
        }

        private void BoxMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                RichTextBox box = (RichTextBox)sender;
                Doc d = (Doc)box.Tag;
                if (d != active) Activate(d);
                box.Focus();
            }
        }

        private void Activate(Doc d)
        {
            if (d == null) return;

            tabs.SettingsActive = false;
            settingsPanel.Visible = false;
            bar.Visible = true;

            if (active != null && active != d) active.Box.Visible = false;

            active = d;
            d.Box.Visible = true;
            d.Box.BringToFront();
            hint.BringToFront();

            int index = docs.IndexOf(d);
            if (index >= 0)
            {
                tabs.Selected = index;
                tabs.Invalidate();
            }

            Text = "Inkwell — " + d.Title;
            statusLeft.Text = d.Dirty ? "Editing…" : "Saved";
            statusLeft.ForeColor = d.Dirty ? P.Accent : P.Muted;

            UpdateToolbarState();
            UpdateCounts();
            UpdateHint();
            d.Box.Focus();
        }

        private void NewDoc()
        {
            Doc d = CreateDoc(NewId());
            ApplyInkDefaults(d.Box);
            UpdateTitle(d);
            Activate(d);
            d.Box.Focus();
            SaveSession();
            SaveDoc(d);
        }

        private void CloseDoc(int index)
        {
            if (index < 0 || index >= docs.Count) return;
            Doc d = docs[index];

            if (d.Dirty) SaveDoc(d);
            docs.RemoveAt(index);
            tabs.Titles.RemoveAt(index);
            editorHost.Controls.Remove(d.Box);
            d.Box.Dispose();

            try { File.Delete(d.FilePath); } catch { }

            if (docs.Count == 0)
            {
                Doc nd = CreateDoc(NewId());
                ApplyInkDefaults(nd.Box);
                UpdateTitle(nd);
                Activate(nd);
                SaveDoc(nd);
            }
            else
            {
                Activate(docs[Math.Min(index, docs.Count - 1)]);
            }

            SaveSession();
            tabs.Invalidate();
        }

        private void CycleTab(int delta)
        {
            if (docs.Count < 2) return;
            int index = docs.IndexOf(active);
            int next = ((index + delta) % docs.Count + docs.Count) % docs.Count;
            Activate(docs[next]);
        }

        private void UpdateTitle(Doc d)
        {
            string title = TitleFrom(d.Box);
            if (title != d.Title)
            {
                d.Title = title;
                int i = docs.IndexOf(d);
                if (i >= 0 && i < tabs.Titles.Count) tabs.Titles[i] = title;
                tabs.Invalidate();
                if (d == active) Text = "Inkwell — " + title;
            }
        }

        private static string TitleFrom(RichTextBox box)
        {
            string text = box.Text;
            int i = 0;
            while (i < text.Length)
            {
                int j = text.IndexOf('\n', i);
                string line = j < 0 ? text.Substring(i) : text.Substring(i, j - i);
                line = line.Replace("\r", "").Trim();
                if (line.Length > 0)
                {
                    line = Regex.Replace(line, @"\s+", " ");
                    if (line.Length > 40) line = line.Substring(0, 40).TrimEnd() + "…";
                    return line;
                }
                if (j < 0) break;
                i = j + 1;
            }
            return "Untitled";
        }

        // ---------- persistence ----------

        private void LoadSession()
        {
            List<string> ids = new List<string>();
            int activeIndex = 0;

            try
            {
                if (File.Exists(sessionPath))
                {
                    foreach (string raw in File.ReadAllLines(sessionPath))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0) continue;
                        if (line.StartsWith("active="))
                        {
                            int parsed;
                            if (int.TryParse(line.Substring(7), out parsed)) activeIndex = parsed;
                        }
                        else ids.Add(line);
                    }
                }
            }
            catch { }

            // migrate a document from the single-tab version
            string legacy = Path.Combine(dataDir, "document.rtf");
            if (ids.Count == 0 && File.Exists(legacy))
            {
                try
                {
                    string id = NewId();
                    File.Move(legacy, Path.Combine(docsDir, id + ".rtf"));
                    ids.Add(id);
                }
                catch { }
            }

            foreach (string id in ids)
            {
                Doc d = CreateDoc(id);
                if (File.Exists(d.FilePath))
                {
                    LoadInto(d);
                }
                else
                {
                    ApplyInkDefaults(d.Box);
                    UpdateTitle(d);
                    d.Dirty = true;
                }
            }

            if (docs.Count == 0)
            {
                Doc d = CreateDoc(NewId());
                ApplyInkDefaults(d.Box);
                UpdateTitle(d);
                Activate(d);
                SaveSession();
                SaveDoc(d);
                return;
            }

            if (activeIndex < 0 || activeIndex >= docs.Count) activeIndex = 0;
            Activate(docs[activeIndex]);
        }

        private void LoadInto(Doc d)
        {
            try
            {
                d.Box.LoadFile(d.FilePath, RichTextBoxStreamType.RichText);
                PositionAfterLoad(d.Box);
                d.Box.SelectionColor = P.Text;
            }
            catch { }

            if (d.Box.TextLength == 0) ApplyInkDefaults(d.Box);
            d.Dirty = false;
            UpdateTitle(d);
        }

        private void ApplyInkDefaults(RichTextBox box)
        {
            updatingState = true;
            try
            {
                box.SelectAll();
                box.SelectionFont = new Font("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Point);
                box.SelectionColor = P.Text;
                box.SelectionStart = box.TextLength;
                box.SelectionLength = 0;
            }
            finally { updatingState = false; }
        }

        private void SaveAll(bool quiet)
        {
            foreach (Doc d in docs)
                if (d.Dirty) SaveDoc(d);
            SaveSession();

            if (!quiet && active != null)
            {
                statusLeft.Text = "Saved  " + DateTime.Now.ToString("HH:mm");
                statusLeft.ForeColor = P.Muted;
            }
        }

        private void SaveDoc(Doc d)
        {
            try
            {
                string tmp = d.FilePath + ".tmp";
                d.Box.SaveFile(tmp, RichTextBoxStreamType.RichText);
                if (File.Exists(d.FilePath))
                {
                    try { File.Replace(tmp, d.FilePath, null, true); }
                    catch
                    {
                        File.Delete(d.FilePath);
                        File.Move(tmp, d.FilePath);
                    }
                }
                else File.Move(tmp, d.FilePath);

                d.Dirty = false;
            }
            catch
            {
                if (d == active)
                {
                    statusLeft.Text = "Autosave failed";
                    statusLeft.ForeColor = Color.FromArgb(255, 120, 120);
                }
            }
        }

        private void SaveSession()
        {
            try
            {
                List<string> lines = new List<string>();
                lines.Add("active=" + Math.Max(0, docs.IndexOf(active)));
                foreach (Doc d in docs) lines.Add(d.Id);
                File.WriteAllLines(sessionPath, lines.ToArray());
            }
            catch { }
        }

        private void LoadBounds()
        {
            try
            {
                if (!File.Exists(boundsPath)) return;
                string[] parts = File.ReadAllText(boundsPath).Split('|');
                if (parts.Length < 5) return;
                int x = int.Parse(parts[0]);
                int y = int.Parse(parts[1]);
                int w = int.Parse(parts[2]);
                int h = int.Parse(parts[3]);
                bool max = parts[4].Trim() == "1";

                Rectangle r = new Rectangle(x, y, w, h);
                bool visible = false;
                foreach (Screen s in Screen.AllScreens)
                    if (s.WorkingArea.IntersectsWith(r)) { visible = true; break; }
                if (!visible) return;

                StartPosition = FormStartPosition.Manual;
                Bounds = r;
                if (max) WindowState = FormWindowState.Maximized;
            }
            catch { }
        }

        private void SaveBounds()
        {
            try
            {
                Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                string max = WindowState == FormWindowState.Maximized ? "1" : "0";
                File.WriteAllText(boundsPath, r.X + "|" + r.Y + "|" + r.Width + "|" + r.Height + "|" + max);
            }
            catch { }
        }

        // ---------- editing ----------

        private void FormKeyDown(object sender, KeyEventArgs e)
        {
            if (tabs.SettingsActive && e.KeyCode == Keys.Escape && !e.Control && !e.Alt)
            {
                if (active != null) Activate(active);
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            InkBox box = rtf as InkBox;
            if (box != null && box.HasExtras && !e.Control && !e.Alt)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    box.ClearExtras();
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    return;
                }
            }

            if (e.Control && !e.Alt)
            {
                if (e.KeyCode == Keys.A && box != null) box.ClearExtras();
                if (e.KeyCode == Keys.T && !e.Shift) { NewDoc(); e.SuppressKeyPress = true; e.Handled = true; return; }
                if (e.KeyCode == Keys.W) { CloseDoc(docs.IndexOf(active)); e.SuppressKeyPress = true; e.Handled = true; return; }
                if (e.KeyCode == Keys.E && !e.Shift) { ExportAs(); e.SuppressKeyPress = true; e.Handled = true; return; }
                if (e.KeyCode == Keys.Tab)
                {
                    CycleTab(e.Shift ? -1 : 1);
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    return;
                }
                if (e.Shift) return;
                if (e.KeyCode == Keys.B) { ToggleStyle(FontStyle.Bold); e.SuppressKeyPress = true; e.Handled = true; }
                else if (e.KeyCode == Keys.I) { ToggleStyle(FontStyle.Italic); e.SuppressKeyPress = true; e.Handled = true; }
                else if (e.KeyCode == Keys.U) { ToggleStyle(FontStyle.Underline); e.SuppressKeyPress = true; e.Handled = true; }
                else if (e.KeyCode == Keys.S) { SaveAll(true); e.SuppressKeyPress = true; e.Handled = true; }
            }
        }

        private void PastePlainOrRich()
        {
            if (rtf == null) return;
            try
            {
                if (Clipboard.ContainsData(DataFormats.Rtf)) rtf.Paste();
                else if (Clipboard.ContainsText()) rtf.Paste(DataFormats.GetFormat(DataFormats.UnicodeText));
            }
            catch { }
        }

        private bool HasFormatTarget()
        {
            if (rtf == null) return false;
            InkBox box = rtf as InkBox;
            return rtf.SelectionLength > 0 || (box != null && box.HasExtras);
        }

        private List<int[]> SelectionSpans()
        {
            List<int[]> list = new List<int[]>();
            InkBox box = rtf as InkBox;
            if (box == null) return list;

            if (box.SelectionLength > 0)
                list.Add(new int[] { box.SelectionStart, box.SelectionLength });
            foreach (InkBox.Span s in box.ExtraSpans)
                list.Add(new int[] { s.Start, s.Length });

            if (list.Count < 2) return list;

            list.Sort(delegate(int[] a, int[] b) { return a[0].CompareTo(b[0]); });

            List<int[]> merged = new List<int[]>();
            int[] cur = list[0];
            for (int i = 1; i < list.Count; i++)
            {
                int[] next = list[i];
                if (next[0] <= cur[0] + cur[1])
                {
                    int end = Math.Max(cur[0] + cur[1], next[0] + next[1]);
                    cur = new int[] { cur[0], end - cur[0] };
                }
                else
                {
                    merged.Add(cur);
                    cur = next;
                }
            }
            merged.Add(cur);
            return merged;
        }

        // Run a formatting operation over every selected span (the normal
        // selection plus any Ctrl+clicked characters), then put the caret back.
        private void ForEachSpan(Action body)
        {
            InkBox box = rtf as InkBox;
            if (box == null) return;

            List<int[]> spans = SelectionSpans();
            if (spans.Count == 0) return;

            int ss = box.SelectionStart;
            int sl = box.SelectionLength;
            bool prev = updatingState;
            updatingState = true;
            SendMessage(box.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                foreach (int[] span in spans)
                {
                    int len = Math.Min(span[1], box.TextLength - span[0]);
                    if (len <= 0) continue;
                    box.Select(span[0], len);
                    body();
                }
            }
            finally
            {
                box.Select(ss, sl);
                SendMessage(box.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                box.Invalidate();
                updatingState = prev;
            }
        }

        private void ToggleStyle(FontStyle style)
        {
            if (!HasFormatTarget()) return;
            Font f = rtf.SelectionFont;
            bool has = false;
            if (f != null) has = (f.Style & style) == style;
            bool add = !has;

            ForEachSpan(delegate
            {
                TransformFonts(delegate(Font cur)
                {
                    FontStyle s = add ? (cur.Style | style) : (cur.Style & ~style);
                    return new Font(cur.FontFamily, cur.Size, s, cur.Unit);
                });
            });

            MarkDirty();
            UpdateToolbarState();
        }

        private void SetWeight(int weight)
        {
            if (!HasFormatTarget()) return;

            ForEachSpan(delegate
            {
                TransformFonts(delegate(Font cur)
                {
                    string fam = cur.FontFamily.Name;
                    string baseFam = fam;
                    if (baseFam.EndsWith(" Light", StringComparison.OrdinalIgnoreCase))
                        baseFam = baseFam.Substring(0, baseFam.Length - 6);

                    FontStyle st = cur.Style;
                    if (weight == 2) st = st | FontStyle.Bold;
                    else st = st & ~FontStyle.Bold;

                    if (weight == 0 && hasLight && string.Equals(baseFam, "Segoe UI", StringComparison.OrdinalIgnoreCase))
                        return new Font("Segoe UI Light", cur.Size, st, cur.Unit);

                    try { return new Font(baseFam, cur.Size, st, cur.Unit); }
                    catch { return new Font("Segoe UI", cur.Size, st, cur.Unit); }
                });
            });

            MarkDirty();
            UpdateToolbarState();
        }

        private void ApplyColor(Color c)
        {
            if (!HasFormatTarget()) return;
            InkBox box = (InkBox)rtf;
            ForEachSpan(delegate { box.SelectionColor = c; });
            bColor.Image = InkIcon(c);
            MarkDirty();
        }

        private void PickCustomColor()
        {
            if (!HasFormatTarget()) return;
            using (ColorPickerDialog dlg = new ColorPickerDialog(rtf.SelectionColor, "Text colour"))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) ApplyColor(dlg.Result);
            }
        }

        private void ClearFormatting()
        {
            if (!HasFormatTarget()) return;
            InkBox box = (InkBox)rtf;
            ForEachSpan(delegate
            {
                TransformFonts(delegate(Font cur)
                {
                    return new Font("Segoe UI", rtf.Font.Size, FontStyle.Regular, GraphicsUnit.Point);
                });
                box.SelectionColor = P.Text;
            });
            bColor.Image = InkIcon(P.Text);
            MarkDirty();
            UpdateToolbarState();
        }

        // ---------- exporting ----------

        private void ExportAs()
        {
            if (active == null) return;

            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Export a copy";
                dlg.FileName = SafeName(active.Title);
                dlg.Filter =
                    "Inkwell document (*.inkwell)|*.inkwell|" +
                    "Rich Text (*.rtf)|*.rtf|" +
                    "Web page (*.html)|*.html|" +
                    "Plain text (*.txt)|*.txt|" +
                    "Markdown (*.md)|*.md";
                dlg.FilterIndex = 1;
                dlg.AddExtension = true;
                dlg.OverwritePrompt = true;
                dlg.RestoreDirectory = true;

                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                    UTF8Encoding utf8 = new UTF8Encoding(false);

                    if (ext == ".rtf" || ext == ".inkwell")
                    {
                        active.Box.SaveFile(dlg.FileName, RichTextBoxStreamType.RichText);
                    }
                    else if (ext == ".html" || ext == ".htm")
                    {
                        File.WriteAllText(dlg.FileName, BuildHtml(active.Box, active.Title), utf8);
                    }
                    else if (ext == ".md" || ext == ".markdown")
                    {
                        File.WriteAllText(dlg.FileName, BuildMarkdown(active.Box), utf8);
                    }
                    else
                    {
                        string plain = active.Box.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
                        File.WriteAllText(dlg.FileName, plain, utf8);
                    }

                    statusLeft.Text = "Exported  " + Path.GetFileName(dlg.FileName);
                    statusLeft.ForeColor = P.Muted;
                }
                catch (Exception ex)
                {
                    statusLeft.Text = "Export failed: " + ex.Message;
                    statusLeft.ForeColor = Color.FromArgb(255, 120, 120);
                }
            }
        }

        private static string SafeName(string title)
        {
            if (string.IsNullOrEmpty(title)) return "Untitled";
            StringBuilder sb = new StringBuilder();
            char[] bad = Path.GetInvalidFileNameChars();
            foreach (char ch in title)
            {
                bool ok = true;
                foreach (char b in bad) if (ch == b) { ok = false; break; }
                sb.Append(ok ? ch : ' ');
            }
            string name = sb.ToString().Trim().TrimEnd('.');
            if (name.Length == 0) name = "Untitled";
            if (name.Length > 60) name = name.Substring(0, 60).TrimEnd();
            return name;
        }

        private string BuildHtml(RichTextBox box, string title)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!doctype html>");
            sb.AppendLine("<html><head><meta charset=\"utf-8\">");
            sb.Append("<title>").Append(HtmlEscape(title)).AppendLine("</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("  body { background: #" + P.Hex(P.Bg) + "; color: #" + P.Hex(P.Text) + ";");
            sb.AppendLine("    font-family: 'Segoe UI', system-ui, sans-serif; font-size: 12pt;");
            sb.AppendLine("    line-height: 1.5; max-width: 900px; margin: 0 auto; padding: 48px 32px; }");
            sb.AppendLine("  .line { white-space: pre-wrap; min-height: 1.5em; }");
            sb.AppendLine("  .bullet { display: inline-block; width: 1.2em; opacity: .65; }");
            sb.AppendLine("</style></head><body>");

            AppendHtmlLines(sb, box);
            sb.AppendLine("</body></html>");
            return sb.ToString();
        }

        private void AppendHtmlLines(StringBuilder sb, RichTextBox box)
        {
            string text = box.Text;
            int start = 0;
            int saveStart = box.SelectionStart;
            int saveLen = box.SelectionLength;
            bool prev = updatingState;

            updatingState = true;
            SendMessage(box.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                while (true)
                {
                    int nl = text.IndexOf('\n', start);
                    int end = nl < 0 ? text.Length : nl;
                    int contentEnd = end;
                    if (contentEnd > start && text[contentEnd - 1] == '\r') contentEnd--;

                    if (text.Length > 0)
                        box.Select(Math.Min(start, text.Length - 1), 0);

                    string style = "text-align:" + AlignCss(box.SelectionAlignment) + ";";
                    int indent = box.SelectionIndent;
                    int right = box.SelectionRightIndent;
                    bool bullet = box.SelectionBullet;
                    if (indent > 0) style += " margin-left:" + indent + "px;";
                    if (right > 0) style += " margin-right:" + right + "px;";
                    if (bullet) style += " padding-left:18px;";

                    sb.Append("<div class=\"line\" style=\"").Append(style).Append("\">");
                    if (contentEnd <= start)
                    {
                        sb.Append("&nbsp;");
                    }
                    else
                    {
                        if (bullet) sb.Append("<span class=\"bullet\">•</span>");
                        AppendHtmlRuns(sb, box, text, start, contentEnd);
                    }
                    sb.AppendLine("</div>");

                    if (nl < 0) break;
                    start = nl + 1;
                }
            }
            finally
            {
                box.Select(saveStart, Math.Min(saveLen, Math.Max(0, box.TextLength - saveStart)));
                SendMessage(box.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                box.Invalidate();
                updatingState = prev;
            }
        }

        private void AppendHtmlRuns(StringBuilder sb, RichTextBox box, string text, int start, int end)
        {
            int i = start;
            while (i < end)
            {
                box.Select(i, 1);
                Font f = box.SelectionFont;
                Color fg = box.SelectionColor;
                Color bg = box.SelectionBackColor;

                int j = i + 1;
                while (j < end)
                {
                    box.Select(j, 1);
                    if (!SameRun(f, fg, bg, box.SelectionFont, box.SelectionColor, box.SelectionBackColor))
                        break;
                    j++;
                }

                string css = HtmlRunCss(box, f, fg, bg);
                string chunk = HtmlEscape(text.Substring(i, j - i));
                if (css.Length == 0) sb.Append(chunk);
                else sb.Append("<span style=\"").Append(css).Append("\">").Append(chunk).Append("</span>");

                i = j;
            }
        }

        private static bool SameRun(Font a, Color af, Color ab, Font b, Color bf, Color bb)
        {
            if (a == null || b == null) return a == b;
            return string.Equals(a.FontFamily.Name, b.FontFamily.Name, StringComparison.OrdinalIgnoreCase)
                && Math.Abs(a.Size - b.Size) < 0.05f
                && a.Style == b.Style
                && af.ToArgb() == bf.ToArgb()
                && ab.ToArgb() == bb.ToArgb();
        }

        private static string HtmlRunCss(RichTextBox box, Font f, Color fg, Color bg)
        {
            StringBuilder css = new StringBuilder();

            if (f != null)
            {
                if (!string.Equals(f.FontFamily.Name, "Segoe UI", StringComparison.OrdinalIgnoreCase))
                {
                    css.Append("font-family:'")
                        .Append(f.FontFamily.Name.Replace("'", "\\'"))
                        .Append("';");
                }

                if (Math.Abs(f.Size - 12f) > 0.1f)
                {
                    css.Append("font-size:")
                        .Append(f.Size.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture))
                        .Append("pt;");
                }

                if ((f.Style & FontStyle.Bold) == FontStyle.Bold) css.Append("font-weight:600;");
                if ((f.Style & FontStyle.Italic) == FontStyle.Italic) css.Append("font-style:italic;");

                string deco = "";
                if ((f.Style & FontStyle.Underline) == FontStyle.Underline) deco += "underline ";
                if ((f.Style & FontStyle.Strikeout) == FontStyle.Strikeout) deco += "line-through ";
                if (deco.Length > 0) css.Append("text-decoration:").Append(deco.Trim()).Append(';');
            }

            if (fg.A != 0 && fg.ToArgb() != P.Text.ToArgb())
                css.Append("color:#").Append(P.Hex(fg)).Append(';');

            if (bg.A != 0 && bg.ToArgb() != box.BackColor.ToArgb())
                css.Append("background-color:#").Append(P.Hex(bg)).Append(';');

            return css.ToString();
        }

        private string BuildMarkdown(RichTextBox box)
        {
            StringBuilder sb = new StringBuilder();
            string text = box.Text;
            int start = 0;
            int saveStart = box.SelectionStart;
            int saveLen = box.SelectionLength;
            bool prev = updatingState;

            updatingState = true;
            SendMessage(box.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                while (true)
                {
                    int nl = text.IndexOf('\n', start);
                    int end = nl < 0 ? text.Length : nl;
                    int contentEnd = end;
                    if (contentEnd > start && text[contentEnd - 1] == '\r') contentEnd--;

                    if (text.Length > 0)
                        box.Select(Math.Min(start, text.Length - 1), 0);

                    bool bullet = box.SelectionBullet;
                    if (bullet) sb.Append("- ");
                    if (contentEnd > start) AppendMarkdownRuns(sb, box, text, start, contentEnd);
                    sb.AppendLine("  ");

                    if (nl < 0) break;
                    start = nl + 1;
                }
            }
            finally
            {
                box.Select(saveStart, Math.Min(saveLen, Math.Max(0, box.TextLength - saveStart)));
                SendMessage(box.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                box.Invalidate();
                updatingState = prev;
            }

            return sb.ToString();
        }

        private void AppendMarkdownRuns(StringBuilder sb, RichTextBox box, string text, int start, int end)
        {
            int i = start;
            while (i < end)
            {
                box.Select(i, 1);
                Font f = box.SelectionFont;
                Color fg = box.SelectionColor;
                Color bg = box.SelectionBackColor;

                int j = i + 1;
                while (j < end)
                {
                    box.Select(j, 1);
                    if (!SameRun(f, fg, bg, box.SelectionFont, box.SelectionColor, box.SelectionBackColor))
                        break;
                    j++;
                }

                List<string> opens = new List<string>();
                List<string> closes = new List<string>();

                if (fg.A != 0 && fg.ToArgb() != P.Text.ToArgb())
                {
                    opens.Add("<span style=\"color:#" + P.Hex(fg) + "\">");
                    closes.Insert(0, "</span>");
                }
                if (bg.A != 0 && bg.ToArgb() != box.BackColor.ToArgb())
                {
                    opens.Add("<mark style=\"background-color:#" + P.Hex(bg) + "\">");
                    closes.Insert(0, "</mark>");
                }

                if (f != null)
                {
                    if ((f.Style & FontStyle.Bold) == FontStyle.Bold)
                    {
                        opens.Add("**");
                        closes.Insert(0, "**");
                    }
                    if ((f.Style & FontStyle.Italic) == FontStyle.Italic)
                    {
                        opens.Add("*");
                        closes.Insert(0, "*");
                    }
                    if ((f.Style & FontStyle.Underline) == FontStyle.Underline)
                    {
                        opens.Add("<u>");
                        closes.Insert(0, "</u>");
                    }
                    if ((f.Style & FontStyle.Strikeout) == FontStyle.Strikeout)
                    {
                        opens.Add("~~");
                        closes.Insert(0, "~~");
                    }
                }

                foreach (string s in opens) sb.Append(s);
                sb.Append(MarkdownEscape(text.Substring(i, j - i)));
                foreach (string s in closes) sb.Append(s);

                i = j;
            }
        }

        private static string AlignCss(HorizontalAlignment a)
        {
            if (a == HorizontalAlignment.Center) return "center";
            if (a == HorizontalAlignment.Right) return "right";
            return "left";
        }

        private static string HtmlEscape(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private static string MarkdownEscape(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char ch in s)
            {
                if (ch == '\\' || ch == '*' || ch == '_' || ch == '`' || ch == '[' || ch == ']')
                    sb.Append('\\');
                else if (ch == '<') { sb.Append("&lt;"); continue; }
                else if (ch == '>') { sb.Append("&gt;"); continue; }
                sb.Append(ch);
            }
            return sb.ToString();
        }

        private void TransformFonts(Func<Font, Font> transform)
        {
            int start = rtf.SelectionStart;
            int len = rtf.SelectionLength;
            if (len <= 0) return;

            bool prev = updatingState;
            updatingState = true;
            try
            {
                if (len > 20000)
                {
                    Font cur = rtf.SelectionFont;
                    Font nf;
                    if (cur == null) nf = transform(rtf.Font);
                    else { nf = transform(cur); cur.Dispose(); }
                    rtf.SelectionFont = nf;
                    nf.Dispose();
                    rtf.Select(start, len);
                    return;
                }

                int pos = start;
                int end = start + len;
                while (pos < end)
                {
                    Font cur = CharFont(pos);
                    if (cur == null) { pos++; continue; }

                    int runEnd = pos + 1;
                    while (runEnd < end)
                    {
                        Font nxt = CharFont(runEnd);
                        bool same = nxt != null && SameFont(cur, nxt);
                        if (nxt != null) nxt.Dispose();
                        if (!same) break;
                        runEnd++;
                    }

                    rtf.Select(pos, runEnd - pos);
                    Font nf = transform(cur);
                    rtf.SelectionFont = nf;
                    nf.Dispose();
                    cur.Dispose();
                    pos = runEnd;
                }

                rtf.Select(start, len);
            }
            finally
            {
                updatingState = prev;
            }
        }

        private Font CharFont(int index)
        {
            rtf.Select(index, 1);
            return rtf.SelectionFont;
        }

        private static bool SameFont(Font a, Font b)
        {
            return string.Equals(a.FontFamily.Name, b.FontFamily.Name, StringComparison.OrdinalIgnoreCase)
                && a.Size == b.Size
                && a.Style == b.Style
                && a.Unit == b.Unit;
        }

        private void MarkDirty()
        {
            if (active != null) active.Dirty = true;
            statusLeft.Text = "Editing…";
            statusLeft.ForeColor = P.Accent;
            saveTimer.Stop();
            saveTimer.Start();
        }

        private void UpdateHint()
        {
            hint.Visible = rtf != null && rtf.TextLength == 0;

            if (rtf != null)
            {
                InkBox box = rtf as InkBox;
                int gutter = box == null ? 0 : box.GutterWidth;
                hint.Location = new Point(rtf.Left + gutter + 2, rtf.Top + 1);
            }
        }

        private void UpdateCounts()
        {
            if (rtf == null) { statusRight.Text = ""; return; }
            string t = rtf.Text;
            int words = t.Length == 0 ? 0 : Regex.Matches(t, @"[^\s]+").Count;

            InkBox box = rtf as InkBox;
            string picked = "";
            if (box != null && box.HasExtras)
            {
                int n = box.ExtraCharCount;
                picked = n + (n == 1 ? " character picked  ·  " : " characters picked  ·  ");
            }

            statusRight.Text = picked
                + words.ToString("N0") + (words == 1 ? " word" : " words")
                + "  ·  " + t.Length.ToString("N0") + " characters";
        }

        // Toolbar text-colour icon: a plain letter A with the current colour
        // as a clean underline. The letter itself stays monochrome.
        private static Image InkIcon(Color c)
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.Clear(Color.Transparent);

                using (Font f = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                using (SolidBrush br = new SolidBrush(P.Text))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("A", f, br, new RectangleF(0, -2, 16, 12), sf);
                }

                using (Pen bar = new Pen(P.Text, 2.2f))
                {
                    bar.StartCap = LineCap.Round;
                    bar.EndCap = LineCap.Round;
                    g.DrawLine(bar, 3, 14, 13, 14);
                }
            }
            return bmp;
        }

        private static Image Swatch(Color c)
        {
            Bitmap bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (GraphicsPath p = RoundRect(new Rectangle(1, 1, 13, 13), 4f))
                {
                    using (SolidBrush br = new SolidBrush(c)) g.FillPath(br, p);
                    using (Pen pen = new Pen(Color.FromArgb(80, 255, 255, 255))) g.DrawPath(pen, p);
                }
            }
            return bmp;
        }

        private static GraphicsPath RoundRect(Rectangle r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(r.X, r.Y, d, d, 180f, 90f);
            path.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            path.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDarkChrome();
        }

        private void ApplyDarkChrome()
        {
            try
            {
                int on = P.Bg.GetBrightness() < 0.5f ? 1 : 0;
                DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
                int caption = ColorTranslator.ToWin32(P.Bg);
                DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
                int textColor = ColorTranslator.ToWin32(P.Text);
                DwmSetWindowAttribute(Handle, 36, ref textColor, sizeof(int));
                int border = ColorTranslator.ToWin32(P.Border);
                DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
            }
            catch { }
        }
    }

    // File associations and shortcuts, shared by the Settings button and the
    // installer/uninstaller command-line modes.
    internal static class Associations
    {
        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        private const int SHCNE_ASSOCCHANGED = 0x08000000;

        private static readonly string[] TextExts =
            new string[] { ".txt", ".md", ".markdown", ".log", ".ini", ".csv" };

        public static string Register(string exe)
        {
            try
            {
                using (RegistryKey classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes"))
                {
                    RegisterProgId(classes, "Inkwell.Text", "Text Document", exe);
                    RegisterProgId(classes, "Inkwell.Document", "Inkwell Document", exe);

                    foreach (string ext in TextExts)
                    {
                        using (RegistryKey k = classes.CreateSubKey(ext + @"\OpenWithProgids"))
                            k.SetValue("Inkwell.Text", new byte[0], RegistryValueKind.Binary);
                    }

                    using (RegistryKey ink = classes.CreateSubKey(".inkwell"))
                    {
                        ink.SetValue("", "Inkwell.Document");
                        using (RegistryKey ow = ink.CreateSubKey("OpenWithProgids"))
                            ow.SetValue("Inkwell.Document", new byte[0], RegistryValueKind.Binary);
                    }

                    using (RegistryKey rtf = classes.CreateSubKey(@".rtf\OpenWithProgids"))
                        rtf.SetValue("Inkwell.Document", new byte[0], RegistryValueKind.Binary);

                    using (RegistryKey app = classes.CreateSubKey(@"Applications\Inkwell.exe"))
                    {
                        app.SetValue("FriendlyAppName", "Inkwell");
                        using (RegistryKey icon = app.CreateSubKey("DefaultIcon"))
                            icon.SetValue("", exe + ",0");
                        using (RegistryKey cmd = app.CreateSubKey(@"shell\open\command"))
                            cmd.SetValue("", "\"" + exe + "\" \"%1\"");
                    }
                }

                using (RegistryKey cap = Registry.CurrentUser.CreateSubKey(@"Software\Inkwell\Capabilities"))
                {
                    cap.SetValue("ApplicationName", "Inkwell");
                    cap.SetValue("ApplicationDescription", "A dark, simple text editor");
                    cap.SetValue("ApplicationIcon", exe + ",0");

                    using (RegistryKey fa = cap.CreateSubKey("FileAssociations"))
                    {
                        foreach (string ext in TextExts)
                            fa.SetValue(ext, "Inkwell.Text");
                        fa.SetValue(".inkwell", "Inkwell.Document");
                    }
                }

                using (RegistryKey ra = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
                    ra.SetValue("Inkwell", @"Software\Inkwell\Capabilities");

                SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        public static void Remove(string exe)
        {
            try
            {
                using (RegistryKey classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes", true))
                {
                    if (classes != null)
                    {
                        DeleteTree(classes, "Inkwell.Text");
                        DeleteTree(classes, "Inkwell.Document");
                        DeleteTree(classes, @"Applications\Inkwell.exe");

                        foreach (string ext in TextExts)
                        {
                            using (RegistryKey k = classes.OpenSubKey(ext + @"\OpenWithProgids", true))
                                if (k != null) k.DeleteValue("Inkwell.Text", false);
                        }

                        using (RegistryKey ink = classes.OpenSubKey(".inkwell", true))
                        {
                            if (ink != null)
                            {
                                string def = ink.GetValue("") as string;
                                if (string.Equals(def, "Inkwell.Document", StringComparison.OrdinalIgnoreCase))
                                    ink.DeleteValue("", false);

                                using (RegistryKey ow = ink.OpenSubKey("OpenWithProgids", true))
                                    if (ow != null) ow.DeleteValue("Inkwell.Document", false);
                            }
                        }

                        using (RegistryKey rtf = classes.OpenSubKey(@".rtf\OpenWithProgids", true))
                            if (rtf != null) rtf.DeleteValue("Inkwell.Document", false);
                    }
                }

                DeleteTree(Registry.CurrentUser, @"Software\Inkwell");
                DeleteValue(Registry.CurrentUser, @"Software\RegisteredApplications", "Inkwell");
                DeleteTree(Registry.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Inkwell");
                DeleteTree(Registry.CurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\App Paths\Inkwell.exe");

                string[] allExts = new string[]
                {
                    ".txt", ".md", ".markdown", ".log", ".ini", ".csv", ".inkwell", ".rtf"
                };

                foreach (string ext in allExts)
                {
                    using (RegistryKey fe = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext, true))
                    {
                        if (fe == null) continue;

                        string prog = null;
                        using (RegistryKey uc = fe.OpenSubKey("UserChoice"))
                            if (uc != null) prog = uc.GetValue("ProgId") as string;

                        if (prog != null && prog.StartsWith("Inkwell.", StringComparison.OrdinalIgnoreCase))
                        {
                            try { fe.DeleteSubKeyTree("UserChoice"); } catch { }
                        }
                    }
                }

                RemoveShortcuts(exe);
                SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }

        public static void RemoveShortcuts(string exe)
        {
            try
            {
                List<string> dirs = new List<string>();
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
                dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
                dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"));

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);

                foreach (string dir in dirs)
                {
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;

                    string[] files;
                    try { files = Directory.GetFiles(dir, "*.lnk", SearchOption.AllDirectories); }
                    catch { continue; }

                    foreach (string lnk in files)
                    {
                        try
                        {
                            object sc = shellType.InvokeMember("CreateShortcut",
                                BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                            Type sct = sc.GetType();
                            string target = sct.InvokeMember("TargetPath",
                                BindingFlags.GetProperty, null, sc, null) as string;

                            if (string.Equals(target, exe, StringComparison.OrdinalIgnoreCase))
                                File.Delete(lnk);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static void RegisterProgId(RegistryKey classes, string name, string label, string exe)
        {
            using (RegistryKey prog = classes.CreateSubKey(name))
            {
                prog.SetValue("", label);

                using (RegistryKey icon = prog.CreateSubKey("DefaultIcon"))
                    icon.SetValue("", exe + ",0");

                using (RegistryKey cmd = prog.CreateSubKey(@"shell\open\command"))
                    cmd.SetValue("", "\"" + exe + "\" \"%1\"");
            }
        }

        private static void DeleteTree(RegistryKey root, string path)
        {
            try { root.DeleteSubKeyTree(path, false); } catch { }
        }

        private static void DeleteValue(RegistryKey root, string path, string name)
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(path, true))
                    if (k != null) k.DeleteValue(name, false);
            }
            catch { }
        }
    }

    internal static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr h, int cmd);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr h);

        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                string command = args[0].Trim().ToLowerInvariant();
                if (command == "--register")
                {
                    string error = Associations.Register(Application.ExecutablePath);
                    if (error != null) LogError(new Exception("Registration failed: " + error));
                    Environment.ExitCode = error == null ? 0 : 1;
                    return;
                }
                if (command == "--uninstall")
                {
                    RunUninstall();
                    return;
                }
            }

            bool created = false;
            Mutex mutex = new Mutex(true, "Inkwell.SingleInstance", out created);

            if (!created)
            {
                string message = args.Length > 0 ? args[0] : "__show__";
                if (SendToExisting(message)) return;

                IntPtr hwnd = FindWindow(null, "Inkwell");
                if (hwnd == IntPtr.Zero) hwnd = FindWindow(null, "Inkwell — Untitled");
                if (hwnd != IntPtr.Zero)
                {
                    ShowWindow(hwnd, 9);
                    SetForegroundWindow(hwnd);
                }
                return;
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
                {
                    LogError(e.Exception);
                };

                EditorForm form = new EditorForm();
                if (args.Length > 0) form.OpenPathLater(args[0]);
                Application.Run(form);
            }
            finally
            {
                mutex.ReleaseMutex();
                mutex.Dispose();
            }
        }

        private static void RunUninstall()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            DialogResult answer = MessageBox.Show(
                "Remove Inkwell from this computer?\n\n" +
                "Your notes stay safely in %APPDATA%\\Inkwell.",
                "Uninstall Inkwell", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (answer != DialogResult.Yes) return;

            string exe = Application.ExecutablePath;

            try
            {
                int self = Process.GetCurrentProcess().Id;
                foreach (Process p in Process.GetProcessesByName("Inkwell"))
                {
                    if (p.Id == self) continue;
                    try
                    {
                        p.CloseMainWindow();
                        if (!p.WaitForExit(2500)) p.Kill();
                    }
                    catch { }
                }

                Associations.Remove(exe);

                string dir = Path.GetDirectoryName(exe);
                string name = Path.GetFileName(exe);

                try
                {
                    foreach (string f in Directory.GetFiles(dir, name + "*"))
                    {
                        if (string.Equals(f, exe, StringComparison.OrdinalIgnoreCase)) continue;
                        try { File.Delete(f); } catch { }
                    }
                }
                catch { }

                string localPrograms = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
                string defaultDir = Path.Combine(localPrograms, "Inkwell");
                bool owned = string.Equals(
                    dir.TrimEnd(Path.DirectorySeparatorChar), defaultDir,
                    StringComparison.OrdinalIgnoreCase);

                string command;
                if (owned)
                {
                    // Try twice, after a short pause, in case a scanner or the
                    // shell still has the exe open for a second.
                    command = "/c ping -n 4 127.0.0.1 >nul & rmdir /s /q \"" + dir + "\" 2>nul" +
                        " & ping -n 4 127.0.0.1 >nul & rmdir /s /q \"" + dir + "\" 2>nul";
                }
                else
                {
                    command = "/c ping -n 4 127.0.0.1 >nul & del /q \"" + exe + "\"";
                }

                MessageBox.Show(
                    "Inkwell has been removed.\n\nYour notes are still in:\n" +
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inkwell"),
                    "Inkwell", MessageBoxButtons.OK, MessageBoxIcon.Information);

                // Schedule the delete only after the message box closes, so the
                // running exe is not still holding its folder open.
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", command);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                // Do not start cmd inside the folder we are deleting.
                psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not remove Inkwell completely:\n" + ex.Message,
                    "Inkwell", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Ask the already-running copy to show itself or open a file.
        private static bool SendToExisting(string message)
        {
            try
            {
                using (NamedPipeClientStream pipe = new NamedPipeClientStream(
                    ".", "Inkwell.Open." + Environment.UserName, PipeDirection.Out))
                {
                    pipe.Connect(1500);
                    using (StreamWriter w = new StreamWriter(pipe))
                    {
                        w.WriteLine(message);
                        w.Flush();
                    }
                }
                return true;
            }
            catch { return false; }
        }

        // Never show the raw WinForms crash dialog: keep the editor alive and
        // leave a log the next time something unexpected happens.
        private static void LogError(Exception ex)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inkwell");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + Environment.NewLine);
            }
            catch { }
        }
    }
}
