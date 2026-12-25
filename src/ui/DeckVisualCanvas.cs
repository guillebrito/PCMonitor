using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace PCMonitor
{
    internal class DeckSelectionEventArgs : EventArgs
    {
        public int DataIndex;

        public DeckSelectionEventArgs(int idx)
        {
            DataIndex = idx;
        }
    }

    internal class DeckReorderEventArgs : EventArgs
    {
        public int FromDataIndex;
        public int ToDataIndex;

        public DeckReorderEventArgs(int fromIdx, int toIdx)
        {
            FromDataIndex = fromIdx;
            ToDataIndex = toIdx;
        }
    }

    internal class DeckVisualCanvas : Control
    {
        private class TileSlot
        {
            public Rectangle Bounds;
            public int DataIndex;
            public AppConfig.CustomButtonConfig Button;
        }

        private class ChipSlot
        {
            public Rectangle Bounds;
            public int DataIndex;
            public AppConfig.CustomButtonConfig Button;
            public bool IsOverflow;
            public int OverflowCount;
        }

        private UiPalette Palette;
        private List<AppConfig.CustomButtonConfig> Buttons = new List<AppConfig.CustomButtonConfig>();
        private int _selectedDataIndex = -1;
        private bool _collapsedPreview = false;

        private readonly List<TileSlot> TileSlots = new List<TileSlot>();
        private readonly List<Rectangle> EmptySlots = new List<Rectangle>();
        private readonly List<ChipSlot> HiddenChips = new List<ChipSlot>();
        private readonly Dictionary<string, Bitmap> IconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, long> IconRetryAfterTicks = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private static readonly long NegativeIconRetryTicks = TimeSpan.FromSeconds(10).Ticks;

        private Rectangle BezelRect;
        private Rectangle LeftPanelRect;
        private Rectangle RightPanelRect;
        private Rectangle GridAreaRect;
        private Rectangle HiddenStripRect;
        private Rectangle HiddenLabelRect;
        private int GridCols = 4;
        private int GridRows = 3;

        private int HoverSlot = -1;
        private int HoverChip = -1;

        private bool DragCandidate = false;
        private bool IsDragging = false;
        private Point DragStartPt;
        private Point DragCurrentPt;
        private int DragSourceSlot = -1;
        private int DragSourceDataIndex = -1;
        private int DropTargetSlot = -1;
        private Size DragTileSize = new Size(76, 64);

        private Font HeaderFont;
        private Font LabelFont;
        private Font ChipFont;
        private Font MetaFont;

        public event EventHandler<DeckSelectionEventArgs> SelectionChanged;
        public event EventHandler<DeckReorderEventArgs> OrderChanged;

        public DeckVisualCanvas()
        {
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            this.DoubleBuffered = true;
            this.TabStop = true;

            Palette = UiPalette.FromTheme("slate");
            this.BackColor = Palette.Bg;
            this.ForeColor = Palette.Text;

            HeaderFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            LabelFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            ChipFont = new Font("Segoe UI", 8.25f, FontStyle.Regular);
            MetaFont = new Font("Segoe UI", 7.75f, FontStyle.Regular);
        }

        public bool CollapsedPreview
        {
            get { return _collapsedPreview; }
        }

        public int SelectedDataIndex
        {
            get { return _selectedDataIndex; }
            set
            {
                if (_selectedDataIndex != value)
                {
                    _selectedDataIndex = value;
                    this.Invalidate();
                }
            }
        }

        public void SetPalette(UiPalette p)
        {
            Palette = p;
            this.BackColor = p.Bg;
            this.ForeColor = p.Text;
            this.Invalidate();
        }

        public void SetButtons(List<AppConfig.CustomButtonConfig> buttons, int selectedDataIndex)
        {
            CancelDragInternal(false);
            Buttons = new List<AppConfig.CustomButtonConfig>();
            if (buttons != null)
            {
                Buttons.AddRange(buttons);
            }
            _selectedDataIndex = selectedDataIndex;
            HoverSlot = -1;
            HoverChip = -1;
            RecalculateLayout();
            this.Invalidate();
        }

        public void SetCollapsedPreview(bool collapsed)
        {
            if (_collapsedPreview == collapsed) return;
            CancelDragInternal(false);
            _collapsedPreview = collapsed;
            HoverSlot = -1;
            RecalculateLayout();
            this.Invalidate();
        }

        public void InvalidateIconCache()
        {
            ClearIconCache();
            this.Invalidate();
        }

        public void InvalidateIconCacheKey(string id, string icon, string target, string kind)
        {
            RemoveIconCacheKey(id, icon, target, kind);
            this.Invalidate();
        }

        public void RemoveIconCacheKey(string id, string icon, string target, string kind)
        {
            string key = (id ?? "") + "|" + (icon ?? "") + "|" + (target ?? "") + "|" + (kind ?? "");
            Bitmap existing;
            if (IconCache.TryGetValue(key, out existing))
            {
                IconCache.Remove(key);
                if (existing != null)
                {
                    try { existing.Dispose(); } catch { }
                }
            }
            IconRetryAfterTicks.Remove(key);
        }

        private void ClearIconCache()
        {
            foreach (KeyValuePair<string, Bitmap> kv in IconCache)
            {
                if (kv.Value != null)
                {
                    try { kv.Value.Dispose(); } catch { }
                }
            }
            IconCache.Clear();
            IconRetryAfterTicks.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearIconCache();
                if (HeaderFont != null) { HeaderFont.Dispose(); HeaderFont = null; }
                if (LabelFont != null) { LabelFont.Dispose(); LabelFont = null; }
                if (ChipFont != null) { ChipFont.Dispose(); ChipFont = null; }
                if (MetaFont != null) { MetaFont.Dispose(); MetaFont = null; }
            }
            base.Dispose(disposing);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RecalculateLayout();
        }

        private void RecalculateLayout()
        {
            TileSlots.Clear();
            EmptySlots.Clear();
            HiddenChips.Clear();

            int w = this.ClientSize.Width;
            int h = this.ClientSize.Height;
            if (w < 80 || h < 80)
            {
                BezelRect = Rectangle.Empty;
                LeftPanelRect = Rectangle.Empty;
                RightPanelRect = Rectangle.Empty;
                GridAreaRect = Rectangle.Empty;
                HiddenStripRect = Rectangle.Empty;
                return;
            }

            List<int> visibleIndices = new List<int>();
            List<int> hiddenIndices = new List<int>();
            for (int i = 0; i < Buttons.Count; i++)
            {
                AppConfig.CustomButtonConfig b = Buttons[i];
                if (b == null) continue;
                if (!b.Enabled)
                {
                    hiddenIndices.Add(i);
                }
                else if (_collapsedPreview || !b.CollapsedOnly)
                {
                    visibleIndices.Add(i);
                }
            }

            bool hasHidden = hiddenIndices.Count > 0;
            int outerPad = 4;
            int hiddenH = hasHidden ? 34 : 0;
            int hiddenGap = hasHidden ? 8 : 0;

            BezelRect = new Rectangle(
                outerPad,
                outerPad,
                Math.Max(60, w - outerPad * 2),
                Math.Max(60, h - outerPad * 2 - hiddenH - hiddenGap));

            int bezelPadX = 10;
            int bezelPadTop = 10;
            int bezelPadBottom = 18;
            int innerX = BezelRect.X + bezelPadX;
            int innerY = BezelRect.Y + bezelPadTop;
            int innerW = Math.Max(40, BezelRect.Width - bezelPadX * 2);
            int innerH = Math.Max(40, BezelRect.Height - bezelPadTop - bezelPadBottom);
            int panelGap = 10;

            int leftW;
            if (_collapsedPreview)
            {
                leftW = (int)Math.Round(innerW * 0.085);
                if (leftW < 44) leftW = 44;
                if (leftW > 62) leftW = 62;
            }
            else
            {
                leftW = (int)Math.Round(innerW * 0.37);
                if (leftW < 150) leftW = Math.Min(150, innerW / 2);
                if (leftW > 260) leftW = 260;
            }

            LeftPanelRect = new Rectangle(innerX, innerY, leftW, innerH);
            RightPanelRect = new Rectangle(
                innerX + leftW + panelGap,
                innerY,
                Math.Max(40, innerW - leftW - panelGap),
                innerH);

            int rightPad = 10;
            int headerH = 24;
            GridAreaRect = new Rectangle(
                RightPanelRect.X + rightPad,
                RightPanelRect.Y + rightPad + headerH,
                Math.Max(20, RightPanelRect.Width - rightPad * 2),
                Math.Max(20, RightPanelRect.Height - rightPad * 2 - headerH));

            GridCols = _collapsedPreview ? 6 : 4;
            GridRows = Math.Max(3, (visibleIndices.Count + GridCols - 1) / GridCols);

            int tileGap = _collapsedPreview ? 5 : 7;
            int availW = Math.Max(10, GridAreaRect.Width - tileGap * (GridCols - 1));
            int availH = Math.Max(10, GridAreaRect.Height - tileGap * (GridRows - 1));
            int tileW = availW / GridCols;
            int tileH = availH / GridRows;
            if (tileW < 20) tileW = 20;
            if (tileH < 20) tileH = 20;

            int gridTotalW = tileW * GridCols + tileGap * (GridCols - 1);
            int gridTotalH = tileH * GridRows + tileGap * (GridRows - 1);
            int startX = GridAreaRect.X + (GridAreaRect.Width - gridTotalW) / 2;
            int startY = GridAreaRect.Y + (GridAreaRect.Height - gridTotalH) / 2;
            if (startY < GridAreaRect.Y) startY = GridAreaRect.Y;

            DragTileSize = new Size(tileW, tileH);

            int totalSlots = GridCols * GridRows;
            for (int s = 0; s < totalSlots; s++)
            {
                int row = s / GridCols;
                int col = s % GridCols;
                Rectangle rect = new Rectangle(
                    startX + col * (tileW + tileGap),
                    startY + row * (tileH + tileGap),
                    tileW,
                    tileH);

                if (s < visibleIndices.Count)
                {
                    int dataIdx = visibleIndices[s];
                    TileSlot slot = new TileSlot();
                    slot.Bounds = rect;
                    slot.DataIndex = dataIdx;
                    slot.Button = Buttons[dataIdx];
                    TileSlots.Add(slot);
                }
                else
                {
                    EmptySlots.Add(rect);
                }
            }

            if (hasHidden)
            {
                HiddenStripRect = new Rectangle(outerPad, BezelRect.Bottom + hiddenGap, BezelRect.Width, hiddenH);
                int cx = HiddenStripRect.X + 8;
                int cy = HiddenStripRect.Y + 5;
                int chipH = HiddenStripRect.Height - 10;

                HiddenLabelRect = new Rectangle(cx, cy, 56, chipH);
                cx += 58;

                int maxRight = HiddenStripRect.Right - 8;
                for (int i = 0; i < hiddenIndices.Count; i++)
                {
                    int dataIdx = hiddenIndices[i];
                    AppConfig.CustomButtonConfig b = Buttons[dataIdx];
                    string text = SafeLabel(b);
                    Size sz = TextRenderer.MeasureText(text, ChipFont, new Size(200, chipH), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    int chipW = Math.Max(42, Math.Min(136, sz.Width + 16));

                    bool isLast = (i == hiddenIndices.Count - 1);
                    int reserve = isLast ? 0 : 42;
                    if (cx + chipW > maxRight - reserve)
                    {
                        int remain = hiddenIndices.Count - i;
                        if (cx + 36 <= maxRight)
                        {
                            ChipSlot ov = new ChipSlot();
                            ov.Bounds = new Rectangle(cx, cy, Math.Min(48, maxRight - cx), chipH);
                            ov.DataIndex = dataIdx;
                            ov.Button = b;
                            ov.IsOverflow = true;
                            ov.OverflowCount = remain;
                            HiddenChips.Add(ov);
                        }
                        break;
                    }

                    ChipSlot chip = new ChipSlot();
                    chip.Bounds = new Rectangle(cx, cy, chipW, chipH);
                    chip.DataIndex = dataIdx;
                    chip.Button = b;
                    chip.IsOverflow = false;
                    chip.OverflowCount = 0;
                    HiddenChips.Add(chip);
                    cx += chipW + 6;
                }
            }
            else
            {
                HiddenStripRect = Rectangle.Empty;
                HiddenLabelRect = Rectangle.Empty;
            }
        }

        private string SafeLabel(AppConfig.CustomButtonConfig b)
        {
            if (b == null) return "";
            if (!string.IsNullOrEmpty(b.Label)) return b.Label.Trim();
            if (!string.IsNullOrEmpty(b.Id)) return b.Id.Trim();
            return "Botón";
        }

        private Bitmap GetCachedIcon(AppConfig.CustomButtonConfig btn)
        {
            if (btn == null) return null;
            string key = (btn.Id ?? "") + "|" + (btn.Icon ?? "") + "|" + (btn.Target ?? "") + "|" + (btn.Kind ?? "");
            Bitmap cached;
            if (IconCache.TryGetValue(key, out cached))
            {
                if (cached != null)
                {
                    return cached;
                }
                long retryAfter;
                if (IconRetryAfterTicks.TryGetValue(key, out retryAfter) && DateTime.UtcNow.Ticks < retryAfter)
                {
                    return null;
                }
                IconCache.Remove(key);
                IconRetryAfterTicks.Remove(key);
            }

            Bitmap loaded = null;
            try
            {
                byte[] bytes = Program.GetButtonIconPng(btn);
                if (bytes != null && bytes.Length > 0)
                {
                    using (MemoryStream ms = new MemoryStream(bytes))
                    using (Image raw = Image.FromStream(ms))
                    {
                        loaded = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppArgb);
                        using (Graphics gImg = Graphics.FromImage(loaded))
                        {
                            gImg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            gImg.DrawImage(raw, 0, 0, raw.Width, raw.Height);
                        }
                    }
                }
            }
            catch
            {
                if (loaded != null)
                {
                    try { loaded.Dispose(); } catch { }
                    loaded = null;
                }
            }

            if (IconCache.Count >= 64)
            {
                ClearIconCache();
            }
            IconCache[key] = loaded;
            if (loaded == null)
            {
                IconRetryAfterTicks[key] = DateTime.UtcNow.Ticks + NegativeIconRetryTicks;
            }
            else
            {
                IconRetryAfterTicks.Remove(key);
            }
            return loaded;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // No-op: OnPaint clears the entire surface with parentBg in the same double buffer.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(ThemeHelper.ResolveParentBackColor(this, Palette.Bg));

            if (BezelRect.IsEmpty) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            // Outer phone bezel
            using (GraphicsPath bezelPath = ThemeHelper.CreateRoundedRect(BezelRect, Palette.CardRadius))
            {
                using (SolidBrush b = new SolidBrush(Palette.Bg))
                {
                    g.FillPath(b, bezelPath);
                }
                using (Pen p = new Pen(Palette.BorderStrong, 1f))
                {
                    g.DrawPath(p, bezelPath);
                }
            }

            // Left panel (media player or slim rail)
            if (_collapsedPreview)
            {
                DrawCollapsedRail(g, LeftPanelRect);
            }
            else
            {
                DrawExpandedPlayer(g, LeftPanelRect);
            }

            // Right panel (grid)
            DrawRightGridPanel(g, RightPanelRect);

            // Bottom swipe dots indicator
            DrawSwipeDots(g, BezelRect);

            // Hidden/disabled tray strip
            if (!HiddenStripRect.IsEmpty && HiddenChips.Count > 0)
            {
                DrawHiddenStrip(g);
            }

            // Floating drag ghost tile
            if (IsDragging && DragSourceSlot >= 0 && DragSourceSlot < TileSlots.Count)
            {
                DrawDragGhost(g, TileSlots[DragSourceSlot]);
            }
        }

        private void DrawCardSurface(Graphics g, Rectangle r, int radius)
        {
            int tileRad = Palette.ControlRadius > 0 ? Palette.ControlRadius : radius;
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(r, tileRad))
            {
                using (SolidBrush b = new SolidBrush(Palette.Card))
                {
                    g.FillPath(b, path);
                }
                using (Pen p = new Pen(Palette.Border, 1f))
                {
                    g.DrawPath(p, path);
                }
            }
        }

        private void DrawExpandedPlayer(Graphics g, Rectangle r)
        {
            DrawCardSurface(g, r, 10);

            int pad = 12;
            int innerX = r.X + pad;
            int innerW = Math.Max(40, r.Width - pad * 2);
            int y = r.Y + pad;

            // Top bar: source pill + collapse glyph
            int topH = 22;
            int pillW = Math.Min(innerW - 28, 106);
            if (pillW < 42) pillW = Math.Max(30, innerW - 24);
            Rectangle sourcePill = new Rectangle(innerX, y, pillW, topH);
            using (GraphicsPath sp = ThemeHelper.CreateRoundedRect(sourcePill, 11))
            using (SolidBrush sb = new SolidBrush(Palette.Elevated))
            using (Pen pen = new Pen(Palette.Border, 1f))
            {
                g.FillPath(sb, sp);
                g.DrawPath(pen, sp);
            }
            using (SolidBrush dot = new SolidBrush(Palette.Accent))
            {
                g.FillEllipse(dot, sourcePill.X + 8, sourcePill.Y + (topH - 6) / 2, 6, 6);
            }
            Rectangle pillText = new Rectangle(sourcePill.X + 18, sourcePill.Y, sourcePill.Width - 22, topH);
            TextRenderer.DrawText(
                g,
                "Reproductor",
                MetaFont,
                pillText,
                Palette.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            Rectangle collapseBtn = new Rectangle(r.Right - pad - 22, y, 22, topH);
            using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(collapseBtn, 6))
            using (SolidBrush cb = new SolidBrush(Palette.Elevated))
            using (Pen cpen = new Pen(Palette.Border, 1f))
            {
                g.FillPath(cb, cp);
                g.DrawPath(cpen, cp);
            }
            DrawDoubleChevronLeft(g, collapseBtn, Palette.Muted);

            y += topH + 12;

            // Remaining vertical budget for cover + skeleton + progress + 4 pills
            int controlsH = 28;
            int progressH = 4;
            int skelBlockH = 28;
            int bottomMargin = pad;
            int availForCover = r.Bottom - bottomMargin - controlsH - 12 - progressH - 14 - skelBlockH - 10 - y;
            int coverSize = Math.Min(innerW - 10, availForCover);
            if (coverSize > 142) coverSize = 142;
            if (coverSize < 44) coverSize = Math.Max(32, availForCover);

            Rectangle coverRect = new Rectangle(innerX + (innerW - coverSize) / 2, y, coverSize, coverSize);
            using (GraphicsPath cvp = ThemeHelper.CreateRoundedRect(coverRect, 10))
            using (SolidBrush cvb = new SolidBrush(Palette.Elevated))
            using (Pen cvpen = new Pen(Palette.Border, 1f))
            {
                g.FillPath(cvb, cvp);
                g.DrawPath(cvpen, cvp);
            }
            DrawMusicNoteGlyph(g, coverRect, Palette.Muted);

            y = coverRect.Bottom + 12;

            // Centered skeleton title & artist bars
            int titleW = (int)Math.Round(innerW * 0.68);
            int artistW = (int)Math.Round(innerW * 0.44);
            Rectangle titleBar = new Rectangle(innerX + (innerW - titleW) / 2, y, titleW, 8);
            Rectangle artistBar = new Rectangle(innerX + (innerW - artistW) / 2, y + 14, artistW, 6);
            using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(titleBar, 4))
            using (SolidBrush tb = new SolidBrush(Palette.BorderStrong))
            {
                g.FillPath(tb, tp);
            }
            using (GraphicsPath ap = ThemeHelper.CreateRoundedRect(artistBar, 3))
            using (SolidBrush ab = new SolidBrush(Palette.Border))
            {
                g.FillPath(ab, ap);
            }

            // Thin progress bar
            int progY = r.Bottom - bottomMargin - controlsH - 14 - progressH;
            if (progY < artistBar.Bottom + 8) progY = artistBar.Bottom + 8;
            Rectangle progTrack = new Rectangle(innerX, progY, innerW, progressH);
            using (GraphicsPath ptp = ThemeHelper.CreateRoundedRect(progTrack, 2))
            using (SolidBrush ptb = new SolidBrush(Palette.Border))
            {
                g.FillPath(ptb, ptp);
            }
            int fillW = Math.Max(8, (int)Math.Round(innerW * 0.42));
            Rectangle progFill = new Rectangle(innerX, progY, fillW, progressH);
            using (GraphicsPath pfp = ThemeHelper.CreateRoundedRect(progFill, 2))
            using (SolidBrush pfb = new SolidBrush(Palette.Accent))
            {
                g.FillPath(pfb, pfp);
            }

            // 4 mini control pills: |<, ▶ (Accent), >|, Vol
            int ctrlY = r.Bottom - bottomMargin - controlsH;
            int gap = 6;
            int pillCtrlW = Math.Max(20, (innerW - gap * 3) / 4);
            int totalCtrlW = pillCtrlW * 4 + gap * 3;
            int cx = innerX + (innerW - totalCtrlW) / 2;

            for (int i = 0; i < 4; i++)
            {
                Rectangle btnR = new Rectangle(cx + i * (pillCtrlW + gap), ctrlY, pillCtrlW, controlsH);
                bool isPlay = (i == 1);
                Color bg = isPlay ? Palette.Accent : Palette.Elevated;
                Color border = isPlay ? Palette.Accent : Palette.Border;
                Color fg = isPlay ? Palette.AccentText : Palette.TextSecondary;

                using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(btnR, 7))
                using (SolidBrush bb = new SolidBrush(bg))
                using (Pen bpen = new Pen(border, 1f))
                {
                    g.FillPath(bb, bp);
                    g.DrawPath(bpen, bp);
                }

                if (i == 0) DrawMediaPrevGlyph(g, btnR, fg);
                else if (i == 1) DrawMediaPlayGlyph(g, btnR, fg);
                else if (i == 2) DrawMediaNextGlyph(g, btnR, fg);
                else DrawSpeakerGlyph(g, btnR, fg);
            }
        }

        private void DrawCollapsedRail(Graphics g, Rectangle r)
        {
            DrawCardSurface(g, r, 10);

            int pad = 7;
            int size = Math.Max(24, Math.Min(36, r.Width - pad * 2));
            int gap = 8;
            int totalH = size * 5 + gap * 4;
            int startX = r.X + (r.Width - size) / 2;
            int startY = r.Y + (r.Height - totalH) / 2;
            if (startY < r.Y + 8)
            {
                gap = 5;
                totalH = size * 5 + gap * 4;
                startY = r.Y + Math.Max(6, (r.Height - totalH) / 2);
            }

            for (int i = 0; i < 5; i++)
            {
                Rectangle itemR = new Rectangle(startX, startY + i * (size + gap), size, size);
                bool isPlay = (i == 2);
                Color bg = isPlay ? Palette.Accent : Palette.Elevated;
                Color border = isPlay ? Palette.Accent : Palette.Border;
                Color fg = isPlay ? Palette.AccentText : Palette.TextSecondary;

                using (GraphicsPath ip = ThemeHelper.CreateRoundedRect(itemR, 8))
                using (SolidBrush ib = new SolidBrush(bg))
                using (Pen ipen = new Pen(border, 1f))
                {
                    g.FillPath(ib, ip);
                    g.DrawPath(ipen, ip);
                }

                if (i == 0)
                {
                    DrawDoubleChevronRight(g, itemR, fg);
                }
                else if (i == 1)
                {
                    DrawMusicNoteGlyph(g, itemR, Palette.Muted);
                }
                else if (i == 2)
                {
                    DrawMediaPlayGlyph(g, itemR, fg);
                }
                else if (i == 3)
                {
                    DrawMediaNextGlyph(g, itemR, fg);
                }
                else
                {
                    DrawSpeakerGlyph(g, itemR, fg);
                }
            }
        }

        private void DrawRightGridPanel(Graphics g, Rectangle r)
        {
            DrawCardSurface(g, r, 10);

            // Header
            int pad = 10;
            string title = _collapsedPreview ? "Accesos Rápidos · Contraído" : "Accesos Rápidos";
            Rectangle titleRect = new Rectangle(r.X + pad + 2, r.Y + pad - 1, Math.Max(40, r.Width - pad * 2 - 54), 20);
            TextRenderer.DrawText(
                g,
                title,
                HeaderFont,
                titleRect,
                Palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string countText = string.Format("{0} · {1}×{2}", TileSlots.Count, GridCols, GridRows);
            Rectangle countRect = new Rectangle(r.Right - pad - 60, r.Y + pad - 1, 58, 20);
            TextRenderer.DrawText(
                g,
                countText,
                MetaFont,
                countRect,
                Palette.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            // Empty placeholder slots
            for (int i = 0; i < EmptySlots.Count; i++)
            {
                Rectangle er = EmptySlots[i];
                using (GraphicsPath ep = ThemeHelper.CreateRoundedRect(er, 8))
                using (SolidBrush eb = new SolidBrush(Color.FromArgb(26, 30, 37)))
                using (Pen epen = new Pen(Color.FromArgb(37, 42, 52), 1f))
                {
                    epen.DashStyle = DashStyle.Dot;
                    g.FillPath(eb, ep);
                    g.DrawPath(epen, ep);
                }
            }

            // Active tiles
            for (int i = 0; i < TileSlots.Count; i++)
            {
                TileSlot slot = TileSlots[i];
                bool isDragSource = (IsDragging && i == DragSourceSlot);
                bool isDropTarget = (IsDragging && i == DropTargetSlot && i != DragSourceSlot);
                bool isSelected = (slot.DataIndex == _selectedDataIndex);
                bool isHover = (!IsDragging && i == HoverSlot);

                DrawTile(g, slot.Bounds, slot.Button, isSelected, isHover, isDragSource, isDropTarget, false);
            }
        }

        private void DrawTile(
            Graphics g,
            Rectangle r,
            AppConfig.CustomButtonConfig btn,
            bool isSelected,
            bool isHover,
            bool isDragSource,
            bool isDropTarget,
            bool isGhost)
        {
            if (r.Width < 12 || r.Height < 12) return;

            int radius = _collapsedPreview ? 7 : 8;
            Color fill = Palette.Elevated;
            Color border = Palette.Border;
            float borderWidth = 1f;

            if (isDragSource)
            {
                fill = Color.FromArgb(22, 25, 31);
                border = Palette.BorderStrong;
                borderWidth = 1f;
            }
            else if (isGhost)
            {
                fill = Color.FromArgb(225, Palette.Elevated.R, Palette.Elevated.G, Palette.Elevated.B);
                border = Palette.Accent;
                borderWidth = 1.5f;
            }
            else if (isDropTarget)
            {
                fill = Palette.AccentDim;
                border = Palette.Accent;
                borderWidth = 2f;
            }
            else if (isSelected)
            {
                fill = Palette.AccentDim;
                border = Palette.Accent;
                borderWidth = 1.5f;
            }
            else if (isHover)
            {
                fill = Palette.BtnHover;
                border = Palette.BorderStrong;
                borderWidth = 1f;
            }

            int tileRad = Palette.ControlRadius > 0 ? Palette.ControlRadius : radius;
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(r, tileRad))
            {
                using (SolidBrush b = new SolidBrush(fill))
                {
                    g.FillPath(b, path);
                }

                // Bottom accent color bar if custom hex color is set
                if (!isDragSource && btn != null && !string.IsNullOrEmpty(btn.Color))
                {
                    Color customCol = UiPalette.TryParseHexColor(btn.Color, Color.Empty);
                    if (!customCol.IsEmpty)
                    {
                        Color barCol = isGhost ? Color.FromArgb(210, customCol.R, customCol.G, customCol.B) : customCol;
                        int barInset = 8;
                        if (r.Width > barInset * 2 + 6)
                        {
                            Rectangle barR = new Rectangle(r.X + barInset, r.Bottom - 5, r.Width - barInset * 2, 3);
                            using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(barR, 1))
                            using (SolidBrush bb = new SolidBrush(barCol))
                            {
                                g.FillPath(bb, bp);
                            }
                        }
                    }
                }

                using (Pen p = new Pen(border, borderWidth))
                {
                    if (isDragSource)
                    {
                        p.DashStyle = DashStyle.Dash;
                    }
                    g.DrawPath(p, path);
                }
            }

            if (isDragSource || btn == null)
            {
                return;
            }

            // Corner indicator for CollapsedOnly tiles when viewing collapsed 6x3 mode
            if (_collapsedPreview && btn.CollapsedOnly)
            {
                Rectangle dotR = new Rectangle(r.Right - 9, r.Y + 4, 5, 5);
                using (SolidBrush db = new SolidBrush(Palette.Accent))
                {
                    g.FillEllipse(db, dotR);
                }
            }

            // Compute icon & label layout
            bool showLabel = (r.Height >= 40 && r.Width >= 34);
            int labelH = showLabel ? 17 : 0;
            int bottomBarPad = (!string.IsNullOrEmpty(btn.Color) && !UiPalette.TryParseHexColor(btn.Color, Color.Empty).IsEmpty) ? 5 : 2;
            int topPad = 4;

            int availIconH = r.Height - topPad - labelH - bottomBarPad - 2;
            int iconSize = Math.Min(r.Width - 14, availIconH);
            int maxIcon = _collapsedPreview ? 24 : 30;
            if (iconSize > maxIcon) iconSize = maxIcon;
            if (iconSize < 14) iconSize = 14;

            int contentH = iconSize + (showLabel ? (labelH + 1) : 0);
            int contentY = r.Y + (r.Height - bottomBarPad - contentH) / 2;
            if (contentY < r.Y + topPad) contentY = r.Y + topPad;

            Rectangle iconRect = new Rectangle(r.X + (r.Width - iconSize) / 2, contentY, iconSize, iconSize);

            Bitmap png = GetCachedIcon(btn);
            if (png != null)
            {
                InterpolationMode prevInterp = g.InterpolationMode;
                try
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    if (isGhost)
                    {
                        ColorMatrix cm = new ColorMatrix();
                        cm.Matrix33 = 0.85f;
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ia.SetColorMatrix(cm);
                            g.DrawImage(png, iconRect, 0, 0, png.Width, png.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                    else
                    {
                        g.DrawImage(png, iconRect);
                    }
                }
                finally
                {
                    g.InterpolationMode = prevInterp;
                }
            }
            else
            {
                Color glyphColor = isSelected || isDropTarget ? Palette.Text : Palette.TextSecondary;
                if (isGhost) glyphColor = Color.FromArgb(220, glyphColor.R, glyphColor.G, glyphColor.B);
                DrawVectorGlyph(g, btn, iconRect, glyphColor);
            }

            if (showLabel)
            {
                Rectangle labelRect = new Rectangle(r.X + 3, iconRect.Bottom + 1, r.Width - 6, labelH);
                Color textCol = isSelected || isDropTarget ? Palette.Text : Palette.TextSecondary;
                Font useFont = _collapsedPreview ? MetaFont : LabelFont;
                TextRenderer.DrawText(
                    g,
                    SafeLabel(btn),
                    useFont,
                    labelRect,
                    textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawDragGhost(Graphics g, TileSlot source)
        {
            int gw = DragTileSize.Width;
            int gh = DragTileSize.Height;
            Rectangle ghostRect = new Rectangle(DragCurrentPt.X - gw / 2, DragCurrentPt.Y - gh / 2, gw, gh);

            // Soft drop shadow
            Rectangle shadowRect = new Rectangle(ghostRect.X + 2, ghostRect.Y + 4, gw, gh);
            using (GraphicsPath sp = ThemeHelper.CreateRoundedRect(shadowRect, _collapsedPreview ? 7 : 8))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
            {
                g.FillPath(sb, sp);
            }

            DrawTile(g, ghostRect, source.Button, true, false, false, false, true);
        }

        private void DrawSwipeDots(Graphics g, Rectangle bezel)
        {
            int dotCount = 4;
            int activeDot = 1; // Screen 2 (Botonera)
            int dotSize = 5;
            int gap = 7;
            int totalW = dotCount * dotSize + (dotCount - 1) * gap;
            int startX = bezel.X + (bezel.Width - totalW) / 2;
            int y = bezel.Bottom - 11;

            for (int i = 0; i < dotCount; i++)
            {
                int dx = startX + i * (dotSize + gap);
                if (i == activeDot)
                {
                    int dRad = Palette.DotRadius > 0 ? Palette.DotRadius : 2;
                    using (GraphicsPath dp = ThemeHelper.CreateRoundedRect(new Rectangle(dx - 2, y, dotSize + 4, dotSize), dRad))
                    using (SolidBrush db = new SolidBrush(Palette.Accent))
                    {
                        g.FillPath(db, dp);
                    }
                }
                else
                {
                    using (SolidBrush db = new SolidBrush(Palette.BorderStrong))
                    {
                        if (Palette.ActiveStyle == "console")
                        {
                            using (GraphicsPath dp = ThemeHelper.CreateRoundedRect(new Rectangle(dx, y, dotSize, dotSize), 1))
                            {
                                g.FillPath(db, dp);
                            }
                        }
                        else
                        {
                            g.FillEllipse(db, dx, y, dotSize, dotSize);
                        }
                    }
                }
            }
        }

        private void DrawHiddenStrip(Graphics g)
        {
            using (GraphicsPath sp = ThemeHelper.CreateRoundedRect(HiddenStripRect, 8))
            using (SolidBrush sb = new SolidBrush(Palette.Card))
            using (Pen pen = new Pen(Palette.Border, 1f))
            {
                g.FillPath(sb, sp);
                g.DrawPath(pen, sp);
            }

            TextRenderer.DrawText(
                g,
                "Ocultos:",
                HeaderFont,
                HiddenLabelRect,
                Palette.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            for (int i = 0; i < HiddenChips.Count; i++)
            {
                ChipSlot chip = HiddenChips[i];
                bool isSelected = (!chip.IsOverflow && chip.DataIndex == _selectedDataIndex);
                bool isHover = (!IsDragging && i == HoverChip);

                Color fill = isSelected ? Palette.AccentDim : (isHover ? Palette.BtnHover : Palette.Elevated);
                Color border = isSelected ? Palette.Accent : (isHover ? Palette.BorderStrong : Palette.Border);
                Color fg = isSelected ? Palette.Text : (chip.IsOverflow ? Palette.Muted : Palette.TextSecondary);

                using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(chip.Bounds, 6))
                using (SolidBrush cb = new SolidBrush(fill))
                using (Pen cpen = new Pen(border, isSelected ? 1.5f : 1f))
                {
                    g.FillPath(cb, cp);
                    g.DrawPath(cpen, cp);
                }

                string text = chip.IsOverflow ? string.Format("+{0}", chip.OverflowCount) : SafeLabel(chip.Button);
                TextRenderer.DrawText(
                    g,
                    text,
                    ChipFont,
                    chip.Bounds,
                    fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        // ==================== MONOCHROME VECTOR GLYPHS ====================

        private void DrawVectorGlyph(Graphics g, AppConfig.CustomButtonConfig btn, Rectangle r, Color color)
        {
            string id = ((btn.Id ?? "")).Trim().ToLowerInvariant();
            string icon = ((btn.Icon ?? "")).Trim().ToLowerInvariant();
            string kind = ((btn.Kind ?? "")).Trim().ToLowerInvariant();

            string key = id;
            if (string.IsNullOrEmpty(key)) key = icon;

            float stroke = Math.Max(1.4f, Math.Min(2.0f, r.Width / 14f));
            using (Pen pen = new Pen(color, stroke))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                float x = r.X + 2f;
                float y = r.Y + 2f;
                float w = Math.Max(8f, r.Width - 4f);
                float h = Math.Max(8f, r.Height - 4f);
                float cx = x + w / 2f;
                float cy = y + h / 2f;

                if (key == "games" || icon == "games")
                {
                    // Gamepad
                    Rectangle body = new Rectangle((int)x, (int)(y + h * 0.24f), (int)w, (int)(h * 0.56f));
                    using (GraphicsPath gp = ThemeHelper.CreateRoundedRect(body, Math.Max(3, (int)(h * 0.24f))))
                    {
                        g.DrawPath(pen, gp);
                    }
                    float dcx = x + w * 0.30f;
                    float dcy = body.Top + body.Height * 0.5f;
                    float arm = Math.Max(2f, w * 0.10f);
                    g.DrawLine(pen, dcx - arm, dcy, dcx + arm, dcy);
                    g.DrawLine(pen, dcx, dcy - arm, dcx, dcy + arm);
                    g.FillEllipse(brush, x + w * 0.66f - 1.5f, body.Top + body.Height * 0.38f - 1.5f, 3f, 3f);
                    g.FillEllipse(brush, x + w * 0.78f - 1.5f, body.Top + body.Height * 0.62f - 1.5f, 3f, 3f);
                }
                else if (key == "bluetooth" || icon == "bluetooth")
                {
                    float top = y + h * 0.08f;
                    float bot = y + h * 0.92f;
                    float rw = w * 0.28f;
                    PointF[] pts = new PointF[]
                    {
                        new PointF(cx - rw * 0.8f, cy - h * 0.18f),
                        new PointF(cx + rw, cy + h * 0.18f),
                        new PointF(cx, bot),
                        new PointF(cx, top),
                        new PointF(cx + rw, cy - h * 0.18f),
                        new PointF(cx - rw * 0.8f, cy + h * 0.18f)
                    };
                    g.DrawLines(pen, pts);
                }
                else if (key == "mutemic" || icon == "mutemic")
                {
                    Rectangle mic = new Rectangle((int)(cx - w * 0.18f), (int)(y + h * 0.08f), Math.Max(4, (int)(w * 0.36f)), Math.Max(6, (int)(h * 0.48f)));
                    using (GraphicsPath mp = ThemeHelper.CreateRoundedRect(mic, Math.Max(2, mic.Width / 2)))
                    {
                        g.DrawPath(pen, mp);
                    }
                    g.DrawArc(pen, cx - w * 0.32f, y + h * 0.22f, w * 0.64f, h * 0.48f, 0, 180);
                    g.DrawLine(pen, cx, y + h * 0.70f, cx, y + h * 0.88f);
                    g.DrawLine(pen, cx - w * 0.22f, y + h * 0.88f, cx + w * 0.22f, y + h * 0.88f);
                    g.DrawLine(pen, x + w * 0.12f, y + h * 0.14f, x + w * 0.88f, y + h * 0.84f);
                }
                else if (key == "phone_tv_power" || key == "power" || icon == "power")
                {
                    g.DrawArc(pen, x + w * 0.14f, y + h * 0.16f, w * 0.72f, h * 0.72f, -50, 280);
                    g.DrawLine(pen, cx, y + h * 0.08f, cx, cy);
                }
                else if (key == "phone_usbtether" || icon == "phone_usbtether")
                {
                    g.DrawLine(pen, cx, y + h * 0.14f, cx, y + h * 0.82f);
                    g.FillEllipse(brush, cx - 2.5f, y + h * 0.78f - 2f, 5f, 5f);
                    PointF[] tri = new PointF[]
                    {
                        new PointF(cx, y + h * 0.06f),
                        new PointF(cx - w * 0.14f, y + h * 0.24f),
                        new PointF(cx + w * 0.14f, y + h * 0.24f)
                    };
                    g.FillPolygon(brush, tri);
                    g.DrawLine(pen, cx, y + h * 0.62f, cx - w * 0.26f, y + h * 0.42f);
                    g.FillEllipse(brush, cx - w * 0.26f - 2f, y + h * 0.38f - 2f, 4f, 4f);
                    g.DrawLine(pen, cx, y + h * 0.56f, cx + w * 0.26f, y + h * 0.38f);
                    g.FillRectangle(brush, cx + w * 0.26f - 2f, y + h * 0.34f - 2f, 4f, 4f);
                }
                else if (key == "audiohub" || key == "switchaudio" || icon == "audiohub" || icon == "switchaudio")
                {
                    // Headphones
                    g.DrawArc(pen, x + w * 0.14f, y + h * 0.12f, w * 0.72f, h * 0.68f, 180, 180);
                    Rectangle leftCup = new Rectangle((int)(x + w * 0.10f), (int)(y + h * 0.48f), Math.Max(3, (int)(w * 0.20f)), Math.Max(5, (int)(h * 0.34f)));
                    Rectangle rightCup = new Rectangle((int)(x + w * 0.70f), (int)(y + h * 0.48f), Math.Max(3, (int)(w * 0.20f)), Math.Max(5, (int)(h * 0.34f)));
                    using (GraphicsPath lp = ThemeHelper.CreateRoundedRect(leftCup, 2))
                    using (GraphicsPath rp = ThemeHelper.CreateRoundedRect(rightCup, 2))
                    {
                        g.FillPath(brush, lp);
                        g.FillPath(brush, rp);
                    }
                }
                else if (key == "phone_bright" || icon == "phone_bright")
                {
                    // Sun
                    float sr = Math.Min(w, h) * 0.22f;
                    g.DrawEllipse(pen, cx - sr, cy - sr, sr * 2f, sr * 2f);
                    float r1 = sr * 1.45f;
                    float r2 = Math.Min(w, h) * 0.46f;
                    for (int a = 0; a < 8; a++)
                    {
                        double rad = a * Math.PI / 4.0;
                        g.DrawLine(
                            pen,
                            cx + (float)(Math.Cos(rad) * r1),
                            cy + (float)(Math.Sin(rad) * r1),
                            cx + (float)(Math.Cos(rad) * r2),
                            cy + (float)(Math.Sin(rad) * r2));
                    }
                }
                else if (key == "volmute" || icon == "volmute")
                {
                    DrawSpeakerCore(g, x, y, w * 0.86f, h, pen, brush);
                    g.DrawLine(pen, x + w * 0.68f, cy - h * 0.16f, x + w * 0.92f, cy + h * 0.16f);
                    g.DrawLine(pen, x + w * 0.92f, cy - h * 0.16f, x + w * 0.68f, cy + h * 0.16f);
                }
                else if (key == "clipboard" || icon == "clipboard")
                {
                    Rectangle board = new Rectangle((int)(x + w * 0.16f), (int)(y + h * 0.18f), (int)(w * 0.68f), (int)(h * 0.70f));
                    using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(board, 2))
                    {
                        g.DrawPath(pen, bp);
                    }
                    Rectangle clip = new Rectangle((int)(cx - w * 0.18f), (int)(y + h * 0.08f), Math.Max(4, (int)(w * 0.36f)), Math.Max(3, (int)(h * 0.18f)));
                    using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(clip, 2))
                    {
                        g.FillPath(brush, cp);
                    }
                    g.DrawLine(pen, board.Left + 3, board.Top + board.Height * 0.48f, board.Right - 3, board.Top + board.Height * 0.48f);
                    g.DrawLine(pen, board.Left + 3, board.Top + board.Height * 0.72f, board.Right - 5, board.Top + board.Height * 0.72f);
                }
                else if (key == "free" || kind == "free")
                {
                    // Star / spark
                    PointF[] star = new PointF[10];
                    float outer = Math.Min(w, h) * 0.46f;
                    float inner = outer * 0.44f;
                    for (int i = 0; i < 10; i++)
                    {
                        double rad = -Math.PI / 2.0 + i * Math.PI / 5.0;
                        float radLen = (i % 2 == 0) ? outer : inner;
                        star[i] = new PointF(cx + (float)(Math.Cos(rad) * radLen), cy + (float)(Math.Sin(rad) * radLen));
                    }
                    g.DrawPolygon(pen, star);
                }
                else if (key == "whatsapp" || icon == "whatsapp")
                {
                    g.DrawEllipse(pen, x + w * 0.12f, y + h * 0.10f, w * 0.76f, h * 0.72f);
                    PointF[] tail = new PointF[]
                    {
                        new PointF(x + w * 0.24f, y + h * 0.72f),
                        new PointF(x + w * 0.12f, y + h * 0.90f),
                        new PointF(x + w * 0.36f, y + h * 0.80f)
                    };
                    g.DrawLines(pen, tail);
                    g.DrawArc(pen, x + w * 0.32f, y + h * 0.28f, w * 0.36f, h * 0.36f, 20, 160);
                }
                else if (key == "discord" || icon == "discord")
                {
                    Rectangle chat = new Rectangle((int)(x + w * 0.10f), (int)(y + h * 0.20f), (int)(w * 0.80f), (int)(h * 0.56f));
                    using (GraphicsPath dp = ThemeHelper.CreateRoundedRect(chat, Math.Max(3, (int)(h * 0.20f))))
                    {
                        g.DrawPath(pen, dp);
                    }
                    g.FillEllipse(brush, x + w * 0.33f - 2f, cy - 2f, 4f, 4f);
                    g.FillEllipse(brush, x + w * 0.67f - 2f, cy - 2f, 4f, 4f);
                }
                else if (key == "stremio" || icon == "stremio")
                {
                    PointF[] diamond = new PointF[]
                    {
                        new PointF(cx, y + h * 0.08f),
                        new PointF(x + w * 0.92f, cy),
                        new PointF(cx, y + h * 0.92f),
                        new PointF(x + w * 0.08f, cy)
                    };
                    g.DrawPolygon(pen, diamond);
                    DrawMediaPlayGlyph(g, new Rectangle((int)(cx - w * 0.20f), (int)(cy - h * 0.20f), (int)(w * 0.44f), (int)(h * 0.40f)), color);
                }
                else if (key == "ytmusic" || icon == "ytmusic")
                {
                    g.DrawEllipse(pen, x + w * 0.10f, y + h * 0.10f, w * 0.80f, h * 0.80f);
                    DrawMediaPlayGlyph(g, new Rectangle((int)(cx - w * 0.18f), (int)(cy - h * 0.20f), (int)(w * 0.42f), (int)(h * 0.40f)), color);
                }
                else if (key == "pip" || icon == "pip")
                {
                    Rectangle outer = new Rectangle((int)(x + w * 0.08f), (int)(y + h * 0.16f), (int)(w * 0.84f), (int)(h * 0.68f));
                    using (GraphicsPath op = ThemeHelper.CreateRoundedRect(outer, 2))
                    {
                        g.DrawPath(pen, op);
                    }
                    Rectangle inner = new Rectangle(outer.Right - Math.Max(6, (int)(w * 0.38f)) - 2, outer.Bottom - Math.Max(5, (int)(h * 0.30f)) - 2, Math.Max(6, (int)(w * 0.38f)), Math.Max(5, (int)(h * 0.30f)));
                    g.FillRectangle(brush, inner);
                }
                else if (key == "phone_dim" || icon == "phone_dim")
                {
                    // Crescent moon
                    g.DrawArc(pen, x + w * 0.16f, y + h * 0.12f, w * 0.72f, h * 0.76f, 55, 250);
                    g.DrawArc(pen, x + w * 0.36f, y + h * 0.14f, w * 0.50f, h * 0.60f, 100, 175);
                }
                else if (key == "phone_flashlight" || icon == "phone_flashlight")
                {
                    PointF[] head = new PointF[]
                    {
                        new PointF(x + w * 0.26f, y + h * 0.14f),
                        new PointF(x + w * 0.74f, y + h * 0.14f),
                        new PointF(x + w * 0.60f, y + h * 0.42f),
                        new PointF(x + w * 0.40f, y + h * 0.42f)
                    };
                    g.DrawPolygon(pen, head);
                    Rectangle handle = new Rectangle((int)(x + w * 0.40f), (int)(y + h * 0.42f), Math.Max(4, (int)(w * 0.20f)), Math.Max(6, (int)(h * 0.46f)));
                    using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(handle, 2))
                    {
                        g.DrawPath(pen, hp);
                    }
                    g.FillEllipse(brush, cx - 1.5f, handle.Top + handle.Height * 0.35f - 1.5f, 3f, 3f);
                }
                else if (key == "screenshot" || key == "snip" || icon == "screenshot" || icon == "snip")
                {
                    // Camera / crop corners
                    float cLen = Math.Min(w, h) * 0.26f;
                    g.DrawLine(pen, x + w * 0.10f, y + h * 0.18f, x + w * 0.10f + cLen, y + h * 0.18f);
                    g.DrawLine(pen, x + w * 0.10f, y + h * 0.18f, x + w * 0.10f, y + h * 0.18f + cLen);
                    g.DrawLine(pen, x + w * 0.90f, y + h * 0.18f, x + w * 0.90f - cLen, y + h * 0.18f);
                    g.DrawLine(pen, x + w * 0.90f, y + h * 0.18f, x + w * 0.90f, y + h * 0.18f + cLen);
                    g.DrawLine(pen, x + w * 0.10f, y + h * 0.82f, x + w * 0.10f + cLen, y + h * 0.82f);
                    g.DrawLine(pen, x + w * 0.10f, y + h * 0.82f, x + w * 0.10f, y + h * 0.82f - cLen);
                    g.DrawLine(pen, x + w * 0.90f, y + h * 0.82f, x + w * 0.90f - cLen, y + h * 0.82f);
                    g.DrawLine(pen, x + w * 0.90f, y + h * 0.82f, x + w * 0.90f, y + h * 0.82f - cLen);
                    float cr = Math.Min(w, h) * 0.14f;
                    g.DrawEllipse(pen, cx - cr, cy - cr, cr * 2f, cr * 2f);
                }
                else if (key == "desktop" || icon == "desktop")
                {
                    Rectangle mon = new Rectangle((int)(x + w * 0.08f), (int)(y + h * 0.14f), (int)(w * 0.84f), (int)(h * 0.56f));
                    using (GraphicsPath mp = ThemeHelper.CreateRoundedRect(mon, 2))
                    {
                        g.DrawPath(pen, mp);
                    }
                    g.DrawLine(pen, cx, mon.Bottom, cx, y + h * 0.84f);
                    g.DrawLine(pen, cx - w * 0.22f, y + h * 0.84f, cx + w * 0.22f, y + h * 0.84f);
                }
                else if (key == "settings" || icon == "settings")
                {
                    float sr = Math.Min(w, h) * 0.22f;
                    g.DrawEllipse(pen, cx - sr, cy - sr, sr * 2f, sr * 2f);
                    float r1 = sr * 1.18f;
                    float r2 = Math.Min(w, h) * 0.44f;
                    for (int a = 0; a < 6; a++)
                    {
                        double rad = a * Math.PI / 3.0;
                        g.DrawLine(
                            pen,
                            cx + (float)(Math.Cos(rad) * r1),
                            cy + (float)(Math.Sin(rad) * r1),
                            cx + (float)(Math.Cos(rad) * r2),
                            cy + (float)(Math.Sin(rad) * r2));
                    }
                }
                else if (key == "taskmgr" || icon == "taskmgr")
                {
                    Rectangle frame = new Rectangle((int)(x + w * 0.08f), (int)(y + h * 0.16f), (int)(w * 0.84f), (int)(h * 0.68f));
                    using (GraphicsPath fp = ThemeHelper.CreateRoundedRect(frame, 2))
                    {
                        g.DrawPath(pen, fp);
                    }
                    PointF[] pulse = new PointF[]
                    {
                        new PointF(frame.Left + 2, cy + 1),
                        new PointF(x + w * 0.36f, cy + 1),
                        new PointF(x + w * 0.48f, y + h * 0.28f),
                        new PointF(x + w * 0.60f, y + h * 0.72f),
                        new PointF(x + w * 0.70f, cy + 1),
                        new PointF(frame.Right - 2, cy + 1)
                    };
                    g.DrawLines(pen, pulse);
                }
                else if (kind == "macro" || icon == "macro")
                {
                    // Keyboard / macro bolt
                    PointF[] bolt = new PointF[]
                    {
                        new PointF(cx + w * 0.06f, y + h * 0.08f),
                        new PointF(x + w * 0.22f, cy + h * 0.04f),
                        new PointF(cx + w * 0.02f, cy + h * 0.04f),
                        new PointF(cx - w * 0.08f, y + h * 0.92f),
                        new PointF(x + w * 0.78f, cy - h * 0.04f),
                        new PointF(cx - w * 0.02f, cy - h * 0.04f)
                    };
                    g.DrawPolygon(pen, bolt);
                }
                else if (kind == "url" || icon == "url")
                {
                    // Globe
                    float gr = Math.Min(w, h) * 0.40f;
                    g.DrawEllipse(pen, cx - gr, cy - gr, gr * 2f, gr * 2f);
                    g.DrawEllipse(pen, cx - gr * 0.46f, cy - gr, gr * 0.92f, gr * 2f);
                    g.DrawLine(pen, cx - gr, cy, cx + gr, cy);
                }
                else
                {
                    // Fallback rounded square
                    Rectangle sq = new Rectangle((int)(x + w * 0.14f), (int)(y + h * 0.14f), (int)(w * 0.72f), (int)(h * 0.72f));
                    using (GraphicsPath sp = ThemeHelper.CreateRoundedRect(sq, 3))
                    {
                        g.DrawPath(pen, sp);
                    }
                    g.FillEllipse(brush, cx - 2f, cy - 2f, 4f, 4f);
                }
            }
        }

        private void DrawMusicNoteGlyph(Graphics g, Rectangle r, Color color)
        {
            float size = Math.Max(12f, Math.Min(r.Width, r.Height) * 0.42f);
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (Pen pen = new Pen(color, Math.Max(1.5f, size / 11f)))
            using (SolidBrush b = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float x1 = cx - size * 0.22f;
                float x2 = cx + size * 0.26f;
                float yTop1 = cy - size * 0.34f;
                float yTop2 = cy - size * 0.44f;
                float yBot1 = cy + size * 0.28f;
                float yBot2 = cy + size * 0.18f;

                g.DrawLine(pen, x1, yTop1, x1, yBot1);
                g.DrawLine(pen, x2, yTop2, x2, yBot2);
                g.DrawLine(pen, x1, yTop1, x2, yTop2);
                float hw = Math.Max(4f, size * 0.28f);
                float hh = Math.Max(3f, size * 0.20f);
                g.FillEllipse(b, x1 - hw + 1f, yBot1 - hh / 2f, hw, hh);
                g.FillEllipse(b, x2 - hw + 1f, yBot2 - hh / 2f, hw, hh);
            }
        }

        private void DrawDoubleChevronLeft(Graphics g, Rectangle r, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (Pen pen = new Pen(color, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[] { new PointF(cx - 1f, cy - 3.5f), new PointF(cx - 4.5f, cy), new PointF(cx - 1f, cy + 3.5f) });
                g.DrawLines(pen, new PointF[] { new PointF(cx + 3.5f, cy - 3.5f), new PointF(cx, cy), new PointF(cx + 3.5f, cy + 3.5f) });
            }
        }

        private void DrawDoubleChevronRight(Graphics g, Rectangle r, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (Pen pen = new Pen(color, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[] { new PointF(cx - 3.5f, cy - 3.5f), new PointF(cx, cy), new PointF(cx - 3.5f, cy + 3.5f) });
                g.DrawLines(pen, new PointF[] { new PointF(cx + 1f, cy - 3.5f), new PointF(cx + 4.5f, cy), new PointF(cx + 1f, cy + 3.5f) });
            }
        }

        private void DrawMediaPlayGlyph(Graphics g, Rectangle r, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float s = Math.Max(4f, Math.Min(r.Width, r.Height) * 0.30f);
            PointF[] tri = new PointF[]
            {
                new PointF(cx - s * 0.65f, cy - s),
                new PointF(cx + s * 0.95f, cy),
                new PointF(cx - s * 0.65f, cy + s)
            };
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillPolygon(b, tri);
            }
        }

        private void DrawMediaPrevGlyph(Graphics g, Rectangle r, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float s = Math.Max(4f, Math.Min(r.Width, r.Height) * 0.28f);
            using (SolidBrush b = new SolidBrush(color))
            using (Pen p = new Pen(color, 1.8f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - s * 0.9f, cy - s, cx - s * 0.9f, cy + s);
                PointF[] tri = new PointF[]
                {
                    new PointF(cx + s * 0.85f, cy - s),
                    new PointF(cx - s * 0.45f, cy),
                    new PointF(cx + s * 0.85f, cy + s)
                };
                g.FillPolygon(b, tri);
            }
        }

        private void DrawMediaNextGlyph(Graphics g, Rectangle r, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float s = Math.Max(4f, Math.Min(r.Width, r.Height) * 0.28f);
            using (SolidBrush b = new SolidBrush(color))
            using (Pen p = new Pen(color, 1.8f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx + s * 0.9f, cy - s, cx + s * 0.9f, cy + s);
                PointF[] tri = new PointF[]
                {
                    new PointF(cx - s * 0.85f, cy - s),
                    new PointF(cx + s * 0.45f, cy),
                    new PointF(cx - s * 0.85f, cy + s)
                };
                g.FillPolygon(b, tri);
            }
        }

        private void DrawSpeakerGlyph(Graphics g, Rectangle r, Color color)
        {
            float s = Math.Max(10f, Math.Min(r.Width, r.Height) * 0.44f);
            float x = r.X + (r.Width - s) / 2f;
            float y = r.Y + (r.Height - s) / 2f;
            using (Pen pen = new Pen(color, 1.4f))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                DrawSpeakerCore(g, x, y, s, s, pen, brush);
                g.DrawArc(pen, x + s * 0.50f, y + s * 0.24f, s * 0.40f, s * 0.52f, -55, 110);
            }
        }

        private void DrawSpeakerCore(Graphics g, float x, float y, float w, float h, Pen pen, SolidBrush brush)
        {
            PointF[] spk = new PointF[]
            {
                new PointF(x + w * 0.10f, y + h * 0.36f),
                new PointF(x + w * 0.30f, y + h * 0.36f),
                new PointF(x + w * 0.58f, y + h * 0.16f),
                new PointF(x + w * 0.58f, y + h * 0.84f),
                new PointF(x + w * 0.30f, y + h * 0.64f),
                new PointF(x + w * 0.10f, y + h * 0.64f)
            };
            g.FillPolygon(brush, spk);
        }

        // ==================== HIT-TESTING & DRAG-AND-DROP ====================

        private int HitTestTile(Point pt)
        {
            for (int i = 0; i < TileSlots.Count; i++)
            {
                if (TileSlots[i].Bounds.Contains(pt)) return i;
            }
            return -1;
        }

        private int HitTestChip(Point pt)
        {
            for (int i = 0; i < HiddenChips.Count; i++)
            {
                if (HiddenChips[i].Bounds.Contains(pt)) return i;
            }
            return -1;
        }

        private int FindDropTargetSlot(Point pt)
        {
            int direct = HitTestTile(pt);
            if (direct >= 0) return direct;

            Rectangle expandedGrid = GridAreaRect;
            expandedGrid.Inflate(18, 18);
            if (!expandedGrid.Contains(pt) || TileSlots.Count == 0) return -1;

            int bestSlot = -1;
            double bestDistSq = double.MaxValue;
            for (int i = 0; i < TileSlots.Count; i++)
            {
                Rectangle b = TileSlots[i].Bounds;
                double cx = b.X + b.Width / 2.0;
                double cy = b.Y + b.Height / 2.0;
                double dx = pt.X - cx;
                double dy = pt.Y - cy;
                double distSq = dx * dx + dy * dy;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestSlot = i;
                }
            }
            return bestSlot;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            this.Focus();

            int tileIdx = HitTestTile(e.Location);
            if (tileIdx >= 0)
            {
                TileSlot slot = TileSlots[tileIdx];
                _selectedDataIndex = slot.DataIndex;
                RaiseSelectionChanged(slot.DataIndex);

                DragCandidate = true;
                IsDragging = false;
                DragStartPt = e.Location;
                DragCurrentPt = e.Location;
                DragSourceSlot = tileIdx;
                DragSourceDataIndex = slot.DataIndex;
                DropTargetSlot = tileIdx;
                this.Capture = true;
                this.Invalidate();
                return;
            }

            int chipIdx = HitTestChip(e.Location);
            if (chipIdx >= 0)
            {
                ChipSlot chip = HiddenChips[chipIdx];
                _selectedDataIndex = chip.DataIndex;
                RaiseSelectionChanged(chip.DataIndex);
                this.Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (DragCandidate)
            {
                if (!IsDragging)
                {
                    int dx = e.X - DragStartPt.X;
                    int dy = e.Y - DragStartPt.Y;
                    if (dx * dx + dy * dy > 36) // > 6px
                    {
                        IsDragging = true;
                        this.Cursor = Cursors.SizeAll;
                    }
                }

                if (IsDragging)
                {
                    DragCurrentPt = e.Location;
                    DropTargetSlot = FindDropTargetSlot(e.Location);
                    this.Invalidate();
                }
                return;
            }

            int prevTile = HoverSlot;
            int prevChip = HoverChip;
            HoverSlot = HitTestTile(e.Location);
            HoverChip = (HoverSlot >= 0) ? -1 : HitTestChip(e.Location);

            if (HoverSlot >= 0 || HoverChip >= 0)
            {
                this.Cursor = Cursors.Hand;
            }
            else
            {
                this.Cursor = Cursors.Default;
            }

            if (prevTile != HoverSlot || prevChip != HoverChip)
            {
                this.Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            if (IsDragging)
            {
                int fromDataIdx = DragSourceDataIndex;
                int srcSlot = DragSourceSlot;
                int targetSlot = DropTargetSlot;
                CancelDragInternal(true);

                if (targetSlot >= 0 && targetSlot != srcSlot && targetSlot < TileSlots.Count)
                {
                    int toDataIdx = TileSlots[targetSlot].DataIndex;
                    if (fromDataIdx >= 0 && toDataIdx >= 0 && fromDataIdx != toDataIdx)
                    {
                        RaiseOrderChanged(fromDataIdx, toDataIdx);
                    }
                }
                return;
            }

            if (DragCandidate)
            {
                CancelDragInternal(true);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!IsDragging && (HoverSlot != -1 || HoverChip != -1))
            {
                HoverSlot = -1;
                HoverChip = -1;
                this.Cursor = Cursors.Default;
                this.Invalidate();
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!this.Capture && (DragCandidate || IsDragging))
            {
                CancelDragInternal(false);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && (DragCandidate || IsDragging))
            {
                CancelDragInternal(true);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        private void CancelDragInternal(bool releaseCapture)
        {
            bool changed = DragCandidate || IsDragging;
            DragCandidate = false;
            IsDragging = false;
            DragSourceSlot = -1;
            DragSourceDataIndex = -1;
            DropTargetSlot = -1;
            this.Cursor = Cursors.Default;
            if (releaseCapture && this.Capture)
            {
                this.Capture = false;
            }
            if (changed)
            {
                this.Invalidate();
            }
        }

        private void RaiseSelectionChanged(int dataIndex)
        {
            EventHandler<DeckSelectionEventArgs> handler = SelectionChanged;
            if (handler != null)
            {
                handler(this, new DeckSelectionEventArgs(dataIndex));
            }
        }

        private void RaiseOrderChanged(int fromDataIdx, int toDataIdx)
        {
            EventHandler<DeckReorderEventArgs> handler = OrderChanged;
            if (handler != null)
            {
                handler(this, new DeckReorderEventArgs(fromDataIdx, toDataIdx));
            }
        }
    }
}
