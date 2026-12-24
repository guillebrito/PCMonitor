using System;
using System.Collections.Generic;
using System.Drawing;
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
        private ListBox PresetList;
        private Button AddBtn;
        private string ActiveCategory = "Todos";
        private List<Button> CatButtons = new List<Button>();
        private List<ButtonPreset> AllPresets = new List<ButtonPreset>();
        private List<ButtonPreset> FilteredPresets = new List<ButtonPreset>();

        private Font BaseFont;
        private Font TitleFont;
        private Font CatFont;
        private Font ActionBoldFont;
        private Font AddBtnFont;
        private Font ItemTitleFont;
        private Font ItemDescFont;
        private Font ItemTagFont;

        public AddButtonPresetDialog(UiPalette palette)
        {
            Palette = palette;
            BuildPresets();

            BaseFont = new Font("Segoe UI", 9.0f, FontStyle.Regular);
            TitleFont = new Font("Segoe UI", 12f, FontStyle.Bold);
            CatFont = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            ActionBoldFont = new Font("Segoe UI", 9.0f, FontStyle.Bold);
            AddBtnFont = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            ItemTitleFont = new Font("Segoe UI", 9.4f, FontStyle.Bold);
            ItemDescFont = new Font("Segoe UI", 8.1f, FontStyle.Regular);
            ItemTagFont = new Font("Segoe UI", 7.6f, FontStyle.Bold);

            this.Text = "Agregar botón a la Botonera";
            this.ClientSize = new Size(520, 540);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = palette.Bg;
            this.ForeColor = palette.Text;
            this.Font = BaseFont;

            Label title = new Label();
            title.Text = "Elegí un botón predeterminado";
            title.Font = TitleFont;
            title.ForeColor = palette.Accent;
            title.Location = new Point(16, 12);
            title.AutoSize = true;
            this.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "O creá un acceso directo propio (.exe / URL) o una Macro de teclado.";
            sub.ForeColor = palette.Muted;
            sub.Location = new Point(16, 36);
            sub.AutoSize = true;
            this.Controls.Add(sub);

            string[] cats = new string[] { "Todos", "Celular", "Sistema", "Audio", "PCMonitor", "Apps y Webs" };
            int cx = 16;
            for (int i = 0; i < cats.Length; i++)
            {
                string cat = cats[i];
                Button cb = new Button();
                cb.Text = cat;
                cb.Tag = cat;
                cb.FlatStyle = FlatStyle.Flat;
                cb.FlatAppearance.BorderSize = 1;
                cb.UseVisualStyleBackColor = false;
                cb.Font = CatFont;
                cb.Location = new Point(cx, 62);
                int cw = 58;
                if (cat == "Celular" || cat == "Sistema") cw = 66;
                else if (cat == "Audio") cw = 56;
                else if (cat == "PCMonitor") cw = 82;
                else if (cat == "Apps y Webs") cw = 92;
                cb.Size = new Size(cw, 26);
                cb.Cursor = Cursors.Hand;
                cb.Click += delegate
                {
                    ActiveCategory = cat;
                    UpdateCategoryButtons();
                    RefilterList();
                };
                this.Controls.Add(cb);
                CatButtons.Add(cb);
                cx += cb.Width + 6;
            }

            Label filterLbl = new Label();
            filterLbl.Text = "Buscar:";
            filterLbl.ForeColor = palette.Muted;
            filterLbl.Location = new Point(16, 97);
            filterLbl.AutoSize = true;
            this.Controls.Add(filterLbl);

            FilterBox = new TextBox();
            FilterBox.BorderStyle = BorderStyle.FixedSingle;
            FilterBox.BackColor = palette.Input;
            FilterBox.ForeColor = palette.Text;
            FilterBox.Location = new Point(68, 94);
            FilterBox.Size = new Size(436, 23);
            FilterBox.TextChanged += delegate { RefilterList(); };
            this.Controls.Add(FilterBox);

            Panel listFrame = new Panel();
            listFrame.Location = new Point(16, 124);
            listFrame.Size = new Size(488, 266);
            listFrame.BackColor = palette.Border;
            listFrame.Padding = new Padding(1);
            this.Controls.Add(listFrame);

            PresetList = new ListBox();
            PresetList.Dock = DockStyle.Fill;
            PresetList.BorderStyle = BorderStyle.None;
            PresetList.BackColor = palette.Card;
            PresetList.ForeColor = palette.Text;
            PresetList.DrawMode = DrawMode.OwnerDrawFixed;
            PresetList.ItemHeight = 42;
            PresetList.IntegralHeight = false;
            PresetList.DrawItem += DrawPresetItem;
            PresetList.SelectedIndexChanged += delegate
            {
                AddBtn.Enabled = (PresetList.SelectedIndex >= 0 && PresetList.SelectedIndex < FilteredPresets.Count);
            };
            PresetList.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (PresetList.IndexFromPoint(e.Location) < 0) return;
                ConfirmSelected();
            };
            listFrame.Controls.Add(PresetList);

            Button macroBtn = new Button();
            macroBtn.Text = "+ Crear Macro / Atajo de teclado (ej. CTRL+ALT+F10, WIN+G)";
            macroBtn.FlatStyle = FlatStyle.Flat;
            macroBtn.UseVisualStyleBackColor = false;
            macroBtn.BackColor = palette.Input;
            macroBtn.ForeColor = palette.Accent2;
            macroBtn.FlatAppearance.BorderColor = palette.Accent2;
            macroBtn.FlatAppearance.BorderSize = 1;
            macroBtn.FlatAppearance.MouseOverBackColor = palette.BtnHover;
            macroBtn.Font = ActionBoldFont;
            macroBtn.Location = new Point(16, 402);
            macroBtn.Size = new Size(488, 34);
            macroBtn.Cursor = Cursors.Hand;
            macroBtn.Click += delegate
            {
                CreateMacro = true;
                CreateFromScratch = false;
                SelectedPreset = null;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            this.Controls.Add(macroBtn);

            Button scratchBtn = new Button();
            scratchBtn.Text = "+ Crear acceso directo desde cero (.exe / URL)";
            scratchBtn.FlatStyle = FlatStyle.Flat;
            scratchBtn.UseVisualStyleBackColor = false;
            scratchBtn.BackColor = palette.Input;
            scratchBtn.ForeColor = palette.Accent;
            scratchBtn.FlatAppearance.BorderColor = palette.Accent;
            scratchBtn.FlatAppearance.BorderSize = 1;
            scratchBtn.FlatAppearance.MouseOverBackColor = palette.BtnHover;
            scratchBtn.Font = ActionBoldFont;
            scratchBtn.Location = new Point(16, 444);
            scratchBtn.Size = new Size(488, 34);
            scratchBtn.Cursor = Cursors.Hand;
            scratchBtn.Click += delegate
            {
                CreateFromScratch = true;
                CreateMacro = false;
                SelectedPreset = null;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            this.Controls.Add(scratchBtn);

            AddBtn = new Button();
            AddBtn.Text = "Agregar seleccionado";
            AddBtn.FlatStyle = FlatStyle.Flat;
            AddBtn.UseVisualStyleBackColor = false;
            AddBtn.BackColor = palette.Accent;
            AddBtn.ForeColor = palette.AccentText;
            AddBtn.FlatAppearance.BorderSize = 0;
            AddBtn.FlatAppearance.MouseOverBackColor = palette.Accent2;
            AddBtn.Font = AddBtnFont;
            AddBtn.Location = new Point(256, 490);
            AddBtn.Size = new Size(154, 34);
            AddBtn.Cursor = Cursors.Hand;
            AddBtn.Click += delegate { ConfirmSelected(); };
            this.Controls.Add(AddBtn);

            Button cancelBtn = new Button();
            cancelBtn.Text = "Cancelar";
            cancelBtn.FlatStyle = FlatStyle.Flat;
            cancelBtn.UseVisualStyleBackColor = false;
            cancelBtn.BackColor = palette.BtnBg;
            cancelBtn.ForeColor = palette.Text;
            cancelBtn.FlatAppearance.BorderColor = palette.Border;
            cancelBtn.FlatAppearance.BorderSize = 1;
            cancelBtn.FlatAppearance.MouseOverBackColor = palette.BtnHover;
            cancelBtn.Font = BaseFont;
            cancelBtn.Location = new Point(418, 490);
            cancelBtn.Size = new Size(86, 34);
            cancelBtn.Cursor = Cursors.Hand;
            cancelBtn.Click += delegate
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };
            this.Controls.Add(cancelBtn);

            this.AcceptButton = AddBtn;
            this.CancelButton = cancelBtn;

            UpdateCategoryButtons();
            RefilterList();
        }

        private void ConfirmSelected()
        {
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
                Button cb = CatButtons[i];
                bool active = string.Equals(cb.Tag as string, ActiveCategory, StringComparison.OrdinalIgnoreCase);
                cb.BackColor = active ? Palette.Accent : Palette.Card;
                cb.ForeColor = active ? Palette.AccentText : Palette.Muted;
                cb.FlatAppearance.BorderColor = active ? Palette.Accent : Palette.Border;
                cb.FlatAppearance.MouseOverBackColor = active ? Palette.Accent2 : Palette.BtnHover;
            }
        }

        private void RefilterList()
        {
            string query = (FilterBox != null) ? FilterBox.Text.Trim() : "";
            FilteredPresets.Clear();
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
                if (FilteredPresets.Count > 0) PresetList.SelectedIndex = 0;
            }
            finally
            {
                PresetList.EndUpdate();
            }
            AddBtn.Enabled = (FilteredPresets.Count > 0);
        }

        private void DrawPresetItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= FilteredPresets.Count) return;
            ButtonPreset p = FilteredPresets[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            Color bg = selected ? Palette.BtnHover : Palette.Card;
            using (SolidBrush b = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
            }
            if (selected)
            {
                using (SolidBrush bar = new SolidBrush(Palette.Accent))
                {
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 4, 3, e.Bounds.Height - 8);
                }
            }
            using (Pen sep = new Pen(Palette.Border, 1))
            {
                e.Graphics.DrawLine(sep, e.Bounds.X + 8, e.Bounds.Bottom - 1, e.Bounds.Right - 8, e.Bounds.Bottom - 1);
            }

            Rectangle titleRect = new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 4, e.Bounds.Width - 110, 18);
            Rectangle descRect = new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 21, e.Bounds.Width - 20, 17);
            Rectangle tagRect = new Rectangle(e.Bounds.Right - 96, e.Bounds.Y + 5, 86, 16);

            TextRenderer.DrawText(e.Graphics, p.Label, ItemTitleFont, titleRect, selected ? Palette.Accent : Palette.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, p.Description, ItemDescFont, descRect, Palette.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, p.Category.ToUpperInvariant(), ItemTagFont, tagRect, Palette.Accent2, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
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
                DisposeFont(ref BaseFont);
                DisposeFont(ref TitleFont);
                DisposeFont(ref CatFont);
                DisposeFont(ref ActionBoldFont);
                DisposeFont(ref AddBtnFont);
                DisposeFont(ref ItemTitleFont);
                DisposeFont(ref ItemDescFont);
                DisposeFont(ref ItemTagFont);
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
