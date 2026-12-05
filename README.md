# PCMonitor

Monitor secundario y centro de control **OLED** para usar el celular como pantalla auxiliar de tu PC en modo horizontal: telemetría de hardware en tiempo real, botonera multimedia/apps, clima, fútbol en vivo con festejos personalizados, alertas de batería del celular y vista cine Picture-in-Picture (PiP).

Podés usarlo desde el navegador como **PWA** o mediante la **App Android nativa (APK)** incluida en `android/`, que además funciona de forma autónoma cuando la PC está apagada.

Todo corre en la PC desde un único servidor C# liviano (`PCMonitor.exe`, compilado nativamente con Windows `.NET Framework 4.x`) sin depender de Node.js, Electron ni frameworks pesados.

---

## Pantallas incluidas

1. **Pantalla 1 — HUD de Hardware**
   - Uso y temperatura de **CPU** y **GPU NVIDIA**, memoria **VRAM**, velocidad de ventilador (`FAN %`), consumo en watts (`PC: W`), uso de **RAM**, estado de discos (`C:` / `E:`) y velocidad de red (`↓ / ↑ Mbps`).
   - Medidor en vivo de **FPS y Frametime** (con promedio, mínimo, máximo, `1% Low` y `0.1% Low`) integrado con MSI Afterburner + RTSS.
2. **Pantalla 2 — Botonera, Audio y Multimedia**
   - Accesos rápidos para abrir/cerrar aplicaciones (**Steam**, **Discord**, **SWGoH** con minimizado automático de EA App a iconos ocultos al cerrar, **Stremio** con cambio automático de salida de audio + pantalla completa, **YouTube Music**, **Administrador de tareas**).
   - **Mezclador de volumen** por aplicación y selector rápido de **salida de audio**.
   - Control multimedia de Windows (SMTC: carátula, barra de progreso interactiva, play/pausa, anterior/siguiente).
   - Modal de **Energía** (bloquear, suspender, reiniciar, apagar, **Atenuado Nocturno**, **Modo Ahorro / Eco** y selector de **Brillo de pantalla** nativo en Android).
3. **Pantalla 3 — Reloj, Clima y Fútbol en Vivo**
   - Reloj OLED con **Pixel Shift** anti-burn-in.
   - **Clima actual y extendido** (Open-Meteo): personaje animado según el clima, resumen de próximas 12 horas y ventana detallada de 7 días.
   - **Fútbol en vivo** con refresco rápido (~5 s en vivo): pestañas `ARG`, `LOS MÁS GRANDES` (Boca + San Martín de Tucumán), `SELECCIONES`, `EUROPA`, `OTROS` y rotación automática (`AUTO`).
   - Tarjetas con etiqueta **`HOY`** resaltada, vista detallada de partido bajo demanda (marcador y reloj ampliados, toggle de **Sustituciones**, **Estadísticas** y **Alineaciones**), **festejos de gol**, animación de **Campeón** (con motivos especiales para **Boca Juniors**, **Argentina** y **San Martín de Tucumán**), y centro de **Torneos** (Posiciones, Tabla Anual, Goleadores, Asistencias y Llaves con las copas oficiales en `trophies/`).
4. **Pantalla 4 — Vista Cine PiP**
   - Transmisión MJPEG en vivo de la ventana **Picture-in-Picture** de Chrome hacia el celular, con cambio automático al detectarla y controles táctiles estilo YouTube (pausa/play, `±10 s`, scrubber, volumen).

---

## App Android Nativa (APK) y Modo PC Apagada

El proyecto incluye una app Android nativa en `android/` (`com.guillebrito.pcmonitor`, `minSdk 24`, `targetSdk 34`) como alternativa completa a Chrome/PWA:

- **Pantalla completa OLED real:** orientación horizontal automática (`sensorLandscape`), barras del sistema ocultas (modo inmersivo), soporte de notch/recorte (`shortEdges`) y pantalla encendida permanente mientras está abierta (`FLAG_KEEP_SCREEN_ON`).
- **Optimización de batería y temperatura:** control real de **brillo de pantalla** por hardware (incluyendo bajada de retroiluminación con **Atenuado Nocturno**), **Modo Ahorro (Eco)** desde el modal de Energía, pausa automática de WebView/timers y animaciones al minimizar o cambiar de pantalla, polling adaptativo con backoff exponencial si la PC está apagada, y transmisión **HTTP Keep-Alive + GZip** con deduplicación de cuadros repetidos en PiP.
- **Activos locales y actualización silenciosa:** incluye `index.html` y los trofeos `trophies/*.png` empaquetados localmente para cargar al instante; cuando detecta la PC conectada, descarga y cachea en segundo plano cualquier actualización nueva de `index.html` sin necesidad de recompilar el APK.
- **Modo PC Apagada (autónomo):** si la PC no responde, el indicador de conexión pasa a **`PC APAGADA`**, aterriza suavemente en la **Pantalla 3** y sigue mostrando **Reloj, Clima, Fútbol en vivo, festejos de gol/campeón y Torneos** consultando Open-Meteo y ESPN directamente desde el internet del celular. Cuando encendés la PC, vuelve automáticamente a modo **`LIVE`**.
- **Configuración de IP y auto-descubrimiento:** tocando el indicador de estado (`LIVE` / `PC APAGADA` en las pantallas 1 o 2) se abre el modal para ingresar la IP/URL del servidor o usar **Buscar PC automáticamente** (escanea USB tethering y red local en el puerto `8080`).

