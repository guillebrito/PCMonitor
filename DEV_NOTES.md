# PCMonitor — Notas de Desarrollo (DEV_NOTES)

Referencia técnica breve para futuras conversaciones y mantenimiento.

## 1. Arquitectura y mapa de archivos
- `src/`: servidor HTTP/backend en Windows (**C# 5.0**): telemetría (`nvidia-smi`/RTSS), audio/mezclador, Discord IPC, lanzador y sesiones de juegos, historial térmico, clima/fútbol (`WidgetManager.cs`), simulador demo, respaldo de preferencias y helper JSON (`JsonMini.cs`).
- `src/ui/`: interfaz WinForms dividida (`StatusForm.*.cs`, `AddButtonDialog.cs` con filtro de presets, paleta oscura compartida).
- `ui/`: módulos frontend para WebView/PWA (`core.js`, `futbol.js`, `modals.js`, `styles.css`).
- `index.html`: shell HTML OLED común para APK y PWA.
- `trophies/`: imágenes PNG de copas usadas en la pestaña **Torneos**.
- `android/`: proyecto Android (Gradle + WebView nativo con `PCMonitorNative`).
- `build.ps1`: script único que valida sintaxis JS, espeja assets, compila `PCMonitor.exe` y opcionalmente compila/instala el APK.

## 2. Compilación e instalación
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Apk -Install -Run
```
- Flags combinables: `-Run` (inicia `PCMonitor.exe`), `-Apk` (compila debug APK con Gradle), `-Install` (instala por ADB y otorga permisos).
- **Restricción estricta de C# 5.0** para todo `src/**/*.cs` (compila con `csc.exe` de .NET Framework 4.0):
  - **NO usar**: `$""`, `?.`, miembros con `=>`, `nameof()`, `out var`.
  - Referencias obligatorias: `System.Runtime.dll`, `System.Runtime.WindowsRuntime.dll` y WinMetadata (`Windows.Media.winmd`, `Windows.Foundation.winmd`, `Windows.Storage.winmd`).
- Validación rápida frontend: `node --check ui/core.js`, `ui/futbol.js`, `ui/modals.js`.

## 3. Contrato de seguridad HTTP
- Todas las rutas que modifican estado son **`POST`-only** (acciones, volumen, media, PiP, etc.).
- **CORS** restringido a lista permitida (incluye `http://appassets.androidplatform.net` para WebView nativo y orígenes LAN/localhost).
- **Token opcional** `apiToken` en `config.json`: el cliente lo envía en el header `X-PCMonitor-Token` (configurado desde el selector **IP PC** o `?token=` en la PWA).
- Geolocalización standalone en el celular usa solo **HTTPS**: `https://ipwho.is/` con fallback a `https://get.geojs.io/v1/ip/geo.json`.

## 4. Sincronización de assets (sin OTA)
- `build.ps1` espeja automáticamente `index.html`, `ui/*` y `trophies/*` dentro de `android/app/src/main/assets/`.
- **No existe `cached_index.html` OTA**: el APK siempre carga los assets empaquetados mediante `WebViewAssetLoader`.
- En modo navegador/PWA, `core.js` recarga automáticamente cuando cambia `d.uiVersion`.

## 5. Escalera de `z-index` (frontend)
- `85` / `90`: modales estándar (`#audioHubModal`, `#discordModal`, etc.)
- `92`: **Modo Estadio** y tarjeta **Postgame**
- `95`: banners de eventos (gol, tarjetas, etc.)
- `96`: overlays de campeón / final del partido
- `110`: toast general
- `120`: alertas de **batería** y **hardware** (CPU/GPU/disco)
- `130`: aviso de rotación de pantalla
- `99995`: dim OLED (atenuación)
- `99999`: cortina negra **standby** (`#standbyCurtain`)

## 6. Comportamientos e invariantes clave
- **Stremio:** se abre en el monitor configurado (por defecto el principal), espera **3 s** y envía `F` para pantalla completa.
- **SWGoH / EA:** el cierre automático de SWGoH/EA corre de forma **independiente** de si el botón de SWGoH está presente en la botonera.
- **Historial térmico (`temp_history.json`):** muestrea cada **5 min** (muestras detalladas retenidas **7 días** / máx. `2016`; promedios diarios, semanales y mensuales conservados **2 años** / `730` días y `24` meses); botones de período ordenados **`5m / Día / Sem / Mes`**. Clasificación independiente por carga de CPU y GPU.
- **Escritura atómica:** `WriteFileAtomically` pasa `null` como ruta de backup (no genera archivos `.bak`).
- **Slugs ESPN standalone (`ui/futbol.js`):** incluye `arg.copa_lpf` y `fifa.cwc` para igualar a `WidgetManager.cs`.
- **Puente nativo offline:** al pulsar `phone_screenoff` sin PC se invoca `PCMonitorNative.enterStandbySleep()` además de la cortina negra; en `poll()` offline, si `!hasSavedServerUrl()` y no hay USB activo, se permite escaneo profundo LAN (`nativeDiscoverPcUrl(false)`).
- **Pronóstico horario/diario:** el marcador `"AHORA"` usa `w.weather.current.time` (zona horaria de la ciudad), con fallback a `new Date()`.
- **Reproductor contraíble (Pantalla 2):** el estado se persiste en `localStorage` bajo `pcmon_player_collapsed_v1` (`'1'`/`'0'`) y está incluido en `PREFS_BACKUP_KEYS` (respaldo en `phone_prefs_backup.json`). En `customButtons`, cada botón admite el booleano `collapsedOnly` (default `false`): expandido muestra grilla `4×3` filtrando `collapsedOnly: true`; contraído (rail `54px`) muestra grilla `6×3` con todos los botones habilitados. `applyCustomButtons()` guarda `lastCustomButtonsList` y `renderDeckButtonsForCurrentMode()` fuerza re-render inmediato al alternar.
- **TV por infrarrojo (`phone_tv_power`) y automatización:** `AndroidManifest.xml` declara `TRANSMIT_IR` y `android.hardware.consumerir` (`required="false"`). `PCMonitorBridge.sendTvIr(mode)` transmite códigos Philips a `36 kHz` (botón manual = `"toggle"` RC6 Mode 0 `0x00/0x0C`; `"rc6_off"` = RC6 `0x00/0x3D` solo-apagar; `"on"` = RC5 `0x00/0x3F` solo-encender; también acepta `rc6:addr:cmd` / `rc5:addr:cmd`). `sendTvAutoPower("off"|"on")` dispara ráfagas con `PARTIAL_WAKE_LOCK` y deduplicación de `12 s` (**3× `RC6 0x3D` @ `650 ms`** al apagar/suspender; **4× `RC5 0x3F` @ `700 ms`** al encender/reanudar) y persiste `tv_auto_off_pending_wake` para `consumePendingTvWake()`. Se dispara desde: (1) `Program.cs` (`SystemEvents.PowerModeChanged`, `SessionEnding` y `/api/action` `sleep`/`shutdown`) vía `UsbPhoneWatcher.NotifyPhoneTvPower()` usando intent extra `tv_auto_ir`, (2) `ui/core.js` al detectar caída/reconexión de `PCMonitor.exe`, y (3) `MainActivity.enterStandbySleep()` / `wakeScreenForConnection()`.

## 7. Reglas de Git
- **NUNCA** ejecutar `git commit` ni `git push` automáticamente (solo si el usuario lo pide explícitamente).
- Nunca versionar configs locales, secretos ni builds: `discord.json`, `config.json`, `theme.txt`, `temp_history.json`, `game_sessions.json`, `discord_channels.json`, `recent_games.json`, `phone_prefs_backup.json`, `_backup/`, `*.bak`, `floorplan/`, `PCMonitor.exe`, `android/.gradle/`, `android/app/build/`, `android/local.properties`, `*.apk`.
- Mantener `README.md` actualizado cuando se agreguen o cambien funcionalidades visibles.
