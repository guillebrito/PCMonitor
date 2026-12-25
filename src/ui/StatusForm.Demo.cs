using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== TAB 3: SIMULADOR DEMO ====================
    partial class StatusForm : Form
    {
        private Panel DemoRootTab;
        private Panel DemoColumn;
        private Label DemoTitleLbl;
        private Label DemoSubLbl;
        private Panel DemoHeaderDiv;

        private CardPanel DemoStateCard;
        private Label DemoStateHeadingLbl;
        private CardPanel DemoStateBadge;
        private Label DemoStateBadgeLbl;
        private FlatToggle DemoModeToggle;
        private Panel DemoStateDiv;
        private Label DemoFeedbackLbl;

        private CardPanel DemoEventsCard;
        private Label DemoEventsHeadingLbl;
        private Label DemoEventsHintLbl;
        private Label DemoGroupFutbolLbl;
        private FlowLayoutPanel DemoGroupFutbolFlow;
        private Panel DemoEventsDiv1;
        private Label DemoGroupGamesLbl;
        private FlowLayoutPanel DemoGroupGamesFlow;
        private Panel DemoEventsDiv2;
        private Label DemoGroupControlLbl;
        private FlowLayoutPanel DemoGroupControlFlow;

        private FlatButton DemoGoalBtn;
        private FlatButton DemoYellowBtn;
        private FlatButton DemoRedBtn;
        private FlatButton DemoFinalBtn;
        private FlatButton DemoGameStartBtn;
        private FlatButton DemoGameEndBtn;
        private FlatButton DemoDiscordVoiceBtn;
        private FlatButton DemoDiscordDeafenBtn;
        private FlatButton DemoResetBtn;

        private List<FlatButton> DemoAllButtons = new List<FlatButton>();
        private Label DemoSummaryHeadingLbl;
        private Label DemoSummaryBodyLbl;

        private bool SuppressDemoEvent = false;

        // Local fonts (3 sizes max: 12.5pt, 9.5pt, 8.5pt; 2 weights: Regular/Bold)
        private Font DemoTitleFont;
        private Font DemoBodyFont;
        private Font DemoBodyBoldFont;
        private Font DemoMetaFont;
        private Font DemoMetaBoldFont;

        private void BuildTabDemo(Panel tab)
        {
            DemoRootTab = tab;
            DemoRootTab.AutoScroll = true;
            DemoRootTab.BackColor = Palette.Bg;
            DemoRootTab.Padding = new Padding(0);
            DemoAllButtons.Clear();

            DemoTitleFont = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            DemoBodyFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            DemoBodyBoldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            DemoMetaFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            DemoMetaBoldFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);

            DemoRootTab.Disposed += delegate { DisposeDemoFonts(); };

            DemoColumn = new Panel();
            DemoColumn.Location = new Point(24, 24);
            DemoColumn.Size = new Size(720, 560);
            DemoColumn.BackColor = Color.Transparent;
            DemoRootTab.Controls.Add(DemoColumn);

            // --- Page header ---
            DemoTitleLbl = new Label();
            DemoTitleLbl.Text = "Simulador Demo";
            DemoTitleLbl.Font = DemoTitleFont;
            DemoTitleLbl.ForeColor = Palette.Text;
            DemoTitleLbl.AutoSize = true;
            DemoColumn.Controls.Add(DemoTitleLbl);

            DemoSubLbl = new Label();
            DemoSubLbl.Text = "Probá telemetría, voz en Discord, música y partidos en vivo sin tocar datos reales.";
            DemoSubLbl.Font = DemoBodyFont;
            DemoSubLbl.ForeColor = Palette.Muted;
            DemoSubLbl.AutoSize = false;
            DemoColumn.Controls.Add(DemoSubLbl);

            DemoHeaderDiv = new Panel();
            DemoHeaderDiv.Height = 1;
            DemoHeaderDiv.BackColor = Palette.Border;
            DemoColumn.Controls.Add(DemoHeaderDiv);

            // --- Card 1: Estado del simulador ---
            DemoStateCard = new CardPanel();
            DemoStateCard.CornerRadius = 12;
            DemoStateCard.BorderThickness = 1;
            DemoStateCard.BackColor = Palette.Card;
            DemoStateCard.FillColor = Palette.Card;
            DemoStateCard.BorderColor = Palette.Border;
            DemoColumn.Controls.Add(DemoStateCard);

            DemoStateHeadingLbl = new Label();
            DemoStateHeadingLbl.Text = "ESTADO DEL SIMULADOR";
            DemoStateHeadingLbl.Font = DemoMetaBoldFont;
            DemoStateHeadingLbl.ForeColor = Palette.Muted;
            DemoStateHeadingLbl.BackColor = Palette.Card;
            DemoStateHeadingLbl.AutoSize = true;
            DemoStateCard.Controls.Add(DemoStateHeadingLbl);

            DemoStateBadge = new CardPanel();
            DemoStateBadge.CornerRadius = 10;
            DemoStateBadge.BorderThickness = 0;
            DemoStateBadge.Size = new Size(76, 22);
            DemoStateCard.Controls.Add(DemoStateBadge);

            DemoStateBadgeLbl = new Label();
            DemoStateBadgeLbl.Dock = DockStyle.Fill;
            DemoStateBadgeLbl.Font = DemoMetaBoldFont;
            DemoStateBadgeLbl.TextAlign = ContentAlignment.MiddleCenter;
            DemoStateBadge.Controls.Add(DemoStateBadgeLbl);

            DemoModeToggle = new FlatToggle();
            DemoModeToggle.LabelText = "Activar Modo Demo / Simulador";
            DemoModeToggle.Font = DemoBodyBoldFont;
            DemoModeToggle.ApplyPalette(Palette);
            DemoModeToggle.SetCheckedSilent(DemoSimulator.Enabled);
            DemoModeToggle.CheckedChanged += delegate
            {
                if (SuppressDemoEvent) return;
                bool on = DemoModeToggle.Checked;
                DemoSimulator.SetEnabled(on);
                AppConfig.DemoMode = on;
                AppConfig.Save(Program.BaseDir);
                SyncDemoUi();
                if (DemoFeedbackLbl != null)
                {
                    DemoFeedbackLbl.Text = on
                        ? "Modo Demo activado. El celular muestra datos simulados."
                        : "Modo Demo desactivado. Volvió a telemetría real.";
                }
            };
            DemoStateCard.Controls.Add(DemoModeToggle);

            DemoStateDiv = new Panel();
            DemoStateDiv.Height = 1;
            DemoStateDiv.BackColor = Palette.Border;
            DemoStateCard.Controls.Add(DemoStateDiv);

            DemoFeedbackLbl = new Label();
            DemoFeedbackLbl.Font = DemoBodyFont;
            DemoFeedbackLbl.ForeColor = Palette.TextSecondary;
            DemoFeedbackLbl.BackColor = Palette.Card;
            DemoFeedbackLbl.AutoSize = false;
            DemoFeedbackLbl.Text = DemoSimulator.Enabled
                ? "Simulador activo. Podés disparar eventos de prueba."
                : "Simulador inactivo. Activá el modo Demo o dispará un evento.";
            DemoStateCard.Controls.Add(DemoFeedbackLbl);

            // --- Card 2: Eventos de prueba (3 sub-rows separated by 1px dividers) ---
            DemoEventsCard = new CardPanel();
            DemoEventsCard.CornerRadius = 12;
            DemoEventsCard.BorderThickness = 1;
            DemoEventsCard.BackColor = Palette.Card;
            DemoEventsCard.FillColor = Palette.Card;
            DemoEventsCard.BorderColor = Palette.Border;
            DemoColumn.Controls.Add(DemoEventsCard);

            DemoEventsHeadingLbl = new Label();
            DemoEventsHeadingLbl.Text = "EVENTOS DE PRUEBA";
            DemoEventsHeadingLbl.Font = DemoMetaBoldFont;
            DemoEventsHeadingLbl.ForeColor = Palette.Muted;
            DemoEventsHeadingLbl.BackColor = Palette.Card;
            DemoEventsHeadingLbl.AutoSize = true;
            DemoEventsCard.Controls.Add(DemoEventsHeadingLbl);

            DemoEventsHintLbl = new Label();
            DemoEventsHintLbl.Text = "Si el simulador está apagado, se activa automáticamente al disparar un evento.";
            DemoEventsHintLbl.Font = DemoMetaFont;
            DemoEventsHintLbl.ForeColor = Palette.Muted;
            DemoEventsHintLbl.BackColor = Palette.Card;
            DemoEventsHintLbl.AutoSize = false;
            DemoEventsCard.Controls.Add(DemoEventsHintLbl);

            // Sub-row 1: Fútbol
            DemoGroupFutbolLbl = MakeDemoGroupLabel("Fútbol");
            DemoEventsCard.Controls.Add(DemoGroupFutbolLbl);

            DemoGroupFutbolFlow = MakeDemoFlow();
            DemoGoalBtn = MakeDemoActionButton("+ Gol", "primary", 88);
            DemoGoalBtn.Click += delegate { TriggerDemoEvent("goal"); };
            DemoYellowBtn = MakeDemoActionButton("Amarilla", "secondary", 96);
            DemoYellowBtn.Click += delegate { TriggerDemoEvent("yellow"); };
            DemoRedBtn = MakeDemoActionButton("Roja", "secondary", 82);
            DemoRedBtn.Click += delegate { TriggerDemoEvent("red"); };
            DemoFinalBtn = MakeDemoActionButton("Final", "secondary", 82);
            DemoFinalBtn.Click += delegate { TriggerDemoEvent("final"); };
            DemoGroupFutbolFlow.Controls.Add(DemoGoalBtn);
            DemoGroupFutbolFlow.Controls.Add(DemoYellowBtn);
            DemoGroupFutbolFlow.Controls.Add(DemoRedBtn);
            DemoGroupFutbolFlow.Controls.Add(DemoFinalBtn);
            DemoEventsCard.Controls.Add(DemoGroupFutbolFlow);

            DemoEventsDiv1 = new Panel();
            DemoEventsDiv1.Height = 1;
            DemoEventsDiv1.BackColor = Palette.Border;
            DemoEventsCard.Controls.Add(DemoEventsDiv1);

            // Sub-row 2: Juegos y Discord
            DemoGroupGamesLbl = MakeDemoGroupLabel("Juegos y Discord");
            DemoEventsCard.Controls.Add(DemoGroupGamesLbl);

            DemoGroupGamesFlow = MakeDemoFlow();
            DemoGameStartBtn = MakeDemoActionButton("Iniciar juego", "secondary", 118);
            DemoGameStartBtn.Click += delegate { TriggerDemoEvent("game_start"); };
            DemoGameEndBtn = MakeDemoActionButton("Fin de juego", "secondary", 118);
            DemoGameEndBtn.Click += delegate { TriggerDemoEvent("game_end"); };
            DemoDiscordVoiceBtn = MakeDemoActionButton("Voz Discord", "secondary", 114);
            DemoDiscordVoiceBtn.Click += delegate { TriggerDemoEvent("discord_voice"); };
            DemoDiscordDeafenBtn = MakeDemoActionButton("Ensordecer", "secondary", 110);
            DemoDiscordDeafenBtn.Click += delegate { TriggerDemoEvent("discord_deafen"); };
            DemoGroupGamesFlow.Controls.Add(DemoGameStartBtn);
            DemoGroupGamesFlow.Controls.Add(DemoGameEndBtn);
            DemoGroupGamesFlow.Controls.Add(DemoDiscordVoiceBtn);
            DemoGroupGamesFlow.Controls.Add(DemoDiscordDeafenBtn);
            DemoEventsCard.Controls.Add(DemoGroupGamesFlow);

            DemoEventsDiv2 = new Panel();
            DemoEventsDiv2.Height = 1;
            DemoEventsDiv2.BackColor = Palette.Border;
            DemoEventsCard.Controls.Add(DemoEventsDiv2);

            // Sub-row 3: Control
            DemoGroupControlLbl = MakeDemoGroupLabel("Control");
            DemoEventsCard.Controls.Add(DemoGroupControlLbl);

            DemoGroupControlFlow = MakeDemoFlow();
            DemoResetBtn = MakeDemoActionButton("Reiniciar Demo", "danger", 132);
            DemoResetBtn.Click += delegate { TriggerDemoEvent("reset"); };
            DemoGroupControlFlow.Controls.Add(DemoResetBtn);
            DemoEventsCard.Controls.Add(DemoGroupControlFlow);

            // --- Section 3: Concise summary (no box soup) ---
            DemoSummaryHeadingLbl = new Label();
            DemoSummaryHeadingLbl.Text = "Qué incluye la simulación";
            DemoSummaryHeadingLbl.Font = DemoMetaBoldFont;
            DemoSummaryHeadingLbl.ForeColor = Palette.TextSecondary;
            DemoSummaryHeadingLbl.AutoSize = true;
            DemoColumn.Controls.Add(DemoSummaryHeadingLbl);

            DemoSummaryBodyLbl = new Label();
            DemoSummaryBodyLbl.Text =
                "• Telemetría animada: CPU, GPU, RAM, VRAM y FPS (95–145) en Cyberpunk 2077. \"Fin de juego\" abre el resumen post-sesión.\r\n" +
                "• Discord voz: canales frecuentes (Squad Noche, Ranked CS2, AFK / Chill) con 3 integrantes turnándose para hablar.\r\n" +
                "• Fútbol en vivo: Boca vs River (goles, tarjetas, cambios y penal errado), San Martín (T) vs Belgrano, Argentina vs Brasil y más.\r\n" +
                "• Clima en Tucumán con pronóstico por hora y canción activa en el reproductor.";
            DemoSummaryBodyLbl.Font = DemoMetaFont;
            DemoSummaryBodyLbl.ForeColor = Palette.Muted;
            DemoSummaryBodyLbl.AutoSize = false;
            DemoColumn.Controls.Add(DemoSummaryBodyLbl);

            DemoRootTab.Resize += delegate { LayoutDemoTab(); };

            UpdateDemoStateBadge(DemoSimulator.Enabled);
            ApplyDemoTheme();
            LayoutDemoTab();
        }

        private Label MakeDemoGroupLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = DemoBodyBoldFont;
            lbl.ForeColor = Palette.Text;
            lbl.BackColor = Palette.Card;
            lbl.AutoSize = true;
            return lbl;
        }

        private FlowLayoutPanel MakeDemoFlow()
        {
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.BackColor = Palette.Card;
            flow.WrapContents = true;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.AutoSize = false;
            flow.Margin = new Padding(0);
            flow.Padding = new Padding(0);
            return flow;
        }

        private FlatButton MakeDemoActionButton(string text, string variant, int width)
        {
            FlatButton btn = new FlatButton();
            btn.Text = text;
            btn.Variant = variant;
            btn.CornerRadius = 8;
            btn.Font = (variant == "primary" || variant == "danger") ? DemoBodyBoldFont : DemoBodyFont;
            Size measured = TextRenderer.MeasureText(text, btn.Font);
            btn.Size = new Size(Math.Max(width, measured.Width + 24), 34);
            btn.Margin = new Padding(0, 0, 8, 8);
            btn.Cursor = Cursors.Hand;
            btn.ApplyPalette(Palette);
            DemoAllButtons.Add(btn);
            return btn;
        }

        private void LayoutDemoTab()
        {
            if (DemoRootTab == null || DemoColumn == null) return;
            int availW = DemoRootTab.ClientSize.Width - 48;
            if (availW < 420) availW = 420;
            int colW = Math.Min(760, availW);

            DemoColumn.SuspendLayout();
            try
            {
                DemoColumn.Location = new Point(24, 24);
                DemoColumn.Width = colW;

                int y = 0;

                // Header
                DemoTitleLbl.Location = new Point(0, y);
                y += DemoTitleLbl.PreferredHeight + 4;
                DemoSubLbl.Location = new Point(0, y);
                DemoSubLbl.Size = new Size(colW, MeasureWrappedHeight(DemoSubLbl.Text, DemoBodyFont, colW) + 2);
                y += DemoSubLbl.Height + 12;

                DemoHeaderDiv.Location = new Point(0, y);
                DemoHeaderDiv.Size = new Size(colW, 1);
                y += 17;

                // Card 1: Estado del simulador
                int cardPad = 20;
                int innerW = colW - cardPad * 2;
                DemoStateCard.Location = new Point(0, y);
                DemoStateCard.Width = colW;

                int cy = 18;
                DemoStateHeadingLbl.Location = new Point(cardPad, cy + 3);
                DemoStateBadge.Location = new Point(colW - cardPad - DemoStateBadge.Width, cy);
                cy += 28;

                DemoModeToggle.Location = new Point(cardPad, cy);
                DemoModeToggle.Size = new Size(innerW, 28);
                cy += 38;

                DemoStateDiv.Location = new Point(cardPad, cy);
                DemoStateDiv.Size = new Size(innerW, 1);
                cy += 13;

                int fbH = Math.Max(22, MeasureWrappedHeight(DemoFeedbackLbl.Text, DemoBodyFont, innerW) + 4);
                DemoFeedbackLbl.Location = new Point(cardPad, cy);
                DemoFeedbackLbl.Size = new Size(innerW, fbH);
                cy += fbH + 18;

                DemoStateCard.Height = cy;
                y += DemoStateCard.Height + 16;

                // Card 2: Eventos de prueba
                DemoEventsCard.Location = new Point(0, y);
                DemoEventsCard.Width = colW;

                int ey = 18;
                DemoEventsHeadingLbl.Location = new Point(cardPad, ey);
                ey += DemoEventsHeadingLbl.PreferredHeight + 4;
                int hintH = Math.Max(18, MeasureWrappedHeight(DemoEventsHintLbl.Text, DemoMetaFont, innerW) + 2);
                DemoEventsHintLbl.Location = new Point(cardPad, ey);
                DemoEventsHintLbl.Size = new Size(innerW, hintH);
                ey += hintH + 16;

                ey = LayoutDemoEventGroup(DemoGroupFutbolLbl, DemoGroupFutbolFlow, cardPad, innerW, ey);
                DemoEventsDiv1.Location = new Point(cardPad, ey);
                DemoEventsDiv1.Size = new Size(innerW, 1);
                ey += 15;

                ey = LayoutDemoEventGroup(DemoGroupGamesLbl, DemoGroupGamesFlow, cardPad, innerW, ey);
                DemoEventsDiv2.Location = new Point(cardPad, ey);
                DemoEventsDiv2.Size = new Size(innerW, 1);
                ey += 15;

                ey = LayoutDemoEventGroup(DemoGroupControlLbl, DemoGroupControlFlow, cardPad, innerW, ey);
                DemoEventsCard.Height = ey + 8;
                y += DemoEventsCard.Height + 16;

                // Section 3: Summary
                DemoSummaryHeadingLbl.Location = new Point(2, y);
                y += DemoSummaryHeadingLbl.PreferredHeight + 6;
                int sumH = MeasureWrappedHeight(DemoSummaryBodyLbl.Text, DemoMetaFont, colW - 4) + 8;
                DemoSummaryBodyLbl.Location = new Point(2, y);
                DemoSummaryBodyLbl.Size = new Size(colW - 4, sumH);
                y += sumH + 24;

                DemoColumn.Height = y;
            }
            finally
            {
                DemoColumn.ResumeLayout();
            }
        }

        private int LayoutDemoEventGroup(Label lbl, FlowLayoutPanel flow, int cardPad, int innerW, int startY)
        {
            lbl.Location = new Point(cardPad, startY);
            int y = startY + lbl.PreferredHeight + 8;

            // Compute wrapped height for buttons inside flow
            int rows = 1;
            int rowX = 0;
            int maxBtnH = 34;
            for (int i = 0; i < flow.Controls.Count; i++)
            {
                Control c = flow.Controls[i];
                int bw = c.Width + c.Margin.Horizontal;
                if (rowX > 0 && rowX + bw > innerW)
                {
                    rows++;
                    rowX = 0;
                }
                rowX += bw;
                if (c.Height > maxBtnH) maxBtnH = c.Height;
            }
            int flowH = rows * (maxBtnH + 8);
            flow.Location = new Point(cardPad, y);
            flow.Size = new Size(innerW, flowH);
            return y + flowH + 6;
        }

        private static int MeasureWrappedHeight(string text, Font font, int maxWidth)
        {
            if (string.IsNullOrEmpty(text) || font == null || maxWidth <= 20) return 18;
            Size s = TextRenderer.MeasureText(text, font, new Size(maxWidth, 1000), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            return Math.Max(18, s.Height);
        }

        private void UpdateDemoStateBadge(bool on)
        {
            if (DemoStateBadge == null || DemoStateBadgeLbl == null) return;
            Color bg = on ? Palette.OkBg : Palette.Elevated;
            DemoStateBadge.BackColor = bg;
            DemoStateBadge.FillColor = bg;
            DemoStateBadge.BorderColor = on ? Palette.Ok : Palette.Border;
            DemoStateBadge.BorderThickness = on ? 1 : 0;
            DemoStateBadgeLbl.Text = on ? "Activo" : "Inactivo";
            DemoStateBadgeLbl.ForeColor = on ? Palette.Ok : Palette.Muted;
            DemoStateBadgeLbl.BackColor = bg;
            DemoStateBadge.Invalidate();
        }

        private void SyncDemoTabToggle(bool on)
        {
            if (DemoModeToggle != null)
            {
                SuppressDemoEvent = true;
                try
                {
                    DemoModeToggle.SetCheckedSilent(on);
                }
                finally
                {
                    SuppressDemoEvent = false;
                }
            }
            UpdateDemoStateBadge(on);
        }

        private void ApplyDemoTheme()
        {
            if (DemoRootTab == null) return;
            DemoRootTab.BackColor = Palette.Bg;

            if (DemoTitleLbl != null) DemoTitleLbl.ForeColor = Palette.Text;
            if (DemoSubLbl != null) DemoSubLbl.ForeColor = Palette.Muted;
            if (DemoHeaderDiv != null) DemoHeaderDiv.BackColor = Palette.Border;

            if (DemoStateCard != null)
            {
                DemoStateCard.BackColor = Palette.Card;
                DemoStateCard.FillColor = Palette.Card;
                DemoStateCard.BorderColor = Palette.Border;
                DemoStateCard.Invalidate();
            }
            if (DemoStateHeadingLbl != null)
            {
                DemoStateHeadingLbl.ForeColor = Palette.Muted;
                DemoStateHeadingLbl.BackColor = Palette.Card;
            }
            if (DemoModeToggle != null)
            {
                DemoModeToggle.ApplyPalette(Palette);
            }
            if (DemoStateDiv != null) DemoStateDiv.BackColor = Palette.Border;
            if (DemoFeedbackLbl != null)
            {
                DemoFeedbackLbl.ForeColor = Palette.TextSecondary;
                DemoFeedbackLbl.BackColor = Palette.Card;
            }

            if (DemoEventsCard != null)
            {
                DemoEventsCard.BackColor = Palette.Card;
                DemoEventsCard.FillColor = Palette.Card;
                DemoEventsCard.BorderColor = Palette.Border;
                DemoEventsCard.Invalidate();
            }
            if (DemoEventsHeadingLbl != null)
            {
                DemoEventsHeadingLbl.ForeColor = Palette.Muted;
                DemoEventsHeadingLbl.BackColor = Palette.Card;
            }
            if (DemoEventsHintLbl != null)
            {
                DemoEventsHintLbl.ForeColor = Palette.Muted;
                DemoEventsHintLbl.BackColor = Palette.Card;
            }
            if (DemoGroupFutbolLbl != null) { DemoGroupFutbolLbl.ForeColor = Palette.Text; DemoGroupFutbolLbl.BackColor = Palette.Card; }
            if (DemoGroupGamesLbl != null) { DemoGroupGamesLbl.ForeColor = Palette.Text; DemoGroupGamesLbl.BackColor = Palette.Card; }
            if (DemoGroupControlLbl != null) { DemoGroupControlLbl.ForeColor = Palette.Text; DemoGroupControlLbl.BackColor = Palette.Card; }
            if (DemoGroupFutbolFlow != null) DemoGroupFutbolFlow.BackColor = Palette.Card;
            if (DemoGroupGamesFlow != null) DemoGroupGamesFlow.BackColor = Palette.Card;
            if (DemoGroupControlFlow != null) DemoGroupControlFlow.BackColor = Palette.Card;
            if (DemoEventsDiv1 != null) DemoEventsDiv1.BackColor = Palette.Border;
            if (DemoEventsDiv2 != null) DemoEventsDiv2.BackColor = Palette.Border;

            for (int i = 0; i < DemoAllButtons.Count; i++)
            {
                DemoAllButtons[i].ApplyPalette(Palette);
            }

            if (DemoSummaryHeadingLbl != null) DemoSummaryHeadingLbl.ForeColor = Palette.TextSecondary;
            if (DemoSummaryBodyLbl != null) DemoSummaryBodyLbl.ForeColor = Palette.Muted;

            UpdateDemoStateBadge(DemoSimulator.Enabled);
        }

        private void TriggerDemoEvent(string eventType)
        {
            if (!DemoSimulator.Enabled)
            {
                DemoSimulator.SetEnabled(true);
                AppConfig.DemoMode = true;
                AppConfig.Save(Program.BaseDir);
                SyncDemoUi();
            }
            string res = DemoSimulator.TriggerEvent(eventType);
            string msg = AppConfig.ExtractJsonString(res, "message");
            if (string.IsNullOrEmpty(msg)) msg = res;
            if (DemoFeedbackLbl != null)
            {
                DemoFeedbackLbl.Text = string.IsNullOrEmpty(msg)
                    ? ("Evento '" + eventType + "' disparado.")
                    : msg;
                LayoutDemoTab();
            }
        }

        private static void DisposeDemoFont(ref Font f)
        {
            if (f != null)
            {
                try { f.Dispose(); } catch { }
                f = null;
            }
        }

        private void DisposeDemoFonts()
        {
            DisposeDemoFont(ref DemoTitleFont);
            DisposeDemoFont(ref DemoBodyFont);
            DisposeDemoFont(ref DemoBodyBoldFont);
            DisposeDemoFont(ref DemoMetaFont);
            DisposeDemoFont(ref DemoMetaBoldFont);
        }
    }
}
