# PCMonitor — Notas de Desarrollo (DEV_NOTES)

Referencia técnica breve para futuras conversaciones y mantenimiento.

## 1. Arquitectura y mapa de archivos
- `src/`: servidor HTTP/backend en Windows (**C# 5.0**): telemetría (`nvidia-smi`/RTSS), audio/mezclador, **Bluetooth nativo (`BluetoothManager.cs` vía `BluetoothAPIs.dll`, `setupapi.dll`, `Windows.Devices.Radios` e `IKsControl`)**, Discord IPC, lanzador y sesiones de juegos, historial térmico, clima/fútbol (`WidgetManager.cs`), simulador demo, respaldo de preferencias y helper JSON (`JsonMini.cs`).
- `src/ui/`: interfaz WinForms rediseñada en **Matte Slate + Steel Cobalt (`#5A9BF6`)** (`StatusForm.*.cs`, `DeckVisualCanvas.cs` espejo móvil `4×3`/`6×3` con drag-and-drop, `AddButtonDialog.cs` con hover y empty state, controles GDI+ `DoubleBuffered` y barra de título oscura vía `DwmSetWindowAttribute`).
- `ui/`: módulos frontend para WebView/PWA (`core.js`, `futbol.js`, `modals.js`, `voice.js`, `styles.css`).
- `index.html`: shell HTML OLED común para APK y PWA.
- `android/`: proyecto Android (Gradle + WebView nativo con `PCMonitorNative`).
- `build.ps1`: script único que valida sintaxis JS, espeja assets, compila `PCMonitor.exe` y opcionalmente compila/instala el APK.

## 2. Compilación e instalación
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Apk -Install -Run
```
- Flags combinables: `-Run` (inicia `PCMonitor.exe`), `-Apk` (compila debug APK con Gradle), `-Install` (instala por ADB y otorga permisos).
- **Restricción estricta de C# 5.0** para todo `src/**/*.cs` (compila con `csc.exe` de .NET Framework 4.0):
  - **NO usar**: `$""`, `?.`, miembros con `=>`, `nameof()`, `out var`.
  - Referencias obligatorias: `System.Runtime.dll`, `System.Runtime.WindowsRuntime.dll` y WinMetadata (`Windows.Media.winmd`, `Windows.Foundation.winmd`, `Windows.Storage.winmd`, `Windows.Devices.winmd`).
- Validación rápida frontend: `node --check ui/core.js`, `ui/futbol.js`, `ui/modals.js`, `ui/voice.js`.

## 3. Contrato de seguridad HTTP
- Todas las rutas que modifican estado son **`POST`-only** (acciones, volumen, media, PiP, etc.).
- **CORS** restringido a lista permitida (incluye `http://appassets.androidplatform.net` para WebView nativo y orígenes LAN/localhost).
- **Token opcional** `apiToken` en `config.json`: el cliente lo envía en el header `X-PCMonitor-Token` (configurado desde el selector **IP PC** o `?token=` en la PWA).
- Geolocalización standalone en el celular usa solo **HTTPS**: `https://ipwho.is/` con fallback a `https://get.geojs.io/v1/ip/geo.json`.

## 4. Sincronización de assets (sin OTA)
- `build.ps1` espeja automáticamente `index.html` y `ui/*` dentro de `android/app/src/main/assets/`.
- **No existe `cached_index.html` OTA**: el APK siempre carga los assets empaquetados mediante `WebViewAssetLoader`.
- En modo navegador/PWA, `core.js` recarga automáticamente cuando cambia `d.uiVersion`.

## 5. Escalera de `z-index` (frontend)
- `90`: modales estándar (`#audioHubModal`, `#discordModal`, `#irRemoteModal`, etc.)
- `91`: mini-modal **Temporizador del Aire** (`#acTimerModal`)
- `92`: **Modo Estadio** y tarjeta **Postgame**
- `95`: banners de eventos (gol, tarjetas, etc.)
- `96`: overlays de campeón / final del partido
- `105`: overlay de comandos de voz (`#voiceOverlay`)
- `110`: toast general
- `120`: alertas de **batería** y **hardware** (CPU/GPU/disco)
- `130`: aviso de rotación de pantalla
- `99995`: dim OLED (atenuación)
- `99999`: cortina negra **standby** (`#standbyCurtain`)

## 6. Comportamientos e invariantes clave
- **Stremio:** se abre en el monitor configurado (por defecto el principal), espera **3 s** y envía `F` para pantalla completa.
- **SWGoH / EA:** el cierre automático de SWGoH/EA corre de forma **independiente** de si el botón de SWGoH está presente en la botonera.
- **Historial térmico (`temp_history.json`):** muestrea cada **5 min** (muestras detalladas retenidas **24 horas** / máx. `288`; promedios diarios, semanales y mensuales conservados **2 años** / `730` días y `24` meses); botones de período ordenados **`5m / Día / Sem / Mes`**. Clasificación independiente por carga de CPU y GPU.
- **Historial de sesiones (`game_sessions.json`):** `postGameTracker.isDemo` en `ui/modals.js` + guarda `DemoSimulator.Enabled` en `GameSessionsManager.AddSessionJson` evitan que las sesiones simuladas (`Cyberpunk 2077`) se guarden al salir de la Demo. Borrado individual vía pulsación larga (`550ms`, inline confirm) → `POST /api/sessions/delete?endedAt=...&game=...`.
- **Escritura atómica:** `WriteFileAtomically` pasa `null` como ruta de backup (no genera archivos `.bak`).
- **Slugs ESPN standalone (`ui/futbol.js`):** incluye `arg.copa_lpf` y `fifa.cwc` para igualar a `WidgetManager.cs`.
- **Puente nativo offline:** al pulsar `phone_screenoff` sin PC se invoca `PCMonitorNative.enterStandbySleep()` además de la cortina negra; en `poll()` offline, si `!hasSavedServerUrl()` y no hay USB activo, se permite escaneo profundo LAN (`nativeDiscoverPcUrl(false)`).
- **Pronóstico horario/diario:** el marcador `"AHORA"` usa `w.weather.current.time` (zona horaria de la ciudad), con fallback a `new Date()`.
- **Reproductor contraíble (Pantalla 2):** el estado se persiste en `localStorage` bajo `pcmon_player_collapsed_v1` (`'1'`/`'0'`) y está incluido en `PREFS_BACKUP_KEYS` (respaldo en `phone_prefs_backup.json`). En `customButtons`, cada botón admite el booleano `collapsedOnly` (default `false`): expandido muestra grilla `4×3` filtrando `collapsedOnly: true`; contraído (rail `54px`) muestra grilla `6×3` con todos los botones habilitados. `applyCustomButtons()` guarda `lastCustomButtonsList` y `renderDeckButtonsForCurrentMode()` fuerza re-render inmediato al alternar.
- **Bluetooth rápido e íconos nativos automáticos:** el botón built-in `bluetooth` abre el panel rápido de Windows 11 vía `explorer.exe ms-actioncenter:controlcenter/bluetooth`. `/api/icon/custom?id=...` resuelve automáticamente íconos originales de apps built-in (`ResolveBuiltinAppIconPath`: `stremio`, `discord`, `ytmusic`, `taskmgr`, `explorer`, `calc`, `notepad`) además de `.exe`/`.ico`/`.png` personalizados (`ExtractExeIconPng` incluye fallback `new Icon(path, 128, 128)` para `.ico`). En frontend, `ensureBuiltinNativeIcon` y `BUILTIN_NATIVE_ICON_IDS` cargan el `<img>` con fallback al SVG y `syncSwgohIconSrc` reintenta íconos `img.sd-app-icon[data-icon-id]` al reconectar. La paleta Stealth OLED (`ui/styles.css`) asigna tintes sutiles por botón (`:not(.has-color)`) con estados `.is-open`/`.active-mute`/`.flash` suavizados (`bg 0.10–0.13`, glow `10px @ 0.20–0.24`).
- **Control IR unificado (`phone_tv_power` — TV Philips + Aire Philco/Gree):** `AndroidManifest.xml` declara `TRANSMIT_IR`, `SCHEDULE_EXACT_ALARM` y `android.hardware.consumerir` (`required="false"`), más el receiver `AcTimerReceiver`. En `PCMonitorBridge.java`: (a) `sendTvIr(mode)` transmite Philips `36 kHz` (`"toggle"` RC6 `0x00/0x0C`; `"rc6_off"` RC6 `0x00/0x3D`; `"on"` RC5 `0x00/0x3F`; controles de 1 trama `"vol_up"` `0x10`, `"vol_down"` `0x11`, `"tv_mute"` `0x0D`, `"tv_info"` `0x0F`, `"ch_up"` `0x20`, `"ch_down"` `0x21`, `"tv_source"` `0x38`, `"tv_home"` `0x54`, `"tv_back"` `0x0A`, `"tv_options"` `0x40`, `"tv_up"` `0x58`, `"tv_down"` `0x59`, `"tv_left"` `0x5A`, `"tv_right"` `0x5B`, `"tv_ok"` `0x5C`; y `rc6:addr:cmd` / `rc5:addr:cmd`). (b) `buildKelvinator128Pattern(...)` / `sendAcGreeFull(...)` transmiten **Kelvinator/Gree 128-bit** (2 bloques `0x50`/`0x70`, `38 kHz`, siempre estado completo discreto; estado persistido en `pcmon_ac_state_v1` e incluido en `PREFS_BACKUP_KEYS`). (c) Temporizador autónomo de aire (`setAcTimer` / `cancelAcTimer` / `getAcTimerState`): usa `AlarmManager.setAlarmClock(...)` (fallback `setExactAndAllowWhileIdle`) → `AcTimerReceiver` con `goAsync()`, `PARTIAL_WAKE_LOCK` y ráfaga de **3× Kelvinator 128-bit @ `700 ms`** para funcionar con la PC apagada y el celular bloqueado. (d) `sendTvAutoPower("off"|"on", forceExplicit)` dispara ráfagas con `PARTIAL_WAKE_LOCK` y dedup `12 s` (**3× `RC6 0x3D` @ `650 ms`** al apagar/reiniciar/suspender; **4× `RC5 0x3F` @ `700 ms`** al encender/reanudar). El apagado automático de la TV se dispara **únicamente** por eventos explícitos de energía de la PC (suspender, reiniciar o apagar desde Windows — `SessionEndReasons.SystemShutdown` / `PowerModes.Suspend` — o desde el menú de energía de la app conectado), y **nunca** por fallos de polling, desconexión USB, standby de pantalla del celular ni cierre/reinstalación de la app. Al reconectar, `poll()` solo llama `consumePendingTvWake()`.
- **Comandos de Voz (Fase 1A — `ui/voice.js`):** `AndroidManifest.xml` agrega `RECORD_AUDIO` (otorgado en `build.ps1 -Install`) y `PCMonitorBridge.java` usa `SpeechRecognizer` nativo (`es-AR`, resultados parciales + hasta 4 candidatos) con fallback a Web Speech API en navegador. En `MainActivity.java`, `Sensor.TYPE_PROXIMITY` usa detección de gesto **anti-accidental** (`near → far` entre `40–950 ms`, cooldown `1800 ms`, desregistrado en pausa/standby). En `config.json`, `voiceProximityEnabled` y `voiceDoubleTapEnabled` (default `true`) se exponen al cliente bajo `"voice":{"proximity":...,"doubleTap":...}` y se sincronizan con `localStorage` (`PREFS_BACKUP_KEYS`). El overlay `#voiceOverlay` vive en `z-index: 105` (encima de modales y debajo de toast/alertas), soporta confirmación cancelable de 5 s para energía PC y se configura desde la **6.ª pestaña WinForms (`StatusForm.Voice.cs`, `Ctrl+6`)** con guía de comandos integrada. Para búsquedas por voz, `POST /api/search?engine=google|youtube|gemini&q=...` (`IsExclusiveWriteRoute`, `POST`-only) abre Chrome en el **monitor secundario** (`OpenUrlOnSecondaryMonitor`); en Gemini usa `#pcmon_q=...` junto con la micro-extensión MV3 `chrome-extension-gemini/` (`manifest.json` + `content.js`).

## 7. Reglas de Git
- **NUNCA** ejecutar `git commit` ni `git push` automáticamente (solo si el usuario lo pide explícitamente).
- Nunca versionar configs locales, secretos ni builds: `discord.json`, `config.json`, `theme.txt`, `temp_history.json`, `game_sessions.json`, `discord_channels.json`, `recent_games.json`, `phone_prefs_backup.json`, `_backup/`, `*.bak`, `floorplan/`, `PCMonitor.exe`, `android/.gradle/`, `android/app/build/`, `android/local.properties`, `*.apk`.
- Mantener `README.md` actualizado cuando se agreguen o cambien funcionalidades visibles.
