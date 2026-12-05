# PCMonitor

Monitor secundario y centro de control **OLED** para usar el celular como pantalla auxiliar de tu PC en modo horizontal: telemetría de hardware en tiempo real, botonera multimedia/apps, clima, fútbol en vivo con festejos personalizados y vista cine Picture-in-Picture (PiP).

Todo corre desde un único servidor C# liviano (`PCMonitor.exe`, compilado nativamente con Windows `.NET Framework 4.x`) sin depender de Node.js, Electron ni frameworks pesados.

---

## Pantallas incluidas

1. **Pantalla 1 — HUD de Hardware**
   - Uso y temperatura de **CPU** y **GPU NVIDIA**, memoria **VRAM**, velocidad de ventilador (`FAN %`), consumo en watts (`PC: W`), uso de **RAM**, estado de discos (`C:` / `E:`) y velocidad de red (`↓ / ↑ Mbps`).
   - Medidor en vivo de **FPS y Frametime** (con promedio, mínimo, máximo, `1% Low` y `0.1% Low`) integrado con MSI Afterburner + RTSS.
2. **Pantalla 2 — Botonera, Audio y Multimedia**
   - Accesos rápidos para abrir/cerrar aplicaciones (**Steam**, **Discord**, **SWGoH** con minimizado automático de EA App a iconos ocultos al cerrar, **Stremio** con cambio automático de salida de audio + pantalla completa, **YouTube Music**, **Administrador de tareas**).
   - **Mezclador de volumen** por aplicación y selector rápido de **salida de audio**.
   - Control multimedia de Windows (SMTC: carátula, barra de progreso interactiva, play/pausa, anterior/siguiente).
   - Modal de **Energía** (bloquear, suspender, reiniciar, apagar y **Atenuado Nocturno OLED**).
3. **Pantalla 3 — Reloj, Clima y Fútbol en Vivo**
   - Reloj OLED con **Pixel Shift** anti-burn-in.
   - **Clima actual y extendido** (Open-Meteo): personaje animado según el clima, resumen de próximas 12 horas y ventana detallada de 7 días.
   - **Fútbol en vivo** con refresco rápido (~5 s en vivo): pestañas `ARG`, `LOS MÁS GRANDES` (Boca + San Martín de Tucumán), `SELECCIONES`, `EUROPA`, `OTROS` y rotación automática (`AUTO`).
   - Tarjetas con etiqueta **`HOY`** resaltada, modal cronológico con goles/tarjetas/cambios, **festejos de gol**, animación de **Campeón** (con motivos especiales para **Boca Juniors**, **Argentina** y **San Martín de Tucumán**), y centro de **Torneos** (Posiciones, Tabla Anual, Goleadores, Asistencias y Llaves con las copas oficiales en `trophies/`).
4. **Pantalla 4 — Vista Cine PiP**
   - Transmisión MJPEG en vivo de la ventana **Picture-in-Picture** de Chrome hacia el celular, con cambio automático al detectarla y controles táctiles estilo YouTube (pausa/play, `±10 s`, scrubber, volumen).

---

## Requisitos

- **Windows 10 / 11** (.NET Framework 4.x incluido de fábrica).
- *(Opcional)* **MSI Afterburner + RivaTuner Statistics Server (RTSS)** para métricas de FPS/Frametime y **GPU NVIDIA** (`nvidia-smi`) para telemetría de placa de video.
- Navegador **Chrome** en el celular (conectado por **USB Tethering** o la misma red Wi-Fi).

---

## Paso a paso: instalación y uso

### 1. Clonar el repositorio
```powershell
git clone https://github.com/guillebrito/PCMonitor.git
cd PCMonitor
```

### 2. Compilar `PCMonitor.exe`
No necesitás instalar Visual Studio. Desde PowerShell dentro de la carpeta del proyecto, ejecutá el compilador `csc.exe` que ya trae Windows:

```powershell
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:winexe /optimize+ /out:'PCMonitor.exe' /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Runtime.dll /r:'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll' /r:'C:\Windows\System32\WinMetadata\Windows.Media.winmd' /r:'C:\Windows\System32\WinMetadata\Windows.Foundation.winmd' /r:'C:\Windows\System32\WinMetadata\Windows.Storage.winmd' 'PCMonitorServer.cs'
```

### 3. Iniciar PCMonitor en la PC
- Ejecutá `Iniciar PCMonitor.bat` (o doble clic en `PCMonitor.exe`).
- La aplicación queda corriendo en el puerto `8080` con su icono en **iconos ocultos** (bandeja del sistema), donde también podés activar **Iniciar con Windows**.

### 4. Abrir en el celular
1. Conectá el celular a la PC por **USB Tethering** *(recomendado por mínima latencia y sin lag)* o asegurate de estar en la misma red Wi-Fi.
2. En la ventana de estado de PCMonitor, copiá o mirá la URL mostrada (ej. `http://192.168.x.x:8080`).
3. Abrila en Chrome en el celular, tocá el menú **`⋮` → Agregar a pantalla de inicio** e iniciá la PWA para usarla en pantalla completa horizontal.

### 5. Atajos rápidos desde el teclado de la PC
- **`Ctrl + RePág`**: cambia a la pantalla anterior en el celular (circular).
- **`Ctrl + AvPág`**: cambia a la pantalla siguiente en el celular (circular).

---

## Estructura del proyecto

```text
PCMonitor/
├── PCMonitorServer.cs      # Servidor HTTP/MJPEG, telemetría, audio, hotkeys y widgets
├── index.html              # Interfaz PWA OLED de 4 pantallas
├── manifest.json           # Configuración PWA (pantalla completa horizontal)
├── icon.svg                # Icono de la aplicación
├── Iniciar PCMonitor.bat   # Lanzador rápido en Windows
├── trophies/               # Trofeos PNG transparentes para las llaves de Torneos
└── .gitignore              # Excluye credenciales y archivos locales
```

> **Nota de seguridad:** Si usás integración local de Discord (`discord.json`) o archivos de estado local (`theme.txt`, `_backup/`), permanecen únicamente en tu PC gracias a `.gitignore` y nunca se suben al repositorio.
