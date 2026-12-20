using System;
using System.Drawing;
using System.Windows.Forms;

namespace PCMonitor
{
    // ==================== TAB 3: SIMULADOR DEMO ====================
    partial class StatusForm : Form
    {
        private CheckBox DemoModeCheck;
        private Button DemoGoalBtn;
        private Button DemoYellowBtn;
        private Button DemoRedBtn;
        private Button DemoFinalBtn;
        private Button DemoGameEndBtn;
        private Label DemoFeedbackLbl;
        private bool SuppressDemoEvent = false;

        private void BuildTabDemo(Panel tab)
        {
            CardPanel demoCard = MakeCard(tab, 12, 10, 568, 198, "MODO DEMO / SIMULADOR", false);
            MakeMutedLabel(
                demoCard,
                "Simula telemetría (Cyberpunk 2077), sala de voz Discord, música, clima y partidos en vivo para probar alertas sin tocar datos reales.",
                14, 34, 540, 34
            );

            DemoModeCheck = MakeCheck(demoCard, "Activar Modo Demo / Simulador", 14, 74, 320);
            DemoModeCheck.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            DemoModeCheck.Checked = DemoSimulator.Enabled;
            DemoModeCheck.CheckedChanged += delegate
            {
                if (SuppressDemoEvent) return;
                bool on = DemoModeCheck.Checked;
                DemoSimulator.SetEnabled(on);
                AppConfig.DemoMode = on;
                AppConfig.Save(Program.BaseDir);
                SyncDemoUi();
                DemoFeedbackLbl.Text = on ? "Modo Demo ACTIVADO. El celular muestra datos simulados." : "Modo Demo desactivado. Volvió a telemetría real.";
            };

            MakeMutedLabel(demoCard, "Disparar evento de prueba:", 14, 108, 260, 16);

            DemoGoalBtn = MakeButton(demoCard, "+ Gol", 14, 128, 100, 34, "primary");
            DemoGoalBtn.Click += delegate { TriggerDemoEvent("goal"); };

            DemoYellowBtn = MakeButton(demoCard, "Amarilla", 124, 128, 100, 34, "secondary");
            DemoYellowBtn.Click += delegate { TriggerDemoEvent("yellow"); };

            DemoRedBtn = MakeButton(demoCard, "Roja", 234, 128, 100, 34, "danger");
            DemoRedBtn.Click += delegate { TriggerDemoEvent("red"); };

            DemoFinalBtn = MakeButton(demoCard, "Final", 344, 128, 100, 34, "secondary");
            DemoFinalBtn.Click += delegate { TriggerDemoEvent("final"); };

            DemoGameEndBtn = MakeButton(demoCard, "Fin de Juego", 454, 128, 100, 34, "secondary");
            DemoGameEndBtn.Click += delegate { TriggerDemoEvent("game_end"); };

            DemoFeedbackLbl = MakeMutedLabel(demoCard, "Estado: " + (DemoSimulator.Enabled ? "Activo" : "Inactivo"), 14, 170, 540, 20);

            CardPanel infoCard = MakeCard(tab, 12, 220, 568, 152, "QUÉ INCLUYE LA SIMULACIÓN", false);
            MakeMutedLabel(
                infoCard,
                "• Telemetría animada: CPU/GPU/RAM/VRAM y FPS 95–145 en Cyberpunk 2077 (\"Fin de Juego\" abre el resumen post-sesión).\n" +
                "• Discord voz: canales frecuentes (\"Squad Noche\", \"Ranked CS2\", \"AFK / Chill\") y 3 integrantes turnándose para hablar.\n" +
                "• Fútbol en vivo: Boca vs River (con goles, tarjetas, cambios y penal errado), San Martín (T) vs Belgrano, Argentina vs Brasil y más.\n" +
                "• Clima Tucumán con pronóstico por hora y canción activa en el reproductor.",
                14, 30, 540, 112
            );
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
            DemoFeedbackLbl.Text = "Evento '" + eventType + "' disparado: " + res;
        }
    }
}
