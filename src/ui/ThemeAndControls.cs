using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== HOTKEY WINDOW, PALETTE & DARK CONTROLS ====================
    class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_PRIOR = 0x21; // Page Up (RePag)
        private const uint VK_NEXT = 0x22;  // Page Down (AvPag)
        private const int HOTKEY_PREV = 101;
        private const int HOTKEY_NEXT = 102;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private bool Disposed = false;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
            bool okPrev = RegisterHotKey(this.Handle, HOTKEY_PREV, MOD_CONTROL | MOD_NOREPEAT, VK_PRIOR);
            bool okNext = RegisterHotKey(this.Handle, HOTKEY_NEXT, MOD_CONTROL | MOD_NOREPEAT, VK_NEXT);
            Program.RemoteHotkeysOk = okPrev && okNext;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_PREV) Program.QueueRemotePageStep(-1);
                else if (id == HOTKEY_NEXT) Program.QueueRemotePageStep(1);
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            try
            {
                if (this.Handle != IntPtr.Zero)
                {
                    UnregisterHotKey(this.Handle, HOTKEY_PREV);
                    UnregisterHotKey(this.Handle, HOTKEY_NEXT);
                    DestroyHandle();
                }
            }
            catch { }
        }
    }

    internal struct UiPalette
    {
        public string Id;
        public string DisplayName;
        public Color Bg;
        public Color Card;
        public Color Input;
        public Color Border;
        public Color Accent;
        public Color Accent2;
        public Color AccentText;
        public Color Text;
        public Color Muted;
        public Color BtnBg;
        public Color BtnHover;
        public Color DangerBg;
        public Color DangerBorder;
        public Color DangerText;

        public static UiPalette FromTheme(string themeId)
        {
            UiPalette p = new UiPalette();
            string id = (themeId ?? "oled").Trim().ToLowerInvariant();
            if (id == "amber")
            {
                p.Id = "amber";
                p.DisplayName = "CYBER AMBER";
                p.Bg = Color.FromArgb(14, 11, 7);          // #0E0B07
                p.Card = Color.FromArgb(27, 21, 14);       // #1B150E
                p.Input = Color.FromArgb(19, 15, 10);
                p.Border = Color.FromArgb(58, 44, 27);     // #3A2C1B
                p.Accent = Color.FromArgb(245, 158, 11);   // #F59E0B
                p.Accent2 = Color.FromArgb(251, 191, 36);  // #FBBF24
                p.AccentText = Color.FromArgb(20, 13, 3);
                p.Text = Color.FromArgb(247, 240, 228);
                p.Muted = Color.FromArgb(182, 162, 132);
                p.BtnBg = Color.FromArgb(38, 29, 18);
                p.BtnHover = Color.FromArgb(52, 40, 24);
                p.DangerBg = Color.FromArgb(58, 22, 20);
                p.DangerBorder = Color.FromArgb(150, 52, 44);
                p.DangerText = Color.FromArgb(255, 130, 118);
            }
            else if (id == "crimson")
            {
                p.Id = "crimson";
                p.DisplayName = "CRIMSON CARBON";
                p.Bg = Color.FromArgb(16, 9, 11);          // #10090B
                p.Card = Color.FromArgb(29, 17, 21);       // #1D1115
                p.Input = Color.FromArgb(21, 12, 15);
                p.Border = Color.FromArgb(59, 31, 39);     // #3B1F27
                p.Accent = Color.FromArgb(255, 61, 87);    // #FF3D57
                p.Accent2 = Color.FromArgb(251, 113, 133); // #FB7185
                p.AccentText = Color.FromArgb(26, 6, 10);
                p.Text = Color.FromArgb(248, 236, 240);
                p.Muted = Color.FromArgb(190, 156, 166);
                p.BtnBg = Color.FromArgb(42, 22, 28);
                p.BtnHover = Color.FromArgb(58, 30, 38);
                p.DangerBg = Color.FromArgb(64, 18, 26);
                p.DangerBorder = Color.FromArgb(165, 42, 62);
                p.DangerText = Color.FromArgb(255, 132, 150);
            }
            else
            {
                p.Id = "oled";
                p.DisplayName = "OLED NEON";
                p.Bg = Color.FromArgb(9, 13, 22);          // #090D16
                p.Card = Color.FromArgb(17, 24, 39);       // #111827
                p.Input = Color.FromArgb(12, 18, 30);
                p.Border = Color.FromArgb(31, 41, 55);     // #1F2937
                p.Accent = Color.FromArgb(0, 229, 255);    // #00E5FF
                p.Accent2 = Color.FromArgb(0, 230, 118);   // #00E676
                p.AccentText = Color.FromArgb(6, 16, 24);
                p.Text = Color.FromArgb(238, 243, 251);
                p.Muted = Color.FromArgb(152, 168, 194);
                p.BtnBg = Color.FromArgb(25, 35, 54);
                p.BtnHover = Color.FromArgb(34, 48, 72);
                p.DangerBg = Color.FromArgb(58, 20, 28);
                p.DangerBorder = Color.FromArgb(148, 42, 58);
                p.DangerText = Color.FromArgb(255, 118, 134);
            }
            return p;
        }

        public static Color TryParseHexColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            string s = hex.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return fallback;
            try
            {
                int r = Convert.ToInt32(s.Substring(0, 2), 16);
                int g = Convert.ToInt32(s.Substring(2, 2), 16);
                int b = Convert.ToInt32(s.Substring(4, 2), 16);
                return Color.FromArgb(r, g, b);
            }
            catch
            {
                return fallback;
            }
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }
    }

    internal class CardPanel : Panel
    {
        public Color BorderColor = Color.FromArgb(31, 41, 55);
        public int BorderThickness = 1;

        public CardPanel()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(BorderColor, BorderThickness))
            {
                int off = BorderThickness > 1 ? 1 : 0;
                e.Graphics.DrawRectangle(pen, off, off, this.Width - 1 - off * 2, this.Height - 1 - off * 2);
            }
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        private UiPalette P;
        public DarkColorTable(UiPalette p) { P = p; }
        public void SetPalette(UiPalette p) { P = p; }

        public override Color MenuBorder { get { return P.Border; } }
        public override Color MenuItemBorder { get { return P.Accent; } }
        public override Color MenuItemSelected { get { return P.BtnHover; } }
        public override Color MenuStripGradientBegin { get { return P.Card; } }
        public override Color MenuStripGradientEnd { get { return P.Card; } }
        public override Color ToolStripDropDownBackground { get { return P.Card; } }
        public override Color ImageMarginGradientBegin { get { return P.Card; } }
        public override Color ImageMarginGradientMiddle { get { return P.Card; } }
        public override Color ImageMarginGradientEnd { get { return P.Card; } }
        public override Color SeparatorDark { get { return P.Border; } }
        public override Color SeparatorLight { get { return P.Border; } }
        public override Color CheckBackground { get { return P.BtnBg; } }
        public override Color CheckSelectedBackground { get { return P.BtnHover; } }
        public override Color CheckPressedBackground { get { return P.Accent; } }
    }

    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private UiPalette P;
        private DarkColorTable Table;

        public DarkMenuRenderer(DarkColorTable table, UiPalette p) : base(table)
        {
            Table = table;
            P = p;
        }

        public void SetPalette(UiPalette p)
        {
            P = p;
            Table.SetPalette(p);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = P.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            r.Inflate(-2, -2);
            using (SolidBrush b = new SolidBrush(P.Accent))
            {
                e.Graphics.FillRectangle(b, r);
            }
            SmoothingMode prev = e.Graphics.SmoothingMode;
            try
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = new Pen(P.AccentText, 2f))
                {
                    e.Graphics.DrawLine(pen, r.Left + 3, r.Top + r.Height / 2, r.Left + r.Width / 2 - 1, r.Bottom - 4);
                    e.Graphics.DrawLine(pen, r.Left + r.Width / 2 - 1, r.Bottom - 4, r.Right - 3, r.Top + 4);
                }
            }
            finally
            {
                e.Graphics.SmoothingMode = prev;
            }
        }
    }
}
