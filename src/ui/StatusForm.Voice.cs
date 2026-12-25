using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== TAB 5: COMANDOS DE VOZ ====================
    partial class StatusForm : Form
    {
        private class VoiceCommandRow
        {
            public Label ActionLbl;
            public Label ExamplesLbl;
            public string ActionText;
            public string ExamplesText;
        }

        private class VoiceCategoryBlock
        {
            public CardPanel Container;
            public Panel AccentBar;
            public Label TitleLbl;
            public CardPanel BadgeCard;
            public Label BadgeLbl;
            public Panel HeaderDiv;
            public List<VoiceCommandRow> Rows;
            public string Title;
            public string BadgeText;
            public bool WorksOffline;
            public bool IsWarnBadge;
        }

        private bool VoiceDirty = false;
        private bool SuppressVoiceEvents = false;

        private Panel VoiceRootTab;
        private Panel VoiceColumn;
        private Label VoicePageTitleLbl;
        private Label VoicePageSubLbl;
        private CardPanel VoiceDirtyBar;
        private Label VoiceDirtyLbl;
        private FlatButton VoiceDiscardBtn;
        private FlatButton VoiceSaveBtn;
        private Panel VoicePageDivider;

        // Card 1: Activación en el celular
        private CardPanel VoiceTriggersCard;
        private Label VoiceTriggersHeadingLbl;
        private Label VoiceFeedbackLbl;
        private FlatToggle VoiceProxToggle;
        private Label VoiceProxDescLbl;
        private Panel VoiceTriggersDiv;
        private FlatToggle VoiceDoubleTapToggle;
        private Label VoiceDoubleTapDescLbl;

        // Card 2: Guía completa de comandos de voz
        private CardPanel VoiceGuideCard;
        private Label VoiceGuideHeadingLbl;
        private Label VoiceGuideSubLbl;
        private List<VoiceCategoryBlock> VoiceCategories = new List<VoiceCategoryBlock>();
        private Label VoiceTipLbl;
        private Panel VoiceBottomSpacer;

        private void BuildVoiceTab(Panel panel)
        {
            VoiceRootTab = panel;
            VoiceRootTab.AutoScroll = true;
            VoiceRootTab.BackColor = Palette.Bg;
            VoiceRootTab.Padding = new Padding(0);
            VoiceCategories.Clear();

            VoiceColumn = new Panel();
            VoiceColumn.Location = new Point(0, 0);
            VoiceColumn.Size = new Size(840, 1200);
            VoiceColumn.BackColor = Palette.Bg;
            VoiceRootTab.Controls.Add(VoiceColumn);

            // --- Page Header ---
            VoicePageTitleLbl = new Label();
            VoicePageTitleLbl.Text = "Comandos de Voz";
            VoicePageTitleLbl.Font = DisplayFont;
            VoicePageTitleLbl.ForeColor = Palette.Text;
            VoicePageTitleLbl.BackColor = Palette.Bg;
            VoicePageTitleLbl.Location = new Point(28, 18);
            VoicePageTitleLbl.AutoSize = true;
            VoiceColumn.Controls.Add(VoicePageTitleLbl);

            VoicePageSubLbl = new Label();
            VoicePageSubLbl.Text = "Activación rápida en el celular (es-AR) · IR, Clima y Fútbol funcionan incluso con la PC apagada.";
            VoicePageSubLbl.Font = BodyFont;
            VoicePageSubLbl.ForeColor = Palette.Muted;
            VoicePageSubLbl.BackColor = Palette.Bg;
            VoicePageSubLbl.AutoSize = false;
            VoiceColumn.Controls.Add(VoicePageSubLbl);

            BuildDirtyBar(
                VoiceColumn,
                out VoiceDirtyBar,
                out VoiceDirtyLbl,
                out VoiceDiscardBtn,
                out VoiceSaveBtn,
                delegate { DiscardVoiceChanges(); },
                delegate { SaveVoiceToConfig(); }
            );

            VoicePageDivider = new Panel();
            VoicePageDivider.Height = 1;
            VoicePageDivider.BackColor = Palette.Border;
            VoiceColumn.Controls.Add(VoicePageDivider);

            // --- Card 1: Activación en el celular ---
            VoiceTriggersCard = new CardPanel();
            VoiceTriggersCard.CornerRadius = Palette.CardRadius;
            VoiceTriggersCard.BorderThickness = 1;
            VoiceTriggersCard.BackColor = Palette.Card;
            VoiceTriggersCard.FillColor = Palette.Card;
            VoiceTriggersCard.BorderColor = Palette.Border;
            VoiceColumn.Controls.Add(VoiceTriggersCard);

            VoiceTriggersHeadingLbl = new Label();
            VoiceTriggersHeadingLbl.Text = "Activación en el celular";
            VoiceTriggersHeadingLbl.Font = TitleFont;
            VoiceTriggersHeadingLbl.ForeColor = Palette.Text;
            VoiceTriggersHeadingLbl.BackColor = Palette.Card;
            VoiceTriggersHeadingLbl.AutoSize = true;
            VoiceTriggersCard.Controls.Add(VoiceTriggersHeadingLbl);

            VoiceFeedbackLbl = new Label();
            VoiceFeedbackLbl.Text = "";
            VoiceFeedbackLbl.Font = MetaFont;
            VoiceFeedbackLbl.ForeColor = Palette.Muted;
            VoiceFeedbackLbl.BackColor = Palette.Card;
            VoiceFeedbackLbl.TextAlign = ContentAlignment.MiddleRight;
            VoiceFeedbackLbl.AutoSize = false;
            VoiceTriggersCard.Controls.Add(VoiceFeedbackLbl);

            VoiceProxToggle = new FlatToggle();
            VoiceProxToggle.LabelText = "Sensor de proximidad";
            VoiceProxToggle.Font = BodyBoldFont;
            VoiceProxToggle.ApplyPalette(Palette);
            VoiceProxToggle.CheckedChanged += delegate
            {
                if (SuppressVoiceEvents) return;
                SetVoiceDirty(true);
            };
            VoiceTriggersCard.Controls.Add(VoiceProxToggle);

            VoiceProxDescLbl = new Label();
            VoiceProxDescLbl.Text = "Pasá la mano cerca del celular (< 0.9 s) para activar el micrófono sin tocar la pantalla.";
            VoiceProxDescLbl.Font = MetaFont;
            VoiceProxDescLbl.ForeColor = Palette.Muted;
            VoiceProxDescLbl.BackColor = Palette.Card;
            VoiceProxDescLbl.AutoSize = false;
            VoiceTriggersCard.Controls.Add(VoiceProxDescLbl);

            VoiceTriggersDiv = new Panel();
            VoiceTriggersDiv.Height = 1;
            VoiceTriggersDiv.BackColor = Palette.Border;
            VoiceTriggersCard.Controls.Add(VoiceTriggersDiv);

            VoiceDoubleTapToggle = new FlatToggle();
            VoiceDoubleTapToggle.LabelText = "Doble toque en barras de sección";
            VoiceDoubleTapToggle.Font = BodyBoldFont;
            VoiceDoubleTapToggle.ApplyPalette(Palette);
            VoiceDoubleTapToggle.CheckedChanged += delegate
            {
                if (SuppressVoiceEvents) return;
                SetVoiceDirty(true);
            };
            VoiceTriggersCard.Controls.Add(VoiceDoubleTapToggle);

            VoiceDoubleTapDescLbl = new Label();
            VoiceDoubleTapDescLbl.Text = "Tocá dos veces encabezados como Rendimiento, GPU, CPU, Accesos Rápidos o Clima para activar la voz.";
            VoiceDoubleTapDescLbl.Font = MetaFont;
            VoiceDoubleTapDescLbl.ForeColor = Palette.Muted;
            VoiceDoubleTapDescLbl.BackColor = Palette.Card;
            VoiceDoubleTapDescLbl.AutoSize = false;
            VoiceTriggersCard.Controls.Add(VoiceDoubleTapDescLbl);

            // --- Card 2: Guía completa de comandos de voz ---
            VoiceGuideCard = new CardPanel();
            VoiceGuideCard.CornerRadius = Palette.CardRadius;
            VoiceGuideCard.BorderThickness = 1;
            VoiceGuideCard.BackColor = Palette.Card;
            VoiceGuideCard.FillColor = Palette.Card;
            VoiceGuideCard.BorderColor = Palette.Border;
            VoiceColumn.Controls.Add(VoiceGuideCard);

            VoiceGuideHeadingLbl = new Label();
            VoiceGuideHeadingLbl.Text = "Guía de comandos de voz";
            VoiceGuideHeadingLbl.Font = TitleFont;
            VoiceGuideHeadingLbl.ForeColor = Palette.Text;
            VoiceGuideHeadingLbl.BackColor = Palette.Card;
            VoiceGuideHeadingLbl.AutoSize = true;
            VoiceGuideCard.Controls.Add(VoiceGuideHeadingLbl);

            VoiceGuideSubLbl = new Label();
            VoiceGuideSubLbl.Text = "Activá el micrófono desde el celular y hablá en español argentino (es-AR).";
            VoiceGuideSubLbl.Font = MetaFont;
            VoiceGuideSubLbl.ForeColor = Palette.Muted;
            VoiceGuideSubLbl.BackColor = Palette.Card;
            VoiceGuideSubLbl.AutoSize = false;
            VoiceGuideCard.Controls.Add(VoiceGuideSubLbl);

            AddVoiceCategory(
                "1. Aire Acondicionado",
                "IR · Funciona sin PC",
                true,
                false,
                new string[] {
                    "Encender / Apagar",
                    "Temperatura",
                    "Modos y ventilador",
                    "Extras",
                    "Temporizador"
                },
                new string[] {
                    "\"Prendé el aire\"  ·  \"Apagá el aire\"",
                    "\"Poné el aire en 24\"  ·  \"Prendé el aire en 23 frío\"  ·  \"Subí / bajá el aire\"",
                    "\"Aire en frío / calor / seco / ventilador / auto\"  ·  \"Ventilador bajo / medio / alto\"",
                    "\"Aire turbo\"  ·  \"Aire swing\"  ·  \"Aire luz\"  ·  \"Aire modo sueño\"  ·  \"Aire en 24 turbo\"",
                    "\"Apagá el aire en 30 minutos\"  ·  \"En 2 horas\"  ·  \"Cancelá el temporizador del aire\""
                }
            );

            AddVoiceCategory(
                "2. Televisión Philips",
                "IR · Funciona sin PC",
                true,
                false,
                new string[] {
                    "Encender / Apagar",
                    "Volumen",
                    "Canales y fuente",
                    "Navegación"
                },
                new string[] {
                    "\"Prendé la tele\"  ·  \"Apagá la tele\"",
                    "\"Subí / bajá el volumen de la tele\"  ·  \"Silenciá la tele\"",
                    "\"Canal siguiente / anterior\"  ·  \"Cambiá a HDMI / fuente\"",
                    "\"Menú / inicio tele\"  ·  \"Info tele\"  ·  \"Atrás tele\"  ·  \"Opciones tele\""
                }
            );

            AddVoiceCategory(
                "3. Apps, Juegos y Botonera",
                "Requiere PC",
                false,
                false,
                new string[] {
                    "Abrir (enfoca si abierta)",
                    "Cerrar app",
                    "Juegos",
                    "Utilidades"
                },
                new string[] {
                    "\"Abrí Stremio\"  ·  \"Abrí Discord\"  ·  \"Abrí YouTube Music\"  ·  \"Abrí WhatsApp\"  ·  \"Abrí [botón]\"",
                    "\"Cerrá Stremio\"  ·  \"Cerrá Discord\"  ·  \"Cerrá YouTube Music\"  ·  \"Cerrá [app o botón]\"",
                    "\"Abrí juegos\"  ·  \"Abrí [nombre del juego]\"",
                    "\"Captura de pantalla\"  ·  \"Recorte\"  ·  \"Portapapeles\"  ·  \"Escritorio\""
                }
            );

            AddVoiceCategory(
                "4. Búsquedas Web (Chrome · Monitor 2)",
                "Requiere PC",
                false,
                false,
                new string[] {
                    "Google",
                    "YouTube",
                    "Gemini (extensión)"
                },
                new string[] {
                    "\"Buscá en Google [consulta]\"  ·  \"Googleá [consulta]\"  ·  \"Buscá [consulta]\"",
                    "\"Buscá en YouTube [consulta]\"  ·  \"Poné en YouTube [consulta]\"",
                    "\"Buscá en Gemini [consulta]\"  ·  \"Preguntale a Gemini [consulta]\""
                }
            );

            AddVoiceCategory(
                "5. Audio, Música y Discord",
                "Requiere PC",
                false,
                false,
                new string[] {
                    "Volumen PC",
                    "Música",
                    "Micrófono y Discord"
                },
                new string[] {
                    "\"Subí / bajá el volumen\"  ·  \"Volumen al 40\"  ·  \"Silenciá la PC\"  ·  \"Cambiá la salida de audio\"",
                    "\"Pausá / reproducí la música\"  ·  \"Siguiente canción\"  ·  \"Canción anterior\"",
                    "\"Muteá / desmuteá el micrófono\"  ·  \"Ensordecer Discord\"  ·  \"Salí de voz\"  ·  \"Abrí Discord hub\""
                }
            );

            AddVoiceCategory(
                "6. Fútbol, Clima y Pantallas",
                "Funciona sin PC",
                true,
                false,
                new string[] {
                    "Fútbol",
                    "Clima",
                    "Pantallas"
                },
                new string[] {
                    "\"Ver partido de Boca\"  ·  \"Cómo va River\"  ·  \"Modo estadio [equipo]\"",
                    "\"Mostrá el clima\"  ·  \"Pronóstico\"",
                    "\"Andá a rendimiento\"  ·  \"Andá a botonera\"  ·  \"Andá a clima / fútbol\"  ·  \"Andá a modo cine\""
                }
            );

            AddVoiceCategory(
                "7. Celular y Energía PC",
                "Confirmación 5 s",
                false,
                true,
                new string[] {
                    "Celular (sin PC)",
                    "Bloquear PC",
                    "Energía (5 s cancelar)"
                },
                new string[] {
                    "\"Prendé / apagá la linterna\"  ·  \"Apagá la pantalla del celular\"  ·  \"Modo noche\"  ·  \"Subí / bajá el brillo\"",
                    "\"Bloqueá la PC\"",
                    "\"Suspendé la PC\"  ·  \"Reiniciá la PC\"  ·  \"Apagá la PC\""
                }
            );

            VoiceTipLbl = new Label();
            VoiceTipLbl.Text = "Tip: los botones personalizados de Botonera se reconocen automáticamente diciendo \"Abrí <nombre>\" o \"Cerrá <nombre>\". Decir \"Abrí\" nunca cierra una app que ya esté abierta.";
            VoiceTipLbl.Font = MetaFont;
            VoiceTipLbl.ForeColor = Palette.Muted;
            VoiceTipLbl.BackColor = Palette.Card;
            VoiceTipLbl.AutoSize = false;
            VoiceGuideCard.Controls.Add(VoiceTipLbl);

            VoiceBottomSpacer = new Panel();
            VoiceBottomSpacer.BackColor = Palette.Bg;
            VoiceColumn.Controls.Add(VoiceBottomSpacer);

            VoiceRootTab.Resize += delegate { LayoutVoiceView(); };
            LayoutVoiceView();
        }

        private void AddVoiceCategory(
            string title,
            string badgeText,
            bool worksOffline,
            bool isWarnBadge,
            string[] actions,
            string[] examples)
        {
            VoiceCategoryBlock block = new VoiceCategoryBlock();
            block.Title = title;
            block.BadgeText = badgeText;
            block.WorksOffline = worksOffline;
            block.IsWarnBadge = isWarnBadge;
            block.Rows = new List<VoiceCommandRow>();

            Color badgeBg = worksOffline ? Palette.OkBg : (isWarnBadge ? Palette.WarnBg : Palette.Card);
            Color badgeBorder = worksOffline ? Palette.Ok : (isWarnBadge ? Palette.Warn : Palette.BorderStrong);
            Color badgeFg = worksOffline ? Palette.Ok : (isWarnBadge ? Palette.Warn : Palette.TextSecondary);
            Color accentBarColor = worksOffline ? Palette.Ok : (isWarnBadge ? Palette.Warn : Palette.Accent);

            CardPanel box = new CardPanel();
            box.CornerRadius = Palette.ControlRadius;
            box.BorderThickness = 1;
            box.BackColor = Palette.Elevated;
            box.FillColor = Palette.Elevated;
            box.BorderColor = Palette.Border;
            VoiceGuideCard.Controls.Add(box);
            block.Container = box;

            Panel accentBar = new Panel();
            accentBar.BackColor = accentBarColor;
            box.Controls.Add(accentBar);
            block.AccentBar = accentBar;

            Label titleLbl = new Label();
            titleLbl.Text = title;
            titleLbl.Font = BodyBoldFont;
            titleLbl.ForeColor = Palette.Text;
            titleLbl.BackColor = Palette.Elevated;
            titleLbl.AutoSize = true;
            box.Controls.Add(titleLbl);
            block.TitleLbl = titleLbl;

            CardPanel badgeCard = new CardPanel();
            badgeCard.CornerRadius = Palette.ControlRadius;
            badgeCard.BorderThickness = 1;
            badgeCard.BackColor = badgeBg;
            badgeCard.FillColor = badgeBg;
            badgeCard.BorderColor = badgeBorder;
            box.Controls.Add(badgeCard);
            block.BadgeCard = badgeCard;

            // Real child Label inside CardPanel (CardPanel.OnPaint skips base.OnPaint)
            Label badgeLbl = new Label();
            badgeLbl.Text = badgeText;
            badgeLbl.Font = MetaBoldFont;
            badgeLbl.ForeColor = badgeFg;
            badgeLbl.BackColor = badgeBg;
            badgeLbl.TextAlign = ContentAlignment.MiddleCenter;
            badgeLbl.AutoSize = false;
            badgeCard.Controls.Add(badgeLbl);
            block.BadgeLbl = badgeLbl;

            Panel headerDiv = new Panel();
            headerDiv.Height = 1;
            headerDiv.BackColor = Palette.Border;
            box.Controls.Add(headerDiv);
            block.HeaderDiv = headerDiv;

            int count = Math.Min(actions.Length, examples.Length);
            for (int i = 0; i < count; i++)
            {
                VoiceCommandRow row = new VoiceCommandRow();
                row.ActionText = actions[i];
                row.ExamplesText = examples[i];

                Label actLbl = new Label();
                actLbl.Text = row.ActionText;
                actLbl.Font = MetaBoldFont;
                actLbl.ForeColor = Palette.Text;
                actLbl.BackColor = Palette.Elevated;
                actLbl.AutoSize = false;
                box.Controls.Add(actLbl);
                row.ActionLbl = actLbl;

                Label exLbl = new Label();
                exLbl.Text = row.ExamplesText;
                exLbl.Font = BodyFont;
                exLbl.ForeColor = Palette.TextSecondary;
                exLbl.BackColor = Palette.Elevated;
                exLbl.AutoSize = false;
                box.Controls.Add(exLbl);
                row.ExamplesLbl = exLbl;

                block.Rows.Add(row);
            }

            VoiceCategories.Add(block);
        }

        private void SetVoiceDirty(bool dirty)
        {
            VoiceDirty = dirty;
            if (VoiceDirtyBar != null)
            {
                VoiceDirtyBar.Visible = dirty;
            }
            if (VoiceFeedbackLbl != null && dirty)
            {
                VoiceFeedbackLbl.Text = "Tenés cambios sin guardar.";
            }
            LayoutVoiceView();
        }

        private void LoadVoiceUi()
        {
            if (VoiceProxToggle == null || VoiceDoubleTapToggle == null) return;
            SuppressVoiceEvents = true;
            try
            {
                VoiceProxToggle.SetCheckedSilent(AppConfig.VoiceProximityEnabled);
                VoiceDoubleTapToggle.SetCheckedSilent(AppConfig.VoiceDoubleTapEnabled);
                UpdateVoiceFeedbackSummary();
            }
            finally
            {
                SuppressVoiceEvents = false;
            }
            SetVoiceDirty(false);
        }

        private void UpdateVoiceFeedbackSummary()
        {
            if (VoiceFeedbackLbl == null) return;
            int active = 0;
            if (AppConfig.VoiceProximityEnabled) active++;
            if (AppConfig.VoiceDoubleTapEnabled) active++;
            if (active == 2) VoiceFeedbackLbl.Text = "Activos: Proximidad y doble toque";
            else if (AppConfig.VoiceProximityEnabled) VoiceFeedbackLbl.Text = "Activo: solo Proximidad";
            else if (AppConfig.VoiceDoubleTapEnabled) VoiceFeedbackLbl.Text = "Activo: solo doble toque";
            else VoiceFeedbackLbl.Text = "Activación por voz desactivada";
        }

        private void DiscardVoiceChanges()
        {
            LoadVoiceUi();
            if (VoiceFeedbackLbl != null)
            {
                VoiceFeedbackLbl.Text = "Cambios descartados.";
            }
        }

        private bool SaveVoiceToConfig()
        {
            if (VoiceProxToggle == null || VoiceDoubleTapToggle == null) return true;
            AppConfig.VoiceProximityEnabled = VoiceProxToggle.Checked;
            AppConfig.VoiceDoubleTapEnabled = VoiceDoubleTapToggle.Checked;
            AppConfig.Save(Program.BaseDir);
            AppConfig.InvalidateClientConfigCache();
            Program.InvalidateStatsCache();
            LoadVoiceUi();
            if (VoiceFeedbackLbl != null)
            {
                VoiceFeedbackLbl.Text = "Guardado · se sincroniza con el celular";
            }
            return true;
        }

        private void LayoutVoiceView()
        {
            if (VoiceRootTab == null || VoiceColumn == null || VoiceTriggersCard == null || VoiceGuideCard == null) return;

            int pad = 28;
            int availW = VoiceRootTab.ClientSize.Width;
            int contentW = Math.Max(600, Math.Min(820, availW - pad * 2));
            int colW = Math.Max(availW, pad * 2 + contentW);
            int innerW = contentW - 40;

            // Header
            VoicePageTitleLbl.Location = new Point(pad, 18);
            bool dirtyVisible = (VoiceDirtyBar != null && VoiceDirtyBar.Visible);
            if (VoiceDirtyBar != null)
            {
                VoiceDirtyBar.Location = new Point(pad + contentW - VoiceDirtyBar.Width, 20);
            }
            int subW = dirtyVisible ? Math.Max(200, contentW - VoiceDirtyBar.Width - 16) : contentW;
            int subH = MeasureWrappedHeight(VoicePageSubLbl.Text, BodyFont, subW);
            VoicePageSubLbl.SetBounds(pad, 48, subW, subH);

            int divY = Math.Max(74, 48 + subH + 10);
            VoicePageDivider.SetBounds(pad, divY, contentW, 1);

            // Card 1: Activación en el celular
            int triggersY = divY + 18;
            VoiceTriggersHeadingLbl.Location = new Point(20, 14);
            VoiceFeedbackLbl.SetBounds(Math.Max(240, contentW - 310), 17, 290, 18);

            VoiceProxToggle.SetBounds(20, 48, innerW, 26);
            int proxDescH = MeasureWrappedHeight(VoiceProxDescLbl.Text, MetaFont, Math.Max(180, innerW - 47));
            VoiceProxDescLbl.SetBounds(67, 75, Math.Max(180, innerW - 47), proxDescH);

            int tDivY = 75 + proxDescH + 12;
            VoiceTriggersDiv.SetBounds(20, tDivY, innerW, 1);

            int dtY = tDivY + 12;
            VoiceDoubleTapToggle.SetBounds(20, dtY, innerW, 26);
            int dtDescH = MeasureWrappedHeight(VoiceDoubleTapDescLbl.Text, MetaFont, Math.Max(180, innerW - 47));
            VoiceDoubleTapDescLbl.SetBounds(67, dtY + 27, Math.Max(180, innerW - 47), dtDescH);

            int triggersH = dtY + 27 + dtDescH + 18;
            VoiceTriggersCard.SetBounds(pad, triggersY, contentW, triggersH);

            // Card 2: Guía completa de comandos de voz
            int guideY = triggersY + triggersH + 16;
            VoiceGuideHeadingLbl.Location = new Point(20, 14);
            int guideSubH = MeasureWrappedHeight(VoiceGuideSubLbl.Text, MetaFont, innerW);
            VoiceGuideSubLbl.SetBounds(20, 40, innerW, guideSubH);

            int catY = 40 + guideSubH + 14;
            int actionColW = 160;
            int rowLeft = 18;
            int colGap = 14;
            int rightPad = 16;
            int examplesColW = Math.Max(180, innerW - rowLeft - actionColW - colGap - rightPad);

            for (int i = 0; i < VoiceCategories.Count; i++)
            {
                VoiceCategoryBlock block = VoiceCategories[i];
                Size badgeTextSize = TextRenderer.MeasureText(block.BadgeText, MetaBoldFont);
                int badgeW = Math.Max(92, Math.Min(178, badgeTextSize.Width + 20));
                int badgeH = 22;

                block.TitleLbl.Location = new Point(rowLeft, 11);
                block.BadgeCard.SetBounds(innerW - rightPad - badgeW, 9, badgeW, badgeH);
                block.BadgeLbl.SetBounds(4, 2, badgeW - 8, badgeH - 4);
                block.HeaderDiv.SetBounds(rowLeft, 38, innerW - rowLeft - rightPad, 1);

                int ry = 48;
                for (int r = 0; r < block.Rows.Count; r++)
                {
                    VoiceCommandRow row = block.Rows[r];
                    int actH = MeasureWrappedHeight(row.ActionText, MetaBoldFont, actionColW);
                    int exH = MeasureWrappedHeight(row.ExamplesText, BodyFont, examplesColW);
                    int rowH = Math.Max(20, Math.Max(actH, exH));

                    row.ActionLbl.SetBounds(rowLeft, ry + 1, actionColW, rowH);
                    row.ExamplesLbl.SetBounds(rowLeft + actionColW + colGap, ry, examplesColW, rowH);
                    ry += rowH + 8;
                }

                int boxH = ry + 6;
                block.AccentBar.SetBounds(1, 1, 3, boxH - 2);
                block.Container.SetBounds(20, catY, innerW, boxH);
                catY += boxH + 12;
            }

            int tipH = MeasureWrappedHeight(VoiceTipLbl.Text, MetaFont, innerW);
            VoiceTipLbl.SetBounds(20, catY + 2, innerW, tipH);

            int guideH = catY + 2 + tipH + 16;
            VoiceGuideCard.SetBounds(pad, guideY, contentW, guideH);

            int bottomY = guideY + guideH + 16;
            VoiceBottomSpacer.SetBounds(pad, bottomY, 10, 12);

            int totalH = bottomY + 20;
            if (VoiceColumn.Width != colW || VoiceColumn.Height != totalH)
            {
                VoiceColumn.Size = new Size(colW, totalH);
            }
        }

        private void ApplyVoiceTheme()
        {
            if (VoiceRootTab == null) return;
            VoiceRootTab.BackColor = Palette.Bg;
            if (VoiceColumn != null) VoiceColumn.BackColor = Palette.Bg;

            if (VoicePageTitleLbl != null)
            {
                VoicePageTitleLbl.ForeColor = Palette.Text;
                VoicePageTitleLbl.BackColor = Palette.Bg;
            }
            if (VoicePageSubLbl != null)
            {
                VoicePageSubLbl.ForeColor = Palette.Muted;
                VoicePageSubLbl.BackColor = Palette.Bg;
            }
            if (VoicePageDivider != null) VoicePageDivider.BackColor = Palette.Border;
            if (VoiceBottomSpacer != null) VoiceBottomSpacer.BackColor = Palette.Bg;

            if (VoiceDirtyBar != null)
            {
                VoiceDirtyBar.FillColor = Palette.WarnBg;
                VoiceDirtyBar.BackColor = Palette.WarnBg;
                VoiceDirtyBar.BorderColor = Palette.Warn;
                VoiceDirtyBar.CornerRadius = Palette.ControlRadius;
                if (VoiceDirtyLbl != null)
                {
                    VoiceDirtyLbl.ForeColor = Palette.Warn;
                    VoiceDirtyLbl.BackColor = Palette.WarnBg;
                }
                VoiceDirtyBar.Invalidate();
            }

            if (VoiceTriggersCard != null)
            {
                VoiceTriggersCard.BackColor = Palette.Card;
                VoiceTriggersCard.FillColor = Palette.Card;
                VoiceTriggersCard.BorderColor = Palette.Border;
                VoiceTriggersCard.CornerRadius = Palette.CardRadius;
                VoiceTriggersCard.Invalidate();
            }
            if (VoiceTriggersHeadingLbl != null)
            {
                VoiceTriggersHeadingLbl.ForeColor = Palette.Text;
                VoiceTriggersHeadingLbl.BackColor = Palette.Card;
            }
            if (VoiceFeedbackLbl != null)
            {
                VoiceFeedbackLbl.ForeColor = Palette.Muted;
                VoiceFeedbackLbl.BackColor = Palette.Card;
            }
            if (VoiceProxToggle != null) VoiceProxToggle.ApplyPalette(Palette);
            if (VoiceProxDescLbl != null)
            {
                VoiceProxDescLbl.ForeColor = Palette.Muted;
                VoiceProxDescLbl.BackColor = Palette.Card;
            }
            if (VoiceTriggersDiv != null) VoiceTriggersDiv.BackColor = Palette.Border;
            if (VoiceDoubleTapToggle != null) VoiceDoubleTapToggle.ApplyPalette(Palette);
            if (VoiceDoubleTapDescLbl != null)
            {
                VoiceDoubleTapDescLbl.ForeColor = Palette.Muted;
                VoiceDoubleTapDescLbl.BackColor = Palette.Card;
            }

            if (VoiceGuideCard != null)
            {
                VoiceGuideCard.BackColor = Palette.Card;
                VoiceGuideCard.FillColor = Palette.Card;
                VoiceGuideCard.BorderColor = Palette.Border;
                VoiceGuideCard.CornerRadius = Palette.CardRadius;
                VoiceGuideCard.Invalidate();
            }
            if (VoiceGuideHeadingLbl != null)
            {
                VoiceGuideHeadingLbl.ForeColor = Palette.Text;
                VoiceGuideHeadingLbl.BackColor = Palette.Card;
            }
            if (VoiceGuideSubLbl != null)
            {
                VoiceGuideSubLbl.ForeColor = Palette.Muted;
                VoiceGuideSubLbl.BackColor = Palette.Card;
            }
            if (VoiceTipLbl != null)
            {
                VoiceTipLbl.ForeColor = Palette.Muted;
                VoiceTipLbl.BackColor = Palette.Card;
            }

            for (int i = 0; i < VoiceCategories.Count; i++)
            {
                VoiceCategoryBlock block = VoiceCategories[i];
                Color badgeBg = block.WorksOffline ? Palette.OkBg : (block.IsWarnBadge ? Palette.WarnBg : Palette.Card);
                Color badgeBorder = block.WorksOffline ? Palette.Ok : (block.IsWarnBadge ? Palette.Warn : Palette.BorderStrong);
                Color badgeFg = block.WorksOffline ? Palette.Ok : (block.IsWarnBadge ? Palette.Warn : Palette.TextSecondary);
                Color accentBarColor = block.WorksOffline ? Palette.Ok : (block.IsWarnBadge ? Palette.Warn : Palette.Accent);

                block.Container.BackColor = Palette.Elevated;
                block.Container.FillColor = Palette.Elevated;
                block.Container.BorderColor = Palette.Border;
                block.Container.CornerRadius = Palette.ControlRadius;
                block.Container.Invalidate();

                if (block.AccentBar != null) block.AccentBar.BackColor = accentBarColor;

                block.TitleLbl.ForeColor = Palette.Text;
                block.TitleLbl.BackColor = Palette.Elevated;

                block.BadgeCard.BackColor = badgeBg;
                block.BadgeCard.FillColor = badgeBg;
                block.BadgeCard.BorderColor = badgeBorder;
                block.BadgeCard.BorderThickness = 1;
                block.BadgeCard.CornerRadius = Palette.ControlRadius;
                block.BadgeCard.Invalidate();

                if (block.BadgeLbl != null)
                {
                    block.BadgeLbl.ForeColor = badgeFg;
                    block.BadgeLbl.BackColor = badgeBg;
                }

                if (block.HeaderDiv != null) block.HeaderDiv.BackColor = Palette.Border;

                for (int r = 0; r < block.Rows.Count; r++)
                {
                    VoiceCommandRow row = block.Rows[r];
                    row.ActionLbl.ForeColor = Palette.Text;
                    row.ActionLbl.BackColor = Palette.Elevated;
                    row.ExamplesLbl.ForeColor = Palette.TextSecondary;
                    row.ExamplesLbl.BackColor = Palette.Elevated;
                }
            }

            LayoutVoiceView();
        }
    }
}