---

## Indicador y Alertas de Batería (4 niveles)

- **Indicador visible en las 4 pantallas:** muestra el porcentaje y estado de carga del celular en las pantallas 1, 2, 3 y en el HUD de Vista Cine PiP (con estados visuales para carga en verde con rayo, `<= 50%` ámbar, `<= 20%` naranja-rojo y `<= 10%` carmesí pulsante). Funciona mediante el puente nativo de Android (`ACTION_BATTERY_CHANGED`) y con fallback estándar del navegador (`navigator.getBattery()`).
- **Sistema de alertas en 4 niveles** *(con histéresis para no repetir avisos)*:
  1. **90% (aviso suave, sin vibración):** banner temporal (~6 s) al llegar cargando a `>= 90%` (*"Batería al 90% · Podés desconectar"*) o al bajar descargando a `<= 90%`.
  2. **50% (aviso suave, sin vibración):** banner temporal (~6 s) al descargar a `<= 50%`.
  3. **20% (alerta fuerte + vibración):** banner destacado naranja-rojo (~12 s o tocando para cerrar) con patrón de vibración nativa al descargar a `<= 20%`.
  4. **10% (alerta crítica + vibración intensa):** banner carmesí pulsante **persistente** (permanece visible hasta tocarlo o conectar el cargador) con vibración nativa prolongada.
  - Al enchufar el cargador, cualquier alerta activa de `20%` o `10%` se cierra automáticamente.

---

## Requisitos

- **Windows 10 / 11** (.NET Framework 4.x incluido de fábrica).
- *(Opcional)* **MSI Afterburner + RivaTuner Statistics Server (RTSS)** para métricas de FPS/Frametime y **GPU NVIDIA** (`nvidia-smi`) para telemetría de placa de video.
- **En el celular:** App Android **PCMonitor APK** *(recomendada)* o navegador **Chrome** (por **USB Tethering** o la misma red Wi-Fi).
- *(Opcional, solo para compilar el APK)* **JDK 17**, **Android SDK** (`platforms;android-34`, `build-tools;34.0.0`), **Gradle 8.7+** y **ADB** (`platform-tools`).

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

### 4. Abrir en el celular (Opción A: App Android APK — Recomendada)
1. Asegurate de tener `E:\PCMonitor\android\local.properties` apuntando a tu Android SDK (por ejemplo `sdk.dir=C:\\Android\\Sdk`) y sincronizados `index.html` y `trophies/*.png` en `android/app/src/main/assets/`.
2. Compilá el APK debug desde `android/`:
   ```powershell
   cd android
   gradle assembleDebug --no-daemon
   ```
   El APK generado queda en `android\app\build\outputs\apk\debug\app-debug.apk`.
3. Instalalo en el celular por USB (con Depuración USB habilitada):
   ```powershell
   adb install -r "android\app\build\outputs\apk\debug\app-debug.apk"
   ```
4. Abrí **PCMonitor** en el celular. Si la PC está conectada por **USB Tethering** o Wi-Fi, podés tocar el indicador de conexión en pantalla 1 o 2 para usar **Buscar PC automáticamente** o guardar la IP manualmente; si la PC está apagada, funciona igual en **Modo PC Apagada** con Reloj, Clima y Fútbol.

### 5. Abrir en el celular (Opción B: Chrome / PWA)
1. Conectá el celular a la PC por **USB Tethering** *(recomendado por mínima latencia y sin lag)* o asegurate de estar en la misma red Wi-Fi.
2. En la ventana de estado de PCMonitor, copiá o mirá la URL mostrada (ej. `http://192.168.x.x:8080`).
3. Abrila en Chrome en el celular, tocá el menú **`⋮` → Agregar a pantalla de inicio** e iniciá la PWA para usarla en pantalla completa horizontal.

### 6. Atajos rápidos desde el teclado de la PC
- **`Ctrl + RePág`**: cambia a la pantalla anterior en el celular (circular).
- **`Ctrl + AvPág`**: cambia a la pantalla siguiente en el celular (circular).

---

## Estructura del proyecto

```text
PCMonitor/
├── PCMonitorServer.cs      # Servidor HTTP/MJPEG, telemetría, audio, hotkeys y widgets
├── index.html              # Interfaz OLED de 4 pantallas (PWA + modo autónomo APK)
├── manifest.json           # Configuración PWA (pantalla completa horizontal)
├── icon.svg                # Icono de la aplicación
├── Iniciar PCMonitor.bat   # Lanzador rápido en Windows
├── trophies/               # Trofeos PNG transparentes para las llaves de Torneos
├── android/                # Proyecto Gradle Java de la App Android nativa (APK)
│   └── app/src/main/       # MainActivity, PCMonitorBridge, manifest, iconos y assets/
├── README.md               # Documentación del proyecto
└── .gitignore              # Excluye credenciales, binarios y builds locales
```

> **Nota de seguridad y builds locales:** `.gitignore` protege y excluye del repositorio `discord.json`, `_backup/`, `theme.txt`, `PCMonitor.exe`, `android/.gradle/`, `android/app/build/`, `android/local.properties` y `*.apk`, para que nunca se suban tokens, estados locales ni artefactos compilados.
