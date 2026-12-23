# PCMonitor

Pantalla secundaria **OLED** para usar tu celular Android en horizontal junto a la PC: muestra métricas del sistema, accesos rápidos y control de audio, clima, fútbol en vivo y transmisión Picture-in-Picture (PiP).

Funciona con la **App Android (APK)** o desde Chrome (**PWA**) junto al servidor liviano `PCMonitor.exe` en Windows. Si la PC está apagada, el celular sigue mostrando reloj, clima y fútbol por su cuenta.

---

## ¿Qué trae la app?

1. **Hardware, alertas e historial:** monitor en vivo de CPU, GPU, memoria, discos, red y FPS (con polling adaptativo según la pantalla activa); alertas configurables de temperatura CPU/GPU y espacio bajo en disco; historial térmico automático cada 5 min (muestras detalladas retenidas 7 días; promedios diarios, semanales y mensuales conservados por 2 años) con clasificación **independiente** por carga de CPU (`<15%` / `15–54%` / `≥55%`) y GPU (`<15%` / `15–49%` / `≥50%`) y promedios diarios, semanales y mensuales en un **único gráfico** con selector **Ambos / GPU / CPU**, etiquetas `GPU`/`CPU` y puntos coloreados según el nivel de carga, accesible tocando la temperatura de CPU o GPU (`temp_history.json`, ignorado por Git); tarjeta resumen al cerrar un juego (excluyendo SWGoH) e historial de sesiones (`game_sessions.json`, ignorado por Git).
2. **Control de la PC, Celular y Botonera:** accesos rápidos personalizables desde la PC (cualquier botón —incluidos los predeterminados— se puede **cambiar**, **reemplazar** o **eliminar**; color e ícono propios o extraídos automáticamente del `.exe`, estado activo en apps propias, botones **Macro / Atajo de teclado**, catálogo con categoría **Celular** incluyendo **Control IR (TV Philips + Aire Philco/Gree)** [panel ampliado en Pantalla 2 con Power, HDMI, Mute, Info, Volumen, Canal, D-Pad (`▲▼◀▶ OK`), Atrás, Home y Opciones para la TV y On/Off, Temperatura (`16–30°C`), Modos (*Frío/Calor/Seco/Vent*), Velocidad (*Auto/Bajo/Medio/Alto*), *Swing*, *Turbo*, *Sleep* y *Luz* para el aire acondicionado, operativo incluso con la PC apagada, más **apagado y encendido automático de la TV** en ráfaga al apagar/suspender o encender/reanudar la PC — sin apagarla al cerrar `PCMonitor.exe` manualmente o compilar con `build.ps1`], **USB Internet** [tethering RNDIS con reconexión ADB], Wi-Fi, Datos móviles, Bluetooth, Linterna, Brillo, Modo Noche/Eco, Apagar/Captura celular y Notificaciones, además de **Configuración**, apps de Windows y lanzadores), hub de **Audio & Mezclador** compacto, **reproductor multimedia OLED rediseñado y contraíble** (backdrop ambiental difuminado, ecualizador animado al reproducir, volumen compacto inferior y botón **`«` / `»`** que colapsa el reproductor a una barra vertical de `54px` expandiendo la botonera de **`4×3` (12 botones)** a **`6×3` (18 botones)** con 6 accesos extra por defecto: *Vista Cine*, *Modo Noche*, *Cambiar Audio*, *Recorte*, *Escritorio* y *Linterna*, configurable con la casilla **"Solo al contraer reproductor"** en la app de PC), confirmación *hold-to-confirm* para **Suspender / Reiniciar / Apagar**, y **Lanzador de Juegos** (grilla de 5 columnas, cierre tocando fuera, botones rápidos para **Steam, Xbox, Epic, EA y Ubisoft**, filtros por plataforma incluyendo **Ubisoft** y **★ Favoritos** —mantené apretada una carátula para marcar/desmarcar favorito; siempre aparecen primero en el orden en que los agregaste— y botón compacto de orden **🕒 / ↕ A–Z** con `recent_games.json`, ignorado por Git).
3. **Discord Hub:** panel dedicado con botones de **Silenciar Mic**, **Ensordecer** y **Salir de Voz**, chips de **canales de voz frecuentes** para reconectar en un toque (`discord_channels.json`, ignorado por Git), control desplegable de **Audio IPC** (salida `0–200%`, mic `0–100%` y supresión de ruido) y lista horizontal de participantes con avatar y volumen individual. El botón principal en pantalla se ilumina en **verde** al estar en una sala y en **rojo** al estar ensordecido en ella.
4. **Reloj, Clima, Fútbol y Modo Estadio:** hora, pronóstico por hora, resultados con fechas `DÍA DD/MM HH:MM`, equipos de alerta configurables, Torneos y **Modo Estadio** OLED (manual o activación automática con tus favoritos en vivo) con cajón deslizante de **Eventos** en vivo.
5. **Simulador Demo, respaldo y USB:** **Modo Demo** para probar alertas y telemetría sin juegos abiertos, respaldo automático de preferencias del celular en `phone_prefs_backup.json` (ignorado por Git), y túnel ADB fijo (`http://127.0.0.1:8080`) con encendido/apagado automático de pantalla.

---

## Requisitos

- **Windows 10 / 11** (.NET Framework 4.x incluido).
- *(Opcional)* **MSI Afterburner + RTSS** para FPS y **GPU NVIDIA** (`nvidia-smi`).
- **Celular Android:** App **PCMonitor APK** *(recomendada)* o **Chrome**.
- *(Opcional para compilar el APK)* **JDK 17**, **Android SDK** (`platform 34`, `build-tools 34.0.0`), **Gradle 8.7+** y **ADB**.

