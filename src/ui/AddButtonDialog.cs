using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== ADD / CONFIGURE BUTTON PRESET DIALOG ====================
    class ButtonPreset
    {
        public string Id;
        public string Label;
        public string Category;
        public string Description;
        public string Kind;
        public string Target;
        public string Icon;

        public ButtonPreset(string id, string label, string category, string description, string kind, string target, string icon)
        {
            Id = id;
            Label = label;
            Category = category;
            Description = description;
            Kind = kind;
            Target = target;
            Icon = icon;
        }
    }

    class AddButtonPresetDialog : Form
    {
        public ButtonPreset SelectedPreset = null;
        public bool CreateFromScratch = false;
        public bool CreateMacro = false;

        private UiPalette Palette;
        private TextBox FilterBox;
        private Label FilterCueLbl;
        private FlatInputHost FilterHost;
        private CardPanel ListFrame;
        private ListBox PresetList;
        private Label EmptyStateLbl;
        private FlatButton AddBtn;
        private FlatButton CancelBtn;
        private FlatButton ScratchBtn;
        private FlatButton MacroBtn;

        private string ActiveCategory = "Todos";
        private int HoveredIndex = -1;
        private List<FlatButton> CatButtons = new List<FlatButton>();
        private List<ButtonPreset> AllPresets = new List<ButtonPreset>();
        private List<ButtonPreset> FilteredPresets = new List<ButtonPreset>();

        // 3 sizes max (12.5pt, 9.5pt, 8.5pt), 2 weights (Regular, Bold)
        private Font TitleFont;
        private Font BodyFont;
        private Font BodyBoldFont;
        private Font MetaFont;
        private Font MetaBoldFont;

        public AddButtonPresetDialog(UiPalette palette)
        {
            Palette = palette;
            BuildPresets();

            TitleFont = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            BodyFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            BodyBoldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            MetaFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            MetaBoldFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);

            this.Text = "Agregar botón";
            this.ClientSize = new Size(560, 580);
            this.MinimumSize = new Size(500, 480);
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.BackColor = Palette.Bg;
            this.ForeColor = Palette.Text;
            this.Font = BodyFont;
            this.Padding = new Padding(24);
            this.DoubleBuffered = true;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.BackColor = Color.Transparent;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 0: Header
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 1: Category chips
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 2: Search input
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));  // 3: Preset list
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 4: Custom creation buttons
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 5: Footer actions
            this.Controls.Add(root);

            // --- Header ---
            Panel headerPanel = new Panel();
            headerPanel.Dock = DockStyle.Top;
            headerPanel.AutoSize = true;
            headerPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            headerPanel.BackColor = Color.Transparent;
            headerPanel.Margin = new Padding(0, 0, 0, 14);

            Label titleLbl = new Label();
            titleLbl.Text = "Agregar botón";
            titleLbl.Font = TitleFont;
            titleLbl.ForeColor = Palette.Text;
            titleLbl.AutoSize = true;
            titleLbl.Location = new Point(0, 0);
            headerPanel.Controls.Add(titleLbl);

            Label subLbl = new Label();
            subLbl.Text = "Elegí un acceso predeterminado o creá un acceso propio / macro de teclado.";
            subLbl.Font = MetaFont;
            subLbl.ForeColor = Palette.Muted;
            subLbl.AutoSize = true;
            subLbl.Location = new Point(0, 26);
            headerPanel.Controls.Add(subLbl);

            root.Controls.Add(headerPanel, 0, 0);

            // --- Category filter chips ---
            FlowLayoutPanel catFlow = new FlowLayoutPanel();
            catFlow.Dock = DockStyle.Top;
            catFlow.AutoSize = true;
            catFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            catFlow.WrapContents = true;
            catFlow.FlowDirection = FlowDirection.LeftToRight;
            catFlow.BackColor = Color.Transparent;
            catFlow.Margin = new Padding(0, 0, 0, 10);

            string[] cats = new string[] { "Todos", "Celular", "Sistema", "Audio", "PCMonitor", "Apps y Webs" };
            for (int i = 0; i < cats.Length; i++)
            {
                string cat = cats[i];
                FlatButton cb = new FlatButton();
                cb.Text = cat;
                cb.Tag = cat;
                cb.Font = MetaBoldFont;
                cb.CornerRadius = 8;
                cb.ApplyPalette(Palette);
                Size measured = TextRenderer.MeasureText(cat, MetaBoldFont);
                cb.Size = new Size(Math.Max(58, measured.Width + 22), 28);
                cb.Margin = new Padding(0, 0, 6, 4);
                cb.Cursor = Cursors.Hand;
                cb.Click += delegate
                {
                    ActiveCategory = cat;
                    UpdateCategoryButtons();
                    RefilterList();
                    if (FilterBox != null) FilterBox.Focus();
                };
                catFlow.Controls.Add(cb);
                CatButtons.Add(cb);
            }
            root.Controls.Add(catFlow, 0, 1);

            // --- Search input ---
            FilterHost = new FlatInputHost();
            FilterHost.Dock = DockStyle.Top;
            FilterHost.Height = 36;
            FilterHost.CornerRadius = 8;
            FilterHost.Padding = new Padding(10, 7, 10, 7);
            FilterHost.Margin = new Padding(0, 0, 0, 12);
            FilterHost.ApplyPalette(Palette);

            Panel filterInner = new Panel();
            filterInner.Dock = DockStyle.Fill;
            filterInner.BackColor = Palette.Input;

            FilterBox = new TextBox();
            FilterBox.Dock = DockStyle.Fill;
            FilterBox.BorderStyle = BorderStyle.None;
            FilterBox.BackColor = Palette.Input;
            FilterBox.ForeColor = Palette.Text;
            FilterBox.Font = BodyFont;
            FilterBox.TabIndex = 0;
            FilterBox.TextChanged += delegate
            {
                UpdateFilterCue();
                RefilterList();
            };
            FilterBox.Enter += delegate { UpdateFilterCue(); };
            FilterBox.Leave += delegate { UpdateFilterCue(); };
            FilterBox.KeyDown += FilterBox_KeyDown;

            FilterCueLbl = new Label();
            FilterCueLbl.Text = "Buscar por nombre, categoría o descripción...";
            FilterCueLbl.Font = BodyFont;
            FilterCueLbl.ForeColor = Palette.Muted;
            FilterCueLbl.BackColor = Palette.Input;
            FilterCueLbl.Dock = DockStyle.Fill;
            FilterCueLbl.TextAlign = ContentAlignment.MiddleLeft;
            FilterCueLbl.Cursor = Cursors.IBeam;
            FilterCueLbl.Click += delegate { FilterBox.Focus(); };

            filterInner.Controls.Add(FilterBox);
            filterInner.Controls.Add(FilterCueLbl);
            FilterCueLbl.BringToFront();
            FilterHost.Controls.Add(filterInner);
            FilterHost.BindInput(FilterBox);

            root.Controls.Add(FilterHost, 0, 2);

            // --- Preset list container ---
            ListFrame = new CardPanel();
            ListFrame.Dock = DockStyle.Fill;
            ListFrame.BackColor = Palette.Card;
            ListFrame.FillColor = Palette.Card;
            ListFrame.BorderColor = Palette.Border;
            ListFrame.BorderThickness = 1;
            ListFrame.CornerRadius = 10;
            ListFrame.Padding = new Padding(2, 6, 2, 6);
            ListFrame.Margin = new Padding(0, 0, 0, 14);
            ListFrame.MinimumSize = new Size(0, 180);

            PresetList = new ListBox();
            PresetList.Dock = DockStyle.Fill;
            PresetList.BorderStyle = BorderStyle.None;
            PresetList.BackColor = Palette.Card;
            PresetList.ForeColor = Palette.Text;
            PresetList.DrawMode = DrawMode.OwnerDrawFixed;
            PresetList.ItemHeight = 52;
            PresetList.IntegralHeight = false;
            PresetList.TabIndex = 1;
            PresetList.DrawItem += DrawPresetItem;
            PresetList.SelectedIndexChanged += delegate
            {
                UpdateAddButtonState();
            };
            PresetList.MouseMove += PresetList_MouseMove;
            PresetList.MouseLeave += PresetList_MouseLeave;
            PresetList.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (PresetList.IndexFromPoint(e.Location) < 0) return;
                ConfirmSelected();
            };
            PresetList.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    if (FilteredPresets.Count > 0 && PresetList.SelectedIndex >= 0)
                    {
                        ConfirmSelected();
                    }
                }
            };

            EmptyStateLbl = new Label();
            EmptyStateLbl.Dock = DockStyle.Fill;
            EmptyStateLbl.Text = "No se encontraron botones para este filtro.";
            EmptyStateLbl.Font = BodyFont;
            EmptyStateLbl.ForeColor = Palette.Muted;
            EmptyStateLbl.BackColor = Palette.Card;
            EmptyStateLbl.TextAlign = ContentAlignment.MiddleCenter;
            EmptyStateLbl.Visible = false;

            ListFrame.Controls.Add(PresetList);
            ListFrame.Controls.Add(EmptyStateLbl);
            root.Controls.Add(ListFrame, 0, 3);

            // --- Custom creation secondary actions ---
            TableLayoutPanel customRow = new TableLayoutPanel();
            customRow.Dock = DockStyle.Top;
            customRow.ColumnCount = 2;
            customRow.RowCount = 1;
            customRow.Height = 36;
            customRow.BackColor = Color.Transparent;
            customRow.Margin = new Padding(0, 0, 0, 12);
            customRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            customRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            customRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            ScratchBtn = new FlatButton();
            ScratchBtn.Text = "Crear acceso propio";
            ScratchBtn.Variant = "secondary";
            ScratchBtn.CornerRadius = 8;
            ScratchBtn.Font = BodyBoldFont;
            ScratchBtn.Dock = DockStyle.Fill;
            ScratchBtn.Margin = new Padding(0, 0, 4, 0);
            ScratchBtn.ApplyPalette(Palette);
            ScratchBtn.Click += delegate
            {
                CreateFromScratch = true;
                CreateMacro = false;
                SelectedPreset = null;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            MacroBtn = new FlatButton();
            MacroBtn.Text = "Crear macro";
            MacroBtn.Variant = "secondary";
            MacroBtn.CornerRadius = 8;
            MacroBtn.Font = BodyBoldFont;
            MacroBtn.Dock = DockStyle.Fill;
            MacroBtn.Margin = new Padding(4, 0, 0, 0);
            MacroBtn.ApplyPalette(Palette);
            MacroBtn.Click += delegate
            {
                CreateMacro = true;
                CreateFromScratch = false;
                SelectedPreset = null;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            customRow.Controls.Add(ScratchBtn, 0, 0);
            customRow.Controls.Add(MacroBtn, 1, 0);
            root.Controls.Add(customRow, 0, 4);

            // --- Footer: divider + Cancelar / Agregar ---
            Panel footerWrap = new Panel();
            footerWrap.Dock = DockStyle.Top;
            footerWrap.Height = 49;
            footerWrap.BackColor = Color.Transparent;
            footerWrap.Margin = new Padding(0);

            Panel divider = new Panel();
            divider.Dock = DockStyle.Top;
            divider.Height = 1;
            divider.BackColor = Palette.Border;
            footerWrap.Controls.Add(divider);

            Panel footerRow = new Panel();
            footerRow.Dock = DockStyle.Fill;
            footerRow.BackColor = Color.Transparent;
            footerRow.Padding = new Padding(0, 12, 0, 0);

            AddBtn = new FlatButton();
            AddBtn.Text = "Agregar";
            AddBtn.Variant = "primary";
            AddBtn.CornerRadius = 8;
            AddBtn.Font = BodyBoldFont;
            AddBtn.Size = new Size(116, 36);
            AddBtn.Dock = DockStyle.Right;
            AddBtn.ApplyPalette(Palette);
            AddBtn.Click += delegate { ConfirmSelected(); };

            Panel btnGap = new Panel();
            btnGap.Width = 8;
            btnGap.Dock = DockStyle.Right;
            btnGap.BackColor = Color.Transparent;

            CancelBtn = new FlatButton();
            CancelBtn.Text = "Cancelar";
            CancelBtn.Variant = "ghost";
            CancelBtn.CornerRadius = 8;
            CancelBtn.Font = BodyFont;
            CancelBtn.Size = new Size(96, 36);
            CancelBtn.Dock = DockStyle.Right;
            CancelBtn.ApplyPalette(Palette);
            CancelBtn.Click += delegate
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            footerRow.Controls.Add(CancelBtn);
            footerRow.Controls.Add(btnGap);
            footerRow.Controls.Add(AddBtn);
            footerWrap.Controls.Add(footerRow);
            footerRow.BringToFront();

            root.Controls.Add(footerWrap, 0, 5);

            // Do not set AcceptButton globally so Enter inside empty FilterBox never submits awkwardly.
            this.CancelButton = CancelBtn;
            this.ActiveControl = FilterBox;

            UpdateCategoryButtons();
            RefilterList();
            UpdateFilterCue();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyDarkTitleBar(this.Handle);
        }

        private void UpdateFilterCue()
        {
            if (FilterCueLbl == null || FilterBox == null) return;
            bool showCue = string.IsNullOrEmpty(FilterBox.Text);
            FilterCueLbl.Visible = showCue;
            if (!showCue)
            {
                FilterBox.BringToFront();
            }
            else
            {
                FilterCueLbl.BringToFront();
            }
        }

        private void FilterBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                if (FilteredPresets.Count > 0)
                {
                    if (PresetList.SelectedIndex < 0)
                    {
                        PresetList.SelectedIndex = 0;
                    }
                    ConfirmSelected();
                }
                else
                {
                    FilterBox.Focus();
                }
            }
            else if (e.KeyCode == Keys.Down)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                if (FilteredPresets.Count > 0)
                {
                    int next = PresetList.SelectedIndex + 1;
                    if (next >= FilteredPresets.Count) next = FilteredPresets.Count - 1;
                    PresetList.SelectedIndex = next;
                }
            }
            else if (e.KeyCode == Keys.Up)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                if (FilteredPresets.Count > 0)
                {
                    int prev = PresetList.SelectedIndex - 1;
                    if (prev < 0) prev = 0;
                    PresetList.SelectedIndex = prev;
                }
            }
        }

        private void PresetList_MouseMove(object sender, MouseEventArgs e)
        {
            int idx = PresetList.IndexFromPoint(e.Location);
            if (idx < 0 || idx >= FilteredPresets.Count) idx = -1;
            if (idx != HoveredIndex)
            {
                int prev = HoveredIndex;
                HoveredIndex = idx;
                InvalidatePresetRow(prev);
                InvalidatePresetRow(HoveredIndex);
                PresetList.Cursor = (HoveredIndex >= 0) ? Cursors.Hand : Cursors.Default;
            }
        }

        private void PresetList_MouseLeave(object sender, EventArgs e)
        {
            if (HoveredIndex != -1)
            {
                int prev = HoveredIndex;
                HoveredIndex = -1;
                InvalidatePresetRow(prev);
                PresetList.Cursor = Cursors.Default;
            }
        }

        private void InvalidatePresetRow(int idx)
        {
            if (idx < 0 || idx >= PresetList.Items.Count) return;
            try
            {
                Rectangle r = PresetList.GetItemRectangle(idx);
                PresetList.Invalidate(r);
            }
            catch { }
        }

        private void UpdateAddButtonState()
        {
            if (AddBtn == null) return;
            AddBtn.Enabled = (PresetList != null && PresetList.SelectedIndex >= 0 && PresetList.SelectedIndex < FilteredPresets.Count);
        }

        private void ConfirmSelected()
        {
            if (PresetList == null) return;
            int idx = PresetList.SelectedIndex;
            if (idx < 0 || idx >= FilteredPresets.Count) return;
            SelectedPreset = FilteredPresets[idx];
            CreateFromScratch = false;
            CreateMacro = false;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void UpdateCategoryButtons()
        {
            for (int i = 0; i < CatButtons.Count; i++)
            {
                FlatButton cb = CatButtons[i];
                bool active = string.Equals(cb.Tag as string, ActiveCategory, StringComparison.OrdinalIgnoreCase);
                cb.Variant = active ? "segmented-active" : "segmented";
                cb.ApplyPalette(Palette);
                cb.Invalidate();
            }
        }

        private void RefilterList()
        {
            string query = (FilterBox != null) ? FilterBox.Text.Trim() : "";
            FilteredPresets.Clear();
            HoveredIndex = -1;
            PresetList.BeginUpdate();
            try
            {
                PresetList.Items.Clear();
                for (int i = 0; i < AllPresets.Count; i++)
                {
                    ButtonPreset p = AllPresets[i];
                    if (ActiveCategory != "Todos" && !string.Equals(p.Category, ActiveCategory, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (!string.IsNullOrEmpty(query))
                    {
                        bool match =
                            (p.Label != null && p.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (p.Category != null && p.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (p.Description != null && p.Description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                        if (!match) continue;
                    }
                    FilteredPresets.Add(p);
                    PresetList.Items.Add(p.Label);
                }
                if (FilteredPresets.Count > 0)
                {
                    PresetList.SelectedIndex = 0;
                }
            }
            finally
            {
                PresetList.EndUpdate();
            }

            bool hasItems = FilteredPresets.Count > 0;
            PresetList.Visible = hasItems;
            EmptyStateLbl.Visible = !hasItems;
            if (!hasItems) EmptyStateLbl.BringToFront();
            UpdateAddButtonState();
        }

        private void DrawPresetItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= FilteredPresets.Count) return;
            ButtonPreset p = FilteredPresets[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hovered = (!selected && e.Index == HoveredIndex);

            Graphics g = e.Graphics;
            SmoothingMode prevMode = g.SmoothingMode;

            Color bg = selected ? Palette.AccentDim : (hovered ? Palette.BtnHover : Palette.Card);
            using (SolidBrush b = new SolidBrush(bg))
            {
                g.FillRectangle(b, e.Bounds);
            }

            if (selected)
            {
                using (SolidBrush bar = new SolidBrush(Palette.Accent))
                {
                    g.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 6, 3, e.Bounds.Height - 12);
                }
            }

            if (e.Index < FilteredPresets.Count - 1)
            {
                using (Pen sep = new Pen(Palette.Border, 1))
                {
                    g.DrawLine(sep, e.Bounds.X + 14, e.Bounds.Bottom - 1, e.Bounds.Right - 14, e.Bounds.Bottom - 1);
                }
            }

            // Single-accent category pill (neutral Elevated + Muted; active Accent + AccentText for crisp contrast)
            string catText = p.Category ?? "";
            Size catSize = TextRenderer.MeasureText(catText, MetaBoldFont);
            int pillW = Math.Max(48, catSize.Width + 14);
            int pillH = 20;
            int pillX = e.Bounds.Right - pillW - 14;
            int pillY = e.Bounds.Y + 8;
            Rectangle pillRect = new Rectangle(pillX, pillY, pillW, pillH);

            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath pillPath = ThemeHelper.CreateRoundedRect(pillRect, 6))
                {
                    Color pillFill = selected ? Palette.Accent : Palette.Elevated;
                    using (SolidBrush pb = new SolidBrush(pillFill))
                    {
                        g.FillPath(pb, pillPath);
                    }
                    if (!selected)
                    {
                        using (Pen ppen = new Pen(Palette.Border, 1))
                        {
                            g.DrawPath(ppen, pillPath);
                        }
                    }
                }
            }
            finally
            {
                g.SmoothingMode = prevMode;
            }

            Color pillFg = selected ? Palette.AccentText : Palette.Muted;
            TextRenderer.DrawText(
                g,
                catText,
                MetaBoldFont,
                pillRect,
                pillFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            );

            int textLeft = e.Bounds.X + 14;
            int titleW = Math.Max(40, pillX - textLeft - 10);
            Rectangle titleRect = new Rectangle(textLeft, e.Bounds.Y + 7, titleW, 20);
            Rectangle descRect = new Rectangle(textLeft, e.Bounds.Y + 28, Math.Max(40, e.Bounds.Width - 28), 18);

            TextRenderer.DrawText(
                g,
                p.Label,
                BodyBoldFont,
                titleRect,
                Palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine
            );
            TextRenderer.DrawText(
                g,
                p.Description,
                MetaFont,
                descRect,
                selected ? Palette.TextSecondary : Palette.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine
            );
        }

        private static void DisposeFont(ref Font f)
        {
            if (f != null)
            {
                try { f.Dispose(); } catch { }
                f = null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                DisposeFont(ref TitleFont);
                DisposeFont(ref BodyFont);
                DisposeFont(ref BodyBoldFont);
                DisposeFont(ref MetaFont);
                DisposeFont(ref MetaBoldFont);
            }
        }

        private static string DetectChromePath()
        {
            string p1 = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
            if (File.Exists(p1)) return p1;
            string p2 = @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe";
            if (File.Exists(p2)) return p2;
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localAppData))
            {
                string p3 = Path.Combine(localAppData, @"Google\Chrome\Application\chrome.exe");
                if (File.Exists(p3)) return p3;
            }
            return p1;
        }

        private void BuildPresets()
        {
            // Celular
            AllPresets.Add(new ButtonPreset("phone_tv_power", "TV / AC", "Celular", "Abre el control IR completo para TV Philips y Aire Philco (temp, modos, fan, swing, turbo, sleep, luz)", "builtin", "", "phone_tv_power"));
            AllPresets.Add(new ButtonPreset("phone_usbtether", "USB Internet", "Celular", "Activa/desactiva compartir internet del celular por USB a la PC", "builtin", "", "phone_usbtether"));
            AllPresets.Add(new ButtonPreset("phone_wifi", "Wi-Fi Cel", "Celular", "Activa o desactiva el Wi-Fi del celular vía ADB", "builtin", "", "phone_wifi"));
            AllPresets.Add(new ButtonPreset("phone_data", "Datos Móv.", "Celular", "Activa o desactiva los datos móviles del celular", "builtin", "", "phone_data"));
            AllPresets.Add(new ButtonPreset("phone_bt", "Bluetooth Cel", "Celular", "Activa o desactiva el Bluetooth del celular", "builtin", "", "phone_bt"));
            AllPresets.Add(new ButtonPreset("phone_flashlight", "Linterna", "Celular", "Enciende o apaga la linterna trasera del celular", "builtin", "", "phone_flashlight"));
            AllPresets.Add(new ButtonPreset("phone_bright", "Brillo Cel", "Celular", "Rota brillo del celular (15% / 50% / 100% / Auto)", "builtin", "", "phone_bright"));
            AllPresets.Add(new ButtonPreset("phone_dim", "Modo Noche", "Celular", "Activa o desactiva el atenuado nocturno OLED", "builtin", "", "phone_dim"));
            AllPresets.Add(new ButtonPreset("phone_eco", "Modo Eco", "Celular", "Activa o desactiva el modo ahorro en el celular", "builtin", "", "phone_eco"));
            AllPresets.Add(new ButtonPreset("phone_screenoff", "Apagar Cel", "Celular", "Apaga la pantalla del celular inmediatamente", "builtin", "", "phone_screenoff"));
            AllPresets.Add(new ButtonPreset("phone_screenshot", "Captura Cel", "Celular", "Guarda una captura de pantalla en la galería del celular", "builtin", "", "phone_screenshot"));
            AllPresets.Add(new ButtonPreset("phone_notifs", "Notif. Cel", "Celular", "Despliega la barra de notificaciones de Android", "builtin", "", "phone_notifs"));

            // Sistema
            AllPresets.Add(new ButtonPreset("screenshot", "Captura", "Sistema", "Captura de pantalla de Windows (Win + ImprPant)", "builtin", "", "screenshot"));
            AllPresets.Add(new ButtonPreset("taskmgr", "Tareas", "Sistema", "Abre o cierra el Administrador de tareas", "builtin", "", "taskmgr"));
            AllPresets.Add(new ButtonPreset("power", "Energía", "Sistema", "Abre el menú de Bloquear / Suspender / Reiniciar / Apagar", "builtin", "", "power"));
            AllPresets.Add(new ButtonPreset("snip", "Recorte", "Sistema", "Abre el recorte de pantalla (Win + Shift + S)", "builtin", "", "snip"));
            AllPresets.Add(new ButtonPreset("desktop", "Escritorio", "Sistema", "Minimiza o restaura todas las ventanas (Win + D)", "builtin", "", "desktop"));
            AllPresets.Add(new ButtonPreset("project", "Proyectar", "Sistema", "Cambia modo de monitores (Win + P)", "builtin", "", "project"));
            AllPresets.Add(new ButtonPreset("monitoroff", "Apagar Monitor", "Sistema", "Apaga la pantalla de la PC sin suspender", "builtin", "", "monitoroff"));
            AllPresets.Add(new ButtonPreset("lock", "Bloquear PC", "Sistema", "Bloquea la sesión de Windows", "builtin", "", "lock"));
            AllPresets.Add(new ButtonPreset("clipboard", "Portapapeles", "Sistema", "Abre el historial del portapapeles (Win + V)", "builtin", "", "clipboard"));
            AllPresets.Add(new ButtonPreset("alttab", "Cambiar Ventana", "Sistema", "Alterna entre ventanas abiertas (Alt + Tab)", "builtin", "", "alttab"));
            AllPresets.Add(new ButtonPreset("closewin", "Cerrar Ventana", "Sistema", "Cierra la ventana activa (Alt + F4)", "builtin", "", "closewin"));
            AllPresets.Add(new ButtonPreset("explorer", "Explorador", "Sistema", "Abre el Explorador de archivos", "builtin", "", "explorer"));
            AllPresets.Add(new ButtonPreset("downloads", "Descargas", "Sistema", "Abre tu carpeta de Descargas", "builtin", "", "downloads"));
            AllPresets.Add(new ButtonPreset("calc", "Calculadora", "Sistema", "Abre la Calculadora de Windows", "builtin", "", "calc"));
            AllPresets.Add(new ButtonPreset("notepad", "Bloc de Notas", "Sistema", "Abre el Bloc de notas", "builtin", "", "notepad"));
            AllPresets.Add(new ButtonPreset("settings", "Ajustes Win", "Sistema", "Abre la Configuración de Windows", "builtin", "", "settings"));
            AllPresets.Add(new ButtonPreset("bluetooth", "Bluetooth", "Sistema", "Abre el panel rápido de Bluetooth de Windows 11", "builtin", "", "bluetooth"));

            // Audio
            AllPresets.Add(new ButtonPreset("audiohub", "Audio", "Audio", "Abre el Hub de Salidas de Audio y Mezclador", "builtin", "", "audiohub"));
            AllPresets.Add(new ButtonPreset("mutemic", "Mute Mic", "Audio", "Silencia o activa el micrófono de Windows", "builtin", "", "mutemic"));
            AllPresets.Add(new ButtonPreset("switchaudio", "Cambiar Audio", "Audio", "Rota rápido entre tus salidas de audio", "builtin", "", "switchaudio"));
            AllPresets.Add(new ButtonPreset("volmute", "Silenciar PC", "Audio", "Silencia o activa el sonido general", "builtin", "", "volmute"));
            AllPresets.Add(new ButtonPreset("playpause", "Play / Pausa", "Audio", "Pausa o reanuda la reproducción actual", "builtin", "", "playpause"));
            AllPresets.Add(new ButtonPreset("nexttrack", "Siguiente", "Audio", "Salta a la pista siguiente", "builtin", "", "nexttrack"));
            AllPresets.Add(new ButtonPreset("prevtrack", "Anterior", "Audio", "Vuelve a la pista anterior", "builtin", "", "prevtrack"));

            // PCMonitor
            AllPresets.Add(new ButtonPreset("free", "Espacio libre", "PCMonitor", "Deja este lugar libre para configurar más adelante", "free", "", "free"));
            AllPresets.Add(new ButtonPreset("discordmute", "Silenciar Discord", "PCMonitor", "Silencia o activa tu micrófono en Discord", "builtin", "", "discordmute"));
            AllPresets.Add(new ButtonPreset("discorddeafen", "Ensordecer Discord", "PCMonitor", "Ensordece o activa el audio de Discord", "builtin", "", "discorddeafen"));
            AllPresets.Add(new ButtonPreset("discordvoice", "Discord Voz", "PCMonitor", "Abre directo el panel de sala de voz de Discord", "builtin", "", "discordvoice"));
            AllPresets.Add(new ButtonPreset("pip", "Vista Cine PiP", "PCMonitor", "Salta directo a la pantalla PiP en el celular", "builtin", "", "pip"));
            AllPresets.Add(new ButtonPreset("demo", "Modo Demo", "PCMonitor", "Activa o desactiva el simulador de métricas y partidos", "builtin", "", "demo"));

            // Apps y Webs
            AllPresets.Add(new ButtonPreset("games", "Juegos", "Apps y Webs", "Abre el Lanzador de Juegos (Steam, Xbox, Epic, EA y Ubisoft)", "builtin", "", "games"));
            AllPresets.Add(new ButtonPreset("swgoh", "SWGoH", "Apps y Webs", "Abre o cierra Star Wars: Galaxy of Heroes", "builtin", "", "swgoh"));
            AllPresets.Add(new ButtonPreset("stremio", "Stremio", "Apps y Webs", "Abre o cierra Stremio", "builtin", "", "stremio"));
            AllPresets.Add(new ButtonPreset("ytmusic", "YT Music", "Apps y Webs", "Abre o cierra YouTube Music", "builtin", "", "ytmusic"));
            AllPresets.Add(new ButtonPreset("discord", "Discord", "Apps y Webs", "Abre el Discord Hub (voz, participantes y canales)", "builtin", "", "discord"));
            AllPresets.Add(new ButtonPreset("xbox", "Xbox App", "Apps y Webs", "Abre o cierra la aplicación Xbox", "builtin", "", "xbox"));
            AllPresets.Add(new ButtonPreset("epic", "Epic Games", "Apps y Webs", "Abre o cierra Epic Games Launcher", "builtin", "", "epic"));
            AllPresets.Add(new ButtonPreset("ea", "EA App", "Apps y Webs", "Abre o cierra EA Desktop", "builtin", "", "ea"));
            AllPresets.Add(new ButtonPreset("ubisoft", "Ubisoft Connect", "Apps y Webs", "Abre o cierra Ubisoft Connect", "builtin", "", "ubisoft"));
            AllPresets.Add(new ButtonPreset("preset_chrome", "Google Chrome", "Apps y Webs", "Abre o enfoca Google Chrome", "app", DetectChromePath(), "chrome"));
            AllPresets.Add(new ButtonPreset("preset_spotify", "Spotify", "Apps y Webs", "Abre la app de escritorio de Spotify", "url", "spotify:", "spotify"));
            AllPresets.Add(new ButtonPreset("preset_youtube", "YouTube", "Apps y Webs", "Abre youtube.com en tu navegador", "url", "https://www.youtube.com", "youtube"));
            AllPresets.Add(new ButtonPreset("preset_twitch", "Twitch", "Apps y Webs", "Abre twitch.tv en tu navegador", "url", "https://www.twitch.tv", "twitch"));
            AllPresets.Add(new ButtonPreset("preset_whatsapp", "WhatsApp Web", "Apps y Webs", "Abre web.whatsapp.com", "url", "https://web.whatsapp.com", "whatsapp"));
            AllPresets.Add(new ButtonPreset("preset_gemini", "Gemini", "Apps y Webs", "Abre gemini.google.com", "url", "https://gemini.google.com", "gemini"));
        }
    }
}
