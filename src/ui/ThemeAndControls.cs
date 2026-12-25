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

    internal static class ThemeHelper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try
            {
                int enabled = 1;
                int hr = DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref enabled, sizeof(int));
                }
            }
            catch { }
        }

        public static Color ResolveParentBackColor(Control c, Color fallback)
        {
            Control cur = c != null ? c.Parent : null;
            while (cur != null)
            {
                CardPanel cp = cur as CardPanel;
                if (cp != null)
                {
                    Color fill = cp.FillColor.IsEmpty ? cp.BackColor : cp.FillColor;
                    if (fill.A > 0 && fill != Color.Transparent) return fill;
                }
                else if (cur.BackColor.A > 0 && cur.BackColor != Color.Transparent)
                {
                    return cur.BackColor;
                }
                cur = cur.Parent;
            }
            return fallback;
        }

        public static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0)
            {
                return path;
            }
            int maxRadius = Math.Min(r.Width, r.Height) / 2;
            int rad = radius;
            if (rad > maxRadius) rad = maxRadius;
            if (rad <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            int d = rad * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal struct UiPalette
    {
        public string Id;
        public string DisplayName;
        public Color Bg;
        public Color Card;
        public Color Elevated;
        public Color Input;
        public Color Border;
        public Color BorderStrong;
        public Color BorderControl;
        public Color Accent;
        public Color AccentHover;
        public Color AccentPressed;
        public Color Accent2;
        public Color AccentDim;
        public Color AccentText;
        public Color Text;
        public Color TextSecondary;
        public Color Muted;
        public Color TextDisabled;
        public Color BtnBg;
        public Color BtnHover;
        public Color Ok;
        public Color OkBg;
        public Color Warn;
        public Color WarnBg;
        public Color DangerBg;
        public Color DangerHoverBg;
        public Color DangerBorder;
        public Color DangerText;
        public int CardRadius;
        public int ControlRadius;
        public int DotRadius;
        public string ActiveStyle;

        public static UiPalette FromTheme(string themeId)
        {
            string id = Program.NormalizeThemeId(themeId);
            UiPalette p = new UiPalette();
            if (id == "moss")
            {
                p.Id = "moss";
                p.DisplayName = "MOSS CARBON";
                p.Bg = Color.FromArgb(15, 20, 18);              // #0F1412
                p.Card = Color.FromArgb(22, 29, 26);            // #161D1A
                p.Elevated = Color.FromArgb(30, 39, 35);        // #1E2723
                p.Input = Color.FromArgb(30, 39, 35);           // #1E2723
                p.BtnBg = Color.FromArgb(30, 39, 35);           // #1E2723
                p.BtnHover = Color.FromArgb(38, 50, 45);        // #26322D
                p.Border = Color.FromArgb(50, 65, 59);          // #32413B
                p.BorderStrong = Color.FromArgb(71, 93, 84);    // #475D54
                p.BorderControl = Color.FromArgb(100, 120, 111);// #64786F
                p.Text = Color.FromArgb(229, 236, 233);         // #E5ECE9
                p.TextSecondary = Color.FromArgb(163, 179, 172);// #A3B3AC
                p.Muted = Color.FromArgb(133, 152, 144);        // #859890
                p.TextDisabled = Color.FromArgb(99, 117, 110);  // #63756E
                p.Accent = Color.FromArgb(79, 191, 142);        // #4FBF8E
                p.AccentHover = Color.FromArgb(103, 207, 161);  // #67CFA1
                p.AccentPressed = Color.FromArgb(60, 166, 121); // #3CA679
                p.Accent2 = Color.FromArgb(111, 209, 166);      // #6FD1A6
                p.AccentDim = Color.FromArgb(22, 45, 35);       // #162D23
                p.AccentText = Color.FromArgb(12, 20, 16);      // #0C1410
                p.Ok = Color.FromArgb(77, 179, 136);            // #4DB388
                p.OkBg = Color.FromArgb(22, 41, 34);            // #162922
                p.Warn = Color.FromArgb(212, 155, 75);          // #D49B4B
                p.WarnBg = Color.FromArgb(43, 34, 22);          // #2B2216
                p.DangerBg = Color.FromArgb(45, 27, 30);        // #2D1B1E
                p.DangerHoverBg = Color.FromArgb(58, 34, 38);   // #3A2226
                p.DangerBorder = Color.FromArgb(229, 123, 132); // #E57B84
                p.DangerText = Color.FromArgb(229, 123, 132);   // #E57B84
                p.CardRadius = 12;
                p.ControlRadius = 8;
                p.DotRadius = 4;
                p.ActiveStyle = "tint";
                return p;
            }
            if (id == "stealth")
            {
                p.Id = "stealth";
                p.DisplayName = "MIDNIGHT STEALTH";
                p.Bg = Color.FromArgb(9, 10, 13);               // #090A0D
                p.Card = Color.FromArgb(16, 18, 23);            // #101217
                p.Elevated = Color.FromArgb(22, 25, 32);        // #161920
                p.Input = Color.FromArgb(22, 25, 32);           // #161920
                p.BtnBg = Color.FromArgb(22, 25, 32);           // #161920
                p.BtnHover = Color.FromArgb(30, 34, 43);        // #1E222B
                p.Border = Color.FromArgb(29, 34, 44);          // #1D222C
                p.BorderStrong = Color.FromArgb(50, 58, 74);    // #323A4A
                p.BorderControl = Color.FromArgb(79, 88, 105);  // #4F5869
                p.Text = Color.FromArgb(207, 213, 223);         // #CFD5DF
                p.TextSecondary = Color.FromArgb(144, 153, 170);// #9099AA
                p.Muted = Color.FromArgb(117, 127, 146);        // #757F92
                p.TextDisabled = Color.FromArgb(85, 95, 112);   // #555F70
                p.Accent = Color.FromArgb(217, 107, 120);       // #D96B78
                p.AccentHover = Color.FromArgb(228, 130, 142);  // #E4828E
                p.AccentPressed = Color.FromArgb(196, 86, 99);  // #C45663
                p.Accent2 = Color.FromArgb(229, 138, 149);      // #E58A95
                p.AccentDim = Color.FromArgb(39, 23, 27);       // #27171B
                p.AccentText = Color.FromArgb(16, 12, 13);      // #100C0D
                p.Ok = Color.FromArgb(77, 179, 136);            // #4DB388
                p.OkBg = Color.FromArgb(20, 36, 30);            // #14241E
                p.Warn = Color.FromArgb(201, 147, 73);          // #C99349
                p.WarnBg = Color.FromArgb(38, 30, 20);          // #261E14
                p.DangerBg = Color.FromArgb(37, 22, 26);        // #25161A
                p.DangerHoverBg = Color.FromArgb(51, 29, 34);   // #331D22
                p.DangerBorder = Color.FromArgb(217, 107, 120); // #D96B78
                p.DangerText = Color.FromArgb(229, 138, 149);   // #E58A95
                p.CardRadius = 10;
                p.ControlRadius = 6;
                p.DotRadius = 4;
                p.ActiveStyle = "stealth";
                return p;
            }
            p.Id = "slate";
            p.DisplayName = "MATTE SLATE";
            p.Bg = Color.FromArgb(17, 19, 23);              // #111317
            p.Card = Color.FromArgb(24, 27, 33);            // #181B21
            p.Elevated = Color.FromArgb(32, 36, 44);        // #20242C
            p.Input = Color.FromArgb(32, 36, 44);           // #20242C
            p.BtnBg = Color.FromArgb(32, 36, 44);           // #20242C
            p.BtnHover = Color.FromArgb(40, 45, 55);        // #282D37
            p.Border = Color.FromArgb(42, 47, 58);          // #2A2F3A
            p.BorderStrong = Color.FromArgb(67, 76, 94);    // #434C5E
            p.BorderControl = Color.FromArgb(103, 114, 134);// #677286
            p.Text = Color.FromArgb(230, 232, 237);         // #E6E8ED
            p.TextSecondary = Color.FromArgb(166, 174, 189);// #A6AEBD
            p.Muted = Color.FromArgb(139, 148, 166);        // #8B94A6
            p.TextDisabled = Color.FromArgb(108, 118, 136); // #6C7688
            p.Accent = Color.FromArgb(90, 155, 246);        // #5A9BF6
            p.AccentHover = Color.FromArgb(115, 171, 248);  // #73ABF8
            p.AccentPressed = Color.FromArgb(68, 134, 228); // #4486E4
            p.Accent2 = Color.FromArgb(120, 176, 248);      // #78B0F8
            p.AccentDim = Color.FromArgb(29, 45, 68);       // #1D2D44
            p.AccentText = Color.FromArgb(14, 18, 24);      // #0E1218
            p.Ok = Color.FromArgb(77, 179, 136);            // #4DB388
            p.OkBg = Color.FromArgb(22, 41, 34);            // #162922
            p.Warn = Color.FromArgb(212, 155, 75);          // #D49B4B
            p.WarnBg = Color.FromArgb(43, 34, 22);          // #2B2216
            p.DangerBg = Color.FromArgb(46, 27, 30);        // #2E1B1E
            p.DangerHoverBg = Color.FromArgb(59, 34, 38);   // #3B2226
            p.DangerBorder = Color.FromArgb(229, 123, 132); // #E57B84
            p.DangerText = Color.FromArgb(229, 123, 132);   // #E57B84
            p.CardRadius = 6;
            p.ControlRadius = 4;
            p.DotRadius = 1;
            p.ActiveStyle = "console";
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
        public Color BorderColor = Color.FromArgb(42, 47, 58);
        public int BorderThickness = 1;
        public int CornerRadius = 12;
        public Color FillColor = Color.Empty;

        public CardPanel()
        {
            this.DoubleBuffered = true;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true
            );
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, UiPalette.FromTheme(Program.CurrentTheme).Bg);
            using (SolidBrush bgBrush = new SolidBrush(parentBg))
            {
                e.Graphics.FillRectangle(bgBrush, this.ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (this.Width <= 1 || this.Height <= 1) return;
            Graphics g = e.Graphics;
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, UiPalette.FromTheme(Program.CurrentTheme).Bg);
            using (SolidBrush clearBrush = new SolidBrush(parentBg))
            {
                g.FillRectangle(clearBrush, this.ClientRectangle);
            }
            SmoothingMode prevMode = g.SmoothingMode;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                if (BorderThickness > 1)
                {
                    int inset = BorderThickness / 2;
                    rect = new Rectangle(inset, inset, this.Width - 1 - inset * 2, this.Height - 1 - inset * 2);
                }
                Color fill = FillColor.IsEmpty ? this.BackColor : FillColor;
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, CornerRadius))
                {
                    if (fill.A > 0)
                    {
                        using (SolidBrush fillBrush = new SolidBrush(fill))
                        {
                            g.FillPath(fillBrush, path);
                        }
                    }
                    if (BorderThickness > 0 && BorderColor.A > 0)
                    {
                        using (Pen pen = new Pen(BorderColor, BorderThickness))
                        {
                            g.DrawPath(pen, path);
                        }
                    }
                }
            }
            finally
            {
                g.SmoothingMode = prevMode;
            }
        }
    }

    internal class FlatButton : Button
    {
        public string Variant = "secondary";
        public int CornerRadius = 8;
        public UiPalette Palette = UiPalette.FromTheme("slate");

        private bool IsHovered = false;
        private bool IsPressed = false;

        public FlatButton()
        {
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true
            );
            this.FlatStyle = FlatStyle.Flat;
            this.FlatAppearance.BorderSize = 0;
            this.Cursor = Cursors.Hand;
            this.UseVisualStyleBackColor = false;
        }

        public void ApplyPalette(UiPalette p)
        {
            Palette = p;
            CornerRadius = p.ControlRadius;
            this.Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            IsHovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            IsHovered = false;
            IsPressed = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left && this.Enabled)
            {
                IsPressed = true;
                this.Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            if (IsPressed)
            {
                IsPressed = false;
                this.Invalidate();
            }
            base.OnMouseUp(mevent);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            IsPressed = false;
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            this.Cursor = this.Enabled ? Cursors.Hand : Cursors.Default;
            this.Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Bg);
            using (SolidBrush bgBrush = new SolidBrush(parentBg))
            {
                pevent.Graphics.FillRectangle(bgBrush, this.ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (this.Width <= 1 || this.Height <= 1) return;
            Graphics g = pevent.Graphics;
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Bg);
            using (SolidBrush clearBrush = new SolidBrush(parentBg))
            {
                g.FillRectangle(clearBrush, this.ClientRectangle);
            }

            Color fillColor = Palette.BtnBg;
            Color borderColor = Palette.BorderStrong;
            Color textColor = Palette.Text;
            string v = (Variant ?? "secondary").Trim().ToLowerInvariant();

            if (!this.Enabled)
            {
                if (v == "ghost" || v == "segmented")
                {
                    fillColor = Color.Transparent;
                    borderColor = Color.Transparent;
                }
                else
                {
                    fillColor = Palette.Card;
                    borderColor = Palette.Border;
                }
                textColor = Palette.TextDisabled;
            }
            else if (v == "primary")
            {
                fillColor = IsPressed ? Palette.AccentPressed : (IsHovered ? Palette.AccentHover : Palette.Accent);
                borderColor = fillColor;
                textColor = Palette.AccentText;
            }
            else if (v == "danger")
            {
                fillColor = IsPressed ? Palette.DangerHoverBg : (IsHovered ? Palette.DangerHoverBg : Palette.DangerBg);
                borderColor = Palette.DangerBorder;
                textColor = Palette.DangerText;
            }
            else if (v == "ghost")
            {
                fillColor = IsPressed ? Palette.Elevated : (IsHovered ? Palette.BtnHover : Color.Transparent);
                borderColor = IsHovered ? Palette.BorderStrong : Color.Transparent;
                textColor = IsHovered ? Palette.Text : Palette.TextSecondary;
            }
            else if (v == "segmented")
            {
                fillColor = IsPressed ? Palette.Elevated : (IsHovered ? Palette.BtnHover : Palette.Card);
                borderColor = IsHovered ? Palette.BorderStrong : Palette.Border;
                textColor = IsHovered ? Palette.Text : Palette.TextSecondary;
            }
            else if (v == "segmented-active")
            {
                fillColor = Palette.AccentDim;
                borderColor = Palette.Accent;
                textColor = Palette.Text;
            }
            else
            {
                fillColor = IsPressed ? Palette.Card : (IsHovered ? Palette.BtnHover : Palette.BtnBg);
                borderColor = IsHovered ? Palette.BorderControl : Palette.BorderStrong;
                textColor = Palette.Text;
            }

            SmoothingMode prevMode = g.SmoothingMode;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, CornerRadius))
                {
                    if (fillColor.A > 0)
                    {
                        using (SolidBrush fillBrush = new SolidBrush(fillColor))
                        {
                            g.FillPath(fillBrush, path);
                        }
                    }
                    if (borderColor.A > 0)
                    {
                        using (Pen borderPen = new Pen(borderColor, 1f))
                        {
                            g.DrawPath(borderPen, path);
                        }
                    }
                }

                if (this.Focused && this.ShowFocusCues && this.Enabled)
                {
                    Rectangle focusRect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
                    Color focusColor = v == "primary" ? Palette.AccentText : Palette.Accent;
                    int focusRad = CornerRadius > 1 ? CornerRadius - 1 : 0;
                    using (GraphicsPath focusPath = ThemeHelper.CreateRoundedRect(focusRect, focusRad))
                    using (Pen focusPen = new Pen(focusColor, 1f))
                    {
                        g.DrawPath(focusPen, focusPath);
                    }
                }
            }
            finally
            {
                g.SmoothingMode = prevMode;
            }

            Rectangle textRect = new Rectangle(6, 0, Math.Max(0, this.Width - 12), this.Height);
            TextFormatFlags flags =
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, this.Text ?? "", this.Font, textRect, textColor, flags);
        }
    }

    internal class FlatToggle : Control
    {
        private bool _checked = false;
        private string _labelText = "";
        private bool _hovered = false;
        private bool _pressed = false;
        private UiPalette Palette = UiPalette.FromTheme("slate");

        public event EventHandler CheckedChanged;

        public FlatToggle()
        {
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true
            );
            this.Cursor = Cursors.Hand;
            this.TabStop = true;
            this.Size = new Size(180, 26);
            this.ForeColor = Palette.Text;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                this.Invalidate();
                EventHandler handler = CheckedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public void SetCheckedSilent(bool value)
        {
            if (_checked == value) return;
            _checked = value;
            this.Invalidate();
        }

        public string LabelText
        {
            get { return _labelText; }
            set
            {
                _labelText = value ?? "";
                this.Invalidate();
            }
        }

        public override string Text
        {
            get { return _labelText; }
            set
            {
                _labelText = value ?? "";
                this.Invalidate();
            }
        }

        public void ApplyPalette(UiPalette p)
        {
            Palette = p;
            this.ForeColor = p.Text;
            this.Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && this.Enabled)
            {
                this.Focus();
                _pressed = true;
                this.Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed)
            {
                _pressed = false;
                if (e.Button == MouseButtons.Left && this.Enabled && this.ClientRectangle.Contains(e.Location))
                {
                    this.Checked = !this.Checked;
                }
                else
                {
                    this.Invalidate();
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (this.Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                this.Checked = !this.Checked;
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            _pressed = false;
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            this.Cursor = this.Enabled ? Cursors.Hand : Cursors.Default;
            this.Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Card);
            using (SolidBrush bgBrush = new SolidBrush(parentBg))
            {
                e.Graphics.FillRectangle(bgBrush, this.ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (this.Width <= 1 || this.Height <= 1) return;
            Graphics g = e.Graphics;
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Card);
            using (SolidBrush clearBrush = new SolidBrush(parentBg))
            {
                g.FillRectangle(clearBrush, this.ClientRectangle);
            }

            int trackW = 36;
            int trackH = 20;
            int trackX = 1;
            int trackY = (this.Height - trackH) / 2;
            if (trackY < 1) trackY = 1;

            Color trackFill;
            Color trackBorder;
            Color thumbColor;
            Color labelColor = this.Enabled ? Palette.Text : Palette.TextDisabled;

            if (!this.Enabled)
            {
                trackFill = _checked ? Palette.AccentDim : Palette.Card;
                trackBorder = Palette.Border;
                thumbColor = Palette.TextDisabled;
            }
            else if (_checked)
            {
                trackFill = _pressed ? Palette.AccentPressed : (_hovered ? Palette.AccentHover : Palette.Accent);
                trackBorder = trackFill;
                thumbColor = Palette.AccentText;
            }
            else
            {
                trackFill = _hovered ? Palette.BtnHover : Palette.Elevated;
                trackBorder = _hovered ? Palette.Accent : Palette.BorderControl;
                thumbColor = Palette.Text;
            }

            SmoothingMode prevMode = g.SmoothingMode;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle trackRect = new Rectangle(trackX, trackY, trackW - 1, trackH - 1);
                using (GraphicsPath trackPath = ThemeHelper.CreateRoundedRect(trackRect, (trackH - 1) / 2))
                {
                    using (SolidBrush b = new SolidBrush(trackFill))
                    {
                        g.FillPath(b, trackPath);
                    }
                    using (Pen p = new Pen(trackBorder, 1f))
                    {
                        g.DrawPath(p, trackPath);
                    }
                }

                int thumbSize = 14;
                int thumbY = trackY + (trackH - thumbSize) / 2;
                int thumbX = _checked ? (trackX + trackW - thumbSize - 3) : (trackX + 3);
                using (SolidBrush thumbBrush = new SolidBrush(thumbColor))
                {
                    g.FillEllipse(thumbBrush, thumbX, thumbY, thumbSize, thumbSize);
                }

                if (this.Focused && this.ShowFocusCues && this.Enabled)
                {
                    Rectangle focusRect = new Rectangle(0, trackY - 1, trackW + 1, trackH + 1);
                    using (GraphicsPath fp = ThemeHelper.CreateRoundedRect(focusRect, trackH / 2))
                    using (Pen fpen = new Pen(Palette.Accent, 1f))
                    {
                        g.DrawPath(fpen, fp);
                    }
                }
            }
            finally
            {
                g.SmoothingMode = prevMode;
            }

            if (!string.IsNullOrEmpty(_labelText))
            {
                int textX = trackX + trackW + 10;
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(0, this.Width - textX), this.Height);
                TextFormatFlags flags =
                    TextFormatFlags.Left |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis |
                    TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(g, _labelText, this.Font, textRect, labelColor, flags);
            }
        }
    }

    internal class FlatInputHost : Panel
    {
        public int CornerRadius = 8;
        private UiPalette Palette = UiPalette.FromTheme("slate");
        private bool IsInputFocused = false;
        private Control BoundChild = null;

        public FlatInputHost()
        {
            this.DoubleBuffered = true;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true
            );
            this.Padding = new Padding(8, 6, 8, 6);
            this.BackColor = Palette.Input;
            this.Cursor = Cursors.IBeam;
            this.Click += delegate
            {
                if (BoundChild != null && !BoundChild.IsDisposed && BoundChild.Enabled)
                {
                    BoundChild.Focus();
                }
            };
        }

        public void ApplyPalette(UiPalette p)
        {
            Palette = p;
            CornerRadius = p.ControlRadius;
            this.BackColor = p.Input;
            if (BoundChild != null && !BoundChild.IsDisposed)
            {
                BoundChild.BackColor = BoundChild.Enabled ? p.Input : p.Card;
                BoundChild.ForeColor = BoundChild.Enabled ? p.Text : p.TextDisabled;
            }
            this.Invalidate();
        }

        public void BindInput(Control child)
        {
            if (child == null) return;
            BoundChild = child;
            child.BackColor = child.Enabled ? Palette.Input : Palette.Card;
            child.ForeColor = child.Enabled ? Palette.Text : Palette.TextDisabled;
            if (child is NumericUpDown)
            {
                this.Padding = new Padding(8, 5, 4, 4);
            }
            if (child.Parent == null)
            {
                child.Dock = DockStyle.Fill;
                this.Controls.Add(child);
            }
            IsInputFocused = child.ContainsFocus;
            child.Enter += delegate
            {
                IsInputFocused = true;
                this.Invalidate();
            };
            child.Leave += delegate
            {
                IsInputFocused = false;
                this.Invalidate();
            };
            child.EnabledChanged += delegate
            {
                if (BoundChild != null && !BoundChild.IsDisposed)
                {
                    BoundChild.BackColor = BoundChild.Enabled ? Palette.Input : Palette.Card;
                    BoundChild.ForeColor = BoundChild.Enabled ? Palette.Text : Palette.TextDisabled;
                }
                this.Invalidate();
            };
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Card);
            using (SolidBrush bgBrush = new SolidBrush(parentBg))
            {
                e.Graphics.FillRectangle(bgBrush, this.ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (this.Width <= 1 || this.Height <= 1) return;
            Graphics g = e.Graphics;
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Card);
            using (SolidBrush clearBrush = new SolidBrush(parentBg))
            {
                g.FillRectangle(clearBrush, this.ClientRectangle);
            }
            SmoothingMode prevMode = g.SmoothingMode;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                bool active = this.Enabled && (BoundChild == null || BoundChild.Enabled);
                Color fill = active ? Palette.Input : Palette.Card;
                Color border = IsInputFocused ? Palette.Accent : (active ? Palette.BorderControl : Palette.Border);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, CornerRadius))
                {
                    using (SolidBrush b = new SolidBrush(fill))
                    {
                        g.FillPath(b, path);
                    }
                    using (Pen p = new Pen(border, 1f))
                    {
                        g.DrawPath(p, path);
                    }
                }
            }
            finally
            {
                g.SmoothingMode = prevMode;
            }
        }
    }

    internal class DarkComboBox : ComboBox
    {
        private const int WM_PAINT = 0x000F;
        private UiPalette Palette = UiPalette.FromTheme("slate");
        private bool IsHovered = false;

        public DarkComboBox()
        {
            this.BackColor = Palette.Input;
            this.ForeColor = Palette.Text;
            this.FlatStyle = FlatStyle.Flat;
        }

        public void ApplyPalette(UiPalette p)
        {
            Palette = p;
            this.BackColor = this.Enabled ? p.Input : p.Card;
            this.ForeColor = this.Enabled ? p.Text : p.TextDisabled;
            this.Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            IsHovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            IsHovered = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_PAINT && this.IsHandleCreated && this.Width > 4 && this.Height > 4)
            {
                try
                {
                    using (Graphics g = Graphics.FromHwnd(this.Handle))
                    {
                        Color borderColor = this.Focused ? Palette.Accent : (IsHovered ? Palette.TextSecondary : Palette.BorderControl);
                        if (!this.Enabled) borderColor = Palette.Border;
                        Color btnBg = this.Enabled ? (IsHovered ? Palette.BtnHover : Palette.Input) : Palette.Card;

                        int btnW = 22;
                        Rectangle btnRect = new Rectangle(this.Width - btnW - 1, 1, btnW, this.Height - 2);
                        using (SolidBrush b = new SolidBrush(btnBg))
                        {
                            g.FillRectangle(b, btnRect);
                        }
                        using (Pen divPen = new Pen(Palette.Border, 1f))
                        {
                            g.DrawLine(divPen, btnRect.Left, 4, btnRect.Left, this.Height - 5);
                        }

                        SmoothingMode prev = g.SmoothingMode;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        try
                        {
                            int cx = btnRect.Left + btnRect.Width / 2;
                            int cy = btnRect.Top + btnRect.Height / 2;
                            Color arrowCol = this.Enabled ? Palette.TextSecondary : Palette.TextDisabled;
                            using (Pen ap = new Pen(arrowCol, 1.5f))
                            {
                                ap.StartCap = LineCap.Round;
                                ap.EndCap = LineCap.Round;
                                ap.LineJoin = LineJoin.Round;
                                g.DrawLine(ap, cx - 4, cy - 2, cx, cy + 2);
                                g.DrawLine(ap, cx, cy + 2, cx + 4, cy - 2);
                            }
                        }
                        finally
                        {
                            g.SmoothingMode = prev;
                        }

                        using (Pen bp = new Pen(borderColor, 1f))
                        {
                            g.DrawRectangle(bp, 0, 0, this.Width - 1, this.Height - 1);
                        }
                    }
                }
                catch { }
            }
        }
    }

    internal class NavItemButton : Control
    {
        public string LabelText = "";
        public string IconKey = "status";
        private bool _active = false;
        private bool _hovered = false;
        private bool _pressed = false;
        private UiPalette Palette = UiPalette.FromTheme("slate");

        public event EventHandler ItemClick;

        public NavItemButton()
        {
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true
            );
            this.Height = 36;
            this.Width = 176;
            this.Cursor = Cursors.Hand;
            this.TabStop = true;
        }

        public bool Active
        {
            get { return _active; }
            set
            {
                if (_active == value) return;
                _active = value;
                this.Invalidate();
            }
        }

        public void ApplyPalette(UiPalette p)
        {
            Palette = p;
            this.Invalidate();
        }

        private void RaiseItemClick()
        {
            EventHandler handler = ItemClick;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && this.Enabled)
            {
                this.Focus();
                _pressed = true;
                this.Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed)
            {
                _pressed = false;
                this.Invalidate();
                if (e.Button == MouseButtons.Left && this.Enabled && this.ClientRectangle.Contains(e.Location))
                {
                    RaiseItemClick();
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (this.Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space))
            {
                RaiseItemClick();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            _pressed = false;
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Bg);
            using (SolidBrush bgBrush = new SolidBrush(parentBg))
            {
                e.Graphics.FillRectangle(bgBrush, this.ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (this.Width <= 1 || this.Height <= 1) return;
            Graphics g = e.Graphics;
            Color parentBg = ThemeHelper.ResolveParentBackColor(this, Palette.Bg);
            using (SolidBrush clearBrush = new SolidBrush(parentBg))
            {
                g.FillRectangle(clearBrush, this.ClientRectangle);
            }

            Color bg = Color.Transparent;
            Color borderColor = Color.Transparent;
            Color iconColor = Palette.TextSecondary;
            Color textColor = Palette.TextSecondary;
            string style = Palette.ActiveStyle ?? "tint";

            if (!this.Enabled)
            {
                iconColor = Palette.TextDisabled;
                textColor = Palette.TextDisabled;
            }
            else if (_active)
            {
                if (style == "console")
                {
                    bg = Palette.Elevated;
                    borderColor = Palette.BorderControl;
                    iconColor = Palette.Accent;
                    textColor = Palette.Text;
                }
                else if (style == "stealth")
                {
                    bg = Color.Transparent;
                    borderColor = Palette.Border;
                    iconColor = Palette.Text;
                    textColor = Palette.Text;
                }
                else
                {
                    bg = Palette.AccentDim;
                    iconColor = Palette.Accent;
                    textColor = Palette.Text;
                }
            }
            else if (_pressed)
            {
                bg = Palette.Elevated;
                iconColor = Palette.Text;
                textColor = Palette.Text;
            }
            else if (_hovered)
            {
                bg = Palette.BtnHover;
                iconColor = Palette.Text;
                textColor = Palette.Text;
            }

            SmoothingMode prevMode = g.SmoothingMode;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                int rad = Palette.ControlRadius > 0 ? Palette.ControlRadius : 8;
                if (bg.A > 0)
                {
                    using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, rad))
                    using (SolidBrush fill = new SolidBrush(bg))
                    {
                        g.FillPath(fill, path);
                    }
                }
                if (borderColor.A > 0)
                {
                    using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(rect, rad))
                    using (Pen bpen = new Pen(borderColor, 1f))
                    {
                        g.DrawPath(bpen, bp);
                    }
                }

                if (_active)
                {
                    int pillH = Math.Max(12, this.Height - 16);
                    int pillY = (this.Height - pillH) / 2;
                    Rectangle pillRect = new Rectangle(2, pillY, 3, pillH);
                    int pillRad = style == "console" ? Palette.DotRadius : 2;
                    using (GraphicsPath pillPath = ThemeHelper.CreateRoundedRect(pillRect, pillRad))
                    using (SolidBrush pillBrush = new SolidBrush(Palette.Accent))
                    {
                        g.FillPath(pillBrush, pillPath);
                    }
                    if (style == "console")
                    {
                        using (SolidBrush ledBrush = new SolidBrush(Palette.Accent))
                        {
                            g.FillRectangle(ledBrush, this.Width - 13, (this.Height - 5) / 2, 5, 5);
                        }
                    }
                    else if (style == "stealth")
                    {
                        using (SolidBrush ledBrush = new SolidBrush(Palette.Accent))
                        {
                            g.FillEllipse(ledBrush, this.Width - 13, (this.Height - 5) / 2, 5, 5);
                        }
                    }
                }
                else if (this.Focused && this.ShowFocusCues && this.Enabled)
                {
                    using (GraphicsPath fp = ThemeHelper.CreateRoundedRect(rect, rad))
                    using (Pen fpen = new Pen(Palette.BorderStrong, 1f))
                    {
                        g.DrawPath(fpen, fp);
                    }
                }

                int iconX = 14;
                int iconY = (this.Height - 16) / 2;
                DrawNavIcon(g, IconKey, new Rectangle(iconX, iconY, 16, 16), iconColor);
            }
            finally
            {
                g.SmoothingMode = prevMode;
            }

            Rectangle textRect = new Rectangle(38, 0, Math.Max(0, this.Width - 46), this.Height);
            TextFormatFlags flags =
                TextFormatFlags.Left |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, LabelText ?? "", this.Font, textRect, textColor, flags);
        }

        private static void DrawNavIcon(Graphics g, string key, Rectangle r, Color color)
        {
            string k = (key ?? "status").Trim().ToLowerInvariant();
            using (Pen pen = new Pen(color, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                if (k == "deck")
                {
                    using (GraphicsPath p1 = ThemeHelper.CreateRoundedRect(new Rectangle(r.X + 1, r.Y + 1, 6, 6), 1))
                    using (GraphicsPath p2 = ThemeHelper.CreateRoundedRect(new Rectangle(r.X + 9, r.Y + 1, 6, 6), 1))
                    using (GraphicsPath p3 = ThemeHelper.CreateRoundedRect(new Rectangle(r.X + 1, r.Y + 9, 6, 6), 1))
                    using (GraphicsPath p4 = ThemeHelper.CreateRoundedRect(new Rectangle(r.X + 9, r.Y + 9, 6, 6), 1))
                    {
                        g.DrawPath(pen, p1);
                        g.DrawPath(pen, p2);
                        g.DrawPath(pen, p3);
                        g.DrawPath(pen, p4);
                    }
                }
                else if (k == "weather")
                {
                    g.DrawEllipse(pen, r.X + 2, r.Y + 2, 6, 6);
                    using (GraphicsPath cloud = new GraphicsPath())
                    {
                        cloud.AddArc(r.X + 4, r.Y + 7, 5, 5, 180, 180);
                        cloud.AddArc(r.X + 6, r.Y + 5, 5, 5, 180, 180);
                        cloud.AddArc(r.X + 9, r.Y + 7, 5, 5, 270, 180);
                        cloud.CloseFigure();
                        g.DrawPath(pen, cloud);
                    }
                }
                else if (k == "alerts")
                {
                    using (GraphicsPath bell = new GraphicsPath())
                    {
                        bell.AddArc(r.X + 4, r.Y + 2, 8, 8, 180, 180);
                        bell.AddLine(r.X + 12, r.Y + 6, r.X + 14, r.Y + 12);
                        bell.AddLine(r.X + 14, r.Y + 12, r.X + 2, r.Y + 12);
                        bell.AddLine(r.X + 2, r.Y + 12, r.X + 4, r.Y + 6);
                        bell.CloseFigure();
                        g.DrawPath(pen, bell);
                    }
                    g.DrawArc(pen, r.X + 6, r.Y + 12, 4, 3, 0, 180);
                }
                else if (k == "demo")
                {
                    g.DrawEllipse(pen, r.X + 1, r.Y + 1, 14, 14);
                    Point[] tri = new Point[]
                    {
                        new Point(r.X + 6, r.Y + 5),
                        new Point(r.X + 11, r.Y + 8),
                        new Point(r.X + 6, r.Y + 11)
                    };
                    using (SolidBrush b = new SolidBrush(color))
                    {
                        g.FillPolygon(b, tri);
                    }
                }
                else
                {
                    PointF[] wave = new PointF[]
                    {
                        new PointF(r.X + 1f, r.Y + 9f),
                        new PointF(r.X + 4f, r.Y + 9f),
                        new PointF(r.X + 6f, r.Y + 3f),
                        new PointF(r.X + 9.5f, r.Y + 13f),
                        new PointF(r.X + 12f, r.Y + 7f),
                        new PointF(r.X + 15f, r.Y + 7f)
                    };
                    g.DrawLines(pen, wave);
                }
            }
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        private UiPalette P;
        public DarkColorTable(UiPalette p) { P = p; }
        public void SetPalette(UiPalette p) { P = p; }

        public override Color MenuBorder { get { return P.Border; } }
        public override Color MenuItemBorder { get { return P.BorderStrong; } }
        public override Color MenuItemSelected { get { return P.BtnHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return P.BtnHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return P.BtnHover; } }
        public override Color MenuStripGradientBegin { get { return P.Card; } }
        public override Color MenuStripGradientEnd { get { return P.Card; } }
        public override Color ToolStripDropDownBackground { get { return P.Card; } }
        public override Color ImageMarginGradientBegin { get { return P.Card; } }
        public override Color ImageMarginGradientMiddle { get { return P.Card; } }
        public override Color ImageMarginGradientEnd { get { return P.Card; } }
        public override Color SeparatorDark { get { return P.Border; } }
        public override Color SeparatorLight { get { return P.Border; } }
        public override Color CheckBackground { get { return P.Elevated; } }
        public override Color CheckSelectedBackground { get { return P.BtnHover; } }
        public override Color CheckPressedBackground { get { return P.AccentDim; } }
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

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                return;
            }
            if (e.Item.Selected)
            {
                Rectangle r = new Rectangle(3, 1, Math.Max(0, e.Item.Width - 6), Math.Max(0, e.Item.Height - 2));
                SmoothingMode prev = e.Graphics.SmoothingMode;
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath path = ThemeHelper.CreateRoundedRect(r, 6))
                    using (SolidBrush b = new SolidBrush(P.BtnHover))
                    using (Pen pen = new Pen(P.BorderStrong, 1f))
                    {
                        e.Graphics.FillPath(b, path);
                        e.Graphics.DrawPath(pen, path);
                    }
                }
                finally
                {
                    e.Graphics.SmoothingMode = prev;
                }
                return;
            }
            base.OnRenderMenuItemBackground(e);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item != null && !e.Item.Enabled)
            {
                TextRenderer.DrawText(e.Graphics, e.Text ?? "", e.TextFont, e.TextRectangle, P.TextDisabled, e.TextFormat);
                return;
            }
            e.TextColor = P.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            r.Inflate(-2, -2);
            SmoothingMode prev = e.Graphics.SmoothingMode;
            try
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(r, 4))
                using (SolidBrush b = new SolidBrush(P.Accent))
                {
                    e.Graphics.FillPath(b, path);
                }
                using (Pen pen = new Pen(P.AccentText, 1.8f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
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