---

## Instalación y uso

### 1. Clonar el proyecto
```powershell
git clone https://github.com/guillebrito/PCMonitor.git
cd PCMonitor
```

### 2. Compilar e iniciar en la PC
No necesitás Visual Studio. Desde PowerShell podés usar el script automático (valida `ui\*.js` e `index.html`, sincroniza `assets\` y `assets\ui\`, compila `src\**\*.cs` y ejecuta `PCMonitor.exe`):
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Run
```
*(También admite `-Apk` para compilar el APK y `-Install` para instalarlo por ADB.)*

Si preferís compilar solo el ejecutable manualmente con `csc.exe`:
```powershell
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:winexe /optimize+ /out:'PCMonitor.exe' /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Runtime.dll /r:'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll' /r:'C:\Windows\System32\WinMetadata\Windows.Media.winmd' /r:'C:\Windows\System32\WinMetadata\Windows.Foundation.winmd' /r:'C:\Windows\System32\WinMetadata\Windows.Storage.winmd' 'src\*.cs' 'src\ui\*.cs'
```
Queda escuchando en el puerto `8080` en los iconos ocultos de Windows. Su ventana en la PC adapta el tema visual (**OLED**, **Amber** o **Crimson**) en vivo y organiza los ajustes en tres pestañas:
- **Estado y Conexión:** URLs de acceso, estado USB/ADB, selector de tema, inicio con Windows y tiempo de apagado al desconectar USB.
- **Personalización:** panel unificado con **Clima y Fútbol** (ciudad automática/manual, equipos de *"Los más grandes"*, auto-Estadio en vivo y equipos de alerta), **Botonera y Reglas** (reordenar, eliminar o reemplazar cualquier botón, filtro rápido de presets al agregar/cambiar botones, color e ícono propios, **Macros/atajos**, catálogo incluyendo **Ubisoft Connect**, accesos `.exe`/URLs y reglas especiales de Stremio y SWGoH) y **Alertas HW** (umbrales de CPU, GPU y disco). Todo se guarda en `config.json` (ignorado por Git).
- **Simulador Demo:** activación rápida del Modo Demo y botones de prueba (`+ Gol`, `Amarilla`, `Roja`, `Final`, `Iniciar Juego`, `Fin Juego`, `Voz Discord`, `Ensordecer`, `Ver Estadio Demo` y `Reiniciar Demo`).

### 3. Instalar en el celular
- **App Android (APK):**
  1. Verificá que `android/local.properties` apunte a tu Android SDK (ej. `sdk.dir=C:\\Android\\Sdk`).
  2. Compilá e instalá por USB (con Depuración USB activada):
     ```powershell
     cd android
     gradle assembleDebug --no-daemon
     adb install -r "app\build\outputs\apk\debug\app-debug.apk"
     ```
  3. Abrí **PCMonitor** en el celular. Con USB y ADB activos se conecta automáticamente a la IP fija `http://127.0.0.1:8080`. *(Opcional)* Si configuraste `apiToken` en `config.json`, cargalo en el campo **Token API** dentro del selector **IP PC** (o con `?token=` en la PWA); todas las acciones que modifican estado usan `POST` y CORS restringido a la APK/LAN. *(Opcional)* Para que la pantalla se apague físicamente justo a los 20 s al desconectar el cable, habilitá el permiso **Modificar configuración del sistema** para PCMonitor en Android (`build.ps1 -Install` intenta otorgarlo automáticamente por ADB).
- **Navegador / PWA:** conectá el celular por **USB Tethering** o a la misma red Wi-Fi, abrí la URL que muestra `PCMonitor` en Chrome y elegí **Agregar a pantalla de inicio**.

**Atajos desde la PC:** `Ctrl + RePág` / `Ctrl + AvPág` cambian de pantalla en el celular.

---

## Vincular con Discord (opcional)

Para que los botones **Silenciar** y **Ensordecer** se sincronicen en tiempo real con tu Discord de escritorio:

1. Creá una aplicación nueva en el [Discord Developer Portal](https://discord.com/developers/applications).
2. Entrá a **OAuth2**, agregá `http://localhost` en **Redirects** y copiá tu **Client ID** y **Client Secret**.
3. Creá el archivo `discord.json` en la misma carpeta que `PCMonitor.exe`:
   ```json
   {
     "clientId": "TU_CLIENT_ID",
     "clientSecret": "TU_CLIENT_SECRET",
     "redirectUri": "http://localhost"
   }
   ```
4. Abrí Discord en la PC, iniciá `PCMonitor.exe` y aceptá la solicitud de autorización que aparece en Discord. Los tokens se guardan automáticamente en `discord.json` (ignorado por Git).

---

## Estructura del proyecto

```text
PCMonitor/
├── src/                 # Servidor modular C# 5.0 (HTTP, telemetría, audio, Discord IPC, juegos, sesiones, demo, respaldo)
│   └── ui/              # Interfaz WinForms dividida (StatusForm parcial, paleta oscura y diálogos)
├── ui/                  # Módulos frontend (styles.css, core.js, futbol.js, modals.js)
├── build.ps1            # Script único: valida JS, sincroniza assets/ui, compila PC y APK
├── index.html           # Shell HTML OLED (APK y PWA)
├── trophies/            # Copas PNG para Torneos
├── android/             # Proyecto Android (Gradle + WebView nativo)
├── Iniciar PCMonitor.bat
├── DEV_NOTES.md         # Referencia técnica interna (arquitectura, C# 5.0, CORS, z-index, reglas Git)
└── README.md
```
