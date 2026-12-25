using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== BOTONERA, CLIMA/FÚTBOL & ALERTAS HW ====================
    partial class StatusForm : Form
    {
        // Dirty tracking across customizable views
        private bool DeckDirty = false;
        private bool WeatherFootballDirty = false;
        private bool HwAlertsDirty = false;

        // ==================== VIEW 1: BOTONERA Y REGLAS ====================
        private Label DeckPageTitleLbl;
        private Label DeckPageSubLbl;
        private CardPanel DeckDirtyBar;
        private Label DeckDirtyLbl;
        private FlatButton DeckDiscardBtn;
        private FlatButton DeckSaveBtn;
        private Panel DeckPageDivider;

        private FlatButton SegExpandedBtn;
        private FlatButton SegCollapsedBtn;
        private FlatButton BtnAdd;
        private FlatButton BtnRestoreDefaults;
        private Label DeckCountLbl;

        private DeckVisualCanvas DeckCanvas;
        private CardPanel InspectorCard;
        private Label InspectorTitleLbl;
        private Label BtnKindBadge;
        private Label BtnLabelCaption;
        private FlatInputHost BtnLabelHost;
        private TextBox BtnLabelBox;
        private Label BtnKindCaption;
        private ComboBox BtnKindCombo;
        private Label BtnMonitorCaption;
        private ComboBox BtnMonitorCombo;
        private Label BtnTargetLbl;
        private FlatInputHost BtnTargetHost;
        private TextBox BtnTargetBox;
        private FlatButton BtnBrowse;
        private FlatButton BtnConfigureFree;
        private Label BtnIconCaption;
        private FlatInputHost BtnIconHost;
        private TextBox BtnIconBox;
        private Label BtnColorCaption;
        private Panel BtnColorSwatch;
        private FlatInputHost BtnColorHexHost;
        private TextBox BtnColorHexBox;
        private FlatButton BtnColorPick;
        private FlatButton BtnColorClear;
        private FlatToggle BtnEnabledToggle;
        private FlatToggle BtnCollapsedOnlyToggle;
        private FlatButton BtnReplace;
        private FlatButton BtnDelete;
        private Label DeckStatusLbl;

        private CardPanel RulesCard;
        private FlatToggle RuleStremioAudioToggle;
        private FlatToggle RuleStremioMon2Toggle;
        private FlatToggle RuleSwgohEaToggle;
        private Label RulesFeedbackLbl;

        private List<AppConfig.CustomButtonConfig> WorkingButtons = new List<AppConfig.CustomButtonConfig>();
        private int SelectedBtnIndex = -1;
        private bool SuppressBtnEdit = false;
        private bool SuppressRuleEvents = false;
        private System.Windows.Forms.Timer IconRefreshTimer;

        // ==================== VIEW 2: CLIMA Y FÚTBOL ====================
        private Label WfPageTitleLbl;
        private Label WfPageSubLbl;
        private CardPanel WfDirtyBar;
        private Label WfDirtyLbl;
        private FlatButton WfDiscardBtn;
        private FlatButton WfSaveBtn;
        private Panel WfPageDivider;

        private CardPanel WeatherCard;
        private FlatToggle WeatherAutoToggle;
        private FlatInputHost CitySearchHost;
        private TextBox CitySearchBox;
        private FlatButton CitySearchBtn;
        private ComboBox CityResultsCombo;
        private Label WeatherFeedbackLbl;

        private CardPanel FootballCard;
        private Panel TeamsWrap;
        private CheckedListBox TeamsCheckedList;
        private Label ExtraTeamsLbl;
        private FlatInputHost ExtraTeamsHost;
        private TextBox ExtraTeamsBox;
        private CardPanel FootballRulesCard;
        private Label FootballRulesHintLbl;
        private FlatToggle FavAutoAlertsToggle;
        private FlatToggle FavAlertGoalsToggle;
        private FlatToggle FavAlertKickoffToggle;
        private FlatToggle FavAlertRedCardsToggle;
        private FlatToggle FavAlertYellowCardsToggle;
        private FlatToggle FavFinalOverlayToggle;
        private FlatToggle FavChampionOverlayToggle;
        private FlatToggle FavGoalJumpScreenToggle;
        private FlatToggle FavAlertVibrationToggle;
        private FlatToggle AutoStadiumToggle;
        private Panel WfBottomSpacer;
        private Label TeamsFeedbackLbl;

        private string SelectedCityName = "";
        private string SelectedCityLat = "";
        private string SelectedCityLon = "";
        private string LastCitySearchQuery = "";
        private int CitySearchSeq = 0;
        private bool SuppressWeatherEvents = false;
        private bool SuppressCitySelectEvent = false;
        private bool SuppressTeamsEvents = false;

        // ==================== VIEW 3: ALERTAS HW ====================
        private Label HwPageTitleLbl;
        private Label HwPageSubLbl;
        private CardPanel HwDirtyBar;
        private Label HwDirtyLbl;
        private FlatButton HwDiscardBtn;
        private FlatButton HwSaveBtn;
        private Panel HwPageDivider;

        private CardPanel HwCard;
        private FlatToggle HwAlertsEnabledToggle;
        private Label CpuTempLbl;
        private FlatInputHost CpuTempHost;
        private NumericUpDown CpuTempInput;
        private Label GpuTempLbl;
        private FlatInputHost GpuTempHost;
        private NumericUpDown GpuTempInput;
        private Label DiskLowLbl;
        private FlatInputHost DiskLowHost;
        private NumericUpDown DiskLowInput;
        private Label HwHelperLbl;
        private Label HwAlertsFeedbackLbl;
        private bool SuppressHwEvents = false;

        private static readonly string[] PresetTeams = new string[]
        {
            "Boca Juniors",
            "San Martín de Tucumán",
            "Argentina",
            "River Plate",
            "Independiente",
            "Racing Club",
            "San Lorenzo",
            "Atlético Tucumán",
            "Real Madrid",
            "Barcelona",
            "Inter Miami",
            "Brasil",
            "España"
        };

        // ==================== UNIFIED DIRTY API ====================
        public bool HasUnsavedChanges()
        {
            return DeckDirty || WeatherFootballDirty || HwAlertsDirty || VoiceDirty;
        }

        public void SaveActiveDirtyView()
        {
            if (ActiveTopTab == 1 && DeckDirty)
            {
                SaveButtonsToConfig();
                return;
            }
            if (ActiveTopTab == 2 && WeatherFootballDirty)
            {
                SaveWeatherAndFootballToConfig();
                return;
            }
            if (ActiveTopTab == 3 && HwAlertsDirty)
            {
                SaveHwAlertsToConfig();
                return;
            }
            if (ActiveTopTab == 5 && VoiceDirty)
            {
                SaveVoiceToConfig();
                return;
            }
            if (DeckDirty) SaveButtonsToConfig();
            else if (WeatherFootballDirty) SaveWeatherAndFootballToConfig();
            else if (HwAlertsDirty) SaveHwAlertsToConfig();
            else if (VoiceDirty) SaveVoiceToConfig();
        }

        private bool SaveAllDirtyViews()
        {
            if (DeckDirty && !SaveButtonsToConfig())
            {
                SelectTopTab(1);
                return false;
            }
            if (WeatherFootballDirty && !SaveWeatherAndFootballToConfig())
            {
                SelectTopTab(2);
                return false;
            }
            if (HwAlertsDirty && !SaveHwAlertsToConfig())
            {
                SelectTopTab(3);
                return false;
            }
            if (VoiceDirty && !SaveVoiceToConfig())
            {
                SelectTopTab(5);
                return false;
            }
            return true;
        }

        private void DiscardAllDirtyViews()
        {
            if (DeckDirty) DiscardDeckChanges();
            if (WeatherFootballDirty) DiscardWeatherFootballChanges();
            if (HwAlertsDirty) DiscardHwAlertsChanges();
            if (VoiceDirty) DiscardVoiceChanges();
        }

        private void BuildDirtyBar(Control parent, out CardPanel bar, out Label lbl, out FlatButton discardBtn, out FlatButton saveBtn, EventHandler onDiscard, EventHandler onSave)
        {
            bar = new CardPanel();
            bar.CornerRadius = 8;
            bar.FillColor = Palette.WarnBg;
            bar.BackColor = Palette.WarnBg;
            bar.BorderColor = Palette.Warn;
            bar.BorderThickness = 1;
            bar.Size = new Size(388, 36);
            bar.Visible = false;
            parent.Controls.Add(bar);

            lbl = new Label();
            lbl.Text = "Cambios sin guardar";
            lbl.Font = MetaBoldFont;
            lbl.ForeColor = Palette.Warn;
            lbl.BackColor = Palette.WarnBg;
            lbl.Location = new Point(12, 6);
            lbl.Size = new Size(142, 24);
            lbl.TextAlign = ContentAlignment.MiddleLeft;
            bar.Controls.Add(lbl);

            discardBtn = MakeFlatButton(bar, "Descartar", 158, 4, 86, 28, "ghost");
            discardBtn.Click += onDiscard;

            saveBtn = MakeFlatButton(bar, "Guardar cambios", 250, 4, 130, 28, "primary");
            saveBtn.Click += onSave;
        }

        private void ApplyCustomDirtyBarTheme()
        {
            if (DeckDirtyBar != null)
            {
                DeckDirtyBar.FillColor = Palette.WarnBg;
                DeckDirtyBar.BackColor = Palette.WarnBg;
                DeckDirtyBar.BorderColor = Palette.Warn;
                DeckDirtyLbl.ForeColor = Palette.Warn;
                DeckDirtyLbl.BackColor = Palette.WarnBg;
                DeckDirtyBar.Invalidate();
            }
            if (WfDirtyBar != null)
            {
                WfDirtyBar.FillColor = Palette.WarnBg;
                WfDirtyBar.BackColor = Palette.WarnBg;
                WfDirtyBar.BorderColor = Palette.Warn;
                WfDirtyLbl.ForeColor = Palette.Warn;
                WfDirtyLbl.BackColor = Palette.WarnBg;
                WfDirtyBar.Invalidate();
            }
            if (HwDirtyBar != null)
            {
                HwDirtyBar.FillColor = Palette.WarnBg;
                HwDirtyBar.BackColor = Palette.WarnBg;
                HwDirtyBar.BorderColor = Palette.Warn;
                HwDirtyLbl.ForeColor = Palette.Warn;
                HwDirtyLbl.BackColor = Palette.WarnBg;
                HwDirtyBar.Invalidate();
            }
            UpdateKindBadgeStyle();
        }

        private void SetDeckDirty(bool dirty)
        {
            DeckDirty = dirty;
            if (DeckDirtyBar != null) DeckDirtyBar.Visible = dirty;
        }

        private void SetWeatherFootballDirty(bool dirty)
        {
            WeatherFootballDirty = dirty;
            if (WfDirtyBar != null) WfDirtyBar.Visible = dirty;
        }

        private void SetHwAlertsDirty(bool dirty)
        {
            HwAlertsDirty = dirty;
            if (HwDirtyBar != null) HwDirtyBar.Visible = dirty;
        }

        // ==================== VIEW 1: BOTONERA Y REGLAS ====================
        private void BuildViewDeckAndRules(Panel panel)
        {
            DeckPageTitleLbl = new Label();
            DeckPageTitleLbl.Text = "Botonera";
            DeckPageTitleLbl.Font = DisplayFont;
            DeckPageTitleLbl.Location = new Point(28, 18);
            DeckPageTitleLbl.AutoSize = true;
            panel.Controls.Add(DeckPageTitleLbl);
            BodyLabels.Add(DeckPageTitleLbl);

            DeckPageSubLbl = MakeMutedLabel(
                panel,
                "Arrastrá cualquier botón para reordenarlo como en el celular.",
                28, 46, 380, 20
            );
            DeckPageSubLbl.Font = BodyFont;

            BuildDirtyBar(
                panel,
                out DeckDirtyBar,
                out DeckDirtyLbl,
                out DeckDiscardBtn,
                out DeckSaveBtn,
                delegate { DiscardDeckChanges(); },
                delegate { SaveButtonsToConfig(); }
            );

            DeckPageDivider = new Panel();
            DeckPageDivider.Location = new Point(28, 72);
            DeckPageDivider.Size = new Size(760, 1);
            panel.Controls.Add(DeckPageDivider);
            DividerPanels.Add(DeckPageDivider);

            // Toolbar row
            SegExpandedBtn = MakeFlatButton(panel, "Expandida (4×3)", 28, 84, 134, 32, "segmented-active");
            SegExpandedBtn.Click += delegate
            {
                if (DeckCanvas != null) DeckCanvas.SetCollapsedPreview(false);
                UpdateSegmentedDeckButtons(false);
                UpdateDeckCountText("");
            };

            SegCollapsedBtn = MakeFlatButton(panel, "Contraída (6×3)", 168, 84, 134, 32, "segmented");
            SegCollapsedBtn.Click += delegate
            {
                if (DeckCanvas != null) DeckCanvas.SetCollapsedPreview(true);
                UpdateSegmentedDeckButtons(true);
                UpdateDeckCountText("");
            };

            BtnAdd = MakeFlatButton(panel, "+ Agregar botón", 316, 84, 136, 32, "primary");
            BtnAdd.Click += delegate { AddCustomButton(); };

            BtnRestoreDefaults = MakeFlatButton(panel, "Restaurar", 460, 84, 92, 32, "ghost");
            BtnRestoreDefaults.Click += delegate { RestoreDefaultButtons(); };

            DeckCountLbl = MakeMutedLabel(panel, "", 560, 91, 220, 18);
            DeckCountLbl.TextAlign = ContentAlignment.MiddleRight;

            // Left: Visual drag-and-drop mobile mirror canvas
            DeckCanvas = new DeckVisualCanvas();
            DeckCanvas.Location = new Point(28, 126);
            DeckCanvas.Size = new Size(460, 348);
            DeckCanvas.SetPalette(Palette);
            DeckCanvas.SelectionChanged += delegate(object sender, DeckSelectionEventArgs e)
            {
                SelectedBtnIndex = e.DataIndex;
                LoadSelectedButtonIntoEditor();
            };
            DeckCanvas.OrderChanged += delegate(object sender, DeckReorderEventArgs e)
            {
                OnDeckOrderChanged(e.FromDataIndex, e.ToDataIndex);
            };
            panel.Controls.Add(DeckCanvas);

            // Right: Inspector card
            InspectorCard = MakeCard(panel, 502, 126, 286, 410, "", false);

            InspectorTitleLbl = new Label();
            InspectorTitleLbl.Text = "Inspector";
            InspectorTitleLbl.Font = TitleFont;
            InspectorTitleLbl.Location = new Point(16, 12);
            InspectorTitleLbl.AutoSize = true;
            InspectorCard.Controls.Add(InspectorTitleLbl);
            HeadingLabels.Add(InspectorTitleLbl);

            BtnKindBadge = new Label();
            BtnKindBadge.Text = "INTEGRADO";
            BtnKindBadge.Font = MetaBoldFont;
            BtnKindBadge.TextAlign = ContentAlignment.MiddleCenter;
            BtnKindBadge.Location = new Point(176, 13);
            BtnKindBadge.Size = new Size(94, 20);
            InspectorCard.Controls.Add(BtnKindBadge);

            BtnLabelCaption = MakeMutedLabel(InspectorCard, "Nombre", 16, 40, 120, 16);
            BtnLabelBox = new TextBox();
            BtnLabelBox.BorderStyle = BorderStyle.None;
            BtnLabelBox.Font = BodyFont;
            BtnLabelBox.TextChanged += delegate { ApplyEditorToSelected(); };
            BtnLabelHost = MakeInputHost(InspectorCard, BtnLabelBox, 16, 56, 254, 30);

            BtnKindCaption = MakeMutedLabel(InspectorCard, "Tipo", 16, 92, 100, 16);
            BtnKindCombo = new DarkComboBox();
            BtnKindCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            BtnKindCombo.Location = new Point(16, 108);
            BtnKindCombo.Size = new Size(124, 28);
            BtnKindCombo.Items.Add("Integrado");
            BtnKindCombo.Items.Add("Programa (.exe)");
            BtnKindCombo.Items.Add("Página Web");
            BtnKindCombo.Items.Add("Espacio libre");
            BtnKindCombo.Items.Add("Macro (Atajo)");
            AttachDarkCombo(BtnKindCombo);
            BtnKindCombo.SelectedIndexChanged += delegate { ApplyEditorToSelected(); };
            InspectorCard.Controls.Add(BtnKindCombo);

            BtnMonitorCaption = MakeMutedLabel(InspectorCard, "Monitor", 148, 92, 100, 16);
            BtnMonitorCombo = new DarkComboBox();
            BtnMonitorCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            BtnMonitorCombo.Location = new Point(148, 108);
            BtnMonitorCombo.Size = new Size(122, 28);
            BtnMonitorCombo.Items.Add("Automático");
            BtnMonitorCombo.Items.Add("Principal");
            BtnMonitorCombo.Items.Add("Secundario");
            AttachDarkCombo(BtnMonitorCombo);
            BtnMonitorCombo.SelectedIndexChanged += delegate { ApplyEditorToSelected(); };
            InspectorCard.Controls.Add(BtnMonitorCombo);

            BtnTargetLbl = MakeMutedLabel(InspectorCard, "Destino (.exe o URL)", 16, 142, 254, 16);
            BtnTargetBox = new TextBox();
            BtnTargetBox.BorderStyle = BorderStyle.None;
            BtnTargetBox.Font = BodyFont;
            BtnTargetBox.TextChanged += delegate { ApplyEditorToSelected(true); };
            BtnTargetHost = MakeInputHost(InspectorCard, BtnTargetBox, 16, 158, 174, 30);

            BtnBrowse = MakeFlatButton(InspectorCard, "Examinar", 196, 158, 74, 30, "secondary");
            BtnBrowse.Font = MetaBoldFont;
            BtnBrowse.Click += delegate { BrowseButtonTarget(); };

            BtnConfigureFree = MakeFlatButton(InspectorCard, "Elegir botón para este espacio", 16, 158, 254, 30, "primary");
            BtnConfigureFree.Visible = false;
            BtnConfigureFree.Click += delegate { ReplaceSelectedButton(); };

            BtnIconCaption = MakeMutedLabel(InspectorCard, "Ícono (opcional)", 16, 194, 200, 16);
            BtnIconBox = new TextBox();
            BtnIconBox.BorderStyle = BorderStyle.None;
            BtnIconBox.Font = MetaFont;
            BtnIconBox.TextChanged += delegate { ApplyEditorToSelected(true); };
            BtnIconHost = MakeInputHost(InspectorCard, BtnIconBox, 16, 210, 254, 30);

            IconRefreshTimer = new System.Windows.Forms.Timer();
            IconRefreshTimer.Interval = 250;
            IconRefreshTimer.Tick += delegate
            {
                if (IconRefreshTimer != null) IconRefreshTimer.Stop();
                SyncDeckCanvas();
            };

            BtnColorCaption = MakeMutedLabel(InspectorCard, "Color", 16, 246, 60, 16);
            BtnColorSwatch = new Panel();
            BtnColorSwatch.Location = new Point(16, 262);
            BtnColorSwatch.Size = new Size(30, 30);
            BtnColorSwatch.BorderStyle = BorderStyle.FixedSingle;
            BtnColorSwatch.Cursor = Cursors.Hand;
            BtnColorSwatch.Click += delegate { PickButtonColor(); };
            InspectorCard.Controls.Add(BtnColorSwatch);

            BtnColorHexBox = new TextBox();
            BtnColorHexBox.BorderStyle = BorderStyle.None;
            BtnColorHexBox.Font = MonoFont;
            BtnColorHexBox.MaxLength = 7;
            BtnColorHexBox.TextChanged += delegate { OnColorHexChanged(); };
            BtnColorHexHost = MakeInputHost(InspectorCard, BtnColorHexBox, 52, 262, 84, 30);

            BtnColorPick = MakeFlatButton(InspectorCard, "Elegir", 142, 262, 62, 30, "secondary");
            BtnColorPick.Font = MetaBoldFont;
            BtnColorPick.Click += delegate { PickButtonColor(); };

            BtnColorClear = MakeFlatButton(InspectorCard, "Limpiar", 208, 262, 62, 30, "ghost");
            BtnColorClear.Font = MetaBoldFont;
            BtnColorClear.Click += delegate { ClearButtonColor(); };

            BtnEnabledToggle = MakeFlatToggle(InspectorCard, "Habilitado en la botonera", 16, 302, 254, 24);
            BtnEnabledToggle.CheckedChanged += delegate { ApplyEditorToSelected(); };

            BtnCollapsedOnlyToggle = MakeFlatToggle(InspectorCard, "Solo al contraer reproductor", 16, 330, 254, 24);
            BtnCollapsedOnlyToggle.CheckedChanged += delegate { ApplyEditorToSelected(); };

            BtnReplace = MakeFlatButton(InspectorCard, "Reemplazar", 16, 364, 124, 30, "secondary");
            BtnReplace.Click += delegate { ReplaceSelectedButton(); };

            BtnDelete = MakeFlatButton(InspectorCard, "Eliminar", 146, 364, 124, 30, "danger");
            BtnDelete.Click += delegate { DeleteSelectedButton(); };

            DeckStatusLbl = MakeMutedLabel(panel, "", 28, 482, 460, 20);

            // Automatic rules card below split (single FlatToggle per rule)
            RulesCard = MakeCard(panel, 28, 524, 760, 124, "Reglas automáticas", false);
            RulesFeedbackLbl = MakeMutedLabel(RulesCard, "", 420, 17, 320, 18);
            RulesFeedbackLbl.TextAlign = ContentAlignment.MiddleRight;

            RuleStremioAudioToggle = MakeFlatToggle(
                RulesCard,
                "Stremio: cambiar audio a " + GetStremioAudioDeviceLabel() + " al abrir y restaurar al cerrar",
                20, 44, 720, 24
            );
            RuleStremioAudioToggle.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.StremioAutoAudio = RuleStremioAudioToggle.Checked;
                SaveRules("Audio Stremio: " + (AppConfig.StremioAutoAudio ? "activo" : "inactivo"));
            };

            RuleStremioMon2Toggle = MakeFlatToggle(
                RulesCard,
                "Stremio: abrir en su monitor configurado y presionar F (pantalla completa)",
                20, 70, 720, 24
            );
            RuleStremioMon2Toggle.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.StremioMonitor2Fullscreen = RuleStremioMon2Toggle.Checked;
                SaveRules("Monitor 2 Stremio: " + (AppConfig.StremioMonitor2Fullscreen ? "activo" : "inactivo"));
            };

            RuleSwgohEaToggle = MakeFlatToggle(
                RulesCard,
                "SWGoH: cerrar / ocultar automáticamente EA Desktop al cerrar el juego",
                20, 96, 720, 24
            );
            RuleSwgohEaToggle.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.SwgohHideEaApp = RuleSwgohEaToggle.Checked;
                SaveRules("EA Desktop SWGoH: " + (AppConfig.SwgohHideEaApp ? "activo" : "inactivo"));
            };

            panel.Resize += delegate { LayoutDeckView(panel); };
            LayoutDeckView(panel);
        }

        private void LayoutDeckView(Panel panel)
        {
            if (DeckCanvas == null || InspectorCard == null || RulesCard == null) return;
            int pad = 28;
            int totalW = Math.Max(660, panel.ClientSize.Width - pad * 2);
            int totalH = Math.Max(560, panel.ClientSize.Height);

            DeckDirtyBar.Location = new Point(pad + totalW - DeckDirtyBar.Width, 22);
            DeckPageSubLbl.Size = new Size(Math.Max(220, totalW - DeckDirtyBar.Width - 16), 20);
            DeckPageDivider.SetBounds(pad, 72, totalW, 1);

            int countX = (BtnRestoreDefaults != null) ? (BtnRestoreDefaults.Right + 8) : 560;
            int countW = Math.Max(80, pad + totalW - countX);
            DeckCountLbl.SetBounds(countX, 91, countW, 18);

            int gap = 14;
            int inspectorW = 286;
            int canvasW = Math.Max(340, totalW - inspectorW - gap);
            int rulesH = 128;
            int splitH = Math.Max(410, totalH - 126 - rulesH - 34);
            int canvasH = Math.Max(340, splitH - 28);

            DeckCanvas.SetBounds(pad, 126, canvasW, canvasH);
            DeckStatusLbl.SetBounds(pad, 126 + canvasH + 6, canvasW, 20);

            int inspectorH = Math.Max(410, splitH);
            InspectorCard.SetBounds(pad + canvasW + gap, 126, inspectorW, inspectorH);

            int rulesY = 126 + inspectorH + 14;
            RulesCard.SetBounds(pad, rulesY, totalW, rulesH);
            int rw = totalW - 40;
            RulesFeedbackLbl.SetBounds(Math.Max(240, totalW - 340), 17, 320, 18);
            RuleStremioAudioToggle.SetBounds(20, 46, rw, 24);
            RuleStremioMon2Toggle.SetBounds(20, 72, rw, 24);
            RuleSwgohEaToggle.SetBounds(20, 98, rw, 24);
        }

        private void UpdateSegmentedDeckButtons(bool collapsed)
        {
            if (SegExpandedBtn == null || SegCollapsedBtn == null) return;
            SegExpandedBtn.Variant = collapsed ? "segmented" : "segmented-active";
            SegCollapsedBtn.Variant = collapsed ? "segmented-active" : "segmented";
            SegExpandedBtn.Font = collapsed ? BodyFont : BodyBoldFont;
            SegCollapsedBtn.Font = collapsed ? BodyBoldFont : BodyFont;
            SegExpandedBtn.ApplyPalette(Palette);
            SegCollapsedBtn.ApplyPalette(Palette);
            SegExpandedBtn.Invalidate();
            SegCollapsedBtn.Invalidate();
        }

        private void UpdateKindBadgeStyle()
        {
            if (BtnKindBadge == null) return;
            BtnKindBadge.BackColor = Palette.AccentDim;
            BtnKindBadge.ForeColor = Palette.Accent;
        }

        private void OnDeckOrderChanged(int fromIdx, int toIdx)
        {
            if (fromIdx < 0 || fromIdx >= WorkingButtons.Count) return;
            if (toIdx < 0 || toIdx >= WorkingButtons.Count) return;
            if (fromIdx == toIdx) return;

            AppConfig.CustomButtonConfig moved = WorkingButtons[fromIdx];
            WorkingButtons.RemoveAt(fromIdx);
            WorkingButtons.Insert(toIdx, moved);
            SelectedBtnIndex = toIdx;
            SetDeckDirty(true);
            SyncDeckCanvas();
            LoadSelectedButtonIntoEditor();
            UpdateDeckCountText("Orden modificado");
        }

        private void SyncDeckCanvas()
        {
            if (DeckCanvas == null) return;
            DeckCanvas.SetButtons(WorkingButtons, SelectedBtnIndex);
        }

        private void UpdateDeckCountText(string extraStatus)
        {
            int normalCount = 0;
            int collapsedCount = 0;
            for (int i = 0; i < WorkingButtons.Count; i++)
            {
                if (!WorkingButtons[i].Enabled) continue;
                collapsedCount++;
                if (!WorkingButtons[i].CollapsedOnly) normalCount++;
            }
            if (DeckCountLbl != null)
            {
                DeckCountLbl.Text = "Expandida: " + normalCount + "  ·  Contraída: " + collapsedCount;
            }
            if (DeckStatusLbl != null && extraStatus != null)
            {
                DeckStatusLbl.Text = extraStatus;
            }
        }

        private void LoadButtonsFromConfig()
        {
            if (IconRefreshTimer != null) IconRefreshTimer.Stop();
            WorkingButtons = AppConfig.GetCustomButtonsSnapshot();
            SelectedBtnIndex = WorkingButtons.Count > 0 ? 0 : -1;
            if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
            SyncDeckCanvas();
            LoadSelectedButtonIntoEditor();
            SetDeckDirty(false);
            UpdateDeckCountText("");
        }

        private void DiscardDeckChanges()
        {
            LoadButtonsFromConfig();
            UpdateDeckCountText("Cambios descartados");
        }

        private void LoadSelectedButtonIntoEditor()
        {
            if (BtnLabelBox == null) return;
            SuppressBtnEdit = true;
            try
            {
                int idx = SelectedBtnIndex;
                bool has = idx >= 0 && idx < WorkingButtons.Count;

                BtnEnabledToggle.Enabled = has;
                BtnReplace.Enabled = has;
                BtnLabelBox.Enabled = has;
                BtnMonitorCombo.Enabled = has;
                BtnIconBox.Enabled = has;
                BtnColorHexBox.Enabled = has;
                BtnColorPick.Enabled = has;
                BtnColorClear.Enabled = has;
                BtnColorSwatch.Enabled = has;
                BtnCollapsedOnlyToggle.Enabled = has;
                BtnDelete.Enabled = has;

                if (!has)
                {
                    BtnKindCombo.Enabled = false;
                    BtnKindBadge.Text = "NINGUNO";
                    BtnTargetBox.Enabled = false;
                    BtnTargetHost.Visible = true;
                    BtnTargetHost.Size = new Size(174, 30);
                    BtnBrowse.Enabled = false;
                    BtnBrowse.Visible = true;
                    BtnConfigureFree.Visible = false;
                    BtnTargetLbl.Text = "Destino (.exe o URL)";
                    BtnLabelBox.Text = "";
                    BtnTargetBox.Text = "";
                    BtnIconBox.Text = "";
                    BtnColorHexBox.Text = "";
                    BtnEnabledToggle.SetCheckedSilent(false);
                    BtnCollapsedOnlyToggle.SetCheckedSilent(false);
                    UpdateColorSwatchPreview();
                    return;
                }

                AppConfig.CustomButtonConfig b = WorkingButtons[idx];
                string kind = (b.Kind ?? "builtin").ToLowerInvariant();
                bool isBuiltin = (kind == "builtin");
                bool isFree = (kind == "free");
                bool isMacro = (kind == "macro");

                BtnEnabledToggle.SetCheckedSilent(b.Enabled);
                BtnCollapsedOnlyToggle.SetCheckedSilent(b.CollapsedOnly);
                BtnLabelBox.Text = b.Label ?? "";
                BtnTargetBox.Text = b.Target ?? "";
                BtnIconBox.Text = b.Icon ?? "";
                BtnColorHexBox.Text = b.Color ?? "";

                if (isMacro)
                {
                    BtnKindCombo.SelectedIndex = 4;
                    BtnKindBadge.Text = "MACRO";
                }
                else if (isFree)
                {
                    BtnKindCombo.SelectedIndex = 3;
                    BtnKindBadge.Text = "LIBRE";
                }
                else if (kind == "url")
                {
                    BtnKindCombo.SelectedIndex = 2;
                    BtnKindBadge.Text = "WEB";
                }
                else if (kind == "app")
                {
                    BtnKindCombo.SelectedIndex = 1;
                    BtnKindBadge.Text = "PROGRAMA";
                }
                else
                {
                    BtnKindCombo.SelectedIndex = 0;
                    BtnKindBadge.Text = "INTEGRADO";
                }

                if (string.Equals(b.Monitor, "primary", StringComparison.OrdinalIgnoreCase)) BtnMonitorCombo.SelectedIndex = 1;
                else if (string.Equals(b.Monitor, "secondary", StringComparison.OrdinalIgnoreCase)) BtnMonitorCombo.SelectedIndex = 2;
                else BtnMonitorCombo.SelectedIndex = 0;

                UpdateSlotEditorMode(isBuiltin, isFree, isMacro);
                UpdateColorSwatchPreview();
                UpdateKindBadgeStyle();
            }
            finally
            {
                SuppressBtnEdit = false;
            }
        }

        private void UpdateSlotEditorMode(bool isBuiltin, bool isFree, bool isMacro)
        {
            BtnKindCombo.Enabled = (SelectedBtnIndex >= 0 && SelectedBtnIndex < WorkingButtons.Count);
            if (isFree)
            {
                BtnTargetLbl.Text = "Espacio libre";
                BtnTargetHost.Visible = false;
                BtnTargetBox.Enabled = false;
                BtnBrowse.Visible = false;
                BtnBrowse.Enabled = false;
                BtnConfigureFree.Visible = true;
                BtnConfigureFree.Enabled = true;
                BtnKindBadge.Text = "LIBRE";
            }
            else if (isMacro)
            {
                BtnTargetLbl.Text = "Atajo (ej. CTRL+ALT+F10, WIN+G)";
                BtnConfigureFree.Visible = false;
                BtnBrowse.Visible = false;
                BtnBrowse.Enabled = false;
                BtnTargetHost.Visible = true;
                BtnTargetHost.Size = new Size(254, 30);
                BtnTargetBox.Enabled = true;
                BtnKindBadge.Text = "MACRO";
            }
            else
            {
                BtnTargetLbl.Text = isBuiltin ? "Destino (integrado)" : "Destino (.exe o URL)";
                BtnConfigureFree.Visible = false;
                BtnTargetHost.Visible = true;
                BtnTargetHost.Size = new Size(174, 30);
                BtnBrowse.Visible = true;
                BtnTargetBox.Enabled = !isBuiltin;
                BtnBrowse.Enabled = !isBuiltin;
                BtnKindBadge.Text = isBuiltin ? "INTEGRADO" : ((BtnKindCombo.SelectedIndex == 2) ? "WEB" : "PROGRAMA");
            }
        }

        private void UpdateColorSwatchPreview()
        {
            if (BtnColorSwatch == null) return;
            int idx = SelectedBtnIndex;
            if (idx >= 0 && idx < WorkingButtons.Count && !string.IsNullOrEmpty(WorkingButtons[idx].Color))
            {
                BtnColorSwatch.BackColor = UiPalette.TryParseHexColor(WorkingButtons[idx].Color, Palette.Elevated);
            }
            else
            {
                BtnColorSwatch.BackColor = Palette.Elevated;
            }
        }

        private void OnColorHexChanged()
        {
            if (SuppressBtnEdit) return;
            int idx = SelectedBtnIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;

            string raw = (BtnColorHexBox.Text ?? "").Trim();
            if (raw.Length == 0)
            {
                if (!string.IsNullOrEmpty(WorkingButtons[idx].Color))
                {
                    WorkingButtons[idx].Color = "";
                    UpdateColorSwatchPreview();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    UpdateDeckCountText("Color quitado");
                }
                return;
            }

            string normalized = raw.StartsWith("#") ? raw : ("#" + raw);
            if (normalized.Length == 7)
            {
                Color sentinel = Color.FromArgb(1, 2, 3);
                Color parsed = UiPalette.TryParseHexColor(normalized, sentinel);
                if (parsed.ToArgb() != sentinel.ToArgb())
                {
                    string hex = UiPalette.ToHex(parsed);
                    if (!string.Equals(WorkingButtons[idx].Color, hex, StringComparison.OrdinalIgnoreCase))
                    {
                        WorkingButtons[idx].Color = hex;
                        UpdateColorSwatchPreview();
                        SetDeckDirty(true);
                        SyncDeckCanvas();
                        UpdateDeckCountText("Color actualizado: " + hex);
                    }
                }
            }
        }

        private void PickButtonColor()
        {
            int idx = SelectedBtnIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;

            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                cd.Color = UiPalette.TryParseHexColor(WorkingButtons[idx].Color, Palette.Accent);
                if (cd.ShowDialog(this) == DialogResult.OK)
                {
                    string hex = UiPalette.ToHex(cd.Color);
                    WorkingButtons[idx].Color = hex;
                    SuppressBtnEdit = true;
                    try { BtnColorHexBox.Text = hex; }
                    finally { SuppressBtnEdit = false; }
                    UpdateColorSwatchPreview();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    UpdateDeckCountText("Color actualizado: " + hex);
                }
            }
        }

        private void ClearButtonColor()
        {
            int idx = SelectedBtnIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            WorkingButtons[idx].Color = "";
            SuppressBtnEdit = true;
            try { BtnColorHexBox.Text = ""; }
            finally { SuppressBtnEdit = false; }
            UpdateColorSwatchPreview();
            SetDeckDirty(true);
            SyncDeckCanvas();
            UpdateDeckCountText("Color quitado");
        }

        private void ApplyEditorToSelected()
        {
            ApplyEditorToSelected(false);
        }

        private void ApplyEditorToSelected(bool debounceIconRefresh)
        {
            if (SuppressBtnEdit) return;
            int idx = SelectedBtnIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;

            AppConfig.CustomButtonConfig b = WorkingButtons[idx];
            int kIdx = BtnKindCombo.SelectedIndex;
            bool wasBuiltin = string.Equals(b.Kind, "builtin", StringComparison.OrdinalIgnoreCase);
            bool wasFree = string.Equals(b.Kind, "free", StringComparison.OrdinalIgnoreCase) || (b.Id != null && b.Id.StartsWith("free_", StringComparison.OrdinalIgnoreCase));

            if (kIdx == 0 && !wasBuiltin)
            {
                int prevIdx = 1;
                if (string.Equals(b.Kind, "macro", StringComparison.OrdinalIgnoreCase)) prevIdx = 4;
                else if (string.Equals(b.Kind, "free", StringComparison.OrdinalIgnoreCase)) prevIdx = 3;
                else if (string.Equals(b.Kind, "url", StringComparison.OrdinalIgnoreCase)) prevIdx = 2;
                else if (string.Equals(b.Kind, "app", StringComparison.OrdinalIgnoreCase)) prevIdx = 1;
                SuppressBtnEdit = true;
                try { BtnKindCombo.SelectedIndex = prevIdx; }
                finally { SuppressBtnEdit = false; }
                UpdateDeckCountText("Usá 'Reemplazar' para elegir un botón integrado");
                return;
            }

            string prevId = b.Id ?? "";
            string prevKind = b.Kind ?? "";
            string prevIcon = b.Icon ?? "";
            string prevTarget = b.Target ?? "";

            b.Enabled = BtnEnabledToggle.Checked;
            b.CollapsedOnly = BtnCollapsedOnlyToggle.Checked;
            b.Label = BtnLabelBox.Text.Trim();
            b.Icon = BtnIconBox.Text.Trim();

            bool iconMutated = false;
            bool targetMutated = false;
            if (kIdx == 0)
            {
                UpdateSlotEditorMode(true, false, false);
            }
            else if (kIdx == 4)
            {
                if (wasBuiltin || wasFree) b.Id = "macro_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                b.Kind = "macro";
                b.Target = BtnTargetBox.Text.Trim().ToUpperInvariant();
                if (wasBuiltin || wasFree || string.IsNullOrEmpty(b.Icon) || string.Equals(b.Icon, "free", StringComparison.OrdinalIgnoreCase))
                {
                    b.Icon = "macro";
                    iconMutated = true;
                }
                UpdateSlotEditorMode(false, false, true);
            }
            else if (kIdx == 3)
            {
                if (wasBuiltin) b.Id = "free_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                b.Kind = "free";
                b.Icon = "free";
                b.Target = "";
                iconMutated = true;
                targetMutated = true;
                UpdateSlotEditorMode(false, true, false);
            }
            else
            {
                if (wasBuiltin || wasFree) b.Id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                b.Kind = (kIdx == 2) ? "url" : "app";
                b.Target = BtnTargetBox.Text.Trim();
                if (wasBuiltin || wasFree || string.Equals(b.Icon, "free", StringComparison.OrdinalIgnoreCase) || string.Equals(b.Icon, "macro", StringComparison.OrdinalIgnoreCase))
                {
                    b.Icon = "";
                    iconMutated = true;
                }
                UpdateSlotEditorMode(false, false, false);
            }

            if ((iconMutated && !string.Equals(BtnIconBox.Text, b.Icon ?? "", StringComparison.Ordinal))
                || (targetMutated && !string.Equals(BtnTargetBox.Text, b.Target ?? "", StringComparison.Ordinal)))
            {
                SuppressBtnEdit = true;
                try
                {
                    if (iconMutated && !string.Equals(BtnIconBox.Text, b.Icon ?? "", StringComparison.Ordinal))
                    {
                        BtnIconBox.Text = b.Icon ?? "";
                    }
                    if (targetMutated && !string.Equals(BtnTargetBox.Text, b.Target ?? "", StringComparison.Ordinal))
                    {
                        BtnTargetBox.Text = b.Target ?? "";
                    }
                }
                finally { SuppressBtnEdit = false; }
            }

            int mIdx = BtnMonitorCombo.SelectedIndex;
            b.Monitor = (mIdx == 1) ? "primary" : ((mIdx == 2) ? "secondary" : "auto");

            bool iconKeyChanged =
                !string.Equals(prevId, b.Id ?? "", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(prevKind, b.Kind ?? "", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(prevIcon, b.Icon ?? "", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(prevTarget, b.Target ?? "", StringComparison.OrdinalIgnoreCase);

            SetDeckDirty(true);
            if (debounceIconRefresh && iconKeyChanged && IconRefreshTimer != null)
            {
                if (DeckCanvas != null) DeckCanvas.RemoveIconCacheKey(prevId, prevIcon, prevTarget, prevKind);
                IconRefreshTimer.Stop();
                IconRefreshTimer.Start();
            }
            else
            {
                if (iconKeyChanged && DeckCanvas != null)
                {
                    DeckCanvas.InvalidateIconCacheKey(prevId, prevIcon, prevTarget, prevKind);
                }
                if (IconRefreshTimer != null) IconRefreshTimer.Stop();
                SyncDeckCanvas();
            }
            UpdateDeckCountText("Cambios sin guardar");
        }

        private void ReplaceSelectedButton()
        {
            if (SelectedBtnIndex < 0 || SelectedBtnIndex >= WorkingButtons.Count) return;
            ApplyPresetDialogResult(SelectedBtnIndex);
        }

        private void AddCustomButton()
        {
            ApplyPresetDialogResult(-1);
        }

        private void ApplyPresetDialogResult(int replaceIdx)
        {
            bool isReplace = (replaceIdx >= 0 && replaceIdx < WorkingButtons.Count);
            bool keepCollapsedOnly = isReplace && WorkingButtons[replaceIdx].CollapsedOnly;
            using (AddButtonPresetDialog dlg = new AddButtonPresetDialog(Palette))
            {
                dlg.Text = isReplace ? "Reemplazar botón" : "Agregar botón a la Botonera";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.CreateMacro)
                {
                    string id = "macro_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(id, "Macro", "macro", "CTRL+ALT+F10", true, "macro", "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    SelectedBtnIndex = isReplace ? replaceIdx : WorkingButtons.Count;
                    if (isReplace) WorkingButtons[replaceIdx] = b;
                    else WorkingButtons.Add(b);
                    if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    LoadSelectedButtonIntoEditor();
                    UpdateDeckCountText(isReplace ? "Macro lista" : "Macro creada");
                    BtnTargetBox.Focus();
                    BtnTargetBox.SelectAll();
                    return;
                }

                if (dlg.CreateFromScratch)
                {
                    string id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(id, "Nuevo acceso", "app", "", true, "", "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    SelectedBtnIndex = isReplace ? replaceIdx : WorkingButtons.Count;
                    if (isReplace) WorkingButtons[replaceIdx] = b;
                    else WorkingButtons.Add(b);
                    if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    LoadSelectedButtonIntoEditor();
                    UpdateDeckCountText("Completá ruta o URL");
                    BtnLabelBox.Focus();
                    BtnLabelBox.SelectAll();
                    return;
                }

                ButtonPreset preset = dlg.SelectedPreset;
                if (preset == null) return;

                if (string.Equals(preset.Kind, "free", StringComparison.OrdinalIgnoreCase))
                {
                    string freeId;
                    if (isReplace && WorkingButtons[replaceIdx].Id != null && WorkingButtons[replaceIdx].Id.StartsWith("free", StringComparison.OrdinalIgnoreCase))
                    {
                        freeId = WorkingButtons[replaceIdx].Id;
                    }
                    else
                    {
                        freeId = "free_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                    }
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(freeId, "Libre", "free", "", true, "free", "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    SelectedBtnIndex = isReplace ? replaceIdx : WorkingButtons.Count;
                    if (isReplace) WorkingButtons[replaceIdx] = b;
                    else WorkingButtons.Add(b);
                    if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    LoadSelectedButtonIntoEditor();
                    UpdateDeckCountText(isReplace ? "Espacio libre" : "Espacio libre agregado");
                    return;
                }

                if (string.Equals(preset.Kind, "builtin", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 0; i < WorkingButtons.Count; i++)
                    {
                        if ((!isReplace || i != replaceIdx) && string.Equals(WorkingButtons[i].Id, preset.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            WorkingButtons[i].Enabled = true;
                            SelectedBtnIndex = i;
                            SetDeckDirty(true);
                            SyncDeckCanvas();
                            LoadSelectedButtonIntoEditor();
                            UpdateDeckCountText("'" + preset.Label + "' ya existía (habilitado)");
                            return;
                        }
                    }
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(
                        preset.Id, preset.Label, "builtin", "", true, preset.Icon, "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    SelectedBtnIndex = isReplace ? replaceIdx : WorkingButtons.Count;
                    if (isReplace) WorkingButtons[replaceIdx] = b;
                    else WorkingButtons.Add(b);
                    if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    LoadSelectedButtonIntoEditor();
                    UpdateDeckCountText(isReplace ? "Botón reemplazado" : "Botón agregado");
                }
                else
                {
                    string newId = preset.Id;
                    bool exists = false;
                    for (int i = 0; i < WorkingButtons.Count; i++)
                    {
                        if ((!isReplace || i != replaceIdx) && string.Equals(WorkingButtons[i].Id, newId, StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (exists)
                    {
                        newId = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    }
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(
                        newId, preset.Label, preset.Kind, preset.Target, true, preset.Icon, "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    SelectedBtnIndex = isReplace ? replaceIdx : WorkingButtons.Count;
                    if (isReplace) WorkingButtons[replaceIdx] = b;
                    else WorkingButtons.Add(b);
                    if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    LoadSelectedButtonIntoEditor();
                    UpdateDeckCountText(isReplace ? "Botón reemplazado" : "Botón agregado");
                }
            }
        }

        private void DeleteSelectedButton()
        {
            int idx = SelectedBtnIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            string name = string.IsNullOrEmpty(WorkingButtons[idx].Label) ? WorkingButtons[idx].Id : WorkingButtons[idx].Label;
            DialogResult res = MessageBox.Show(
                this,
                "¿Eliminar el botón '" + name + "' de la botonera?",
                "Eliminar botón",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );
            if (res != DialogResult.Yes) return;
            WorkingButtons.RemoveAt(idx);
            SelectedBtnIndex = (WorkingButtons.Count == 0) ? -1 : Math.Min(idx, WorkingButtons.Count - 1);
            if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
            SetDeckDirty(true);
            SyncDeckCanvas();
            LoadSelectedButtonIntoEditor();
            UpdateDeckCountText("Botón eliminado");
        }

        private void BrowseButtonTarget()
        {
            int idx = SelectedBtnIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            AppConfig.CustomButtonConfig b = WorkingButtons[idx];
            if (string.Equals(b.Kind, "builtin", StringComparison.OrdinalIgnoreCase)) return;

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Seleccionar ejecutable";
                ofd.Filter = "Aplicaciones (*.exe)|*.exe|Todos los archivos (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    SuppressBtnEdit = true;
                    try
                    {
                        if (string.Equals(b.Kind, "free", StringComparison.OrdinalIgnoreCase) || (b.Id != null && b.Id.StartsWith("free_", StringComparison.OrdinalIgnoreCase)))
                        {
                            b.Id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                        }
                        BtnKindCombo.SelectedIndex = 1;
                        b.Kind = "app";
                        BtnTargetBox.Text = ofd.FileName;
                        b.Target = ofd.FileName;
                        if (string.Equals(b.Icon, "web", StringComparison.OrdinalIgnoreCase) || string.Equals(b.Icon, "free", StringComparison.OrdinalIgnoreCase) || string.Equals(b.Icon, "macro", StringComparison.OrdinalIgnoreCase))
                        {
                            b.Icon = "";
                            BtnIconBox.Text = "";
                        }
                        if (b.Label == "Nuevo acceso" || b.Label == "Nuevo botón" || string.IsNullOrEmpty(b.Label))
                        {
                            string name = Path.GetFileNameWithoutExtension(ofd.FileName);
                            BtnLabelBox.Text = name;
                            b.Label = name;
                        }
                        UpdateSlotEditorMode(false, false, false);
                    }
                    finally { SuppressBtnEdit = false; }
                    if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
                    SetDeckDirty(true);
                    SyncDeckCanvas();
                    UpdateDeckCountText("Ejecutable asignado");
                }
            }
        }

        private void RestoreDefaultButtons()
        {
            DialogResult res = MessageBox.Show(
                this,
                "¿Restaurar los 18 botones predeterminados (12 expandidos + 6 al contraer)? Se quitarán los botones personalizados.",
                "Restaurar botonera",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );
            if (res != DialogResult.Yes) return;
            AppConfig.ResetDefaultButtons();
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            LoadButtonsFromConfig();
            UpdateDeckCountText("Predeterminados restaurados");
        }

        private static bool HasSupportedUrlScheme(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            if (target.IndexOf("://", StringComparison.Ordinal) >= 0) return true;
            if (target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return true;
            if (target.StartsWith("spotify:", StringComparison.OrdinalIgnoreCase)) return true;
            if (target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private bool SaveButtonsToConfig()
        {
            if (WorkingButtons.Count == 0)
            {
                UpdateDeckCountText("Debe haber al menos 1 botón en la botonera");
                return false;
            }
            for (int i = 0; i < WorkingButtons.Count; i++)
            {
                AppConfig.CustomButtonConfig b = WorkingButtons[i];
                string kind = (b.Kind ?? "builtin").Trim().ToLowerInvariant();
                string label = string.IsNullOrEmpty(b.Label) ? b.Id : b.Label;
                string target = (b.Target ?? "").Trim();
                if (kind == "app" || kind == "url" || kind == "macro")
                {
                    if (string.IsNullOrEmpty(target))
                    {
                        SelectedBtnIndex = i;
                        SyncDeckCanvas();
                        LoadSelectedButtonIntoEditor();
                        UpdateDeckCountText("Falta destino en '" + label + "'");
                        MessageBox.Show(
                            this,
                            "El botón '" + label + "' (tipo " + kind + ") no tiene destino/atajo configurado. Completalo antes de guardar.",
                            "Destino vacío",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning
                        );
                        BtnTargetBox.Focus();
                        return false;
                    }
                    if (kind == "url" && !HasSupportedUrlScheme(target))
                    {
                        target = "https://" + target;
                    }
                    b.Target = target;
                }
            }

            List<AppConfig.CustomButtonConfig> toSave = new List<AppConfig.CustomButtonConfig>(WorkingButtons.Count);
            for (int i = 0; i < WorkingButtons.Count; i++)
            {
                AppConfig.CustomButtonConfig b = WorkingButtons[i];
                if (string.IsNullOrEmpty(b.Label)) b.Label = b.Id;
                toSave.Add(b.Clone());
            }
            AppConfig.SetCustomButtons(toSave);
            if (AppConfig.Save(Program.BaseDir))
            {
                if (IconRefreshTimer != null) IconRefreshTimer.Stop();
                Program.InvalidateStatsCache();
                if (DeckCanvas != null) DeckCanvas.InvalidateIconCache();
                SetDeckDirty(false);
                SyncDeckCanvas();
                LoadSelectedButtonIntoEditor();
                UpdateDeckCountText("Botonera guardada");
                return true;
            }
            UpdateDeckCountText("Error al guardar la botonera en disco");
            return false;
        }

        private static string GetStremioAudioDeviceLabel()
        {
            return string.IsNullOrEmpty(AppConfig.StremioAudioDevice) ? "Altavoces 2.1" : AppConfig.StremioAudioDevice;
        }

        private void LoadRulesFromConfig()
        {
            if (RuleStremioAudioToggle == null) return;
            SuppressRuleEvents = true;
            try
            {
                RuleStremioAudioToggle.LabelText = "Stremio: cambiar audio a " + GetStremioAudioDeviceLabel() + " al abrir y restaurar al cerrar";
                RuleStremioAudioToggle.SetCheckedSilent(AppConfig.StremioAutoAudio);
                RuleStremioMon2Toggle.SetCheckedSilent(AppConfig.StremioMonitor2Fullscreen);
                RuleSwgohEaToggle.SetCheckedSilent(AppConfig.SwgohHideEaApp);
            }
            finally { SuppressRuleEvents = false; }
        }

        private void SaveRules(string msg)
        {
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            LoadRulesFromConfig();
            if (RulesFeedbackLbl != null) RulesFeedbackLbl.Text = msg;
        }

        // ==================== VIEW 2: CLIMA Y FÚTBOL ====================
        private void BuildViewWeatherAndFootball(Panel panel)
        {
            WfPageTitleLbl = new Label();
            WfPageTitleLbl.Text = "Clima y Fútbol";
            WfPageTitleLbl.Font = DisplayFont;
            WfPageTitleLbl.Location = new Point(28, 18);
            WfPageTitleLbl.AutoSize = true;
            panel.Controls.Add(WfPageTitleLbl);
            BodyLabels.Add(WfPageTitleLbl);

            WfPageSubLbl = MakeMutedLabel(
                panel,
                "Ubicación del clima, equipos destacados y alertas automáticas de partido.",
                28, 46, 420, 20
            );
            WfPageSubLbl.Font = BodyFont;

            BuildDirtyBar(
                panel,
                out WfDirtyBar,
                out WfDirtyLbl,
                out WfDiscardBtn,
                out WfSaveBtn,
                delegate { DiscardWeatherFootballChanges(); },
                delegate { SaveWeatherAndFootballToConfig(); }
            );

            WfPageDivider = new Panel();
            WfPageDivider.Location = new Point(28, 72);
            WfPageDivider.Size = new Size(740, 1);
            panel.Controls.Add(WfPageDivider);
            DividerPanels.Add(WfPageDivider);

            // Clima card
            WeatherCard = MakeCard(panel, 28, 90, 740, 174, "Clima — Ciudad", false);
            WeatherFeedbackLbl = MakeMutedLabel(WeatherCard, "", 320, 17, 400, 18);
            WeatherFeedbackLbl.TextAlign = ContentAlignment.MiddleRight;

            WeatherAutoToggle = MakeFlatToggle(WeatherCard, "Detectar ciudad automáticamente por IP", 20, 46, 440, 26);
            WeatherAutoToggle.CheckedChanged += delegate
            {
                if (SuppressWeatherEvents) return;
                bool manual = !WeatherAutoToggle.Checked;
                CitySearchBox.Enabled = manual;
                CitySearchBtn.Enabled = manual;
                CityResultsCombo.Enabled = manual;
                SetWeatherFootballDirty(true);
            };

            CitySearchBox = new TextBox();
            CitySearchBox.BorderStyle = BorderStyle.None;
            CitySearchBox.Font = BodyFont;
            CitySearchBox.Text = AppConfig.WeatherCity;
            CitySearchBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    TriggerCitySearch();
                }
            };
            LastCitySearchQuery = AppConfig.WeatherCity ?? "";
            CitySearchHost = MakeInputHost(WeatherCard, CitySearchBox, 20, 82, 576, 30);

            CitySearchBtn = MakeFlatButton(WeatherCard, "Buscar", 606, 82, 114, 30, "secondary");
            CitySearchBtn.Click += delegate { TriggerCitySearch(); };

            CityResultsCombo = new DarkComboBox();
            CityResultsCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            CityResultsCombo.Location = new Point(20, 124);
            CityResultsCombo.Size = new Size(700, 28);
            AttachDarkCombo(CityResultsCombo);
            CityResultsCombo.SelectedIndexChanged += delegate
            {
                if (SuppressCitySelectEvent) return;
                WidgetManager.CityOption opt = CityResultsCombo.SelectedItem as WidgetManager.CityOption;
                if (opt != null)
                {
                    SelectedCityName = opt.Name;
                    SelectedCityLat = opt.Lat;
                    SelectedCityLon = opt.Lon;
                    WeatherAutoToggle.SetCheckedSilent(false);
                    CitySearchBox.Enabled = true;
                    CitySearchBtn.Enabled = true;
                    CityResultsCombo.Enabled = true;
                    SetWeatherFootballDirty(true);
                }
            };
            WeatherCard.Controls.Add(CityResultsCombo);

            // Fútbol card
            FootballCard = MakeCard(panel, 28, 280, 740, 268, "Fútbol — Los más grandes", false);
            TeamsFeedbackLbl = MakeMutedLabel(FootballCard, "", 360, 17, 360, 18);
            TeamsFeedbackLbl.TextAlign = ContentAlignment.MiddleRight;

            TeamsWrap = new Panel();
            TeamsWrap.Location = new Point(20, 48);
            TeamsWrap.Size = new Size(700, 152);
            TeamsWrap.Padding = new Padding(1);
            FootballCard.Controls.Add(TeamsWrap);
            InputBorders.Add(TeamsWrap);

            TeamsCheckedList = new CheckedListBox();
            TeamsCheckedList.CheckOnClick = true;
            TeamsCheckedList.MultiColumn = true;
            TeamsCheckedList.ColumnWidth = 224;
            TeamsCheckedList.BorderStyle = BorderStyle.None;
            TeamsCheckedList.Font = BodyFont;
            TeamsCheckedList.Dock = DockStyle.Fill;
            TeamsCheckedList.ItemCheck += delegate
            {
                if (SuppressTeamsEvents) return;
                SetWeatherFootballDirty(true);
            };
            TeamsWrap.Controls.Add(TeamsCheckedList);

            ExtraTeamsLbl = MakeMutedLabel(FootballCard, "Otros equipos favoritos (separados por coma):", 20, 208, 500, 16);
            ExtraTeamsBox = new TextBox();
            ExtraTeamsBox.BorderStyle = BorderStyle.None;
            ExtraTeamsBox.Font = BodyFont;
            ExtraTeamsBox.TextChanged += delegate
            {
                if (SuppressTeamsEvents) return;
                SetWeatherFootballDirty(true);
            };
            ExtraTeamsHost = MakeInputHost(FootballCard, ExtraTeamsBox, 20, 226, 700, 28);

            // Reglas de Los más grandes card
            FootballRulesCard = MakeCard(panel, 28, 564, 740, 366, "Reglas de Los más grandes", false);
            FootballRulesHintLbl = MakeMutedLabel(
                FootballRulesCard,
                "Se aplican automáticamente a todos los equipos de Los más grandes.",
                20, 40, 680, 18
            );

            int ry = 66;
            FavAutoAlertsToggle = MakeFlatToggle(FootballRulesCard, "Seguir partidos automáticamente (activar alertas en cada partido)", 20, ry, 680, 26); ry += 28;
            FavAlertGoalsToggle = MakeFlatToggle(FootballRulesCard, "Notificar goles con banner y festejo del equipo", 20, ry, 680, 26); ry += 28;
            FavAlertKickoffToggle = MakeFlatToggle(FootballRulesCard, "Notificar inicio de partido, 2° tiempo, suplementario y penales", 20, ry, 680, 26); ry += 28;
            FavAlertRedCardsToggle = MakeFlatToggle(FootballRulesCard, "Notificar tarjetas rojas", 20, ry, 680, 26); ry += 28;
            FavAlertYellowCardsToggle = MakeFlatToggle(FootballRulesCard, "Notificar tarjetas amarillas", 20, ry, 680, 26); ry += 28;
            FavFinalOverlayToggle = MakeFlatToggle(FootballRulesCard, "Mostrar tarjeta de resultado final al terminar el partido", 20, ry, 680, 26); ry += 28;
            FavChampionOverlayToggle = MakeFlatToggle(FootballRulesCard, "Mostrar festejo especial de campeón al ganar una final", 20, ry, 680, 26); ry += 28;
            FavGoalJumpScreenToggle = MakeFlatToggle(FootballRulesCard, "Saltar automáticamente a la pantalla Fútbol al haber gol", 20, ry, 680, 26); ry += 28;
            FavAlertVibrationToggle = MakeFlatToggle(FootballRulesCard, "Vibrar el celular con las alertas de fútbol", 20, ry, 680, 26); ry += 28;
            AutoStadiumToggle = MakeFlatToggle(FootballRulesCard, "Auto-activar Modo Estadio al iniciar un partido en vivo", 20, ry, 680, 26);

            FlatToggle[] ruleToggles = new FlatToggle[]
            {
                FavAutoAlertsToggle,
                FavAlertGoalsToggle,
                FavAlertKickoffToggle,
                FavAlertRedCardsToggle,
                FavAlertYellowCardsToggle,
                FavFinalOverlayToggle,
                FavChampionOverlayToggle,
                FavGoalJumpScreenToggle,
                FavAlertVibrationToggle,
                AutoStadiumToggle
            };
            for (int i = 0; i < ruleToggles.Length; i++)
            {
                ruleToggles[i].CheckedChanged += delegate
                {
                    if (SuppressTeamsEvents) return;
                    SetWeatherFootballDirty(true);
                };
            }

            WfBottomSpacer = new Panel();
            WfBottomSpacer.BackColor = Color.Transparent;
            WfBottomSpacer.SetBounds(28, 946, 10, 20);
            panel.Controls.Add(WfBottomSpacer);

            panel.Resize += delegate { LayoutWeatherFootballView(panel); };
            LayoutWeatherFootballView(panel);
        }

        private void LayoutWeatherFootballView(Panel panel)
        {
            if (WeatherCard == null || FootballCard == null || FootballRulesCard == null) return;
            int pad = 28;
            int contentW = Math.Max(620, Math.Min(760, panel.ClientSize.Width - pad * 2));
            WfDirtyBar.Location = new Point(pad + contentW - WfDirtyBar.Width, 22);
            WfPageSubLbl.Size = new Size(Math.Max(220, contentW - WfDirtyBar.Width - 16), 20);
            WfPageDivider.SetBounds(pad, 72, contentW, 1);

            int innerW = contentW - 40;
            WeatherCard.SetBounds(pad, 90, contentW, 174);
            WeatherFeedbackLbl.SetBounds(Math.Max(260, contentW - 420), 17, 400, 18);
            int searchBtnW = 114;
            CitySearchHost.SetBounds(20, 82, innerW - searchBtnW - 10, 30);
            CitySearchBtn.SetBounds(20 + innerW - searchBtnW, 82, searchBtnW, 30);
            CityResultsCombo.SetBounds(20, 124, innerW, 28);

            FootballCard.SetBounds(pad, 280, contentW, 268);
            TeamsFeedbackLbl.SetBounds(Math.Max(300, contentW - 380), 17, 360, 18);
            TeamsWrap.SetBounds(20, 48, innerW, 152);
            ExtraTeamsHost.SetBounds(20, 226, innerW, 28);

            FootballRulesCard.SetBounds(pad, 564, contentW, 366);
            FootballRulesHintLbl.SetBounds(20, 40, innerW, 18);
            FlatToggle[] ruleToggles = new FlatToggle[]
            {
                FavAutoAlertsToggle,
                FavAlertGoalsToggle,
                FavAlertKickoffToggle,
                FavAlertRedCardsToggle,
                FavAlertYellowCardsToggle,
                FavFinalOverlayToggle,
                FavChampionOverlayToggle,
                FavGoalJumpScreenToggle,
                FavAlertVibrationToggle,
                AutoStadiumToggle
            };
            for (int i = 0; i < ruleToggles.Length; i++)
            {
                if (ruleToggles[i] != null)
                {
                    ruleToggles[i].SetBounds(20, 66 + i * 28, innerW, 26);
                }
            }
            if (WfBottomSpacer != null) WfBottomSpacer.SetBounds(pad, 946, 10, 20);
        }

        private void TriggerCitySearch()
        {
            string q = CitySearchBox.Text.Trim();
            if (q.Length < 2)
            {
                WeatherFeedbackLbl.Text = "Escribí al menos 2 letras para buscar.";
                return;
            }
            int seq = ++CitySearchSeq;
            CitySearchBtn.Enabled = false;
            WeatherFeedbackLbl.Text = "Buscando '" + q + "'...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<WidgetManager.CityOption> results = WidgetManager.SearchCities(q);
                if (results == null) results = new List<WidgetManager.CityOption>();
                if (this.IsDisposed || this.Disposing || !this.IsHandleCreated) return;
                try
                {
                    this.BeginInvoke(new MethodInvoker(delegate
                    {
                        if (this.IsDisposed || this.Disposing || seq != CitySearchSeq) return;
                        CitySearchBtn.Enabled = !WeatherAutoToggle.Checked;
                        CityResultsCombo.Items.Clear();
                        for (int i = 0; i < results.Count; i++) CityResultsCombo.Items.Add(results[i]);
                        if (results.Count > 0)
                        {
                            bool keepAuto = WeatherAutoToggle.Checked;
                            SuppressCitySelectEvent = true;
                            try { CityResultsCombo.SelectedIndex = 0; }
                            finally { SuppressCitySelectEvent = false; }

                            if (keepAuto)
                            {
                                WeatherFeedbackLbl.Text = results.Count + " resultados. Desactivá auto-ubicación para elegir.";
                            }
                            else
                            {
                                WidgetManager.CityOption first = results[0];
                                SelectedCityName = first.Name;
                                SelectedCityLat = first.Lat;
                                SelectedCityLon = first.Lon;
                                LastCitySearchQuery = q;
                                SetWeatherFootballDirty(true);
                                WeatherFeedbackLbl.Text = results.Count + " resultados. Elegí uno y guardá.";
                            }
                        }
                        else
                        {
                            if (!WeatherAutoToggle.Checked)
                            {
                                SelectedCityName = "";
                                SelectedCityLat = "";
                                SelectedCityLon = "";
                                LastCitySearchQuery = "";
                            }
                            WeatherFeedbackLbl.Text = "Sin resultados para '" + q + "'.";
                        }
                    }));
                }
                catch { }
            });
        }

        private void LoadTeamsUi()
        {
            if (TeamsCheckedList == null) return;
            SuppressWeatherEvents = true;
            SuppressTeamsEvents = true;
            try
            {
                if (WeatherAutoToggle != null)
                {
                    WeatherAutoToggle.SetCheckedSilent(AppConfig.WeatherAuto);
                    bool manual = !AppConfig.WeatherAuto;
                    CitySearchBox.Enabled = manual;
                    CitySearchBtn.Enabled = manual;
                    CityResultsCombo.Enabled = manual;
                    CitySearchBox.Text = AppConfig.WeatherCity ?? "";
                    SelectedCityName = AppConfig.WeatherCity ?? "";
                    SelectedCityLat = AppConfig.WeatherLat ?? "";
                    SelectedCityLon = AppConfig.WeatherLon ?? "";
                    LastCitySearchQuery = AppConfig.WeatherCity ?? "";
                    WeatherFeedbackLbl.Text = AppConfig.WeatherAuto
                        ? "Modo: Automático por IP"
                        : ("Guardada: " + AppConfig.WeatherCity);
                }

                string[] current = AppConfig.GetFavoriteTeamsList();
                TeamsCheckedList.Items.Clear();
                List<string> extras = new List<string>();

                for (int i = 0; i < PresetTeams.Length; i++)
                {
                    bool isChecked = false;
                    for (int j = 0; j < current.Length; j++)
                    {
                        if (string.Equals(PresetTeams[i], current[j], StringComparison.OrdinalIgnoreCase))
                        {
                            isChecked = true;
                            break;
                        }
                    }
                    TeamsCheckedList.Items.Add(PresetTeams[i], isChecked);
                }

                for (int j = 0; j < current.Length; j++)
                {
                    bool inPreset = false;
                    for (int i = 0; i < PresetTeams.Length; i++)
                    {
                        if (string.Equals(PresetTeams[i], current[j], StringComparison.OrdinalIgnoreCase))
                        {
                            inPreset = true;
                            break;
                        }
                    }
                    if (!inPreset) extras.Add(current[j]);
                }

                ExtraTeamsBox.Text = string.Join(", ", extras.ToArray());
                if (FavAutoAlertsToggle != null) FavAutoAlertsToggle.SetCheckedSilent(AppConfig.FavAutoAlerts);
                if (FavAlertGoalsToggle != null) FavAlertGoalsToggle.SetCheckedSilent(AppConfig.FavAlertGoals);
                if (FavAlertKickoffToggle != null) FavAlertKickoffToggle.SetCheckedSilent(AppConfig.FavAlertKickoff);
                if (FavAlertRedCardsToggle != null) FavAlertRedCardsToggle.SetCheckedSilent(AppConfig.FavAlertRedCards);
                if (FavAlertYellowCardsToggle != null) FavAlertYellowCardsToggle.SetCheckedSilent(AppConfig.FavAlertYellowCards);
                if (FavFinalOverlayToggle != null) FavFinalOverlayToggle.SetCheckedSilent(AppConfig.FavFinalOverlay);
                if (FavChampionOverlayToggle != null) FavChampionOverlayToggle.SetCheckedSilent(AppConfig.FavChampionOverlay);
                if (FavGoalJumpScreenToggle != null) FavGoalJumpScreenToggle.SetCheckedSilent(AppConfig.FavGoalJumpScreen);
                if (FavAlertVibrationToggle != null) FavAlertVibrationToggle.SetCheckedSilent(AppConfig.FavAlertVibration);
                if (AutoStadiumToggle != null) AutoStadiumToggle.SetCheckedSilent(AppConfig.AutoStadiumFavorites);
                if (TeamsFeedbackLbl != null)
                {
                    int activeRules = 0;
                    if (AppConfig.FavAutoAlerts) activeRules++;
                    if (AppConfig.FavAlertGoals) activeRules++;
                    if (AppConfig.FavAlertKickoff) activeRules++;
                    if (AppConfig.FavAlertRedCards) activeRules++;
                    if (AppConfig.FavAlertYellowCards) activeRules++;
                    if (AppConfig.FavFinalOverlay) activeRules++;
                    if (AppConfig.FavChampionOverlay) activeRules++;
                    if (AppConfig.FavGoalJumpScreen) activeRules++;
                    if (AppConfig.FavAlertVibration) activeRules++;
                    if (AppConfig.AutoStadiumFavorites) activeRules++;
                    TeamsFeedbackLbl.Text = "Activos: " + current.Length + " equipo" + (current.Length == 1 ? "" : "s") +
                        " · " + activeRules + "/10 reglas";
                }
            }
            finally
            {
                SuppressWeatherEvents = false;
                SuppressTeamsEvents = false;
            }
            SetWeatherFootballDirty(false);
        }

        private void DiscardWeatherFootballChanges()
        {
            LoadTeamsUi();
        }

        private bool SaveWeatherAndFootballToConfig()
        {
            if (!WeatherAutoToggle.Checked)
            {
                WidgetManager.CityOption opt = CityResultsCombo.SelectedItem as WidgetManager.CityOption;
                string typed = CitySearchBox.Text.Trim();
                bool matchesSelection =
                    !string.IsNullOrEmpty(typed) && (
                        string.Equals(typed, SelectedCityName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(typed, LastCitySearchQuery, StringComparison.OrdinalIgnoreCase) ||
                        (opt != null && (
                            string.Equals(typed, opt.Name, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(typed, opt.Display, StringComparison.OrdinalIgnoreCase)
                        ))
                    );
                if (!matchesSelection)
                {
                    WeatherFeedbackLbl.Text = "Buscá y elegí una ciudad antes de guardar.";
                    MessageBox.Show(
                        this,
                        "Escribiste una ciudad diferente o vacía. Presioná Enter o 'Buscar' primero y seleccioná un resultado de la lista antes de guardar.",
                        "Ciudad sin buscar",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
                    CitySearchBox.Focus();
                    return false;
                }
                if (opt != null)
                {
                    SelectedCityName = opt.Name;
                    SelectedCityLat = opt.Lat;
                    SelectedCityLon = opt.Lon;
                }
                if (!string.IsNullOrEmpty(SelectedCityName))
                {
                    AppConfig.WeatherCity = SelectedCityName;
                    AppConfig.WeatherLat = SelectedCityLat;
                    AppConfig.WeatherLon = SelectedCityLon;
                    LastCitySearchQuery = SelectedCityName;
                }
            }
            AppConfig.WeatherAuto = WeatherAutoToggle.Checked;

            // Favorite teams
            List<string> selected = new List<string>();
            for (int i = 0; i < TeamsCheckedList.CheckedItems.Count; i++)
            {
                string name = TeamsCheckedList.CheckedItems[i].ToString().Trim();
                if (name.Length > 0) selected.Add(name);
            }
            string extraRaw = ExtraTeamsBox.Text ?? "";
            string[] extras = extraRaw.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < extras.Length; i++)
            {
                string name = extras[i].Trim();
                if (name.Length == 0) continue;
                bool dup = false;
                for (int j = 0; j < selected.Count; j++)
                {
                    if (string.Equals(selected[j], name, StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
                }
                if (!dup) selected.Add(name);
            }
            AppConfig.FavoriteTeams = string.Join(",", selected.ToArray());

            AppConfig.FavAutoAlerts = FavAutoAlertsToggle.Checked;
            AppConfig.FavAlertGoals = FavAlertGoalsToggle.Checked;
            AppConfig.FavAlertKickoff = FavAlertKickoffToggle.Checked;
            AppConfig.FavAlertRedCards = FavAlertRedCardsToggle.Checked;
            AppConfig.FavAlertYellowCards = FavAlertYellowCardsToggle.Checked;
            AppConfig.FavFinalOverlay = FavFinalOverlayToggle.Checked;
            AppConfig.FavChampionOverlay = FavChampionOverlayToggle.Checked;
            AppConfig.FavGoalJumpScreen = FavGoalJumpScreenToggle.Checked;
            AppConfig.FavAlertVibration = FavAlertVibrationToggle.Checked;
            AppConfig.AutoStadiumFavorites = AutoStadiumToggle.Checked;

            AppConfig.Save(Program.BaseDir);
            WidgetManager.ForceWeatherRefresh();
            Program.InvalidateStatsCache();

            LoadTeamsUi();
            WeatherFeedbackLbl.Text = AppConfig.WeatherAuto ? "Guardado: Automático por IP" : ("Guardado: " + AppConfig.WeatherCity);
            return true;
        }

        // ==================== VIEW 3: ALERTAS HW ====================
        private void BuildViewHwAlerts(Panel panel)
        {
            HwPageTitleLbl = new Label();
            HwPageTitleLbl.Text = "Alertas HW";
            HwPageTitleLbl.Font = DisplayFont;
            HwPageTitleLbl.Location = new Point(28, 18);
            HwPageTitleLbl.AutoSize = true;
            panel.Controls.Add(HwPageTitleLbl);
            BodyLabels.Add(HwPageTitleLbl);

            HwPageSubLbl = MakeMutedLabel(
                panel,
                "Avisos con vibración en el celular al superar límites de temperatura o espacio.",
                28, 46, 440, 20
            );
            HwPageSubLbl.Font = BodyFont;

            BuildDirtyBar(
                panel,
                out HwDirtyBar,
                out HwDirtyLbl,
                out HwDiscardBtn,
                out HwSaveBtn,
                delegate { DiscardHwAlertsChanges(); },
                delegate { SaveHwAlertsToConfig(); }
            );

            HwPageDivider = new Panel();
            HwPageDivider.Location = new Point(28, 72);
            HwPageDivider.Size = new Size(740, 1);
            panel.Controls.Add(HwPageDivider);
            DividerPanels.Add(HwPageDivider);

            HwCard = MakeCard(panel, 28, 92, 740, 266, "Umbrales de alerta", false);

            HwAlertsEnabledToggle = MakeFlatToggle(HwCard, "Activar alertas de hardware en el celular", 20, 48, 520, 28);
            HwAlertsEnabledToggle.CheckedChanged += delegate
            {
                if (SuppressHwEvents) return;
                SyncHwAlertsEnabledState();
                SetHwAlertsDirty(true);
            };

            CpuTempLbl = MakeBodyLabel(HwCard, "CPU temperatura máxima (°C):", 20, 96);
            CpuTempInput = new NumericUpDown();
            CpuTempInput.Minimum = 50;
            CpuTempInput.Maximum = 110;
            CpuTempInput.BorderStyle = BorderStyle.None;
            CpuTempInput.Font = BodyFont;
            CpuTempInput.ValueChanged += delegate
            {
                if (SuppressHwEvents) return;
                SetHwAlertsDirty(true);
            };
            CpuTempHost = MakeInputHost(HwCard, CpuTempInput, 264, 92, 96, 30);

            GpuTempLbl = MakeBodyLabel(HwCard, "GPU temperatura máxima (°C):", 20, 136);
            GpuTempInput = new NumericUpDown();
            GpuTempInput.Minimum = 50;
            GpuTempInput.Maximum = 110;
            GpuTempInput.BorderStyle = BorderStyle.None;
            GpuTempInput.Font = BodyFont;
            GpuTempInput.ValueChanged += delegate
            {
                if (SuppressHwEvents) return;
                SetHwAlertsDirty(true);
            };
            GpuTempHost = MakeInputHost(HwCard, GpuTempInput, 264, 132, 96, 30);

            DiskLowLbl = MakeBodyLabel(HwCard, "Disco espacio libre mínimo (GB):", 20, 176);
            DiskLowInput = new NumericUpDown();
            DiskLowInput.Minimum = 1;
            DiskLowInput.Maximum = 500;
            DiskLowInput.BorderStyle = BorderStyle.None;
            DiskLowInput.Font = BodyFont;
            DiskLowInput.ValueChanged += delegate
            {
                if (SuppressHwEvents) return;
                SetHwAlertsDirty(true);
            };
            DiskLowHost = MakeInputHost(HwCard, DiskLowInput, 264, 172, 96, 30);

            HwHelperLbl = MakeMutedLabel(
                HwCard,
                "Recomendado: CPU/GPU 80–85 °C · Disco 15–20 GB. Máximo 1 alerta cada 5 min por sensor.",
                20, 214, 700, 18
            );

            HwAlertsFeedbackLbl = MakeMutedLabel(HwCard, "", 20, 236, 700, 18);

            panel.Resize += delegate { LayoutHwAlertsView(panel); };
            LayoutHwAlertsView(panel);
        }

        private void LayoutHwAlertsView(Panel panel)
        {
            if (HwCard == null) return;
            int pad = 28;
            int contentW = Math.Max(620, Math.Min(760, panel.ClientSize.Width - pad * 2));
            HwDirtyBar.Location = new Point(pad + contentW - HwDirtyBar.Width, 22);
            HwPageSubLbl.Size = new Size(Math.Max(220, contentW - HwDirtyBar.Width - 16), 20);
            HwPageDivider.SetBounds(pad, 72, contentW, 1);

            HwCard.SetBounds(pad, 92, contentW, 266);
            int innerW = contentW - 40;
            HwAlertsEnabledToggle.SetBounds(20, 48, innerW, 28);
            HwHelperLbl.SetBounds(20, 214, innerW, 18);
            HwAlertsFeedbackLbl.SetBounds(20, 236, innerW, 18);
        }

        private void SyncHwAlertsEnabledState()
        {
            bool enabled = (HwAlertsEnabledToggle != null && HwAlertsEnabledToggle.Checked);
            if (CpuTempInput != null) CpuTempInput.Enabled = enabled;
            if (GpuTempInput != null) GpuTempInput.Enabled = enabled;
            if (DiskLowInput != null) DiskLowInput.Enabled = enabled;
            if (CpuTempHost != null) CpuTempHost.Invalidate();
            if (GpuTempHost != null) GpuTempHost.Invalidate();
            if (DiskLowHost != null) DiskLowHost.Invalidate();
        }

        private void LoadHwAlertsUi()
        {
            if (HwAlertsEnabledToggle == null) return;
            SuppressHwEvents = true;
            try
            {
                HwAlertsEnabledToggle.SetCheckedSilent(AppConfig.HwAlertsEnabled);
                CpuTempInput.Value = Math.Max(50, Math.Min(110, AppConfig.CpuTempAlertC));
                GpuTempInput.Value = Math.Max(50, Math.Min(110, AppConfig.GpuTempAlertC));
                DiskLowInput.Value = Math.Max(1, Math.Min(500, AppConfig.DiskLowAlertGB));
                SyncHwAlertsEnabledState();
                HwAlertsFeedbackLbl.Text = AppConfig.HwAlertsEnabled
                    ? ("Activas: CPU " + AppConfig.CpuTempAlertC + "°C · GPU " + AppConfig.GpuTempAlertC + "°C · Disco " + AppConfig.DiskLowAlertGB + " GB")
                    : "Alertas de hardware desactivadas.";
            }
            finally { SuppressHwEvents = false; }
            SetHwAlertsDirty(false);
        }

        private void DiscardHwAlertsChanges()
        {
            LoadHwAlertsUi();
        }

        private bool SaveHwAlertsToConfig()
        {
            AppConfig.HwAlertsEnabled = HwAlertsEnabledToggle.Checked;
            AppConfig.CpuTempAlertC = (int)CpuTempInput.Value;
            AppConfig.GpuTempAlertC = (int)GpuTempInput.Value;
            AppConfig.DiskLowAlertGB = (int)DiskLowInput.Value;
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            LoadHwAlertsUi();
            return true;
        }
    }
}
