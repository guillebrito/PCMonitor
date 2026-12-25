using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== TAB 5: COMANDOS DE VOZ ====================
    partial class StatusForm : Form
    {
        private class VoiceCategoryBlock
        {
            public CardPanel Container;
            public Label TitleLbl;
            public CardPanel BadgeCard;
            public Label BodyLbl;
            public string Title;
            public string BadgeText;
            public bool WorksOffline;
            public bool IsWarnBadge;
            public string Phrases;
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
            VoiceColumn.Size = new Size(800, 960);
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
            VoiceGuideHeadingLbl.Text = "Guía completa de comandos de voz";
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
                "IR · PC apagada",
                true,
                false,
                "\"Prendé el aire\"  ·  \"Apagá el aire\"  ·  \"Poné el aire en 24\"  ·  \"Prendé el aire en 23 frío\"  ·  " +
                "\"Subí / bajá el aire\"  ·  \"Aire en calor / seco / ventilador / auto\"  ·  " +
                "\"Aire turbo / swing / luz / sueño\"  ·  \"Ventilador bajo / medio / alto / auto\"  ·  " +
                "\"Apagá el aire en 30 minutos\"  ·  \"Cancelá el temporizador del aire\""
            );

            AddVoiceCategory(
                "2. Televisión Philips",
                "IR · PC apagada",
                true,
                false,
                "\"Prendé / apagá la tele\"  ·  \"Subí / bajá el volumen de la tele\"  ·  \"Silenciá la tele\"  ·  " +
                "\"Canal siguiente / anterior\"  ·  \"Cambiá a HDMI / fuente\"  ·  " +
                "\"Menú / inicio tele\"  ·  \"Info tele\"  ·  \"Atrás tele\""
            );

            AddVoiceCategory(
                "3. Apps, Juegos y Botonera",
                "Requiere PC",
                false,
                false,
                "\"Abrí Stremio\"  ·  \"Abrí Discord\"  ·  \"Abrí YouTube Music\"  ·  \"Abrí WhatsApp\"  ·  " +
                "\"Abrí [cualquier botón personalizado]\"  ·  \"Abrí juegos\"  ·  \"Abrí [nombre del juego]\"  ·  " +
                "\"Captura de pantalla\"  ·  \"Recorte\"  ·  \"Portapapeles\"  ·  \"Escritorio\""
            );

            AddVoiceCategory(
                "4. Audio, Música y Discord",
                "Requiere PC",
                false,
                false,
                "\"Subí / bajá el volumen\"  ·  \"Volumen al 40\"  ·  \"Silenciá la PC\"  ·  \"Cambiá la salida de audio\"  ·  " +
                "\"Pausá / reproducí la música\"  ·  \"Siguiente / anterior canción\"  ·  " +
                "\"Muteá / desmuteá el micrófono\"  ·  \"Ensordecer Discord\"  ·  \"Salí de voz\"  ·  " +
                "\"Abrí Discord hub\"  ·  \"Abrí hub de audio\""
            );

            AddVoiceCategory(
                "5. Fútbol, Clima y Pantallas",
                "PC apagada",
                true,
                false,
                "\"Ver partido de Boca\"  ·  \"Cómo va River\"  ·  \"Modo estadio [equipo]\"  ·  " +
                "\"Mostrá el clima\"  ·  \"Pronóstico\"  ·  \"Andá a rendimiento\"  ·  " +
                "\"Andá a botonera\"  ·  \"Andá a clima / fútbol\"  ·  \"Andá a modo cine\""
            );

            AddVoiceCategory(
                "6. Celular y Energía PC",
                "Confirmación 5 s",
                false,
                true,
                "\"Prendé / apagá la linterna\"  ·  \"Apagá la pantalla del celular\"  ·  \"Modo noche\"  ·  " +
                "\"Subí / bajá el brillo\"  ·  \"Bloqueá la PC\"  ·  " +
                "Con confirmación de seguridad (5 s para cancelar): \"Suspendé la PC\"  ·  \"Reiniciá la PC\"  ·  \"Apagá la PC\""
            );

            VoiceTipLbl = new Label();
            VoiceTipLbl.Text = "Tip: los botones personalizados agregados en Botonera se reconocen automáticamente diciendo \"Abrí <nombre>\".";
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

        private void AddVoiceCategory(string title, string badgeText, bool worksOffline, bool isWarnBadge, string phrases)
        {
            VoiceCategoryBlock block = new VoiceCategoryBlock();
            block.Title = title;
            block.BadgeText = badgeText;
            block.WorksOffline = worksOffline;
            block.IsWarnBadge = isWarnBadge;
            block.Phrases = phrases;

            CardPanel box = new CardPanel();
            box.CornerRadius = Palette.ControlRadius;
            box.BorderThickness = 1;
            box.BackColor = Palette.Elevated;
            box.FillColor = Palette.Elevated;
            box.BorderColor = Palette.Border;
            VoiceGuideCard.Controls.Add(box);
            block.Container = box;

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
            badgeCard.Size = new Size(124, 20);
            badgeCard.Paint += delegate(object sender, PaintEventArgs e)
            {
                Color fg = block.WorksOffline ? Palette.Ok : (block.IsWarnBadge ? Palette.Warn : Palette.Muted);
                TextRenderer.DrawText(
                    e.Graphics,
                    block.BadgeText,
                    MetaBoldFont,
                    badgeCard.ClientRectangle,
                    fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix
                );
            };
            box.Controls.Add(badgeCard);
            block.BadgeCard = badgeCard;

            Label bodyLbl = new Label();
            bodyLbl.Text = phrases;
            bodyLbl.Font = BodyFont;
            bodyLbl.ForeColor = Palette.TextSecondary;
            bodyLbl.BackColor = Palette.Elevated;
            bodyLbl.AutoSize = false;
            box.Controls.Add(bodyLbl);
            block.BodyLbl = bodyLbl;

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
            else VoiceFeedbackLbl.Text = "Solo activación manual (botón mic)";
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
            int contentW = Math.Max(580, Math.Min(760, availW - pad * 2));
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

            int catY = 40 + guideSubH + 12;
            int catInnerW = innerW - 28;
            for (int i = 0; i < VoiceCategories.Count; i++)
            {
                VoiceCategoryBlock block = VoiceCategories[i];
                Size badgeSize = TextRenderer.MeasureText(block.BadgeText, MetaBoldFont);
                int badgeW = Math.Max(78, Math.Min(150, badgeSize.Width + 18));

                block.TitleLbl.Location = new Point(14, 11);
                block.BadgeCard.SetBounds(innerW - 14 - badgeW, 10, badgeW, 20);

                int bodyH = MeasureWrappedHeight(block.Phrases, BodyFont, Math.Max(180, catInnerW));
                block.BodyLbl.SetBounds(14, 34, Math.Max(180, catInnerW), bodyH);

                int boxH = 34 + bodyH + 11;
                block.Container.SetBounds(20, catY, innerW, boxH);
                catY += boxH + 10;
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
                block.Container.BackColor = Palette.Elevated;
                block.Container.FillColor = Palette.Elevated;
                block.Container.BorderColor = Palette.Border;
                block.Container.CornerRadius = Palette.ControlRadius;
                block.Container.Invalidate();

                block.TitleLbl.ForeColor = Palette.Text;
                block.TitleLbl.BackColor = Palette.Elevated;

                Color badgeBg = block.WorksOffline ? Palette.OkBg : (block.IsWarnBadge ? Palette.WarnBg : Palette.Card);
                Color badgeBorder = block.WorksOffline ? Palette.Ok : (block.IsWarnBadge ? Palette.Warn : Palette.BorderStrong);
                block.BadgeCard.BackColor = badgeBg;
                block.BadgeCard.FillColor = badgeBg;
                block.BadgeCard.BorderColor = badgeBorder;
                block.BadgeCard.BorderThickness = 1;
                block.BadgeCard.CornerRadius = Palette.ControlRadius;
                block.BadgeCard.Invalidate();

                block.BodyLbl.ForeColor = Palette.TextSecondary;
                block.BodyLbl.BackColor = Palette.Elevated;
            }

            LayoutVoiceView();
        }
    }
}
