# PCMonitor

Pantalla secundaria **OLED** para usar tu celular Android en horizontal junto a la PC: muestra métricas del sistema, accesos rápidos y control de audio, clima, fútbol en vivo y transmisión Picture-in-Picture (PiP).

Funciona con la **App Android (APK)** o desde Chrome (**PWA**) junto al servidor liviano `PCMonitor.exe` en Windows. Si la PC está apagada, el celular sigue mostrando reloj, clima y fútbol por su cuenta.

---

## ¿Qué trae la app?

1. **Hardware:** monitor en vivo de CPU, GPU, memoria, discos, red y FPS.
2. **Control de la PC:** accesos directos, volumen por aplicación, reproductor multimedia y controles de energía.
3. **Reloj, Clima y Fútbol:** hora, pronóstico, resultados y próximos partidos con alertas en vivo y centro de Torneos.
4. **Vista Cine (PiP):** reproduce en el celular la ventana Picture-in-Picture de Chrome con controles táctiles.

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
No necesitás Visual Studio. Desde PowerShell podés usar el script automático (valida JS, sincroniza `assets\index.html`, compila `src\*.cs` y ejecuta `PCMonitor.exe`):
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Run
```
*(También admite `-Apk` para compilar el APK y `-Install` para instalarlo por ADB.)*

Si preferís compilar solo el ejecutable manualmente con `csc.exe`:
```powershell
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:winexe /optimize+ /out:'PCMonitor.exe' /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Runtime.dll /r:'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll' /r:'C:\Windows\System32\WinMetadata\Windows.Media.winmd' /r:'C:\Windows\System32\WinMetadata\Windows.Foundation.winmd' /r:'C:\Windows\System32\WinMetadata\Windows.Storage.winmd' 'src\*.cs'
```
Queda escuchando en el puerto `8080` en los iconos ocultos de Windows. Opcionalmente podés crear `config.json` (ignorado por Git) para personalizar rutas de apps, puerto, `idleTimeoutSeconds` o `apiToken`.

### 3. Instalar en el celular
- **App Android (APK):**
  1. Verificá que `android/local.properties` apunte a tu Android SDK (ej. `sdk.dir=C:\\Android\\Sdk`).
  2. Compilá e instalá por USB (con Depuración USB activada):
     ```powershell
     cd android
     gradle assembleDebug --no-daemon
     adb install -r "app\build\outputs\apk\debug\app-debug.apk"
     ```
  3. Abrí **PCMonitor** en el celular. Tocando el estado (`LIVE` / `PC APAGADA` en las pantallas 1 o 2) podés guardar la IP de tu PC o usar **Buscar PC automáticamente**.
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
├── src/                 # Servidor modular C# 5.0 (HTTP, telemetría, audio, Discord, PiP, widgets)
├── build.ps1            # Script único: valida JS, sincroniza assets, compila PC y APK
├── index.html           # Interfaz OLED (APK y PWA)
├── trophies/            # Copas PNG para Torneos
├── android/             # Proyecto Android (Gradle + WebView nativo)
├── Iniciar PCMonitor.bat
└── README.md
```
