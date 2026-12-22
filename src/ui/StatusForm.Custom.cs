using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== TAB 2: PERSONALIZACION (3 SUB-TABS) ====================
    partial class StatusForm : Form
    {
        // Sub-navigation
        private CardPanel SubNavPanel;
        private Button SubTabWeatherBtn;
        private Button SubTabDeckBtn;
        private Button SubTabHwBtn;
        private Panel SubWeatherFootballPanel;
        private Panel SubDeckRulesPanel;
        private Panel SubHwAlertsPanel;
        private int ActiveSubTab = 0;

        // Sub-tab 1: Clima y Futbol
        private CheckBox WeatherAutoCheck;
        private TextBox CitySearchBox;
        private Button CitySearchBtn;
        private Button SaveWeatherBtn;
        private ComboBox CityResultsCombo;
        private Label WeatherFeedbackLbl;
        private CheckedListBox TeamsCheckedList;
        private TextBox ExtraTeamsBox;
        private Button SaveTeamsBtn;
        private TextBox AlertTeamsBox;
        private Button SaveAlertTeamsBtn;
        private CheckBox AutoStadiumCheck;
        private Label TeamsFeedbackLbl;
        private string SelectedCityName = "";
        private string SelectedCityLat = "";
        private string SelectedCityLon = "";
        private string LastCitySearchQuery = "";
        private bool SuppressAutoStadiumEvent = false;
        private int CitySearchSeq = 0;
        private bool SuppressCitySelectEvent = false;

        // Sub-tab 2: Botonera y Reglas
        private List<AppConfig.CustomButtonConfig> WorkingButtons = new List<AppConfig.CustomButtonConfig>();
        private ListBox ButtonsListBox;
        private Button BtnMoveUp;
        private Button BtnMoveDown;
        private Button BtnAdd;
        private Button BtnDelete;
        private Button BtnRestoreDefaults;
        private Button BtnSaveDeck;
        private CheckBox BtnEnabledCheck;
        private TextBox BtnLabelBox;
        private ComboBox BtnKindCombo;
        private ComboBox BtnMonitorCombo;
        private Label BtnTargetLbl;
        private TextBox BtnTargetBox;
        private Button BtnBrowse;
        private Button BtnReplace;
        private Button BtnConfigureFree;
        private TextBox BtnIconBox;
        private Panel BtnColorSwatch;
        private Button BtnColorPick;
        private Button BtnColorClear;
        private CheckBox BtnCollapsedOnlyCheck;
        private Label DeckFeedbackLbl;
        private CheckBox RuleStremioAudioCheck;
        private Button RuleStremioAudioRemoveBtn;
        private CheckBox RuleStremioMon2Check;
        private Button RuleStremioMon2RemoveBtn;
        private CheckBox RuleSwgohEaCheck;
        private Button RuleSwgohEaRemoveBtn;
        private Label RulesFeedbackLbl;
        private bool SuppressBtnEdit = false;
        private bool SuppressRuleEvents = false;

        // Sub-tab 3: Alertas HW
        private CheckBox HwAlertsEnabledCheck;
        private NumericUpDown CpuTempInput;
        private NumericUpDown GpuTempInput;
        private NumericUpDown DiskLowInput;
        private Button SaveHwAlertsBtn;
        private Label HwAlertsFeedbackLbl;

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

        private void BuildTabCustomization(Panel tab)
        {
            SubNavPanel = new CardPanel();
            SubNavPanel.Location = new Point(12, 8);
            SubNavPanel.Size = new Size(568, 30);
            SubNavPanel.BorderThickness = 1;
            tab.Controls.Add(SubNavPanel);

            SubTabWeatherBtn = new Button();
            SubTabWeatherBtn.Text = "Clima y Fútbol";
            SubTabWeatherBtn.FlatStyle = FlatStyle.Flat;
            SubTabWeatherBtn.FlatAppearance.BorderSize = 0;
            SubTabWeatherBtn.Cursor = Cursors.Hand;
            SubTabWeatherBtn.UseVisualStyleBackColor = false;
            SubTabWeatherBtn.Location = new Point(1, 1);
            SubTabWeatherBtn.Size = new Size(189, 28);
            SubTabWeatherBtn.Click += delegate { SelectSubTab(0); };
            SubNavPanel.Controls.Add(SubTabWeatherBtn);

            SubTabDeckBtn = new Button();
            SubTabDeckBtn.Text = "Botonera y Reglas";
            SubTabDeckBtn.FlatStyle = FlatStyle.Flat;
            SubTabDeckBtn.FlatAppearance.BorderSize = 0;
            SubTabDeckBtn.Cursor = Cursors.Hand;
            SubTabDeckBtn.UseVisualStyleBackColor = false;
            SubTabDeckBtn.Location = new Point(190, 1);
            SubTabDeckBtn.Size = new Size(189, 28);
            SubTabDeckBtn.Click += delegate { SelectSubTab(1); };
            SubNavPanel.Controls.Add(SubTabDeckBtn);

            SubTabHwBtn = new Button();
            SubTabHwBtn.Text = "Alertas HW";
            SubTabHwBtn.FlatStyle = FlatStyle.Flat;
            SubTabHwBtn.FlatAppearance.BorderSize = 0;
            SubTabHwBtn.Cursor = Cursors.Hand;
            SubTabHwBtn.UseVisualStyleBackColor = false;
            SubTabHwBtn.Location = new Point(379, 1);
            SubTabHwBtn.Size = new Size(188, 28);
            SubTabHwBtn.Click += delegate { SelectSubTab(2); };
            SubNavPanel.Controls.Add(SubTabHwBtn);

            SubWeatherFootballPanel = new Panel();
            SubWeatherFootballPanel.Location = new Point(0, 42);
            SubWeatherFootballPanel.Size = new Size(592, 362);
            tab.Controls.Add(SubWeatherFootballPanel);

            SubDeckRulesPanel = new Panel();
            SubDeckRulesPanel.Location = new Point(0, 42);
            SubDeckRulesPanel.Size = new Size(592, 362);
            SubDeckRulesPanel.Visible = false;
            tab.Controls.Add(SubDeckRulesPanel);

            SubHwAlertsPanel = new Panel();
            SubHwAlertsPanel.Location = new Point(0, 42);
            SubHwAlertsPanel.Size = new Size(592, 362);
            SubHwAlertsPanel.Visible = false;
            tab.Controls.Add(SubHwAlertsPanel);

            BuildSubWeatherAndFootball(SubWeatherFootballPanel);
            BuildSubDeckAndRules(SubDeckRulesPanel);
            BuildSubHwAlerts(SubHwAlertsPanel);
        }

        private void SelectSubTab(int index)
        {
            ActiveSubTab = index;
            if (SubWeatherFootballPanel != null) SubWeatherFootballPanel.Visible = (index == 0);
            if (SubDeckRulesPanel != null) SubDeckRulesPanel.Visible = (index == 1);
            if (SubHwAlertsPanel != null) SubHwAlertsPanel.Visible = (index == 2);
            UpdateSubNavColors();
        }

        private void UpdateSubNavColors()
        {
            if (SubNavPanel != null)
            {
                SubNavPanel.BackColor = Palette.Card;
                SubNavPanel.BorderColor = Palette.Border;
                SubNavPanel.Invalidate();
            }
            StyleSubBtn(SubTabWeatherBtn, ActiveSubTab == 0);
            StyleSubBtn(SubTabDeckBtn, ActiveSubTab == 1);
            StyleSubBtn(SubTabHwBtn, ActiveSubTab == 2);
            if (SubWeatherFootballPanel != null) SubWeatherFootballPanel.BackColor = Palette.Bg;
            if (SubDeckRulesPanel != null) SubDeckRulesPanel.BackColor = Palette.Bg;
            if (SubHwAlertsPanel != null) SubHwAlertsPanel.BackColor = Palette.Bg;
        }

        private void StyleSubBtn(Button b, bool active)
        {
            if (b == null) return;
            b.BackColor = active ? Palette.Accent : Palette.Card;
            b.ForeColor = active ? Palette.AccentText : Palette.Muted;
            b.FlatAppearance.MouseOverBackColor = active ? Palette.Accent2 : Palette.BtnHover;
            b.Font = active ? SubNavBoldFont : SubNavRegFont;
        }

        // ==================== SUB-TAB 1: CLIMA Y FUTBOL ====================
        private void BuildSubWeatherAndFootball(Panel panel)
        {
            CardPanel weatherCard = MakeCard(panel, 12, 2, 568, 114, "CLIMA — CIUDAD", false);

            WeatherFeedbackLbl = MakeMutedLabel(
                weatherCard,
                AppConfig.WeatherAuto ? "Modo: Automático por IP" : ("Guardada: " + AppConfig.WeatherCity),
                190, 9, 364, 16
            );
            WeatherFeedbackLbl.TextAlign = ContentAlignment.TopRight;

            WeatherAutoCheck = MakeCheck(weatherCard, "Detectar ciudad automáticamente por IP", 14, 26, 420);
            WeatherAutoCheck.Checked = AppConfig.WeatherAuto;

            CitySearchBox = new TextBox();
            CitySearchBox.BorderStyle = BorderStyle.FixedSingle;
            CitySearchBox.Location = new Point(14, 51);
            CitySearchBox.Size = new Size(346, 23);
            CitySearchBox.Text = AppConfig.WeatherCity;
            LastCitySearchQuery = AppConfig.WeatherCity ?? "";
            weatherCard.Controls.Add(CitySearchBox);
            InputControls.Add(CitySearchBox);

            CitySearchBtn = MakeButton(weatherCard, "Buscar", 368, 50, 88, 25, "secondary");
            SaveWeatherBtn = MakeButton(weatherCard, "Guardar", 462, 50, 92, 25, "primary");

            CityResultsCombo = new ComboBox();
            CityResultsCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            CityResultsCombo.Location = new Point(14, 81);
            CityResultsCombo.Size = new Size(540, 24);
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
                    WeatherAutoCheck.Checked = false;
                }
            };
            weatherCard.Controls.Add(CityResultsCombo);

            WeatherAutoCheck.CheckedChanged += delegate
            {
                bool manual = !WeatherAutoCheck.Checked;
                CitySearchBox.Enabled = manual;
                CitySearchBtn.Enabled = manual;
                CityResultsCombo.Enabled = manual;
            };
            CitySearchBox.Enabled = !AppConfig.WeatherAuto;
            CitySearchBtn.Enabled = !AppConfig.WeatherAuto;
            CityResultsCombo.Enabled = !AppConfig.WeatherAuto;

            CitySearchBtn.Click += delegate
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
                    if (this.IsDisposed || this.Disposing) return;
                    try
                    {
                        this.BeginInvoke(new MethodInvoker(delegate
                        {
                            if (this.IsDisposed || this.Disposing || seq != CitySearchSeq) return;
                            CitySearchBtn.Enabled = !WeatherAutoCheck.Checked;
                            CityResultsCombo.Items.Clear();
                            for (int i = 0; i < results.Count; i++) CityResultsCombo.Items.Add(results[i]);
                            if (results.Count > 0)
                            {
                                bool keepAuto = WeatherAutoCheck.Checked;
                                SuppressCitySelectEvent = true;
                                try
                                {
                                    CityResultsCombo.SelectedIndex = 0;
                                }
                                finally
                                {
                                    SuppressCitySelectEvent = false;
                                }
                                if (keepAuto)
                                {
                                    WeatherFeedbackLbl.Text = results.Count + " resultados. Desactivá la detección automática para elegir.";
                                }
                                else
                                {
                                    WidgetManager.CityOption first = results[0];
                                    SelectedCityName = first.Name;
                                    SelectedCityLat = first.Lat;
                                    SelectedCityLon = first.Lon;
                                    LastCitySearchQuery = q;
                                    WeatherFeedbackLbl.Text = results.Count + " resultados. Elegí uno y tocá Guardar.";
                                }
                            }
                            else
                            {
                                WeatherFeedbackLbl.Text = "Sin resultados para '" + q + "'.";
                            }
                        }));
                    }
                    catch { }
                });
            };

            SaveWeatherBtn.Click += delegate
            {
                if (!WeatherAutoCheck.Checked)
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
                        WeatherFeedbackLbl.Text = "Tocá 'Buscar' para elegir una ciudad antes de guardar.";
                        MessageBox.Show(
                            this,
                            "Escribiste una ciudad diferente o vacía. Tocá 'Buscar' primero y seleccioná un resultado de la lista antes de guardar.",
                            "Ciudad sin buscar",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning
                        );
                        return;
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
                AppConfig.WeatherAuto = WeatherAutoCheck.Checked;
                AppConfig.Save(Program.BaseDir);
                WidgetManager.ForceWeatherRefresh();
                Program.InvalidateStatsCache();
                WeatherFeedbackLbl.Text = AppConfig.WeatherAuto ? "Guardado: Automático por IP" : ("Guardado: " + AppConfig.WeatherCity);
            };

            CardPanel footballCard = MakeCard(panel, 12, 122, 568, 234, "FÚTBOL — LOS MÁS GRANDES Y ALERTAS", false);

            Panel teamsWrap = new Panel();
            teamsWrap.Location = new Point(14, 28);
            teamsWrap.Size = new Size(540, 78);
            teamsWrap.Padding = new Padding(1);
            footballCard.Controls.Add(teamsWrap);
            InputBorders.Add(teamsWrap);

            TeamsCheckedList = new CheckedListBox();
            TeamsCheckedList.CheckOnClick = true;
            TeamsCheckedList.MultiColumn = true;
            TeamsCheckedList.ColumnWidth = 256;
            TeamsCheckedList.BorderStyle = BorderStyle.None;
            TeamsCheckedList.Dock = DockStyle.Fill;
            teamsWrap.Controls.Add(TeamsCheckedList);

            MakeMutedLabel(footballCard, "Otros (coma):", 14, 114, 88, 16);
            ExtraTeamsBox = new TextBox();
            ExtraTeamsBox.BorderStyle = BorderStyle.FixedSingle;
            ExtraTeamsBox.Location = new Point(104, 111);
            ExtraTeamsBox.Size = new Size(308, 23);
            footballCard.Controls.Add(ExtraTeamsBox);
            InputControls.Add(ExtraTeamsBox);

            SaveTeamsBtn = MakeButton(footballCard, "Guardar equipos", 420, 110, 134, 25, "primary");
            SaveTeamsBtn.Click += delegate
            {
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
                AppConfig.Save(Program.BaseDir);
                Program.InvalidateStatsCache();
                LoadTeamsUi();
                TeamsFeedbackLbl.Text = "Equipos guardados (" + selected.Count + ").";
            };

            MakeMutedLabel(footballCard, "Equipos con alertas especiales por defecto (separados por coma):", 14, 141, 460, 15);
            AlertTeamsBox = new TextBox();
            AlertTeamsBox.BorderStyle = BorderStyle.FixedSingle;
            AlertTeamsBox.Location = new Point(14, 157);
            AlertTeamsBox.Size = new Size(398, 23);
            footballCard.Controls.Add(AlertTeamsBox);
            InputControls.Add(AlertTeamsBox);

            SaveAlertTeamsBtn = MakeButton(footballCard, "Guardar alertas", 420, 156, 134, 25, "secondary");
            SaveAlertTeamsBtn.Click += delegate
            {
                string[] cleaned = AppConfig.SplitTeamsList(AlertTeamsBox.Text ?? "");
                AppConfig.AlertTeams = string.Join(",", cleaned);
                AppConfig.Save(Program.BaseDir);
                Program.InvalidateStatsCache();
                LoadTeamsUi();
                TeamsFeedbackLbl.Text = "Alertas por defecto guardadas (" + cleaned.Length + " equipos).";
            };

            AutoStadiumCheck = MakeCheck(footballCard, "Auto-activar Modo Estadio al iniciar partido de Los más grandes", 14, 187, 540);
            AutoStadiumCheck.Checked = AppConfig.AutoStadiumFavorites;
            AutoStadiumCheck.CheckedChanged += delegate
            {
                if (SuppressAutoStadiumEvent) return;
                AppConfig.AutoStadiumFavorites = AutoStadiumCheck.Checked;
                AppConfig.Save(Program.BaseDir);
                Program.InvalidateStatsCache();
                TeamsFeedbackLbl.Text = AppConfig.AutoStadiumFavorites
                    ? "Auto Modo Estadio ACTIVADO para Los más grandes."
                    : "Auto Modo Estadio desactivado.";
            };

            TeamsFeedbackLbl = MakeMutedLabel(footballCard, "", 14, 211, 540, 16);
        }

        private void LoadTeamsUi()
        {
            string[] current = AppConfig.GetFavoriteTeamsList();
            TeamsCheckedList.Items.Clear();
            List<string> extras = new List<string>();

            for (int i = 0; i < PresetTeams.Length; i++)
            {
                bool isChecked = false;
                for (int j = 0; j < current.Length; j++)
                {
                    if (string.Equals(PresetTeams[i], current[j], StringComparison.OrdinalIgnoreCase)) { isChecked = true; break; }
                }
                TeamsCheckedList.Items.Add(PresetTeams[i], isChecked);
            }

            for (int j = 0; j < current.Length; j++)
            {
                bool inPreset = false;
                for (int i = 0; i < PresetTeams.Length; i++)
                {
                    if (string.Equals(PresetTeams[i], current[j], StringComparison.OrdinalIgnoreCase)) { inPreset = true; break; }
                }
                if (!inPreset) extras.Add(current[j]);
            }

            ExtraTeamsBox.Text = string.Join(", ", extras.ToArray());

            if (AlertTeamsBox != null)
            {
                AlertTeamsBox.Text = string.Join(", ", AppConfig.GetAlertTeamsList());
            }
            if (AutoStadiumCheck != null)
            {
                SuppressAutoStadiumEvent = true;
                try { AutoStadiumCheck.Checked = AppConfig.AutoStadiumFavorites; }
                finally { SuppressAutoStadiumEvent = false; }
            }

            TeamsFeedbackLbl.Text = "Activos: " + current.Length + " equipo" + (current.Length == 1 ? "" : "s") + " | Alertas por defecto: " + AppConfig.GetAlertTeamsList().Length + ".";
        }

        // ==================== SUB-TAB 2: BOTONERA Y REGLAS ====================
        private void BuildSubDeckAndRules(Panel panel)
        {
            CardPanel deckCard = MakeCard(panel, 12, 2, 568, 251, "BOTONES DE PANTALLA 2", false);
            DeckFeedbackLbl = MakeMutedLabel(deckCard, "Marcá la casilla para activar/desactivar", 180, 7, 374, 15);
            DeckFeedbackLbl.TextAlign = ContentAlignment.TopRight;

            Panel listFrame = new Panel();
            listFrame.Location = new Point(12, 26);
            listFrame.Size = new Size(292, 187);
            listFrame.Padding = new Padding(1);
            deckCard.Controls.Add(listFrame);
            InputBorders.Add(listFrame);

            ButtonsListBox = new ListBox();
            ButtonsListBox.Dock = DockStyle.Fill;
            ButtonsListBox.BorderStyle = BorderStyle.None;
            ButtonsListBox.DrawMode = DrawMode.OwnerDrawFixed;
            ButtonsListBox.ItemHeight = 25;
            ButtonsListBox.IntegralHeight = false;
            ButtonsListBox.DrawItem += ButtonsListBox_DrawItem;
            ButtonsListBox.SelectedIndexChanged += delegate { LoadSelectedButtonIntoEditor(); };
            ButtonsListBox.MouseDown += ButtonsListBox_MouseDown;
            listFrame.Controls.Add(ButtonsListBox);

            BtnMoveUp = MakeButton(deckCard, "Subir", 12, 220, 56, 25, "secondary");
            BtnMoveUp.Click += delegate { MoveSelectedButton(-1); };

            BtnMoveDown = MakeButton(deckCard, "Bajar", 72, 220, 56, 25, "secondary");
            BtnMoveDown.Click += delegate { MoveSelectedButton(1); };

            BtnAdd = MakeButton(deckCard, "+ Agregar", 132, 220, 96, 25, "secondary");
            BtnAdd.Click += delegate { AddCustomButton(); };

            BtnDelete = MakeButton(deckCard, "Eliminar", 232, 220, 72, 25, "danger");
            BtnDelete.Click += delegate { DeleteSelectedButton(); };

            // Right-side editor
            BtnEnabledCheck = MakeCheck(deckCard, "Habilitado", 316, 24, 140);
            BtnEnabledCheck.CheckedChanged += delegate { ApplyEditorToSelected(); };

            BtnReplace = MakeButton(deckCard, "Cambiar...", 462, 24, 92, 22, "secondary");
            BtnReplace.Click += delegate { ReplaceSelectedButton(); };

            MakeMutedLabel(deckCard, "Etiqueta:", 316, 47, 120, 15);
            BtnLabelBox = new TextBox();
            BtnLabelBox.BorderStyle = BorderStyle.FixedSingle;
            BtnLabelBox.Location = new Point(316, 62);
            BtnLabelBox.Size = new Size(238, 23);
            BtnLabelBox.TextChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnLabelBox);
            InputControls.Add(BtnLabelBox);

            MakeMutedLabel(deckCard, "Tipo:", 316, 87, 100, 15);
            BtnKindCombo = new ComboBox();
            BtnKindCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            BtnKindCombo.Location = new Point(316, 102);
            BtnKindCombo.Size = new Size(122, 26);
            BtnKindCombo.Items.Add("Integrado");
            BtnKindCombo.Items.Add("Programa (.exe)");
            BtnKindCombo.Items.Add("Página Web");
            BtnKindCombo.Items.Add("Espacio libre");
            BtnKindCombo.Items.Add("Macro (Atajo)");
            AttachDarkCombo(BtnKindCombo);
            BtnKindCombo.SelectedIndexChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnKindCombo);

            MakeMutedLabel(deckCard, "Monitor:", 444, 87, 100, 15);
            BtnMonitorCombo = new ComboBox();
            BtnMonitorCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            BtnMonitorCombo.Location = new Point(444, 102);
            BtnMonitorCombo.Size = new Size(110, 26);
            BtnMonitorCombo.Items.Add("Automático");
            BtnMonitorCombo.Items.Add("Principal");
            BtnMonitorCombo.Items.Add("Secundario");
            AttachDarkCombo(BtnMonitorCombo);
            BtnMonitorCombo.SelectedIndexChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnMonitorCombo);

            BtnTargetLbl = MakeMutedLabel(deckCard, "Destino (.exe o URL):", 316, 130, 238, 15);
            BtnTargetBox = new TextBox();
            BtnTargetBox.BorderStyle = BorderStyle.FixedSingle;
            BtnTargetBox.Location = new Point(316, 145);
            BtnTargetBox.Size = new Size(200, 23);
            BtnTargetBox.TextChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnTargetBox);
            InputControls.Add(BtnTargetBox);

            BtnBrowse = MakeButton(deckCard, "...", 520, 145, 34, 23, "secondary");
            BtnBrowse.Click += delegate { BrowseButtonTarget(); };

            BtnConfigureFree = MakeButton(deckCard, "Elegir botón...", 316, 145, 238, 23, "primary");
            BtnConfigureFree.Visible = false;
            BtnConfigureFree.Click += delegate { ReplaceSelectedButton(); };

            // Feature #3: Icon (blank = auto .exe) & Color picker
            MakeMutedLabel(deckCard, "Ícono:", 316, 175, 42, 15);
            BtnIconBox = new TextBox();
            BtnIconBox.BorderStyle = BorderStyle.FixedSingle;
            BtnIconBox.Location = new Point(358, 171);
            BtnIconBox.Size = new Size(64, 23);
            BtnIconBox.TextChanged += delegate { ApplyEditorToSelected(); };
            deckCard.Controls.Add(BtnIconBox);
            InputControls.Add(BtnIconBox);

            MakeMutedLabel(deckCard, "Color:", 428, 175, 38, 15);
            BtnColorSwatch = new Panel();
            BtnColorSwatch.Location = new Point(468, 171);
            BtnColorSwatch.Size = new Size(24, 23);
            BtnColorSwatch.BorderStyle = BorderStyle.FixedSingle;
            BtnColorSwatch.Cursor = Cursors.Hand;
            BtnColorSwatch.Click += delegate { PickButtonColor(); };
            deckCard.Controls.Add(BtnColorSwatch);

            BtnColorPick = MakeButton(deckCard, "🎨", 495, 170, 34, 24, "secondary");
            BtnColorPick.Click += delegate { PickButtonColor(); };

            BtnColorClear = MakeButton(deckCard, "×", 532, 170, 22, 24, "secondary");
            BtnColorClear.Click += delegate { ClearButtonColor(); };

            BtnCollapsedOnlyCheck = MakeCheck(deckCard, "Solo al contraer reproductor (+Extra)", 316, 196, 238);
            BtnCollapsedOnlyCheck.CheckedChanged += delegate { ApplyEditorToSelected(); };

            BtnRestoreDefaults = MakeButton(deckCard, "Restaurar pred.", 316, 220, 108, 25, "secondary");
            BtnRestoreDefaults.Click += delegate { RestoreDefaultButtons(); };

            BtnSaveDeck = MakeButton(deckCard, "Guardar botonera", 430, 220, 124, 25, "primary");
            BtnSaveDeck.Click += delegate { SaveButtonsToConfig(); };

            // Highlighted special rules card
            CardPanel rulesCard = MakeCard(panel, 12, 257, 568, 101, "REGLAS ESPECIALES CONFIGURADAS (A PEDIDO)", true);
            RulesFeedbackLbl = MakeMutedLabel(rulesCard, "", 310, 8, 244, 15);
            RulesFeedbackLbl.TextAlign = ContentAlignment.TopRight;

            string audioDev = GetStremioAudioDeviceLabel();
            RuleStremioAudioCheck = MakeCheck(rulesCard, "Stremio: cambiar audio a " + audioDev + " al abrir y restaurar al cerrar", 14, 25, 434);
            RuleStremioAudioCheck.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.StremioAutoAudio = RuleStremioAudioCheck.Checked;
                SaveRules("Audio (" + GetStremioAudioDeviceLabel() + ") Stremio: " + (AppConfig.StremioAutoAudio ? "activa" : "desactivada"));
            };
            RuleStremioAudioRemoveBtn = MakeButton(rulesCard, "Quitar regla", 456, 25, 98, 22, "danger");
            RuleStremioAudioRemoveBtn.Click += delegate
            {
                AppConfig.StremioAutoAudio = false;
                LoadRulesFromConfig();
                SaveRules("Regla quitada");
            };

            RuleStremioMon2Check = MakeCheck(rulesCard, "Stremio: abrir en su monitor configurado y presionar F (pantalla completa)", 14, 49, 434);
            RuleStremioMon2Check.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.StremioMonitor2Fullscreen = RuleStremioMon2Check.Checked;
                SaveRules("Monitor 2 Stremio: " + (AppConfig.StremioMonitor2Fullscreen ? "activa" : "desactivada"));
            };
            RuleStremioMon2RemoveBtn = MakeButton(rulesCard, "Quitar regla", 456, 49, 98, 22, "danger");
            RuleStremioMon2RemoveBtn.Click += delegate
            {
                AppConfig.StremioMonitor2Fullscreen = false;
                LoadRulesFromConfig();
                SaveRules("Regla quitada");
            };

            RuleSwgohEaCheck = MakeCheck(rulesCard, "SWGoH: ocultar automáticamente EA Desktop al cerrar el juego", 14, 73, 434);
            RuleSwgohEaCheck.CheckedChanged += delegate
            {
                if (SuppressRuleEvents) return;
                AppConfig.SwgohHideEaApp = RuleSwgohEaCheck.Checked;
                SaveRules("Ocultar EA Desktop: " + (AppConfig.SwgohHideEaApp ? "activa" : "desactivada"));
            };
            RuleSwgohEaRemoveBtn = MakeButton(rulesCard, "Quitar regla", 456, 73, 98, 22, "danger");
            RuleSwgohEaRemoveBtn.Click += delegate
            {
                AppConfig.SwgohHideEaApp = false;
                LoadRulesFromConfig();
                SaveRules("Regla quitada");
            };
        }

        private void ButtonsListBox_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= WorkingButtons.Count) return;
            AppConfig.CustomButtonConfig btn = WorkingButtons[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            Color bg = selected ? Palette.BtnHover : Palette.Input;
            using (SolidBrush br = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(br, e.Bounds);
            }
            if (selected)
            {
                using (SolidBrush bar = new SolidBrush(Palette.Accent))
                {
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
                }
            }

            Rectangle chk = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 5, 14, 14);
            using (SolidBrush cbg = new SolidBrush(btn.Enabled ? Palette.Accent : Palette.Card))
            {
                e.Graphics.FillRectangle(cbg, chk);
            }
            using (Pen cpen = new Pen(btn.Enabled ? Palette.Accent : Palette.Border, 1))
            {
                e.Graphics.DrawRectangle(cpen, chk);
            }
            if (btn.Enabled)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen tick = new Pen(Palette.AccentText, 2f))
                {
                    e.Graphics.DrawLine(tick, chk.Left + 3, chk.Top + 7, chk.Left + 6, chk.Bottom - 4);
                    e.Graphics.DrawLine(tick, chk.Left + 6, chk.Bottom - 4, chk.Right - 3, chk.Top + 4);
                }
                e.Graphics.SmoothingMode = SmoothingMode.Default;
            }

            int labelX = e.Bounds.X + 27;
            if (!string.IsNullOrEmpty(btn.Color))
            {
                Color dotColor = UiPalette.TryParseHexColor(btn.Color, Palette.Accent);
                using (SolidBrush dot = new SolidBrush(dotColor))
                {
                    e.Graphics.FillRectangle(dot, labelX, e.Bounds.Y + 8, 6, 9);
                }
                labelX += 10;
            }

            bool isFree = string.Equals(btn.Kind, "free", StringComparison.OrdinalIgnoreCase);
            bool isMacro = string.Equals(btn.Kind, "macro", StringComparison.OrdinalIgnoreCase);
            Color labelColor = !btn.Enabled ? Palette.Muted : (isFree ? Palette.Accent : Palette.Text);
            string labelText = string.IsNullOrEmpty(btn.Label) ? (isFree ? "Libre" : btn.Id) : btn.Label;
            TextRenderer.DrawText(
                e.Graphics,
                labelText,
                ListItemBoldFont,
                new Rectangle(labelX, e.Bounds.Y, 134 - (labelX - e.Bounds.X), e.Bounds.Height),
                labelColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
            );

            string meta;
            if (isFree)
            {
                meta = "[LIBRE] · Configurable";
            }
            else if (isMacro)
            {
                meta = "[MACRO] " + (string.IsNullOrEmpty(btn.Target) ? "(sin atajo)" : btn.Target);
            }
            else
            {
                meta = btn.Kind;
                if (!string.IsNullOrEmpty(btn.Monitor) && btn.Monitor != "auto")
                {
                    meta = meta + " · " + btn.Monitor;
                }
                if (!string.IsNullOrEmpty(btn.Target))
                {
                    string tgt = btn.Target;
                    if (tgt.Length > 20) tgt = "..." + tgt.Substring(tgt.Length - 17);
                    meta = meta + " · " + tgt;
                }
            }
            int metaRight = e.Bounds.Right - 4;
            if (btn.CollapsedOnly)
            {
                int badgeW = 54;
                int badgeH = Math.Max(13, e.Bounds.Height - 8);
                int badgeX = e.Bounds.Right - badgeW - 4;
                int badgeY = e.Bounds.Y + (e.Bounds.Height - badgeH) / 2;
                Rectangle badgeRect = new Rectangle(badgeX, badgeY, badgeW, badgeH);
                using (SolidBrush bbg = new SolidBrush(Color.FromArgb(32, Palette.Accent2)))
                {
                    e.Graphics.FillRectangle(bbg, badgeRect);
                }
                using (Pen bpen = new Pen(Color.FromArgb(140, Palette.Accent2), 1))
                {
                    e.Graphics.DrawRectangle(bpen, badgeRect);
                }
                TextRenderer.DrawText(
                    e.Graphics,
                    "[+EXTRA]",
                    ListMetaBoldFont,
                    badgeRect,
                    Palette.Accent2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding
                );
                metaRight = badgeX - 4;
            }
            int metaX = e.Bounds.X + 136;
            int metaW = metaRight - metaX;
            if (metaW > 4)
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    meta,
                    (isFree || isMacro) ? ListMetaBoldFont : ListMetaRegFont,
                    new Rectangle(metaX, e.Bounds.Y, metaW, e.Bounds.Height),
                    isFree ? Palette.Accent2 : (isMacro ? Palette.Accent : (selected ? Palette.Accent2 : Palette.Muted)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                );
            }

            using (Pen div = new Pen(Color.FromArgb(40, Palette.Border), 1))
            {
                e.Graphics.DrawLine(div, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
        }

        private void ButtonsListBox_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int idx = ButtonsListBox.IndexFromPoint(e.Location);
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            if (e.X <= 26)
            {
                WorkingButtons[idx].Enabled = !WorkingButtons[idx].Enabled;
                ButtonsListBox.SelectedIndex = idx;
                LoadSelectedButtonIntoEditor();
                ButtonsListBox.Invalidate();
                UpdateDeckCountText("Sin guardar");
            }
        }

        private void UpdateDeckCountText(string extraStatus)
        {
            if (DeckFeedbackLbl == null) return;
            int normalCount = 0;
            int collapsedCount = 0;
            for (int i = 0; i < WorkingButtons.Count; i++)
            {
                if (!WorkingButtons[i].Enabled) continue;
                collapsedCount++;
                if (!WorkingButtons[i].CollapsedOnly) normalCount++;
            }
            string text = "Normal: " + normalCount + " · Contraído: " + collapsedCount;
            if (!string.IsNullOrEmpty(extraStatus))
            {
                text = text + " · " + extraStatus;
            }
            DeckFeedbackLbl.Text = text;
        }

        private void LoadButtonsFromConfig()
        {
            WorkingButtons = AppConfig.GetCustomButtonsSnapshot();
            RefreshButtonsList(WorkingButtons.Count > 0 ? 0 : -1);
            UpdateDeckCountText("");
        }

        private void RefreshButtonsList(int selectIdx)
        {
            ButtonsListBox.BeginUpdate();
            ButtonsListBox.Items.Clear();
            for (int i = 0; i < WorkingButtons.Count; i++)
            {
                ButtonsListBox.Items.Add(WorkingButtons[i].Label ?? WorkingButtons[i].Id);
            }
            ButtonsListBox.EndUpdate();
            if (selectIdx >= 0 && selectIdx < ButtonsListBox.Items.Count)
            {
                ButtonsListBox.SelectedIndex = selectIdx;
            }
            else if (ButtonsListBox.Items.Count > 0)
            {
                ButtonsListBox.SelectedIndex = 0;
            }
            LoadSelectedButtonIntoEditor();
        }

        private void LoadSelectedButtonIntoEditor()
        {
            SuppressBtnEdit = true;
            try
            {
                int idx = ButtonsListBox.SelectedIndex;
                bool has = idx >= 0 && idx < WorkingButtons.Count;
                BtnEnabledCheck.Enabled = has;
                BtnReplace.Enabled = has;
                BtnLabelBox.Enabled = has;
                BtnMonitorCombo.Enabled = has;
                BtnIconBox.Enabled = has;
                BtnColorPick.Enabled = has;
                BtnColorClear.Enabled = has;
                BtnColorSwatch.Enabled = has;
                BtnCollapsedOnlyCheck.Enabled = has;
                BtnMoveUp.Enabled = has && idx > 0;
                BtnMoveDown.Enabled = has && idx < WorkingButtons.Count - 1;

                if (!has)
                {
                    BtnKindCombo.Enabled = false;
                    BtnTargetBox.Enabled = false;
                    BtnTargetBox.Visible = true;
                    BtnTargetBox.Size = new Size(200, 23);
                    BtnBrowse.Enabled = false;
                    BtnBrowse.Visible = true;
                    BtnConfigureFree.Visible = false;
                    BtnTargetLbl.Text = "Destino (.exe o URL):";
                    BtnDelete.Enabled = false;
                    BtnLabelBox.Text = "";
                    BtnTargetBox.Text = "";
                    BtnIconBox.Text = "";
                    BtnCollapsedOnlyCheck.Checked = false;
                    UpdateColorSwatchPreview();
                    return;
                }

                AppConfig.CustomButtonConfig b = WorkingButtons[idx];
                string kind = (b.Kind ?? "builtin").ToLowerInvariant();
                bool isBuiltin = (kind == "builtin");
                bool isFree = (kind == "free");
                bool isMacro = (kind == "macro");

                BtnEnabledCheck.Checked = b.Enabled;
                BtnCollapsedOnlyCheck.Checked = b.CollapsedOnly;
                BtnLabelBox.Text = b.Label ?? "";
                BtnTargetBox.Text = b.Target ?? "";
                BtnIconBox.Text = b.Icon ?? "";

                if (isMacro) BtnKindCombo.SelectedIndex = 4;
                else if (isFree) BtnKindCombo.SelectedIndex = 3;
                else if (kind == "url") BtnKindCombo.SelectedIndex = 2;
                else if (kind == "app") BtnKindCombo.SelectedIndex = 1;
                else BtnKindCombo.SelectedIndex = 0;

                if (string.Equals(b.Monitor, "primary", StringComparison.OrdinalIgnoreCase)) BtnMonitorCombo.SelectedIndex = 1;
                else if (string.Equals(b.Monitor, "secondary", StringComparison.OrdinalIgnoreCase)) BtnMonitorCombo.SelectedIndex = 2;
                else BtnMonitorCombo.SelectedIndex = 0;

                UpdateSlotEditorMode(isBuiltin, isFree, isMacro);
                BtnDelete.Enabled = has;
                UpdateColorSwatchPreview();
            }
            finally
            {
                SuppressBtnEdit = false;
            }
        }

        private void UpdateSlotEditorMode(bool isBuiltin, bool isFree, bool isMacro)
        {
            BtnKindCombo.Enabled = (ButtonsListBox != null && ButtonsListBox.SelectedIndex >= 0 && ButtonsListBox.SelectedIndex < WorkingButtons.Count);
            if (isFree)
            {
                BtnTargetLbl.Text = "Espacio libre (reemplazar aquí):";
                BtnTargetBox.Visible = false;
                BtnTargetBox.Enabled = false;
                BtnBrowse.Visible = false;
                BtnBrowse.Enabled = false;
                BtnConfigureFree.Visible = true;
                BtnConfigureFree.Enabled = true;
            }
            else if (isMacro)
            {
                BtnTargetLbl.Text = "Atajo (ej. CTRL+ALT+F10, WIN+G):";
                BtnConfigureFree.Visible = false;
                BtnBrowse.Visible = false;
                BtnBrowse.Enabled = false;
                BtnTargetBox.Visible = true;
                BtnTargetBox.Enabled = true;
                BtnTargetBox.Size = new Size(238, 23);
            }
            else
            {
                BtnTargetLbl.Text = "Destino (.exe o URL):";
                BtnConfigureFree.Visible = false;
                BtnTargetBox.Visible = true;
                BtnTargetBox.Size = new Size(200, 23);
                BtnBrowse.Visible = true;
                BtnTargetBox.Enabled = !isBuiltin;
                BtnBrowse.Enabled = !isBuiltin;
            }
        }

        private void UpdateColorSwatchPreview()
        {
            if (BtnColorSwatch == null) return;
            int idx = (ButtonsListBox != null) ? ButtonsListBox.SelectedIndex : -1;
            if (idx >= 0 && idx < WorkingButtons.Count && !string.IsNullOrEmpty(WorkingButtons[idx].Color))
            {
                BtnColorSwatch.BackColor = UiPalette.TryParseHexColor(WorkingButtons[idx].Color, Palette.Card);
            }
            else
            {
                BtnColorSwatch.BackColor = Palette.Card;
            }
        }

        private void PickButtonColor()
        {
            int idx = ButtonsListBox.SelectedIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;

            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                cd.Color = UiPalette.TryParseHexColor(WorkingButtons[idx].Color, Palette.Accent);
                if (cd.ShowDialog(this) == DialogResult.OK)
                {
                    WorkingButtons[idx].Color = UiPalette.ToHex(cd.Color);
                    UpdateColorSwatchPreview();
                    ButtonsListBox.Invalidate();
                    UpdateDeckCountText("Color sin guardar");
                }
            }
        }

        private void ClearButtonColor()
        {
            int idx = ButtonsListBox.SelectedIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            WorkingButtons[idx].Color = "";
            UpdateColorSwatchPreview();
            ButtonsListBox.Invalidate();
            UpdateDeckCountText("Color quitado (sin guardar)");
        }

        private void ApplyEditorToSelected()
        {
            if (SuppressBtnEdit) return;
            int idx = ButtonsListBox.SelectedIndex;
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
                try
                {
                    BtnKindCombo.SelectedIndex = prevIdx;
                }
                finally
                {
                    SuppressBtnEdit = false;
                }
                DeckFeedbackLbl.Text = "Usá 'Cambiar...' para elegir un botón integrado";
                return;
            }

            b.Enabled = BtnEnabledCheck.Checked;
            b.CollapsedOnly = BtnCollapsedOnlyCheck.Checked;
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
                finally
                {
                    SuppressBtnEdit = false;
                }
            }

            int mIdx = BtnMonitorCombo.SelectedIndex;
            b.Monitor = (mIdx == 1) ? "primary" : ((mIdx == 2) ? "secondary" : "auto");
            ButtonsListBox.Invalidate();
            UpdateDeckCountText("Sin guardar");
        }

        private void ReplaceSelectedButton()
        {
            int idx = ButtonsListBox.SelectedIndex;
            if (idx < 0 || idx >= WorkingButtons.Count) return;
            ApplyPresetDialogResult(idx);
        }

        private void MoveSelectedButton(int delta)
        {
            int idx = ButtonsListBox.SelectedIndex;
            int target = idx + delta;
            if (idx < 0 || target < 0 || target >= WorkingButtons.Count) return;

            AppConfig.CustomButtonConfig tmp = WorkingButtons[idx];
            WorkingButtons[idx] = WorkingButtons[target];
            WorkingButtons[target] = tmp;
            RefreshButtonsList(target);
            UpdateDeckCountText("Orden sin guardar");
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
                dlg.Text = isReplace ? "Cambiar botón por..." : "Agregar botón a la Botonera";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.CreateMacro)
                {
                    string id = "macro_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(id, "Macro", "macro", "CTRL+ALT+F10", true, "macro", "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    int targetIdx;
                    if (isReplace)
                    {
                        WorkingButtons[replaceIdx] = b;
                        targetIdx = replaceIdx;
                    }
                    else
                    {
                        WorkingButtons.Add(b);
                        targetIdx = WorkingButtons.Count - 1;
                    }
                    RefreshButtonsList(targetIdx);
                    UpdateDeckCountText(isReplace ? "Macro lista (sin guardar)" : "Macro creada (sin guardar)");
                    BtnTargetBox.Focus();
                    BtnTargetBox.SelectAll();
                    return;
                }

                if (dlg.CreateFromScratch)
                {
                    string id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(id, "Nuevo acceso", "app", "", true, "", "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    int targetIdx;
                    if (isReplace)
                    {
                        WorkingButtons[replaceIdx] = b;
                        targetIdx = replaceIdx;
                    }
                    else
                    {
                        WorkingButtons.Add(b);
                        targetIdx = WorkingButtons.Count - 1;
                    }
                    RefreshButtonsList(targetIdx);
                    UpdateDeckCountText(isReplace ? "Completá ruta/URL (sin guardar)" : "Acceso creado (sin guardar)");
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
                    int targetIdx;
                    if (isReplace)
                    {
                        WorkingButtons[replaceIdx] = b;
                        targetIdx = replaceIdx;
                    }
                    else
                    {
                        WorkingButtons.Add(b);
                        targetIdx = WorkingButtons.Count - 1;
                    }
                    RefreshButtonsList(targetIdx);
                    UpdateDeckCountText(isReplace ? "Espacio libre (sin guardar)" : "Libre agregado (sin guardar)");
                    return;
                }

                if (string.Equals(preset.Kind, "builtin", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 0; i < WorkingButtons.Count; i++)
                    {
                        if ((!isReplace || i != replaceIdx) && string.Equals(WorkingButtons[i].Id, preset.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            WorkingButtons[i].Enabled = true;
                            RefreshButtonsList(i);
                            UpdateDeckCountText("'" + preset.Label + "' ya estaba (habilitado)");
                            return;
                        }
                    }
                    AppConfig.CustomButtonConfig b = new AppConfig.CustomButtonConfig(
                        preset.Id, preset.Label, "builtin", "", true, preset.Icon, "auto", "");
                    b.CollapsedOnly = keepCollapsedOnly;
                    int targetIdx;
                    if (isReplace)
                    {
                        WorkingButtons[replaceIdx] = b;
                        targetIdx = replaceIdx;
                    }
                    else
                    {
                        WorkingButtons.Add(b);
                        targetIdx = WorkingButtons.Count - 1;
                    }
                    RefreshButtonsList(targetIdx);
                    UpdateDeckCountText(isReplace ? "Reemplazado (sin guardar)" : "Agregado (sin guardar)");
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
                    int targetIdx;
                    if (isReplace)
                    {
                        WorkingButtons[replaceIdx] = b;
                        targetIdx = replaceIdx;
                    }
                    else
                    {
                        WorkingButtons.Add(b);
                        targetIdx = WorkingButtons.Count - 1;
                    }
                    RefreshButtonsList(targetIdx);
                    UpdateDeckCountText(isReplace ? "Reemplazado (sin guardar)" : "Agregado (sin guardar)");
                }
            }
        }

        private void DeleteSelectedButton()
        {
            int idx = ButtonsListBox.SelectedIndex;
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
            RefreshButtonsList(Math.Max(0, idx - 1));
            UpdateDeckCountText("Eliminado (sin guardar)");
        }

        private void BrowseButtonTarget()
        {
            int idx = ButtonsListBox.SelectedIndex;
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
                    }
                    finally
                    {
                        SuppressBtnEdit = false;
                    }
                    ButtonsListBox.Invalidate();
                    UpdateDeckCountText("Ejecutable sin guardar");
                }
            }
        }

        private void RestoreDefaultButtons()
        {
            DialogResult res = MessageBox.Show(
                this,
                "¿Restaurar los 18 botones predeterminados (12 normales + 6 al contraer)? Se quitarán los botones personalizados.",
                "Restaurar botonera",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );
            if (res != DialogResult.Yes) return;
            AppConfig.ResetDefaultButtons();
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            LoadButtonsFromConfig();
            UpdateDeckCountText("Predeterminados guardados");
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

        private void SaveButtonsToConfig()
        {
            if (WorkingButtons.Count == 0)
            {
                DeckFeedbackLbl.Text = "Debe haber al menos 1 botón en la botonera";
                return;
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
                        ButtonsListBox.SelectedIndex = i;
                        DeckFeedbackLbl.Text = "Falta destino en '" + label + "'";
                        MessageBox.Show(
                            this,
                            "El botón '" + label + "' (tipo " + kind + ") no tiene destino/atajo configurado. Completalo antes de guardar.",
                            "Destino vacío",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning
                        );
                        BtnTargetBox.Focus();
                        return;
                    }
                    if (kind == "url" && !HasSupportedUrlScheme(target))
                    {
                        target = "https://" + target;
                    }
                    b.Target = target;
                }
            }
            int selIdx = ButtonsListBox.SelectedIndex;
            if (selIdx >= 0 && selIdx < WorkingButtons.Count)
            {
                LoadSelectedButtonIntoEditor();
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
                Program.InvalidateStatsCache();
                UpdateDeckCountText("Guardado");
                ButtonsListBox.Invalidate();
            }
            else
            {
                DeckFeedbackLbl.Text = "Error al guardar la botonera en disco";
            }
        }

        private static string GetStremioAudioDeviceLabel()
        {
            return string.IsNullOrEmpty(AppConfig.StremioAudioDevice) ? "Altavoces 2.1" : AppConfig.StremioAudioDevice;
        }

        private void LoadRulesFromConfig()
        {
            SuppressRuleEvents = true;
            try
            {
                RuleStremioAudioCheck.Text = "Stremio: cambiar audio a " + GetStremioAudioDeviceLabel() + " al abrir y restaurar al cerrar";
                RuleStremioAudioCheck.Checked = AppConfig.StremioAutoAudio;
                RuleStremioMon2Check.Checked = AppConfig.StremioMonitor2Fullscreen;
                RuleSwgohEaCheck.Checked = AppConfig.SwgohHideEaApp;
                RuleStremioAudioRemoveBtn.Enabled = AppConfig.StremioAutoAudio;
                RuleStremioMon2RemoveBtn.Enabled = AppConfig.StremioMonitor2Fullscreen;
                RuleSwgohEaRemoveBtn.Enabled = AppConfig.SwgohHideEaApp;
            }
            finally
            {
                SuppressRuleEvents = false;
            }
        }

        private void SaveRules(string msg)
        {
            AppConfig.Save(Program.BaseDir);
            Program.InvalidateStatsCache();
            LoadRulesFromConfig();
            RulesFeedbackLbl.Text = msg;
        }

        // ==================== SUB-TAB 3: ALERTAS HW ====================
        private void BuildSubHwAlerts(Panel panel)
        {
            CardPanel hwCard = MakeCard(panel, 12, 6, 568, 228, "ALERTAS DE HARDWARE EN EL CELULAR", false);
            MakeMutedLabel(
                hwCard,
                "Muestra un aviso visual con vibración en el celular cuando se supera algún límite (máximo 1 alerta cada 5 min por sensor).",
                14, 30, 540, 32
            );

            HwAlertsEnabledCheck = MakeCheck(hwCard, "Activar alertas de hardware en el celular", 14, 66, 360);
            HwAlertsEnabledCheck.Font = NavBoldFont;
            HwAlertsEnabledCheck.CheckedChanged += delegate { SyncHwAlertsEnabledState(); };

            MakeBodyLabel(hwCard, "CPU Temperatura máxima (°C):", 14, 104);
            CpuTempInput = new NumericUpDown();
            CpuTempInput.Minimum = 50;
            CpuTempInput.Maximum = 110;
            CpuTempInput.BorderStyle = BorderStyle.FixedSingle;
            CpuTempInput.Location = new Point(226, 101);
            CpuTempInput.Size = new Size(80, 24);
            hwCard.Controls.Add(CpuTempInput);
            InputControls.Add(CpuTempInput);

            MakeBodyLabel(hwCard, "GPU Temperatura máxima (°C):", 14, 136);
            GpuTempInput = new NumericUpDown();
            GpuTempInput.Minimum = 50;
            GpuTempInput.Maximum = 110;
            GpuTempInput.BorderStyle = BorderStyle.FixedSingle;
            GpuTempInput.Location = new Point(226, 133);
            GpuTempInput.Size = new Size(80, 24);
            hwCard.Controls.Add(GpuTempInput);
            InputControls.Add(GpuTempInput);

            MakeBodyLabel(hwCard, "Disco espacio libre mínimo (GB):", 14, 168);
            DiskLowInput = new NumericUpDown();
            DiskLowInput.Minimum = 1;
            DiskLowInput.Maximum = 500;
            DiskLowInput.BorderStyle = BorderStyle.FixedSingle;
            DiskLowInput.Location = new Point(226, 165);
            DiskLowInput.Size = new Size(80, 24);
            hwCard.Controls.Add(DiskLowInput);
            InputControls.Add(DiskLowInput);

            SaveHwAlertsBtn = MakeButton(hwCard, "Guardar alertas HW", 362, 161, 190, 32, "primary");
            SaveHwAlertsBtn.Click += delegate
            {
                AppConfig.HwAlertsEnabled = HwAlertsEnabledCheck.Checked;
                AppConfig.CpuTempAlertC = (int)CpuTempInput.Value;
                AppConfig.GpuTempAlertC = (int)GpuTempInput.Value;
                AppConfig.DiskLowAlertGB = (int)DiskLowInput.Value;
                AppConfig.Save(Program.BaseDir);
                Program.InvalidateStatsCache();
                HwAlertsFeedbackLbl.Text = AppConfig.HwAlertsEnabled
                    ? ("Guardado: CPU " + AppConfig.CpuTempAlertC + "°C · GPU " + AppConfig.GpuTempAlertC + "°C · Disco " + AppConfig.DiskLowAlertGB + " GB")
                    : "Guardado: Alertas de hardware desactivadas.";
            };

            HwAlertsFeedbackLbl = MakeMutedLabel(hwCard, "", 14, 201, 540, 18);

            CardPanel tipsCard = MakeCard(panel, 12, 246, 568, 96, "VALORES RECOMENDADOS", false);
            MakeMutedLabel(
                tipsCard,
                "• CPU / GPU Temperatura: 80–85 °C para detectar refrigeración exigida antes de thermal throttling.\n" +
                "• Disco espacio bajo: 15–20 GB para evitar lentitud en Windows y fallos de actualizaciones.\n" +
                "• Las alertas se silencian por 5 minutos por sensor luego de mostrarse.",
                14, 30, 540, 54
            );
        }

        private void SyncHwAlertsEnabledState()
        {
            bool enabled = (HwAlertsEnabledCheck != null && HwAlertsEnabledCheck.Checked);
            if (CpuTempInput != null) CpuTempInput.Enabled = enabled;
            if (GpuTempInput != null) GpuTempInput.Enabled = enabled;
            if (DiskLowInput != null) DiskLowInput.Enabled = enabled;
        }

        private void LoadHwAlertsUi()
        {
            if (HwAlertsEnabledCheck == null) return;
            HwAlertsEnabledCheck.Checked = AppConfig.HwAlertsEnabled;
            CpuTempInput.Value = Math.Max(50, Math.Min(110, AppConfig.CpuTempAlertC));
            GpuTempInput.Value = Math.Max(50, Math.Min(110, AppConfig.GpuTempAlertC));
            DiskLowInput.Value = Math.Max(1, Math.Min(500, AppConfig.DiskLowAlertGB));
            SyncHwAlertsEnabledState();
            HwAlertsFeedbackLbl.Text = AppConfig.HwAlertsEnabled
                ? ("Activas: CPU " + AppConfig.CpuTempAlertC + "°C · GPU " + AppConfig.GpuTempAlertC + "°C · Disco " + AppConfig.DiskLowAlertGB + " GB")
                : "Alertas de hardware desactivadas.";
        }
    }
}
