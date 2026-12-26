# PCMonitor

**Tu celular Android convertido en la pantalla secundaria definitiva para tu escritorio.**

PCMonitor aprovecha un teléfono en horizontal con estética **OLED negra** para darte monitoreo de hardware en vivo, un *Stream Deck* táctil totalmente personalizable, control de música, Discord, clima, fútbol en tiempo real y hasta control remoto infrarrojo para tu TV y aire acondicionado.

---

## Todo lo que podés hacer

### 📊 Monitor de hardware en tiempo real
- Métricas instantáneas de **CPU, GPU, RAM, discos, red y FPS** (compatible con MSI Afterburner / RTSS y NVIDIA).
- **Alertas térmicas** y de espacio en disco configurables desde la PC.
- **Historial gráfico automático** (cada 5 min durante **24 horas** y promedios diarios/semanales/mensuales por 2 años) separado por nivel de carga; tocar la temperatura de CPU o GPU abre la vista combinada de ambos.
- **Resumen post-juego** al cerrar cada partida (sin mezclar sesiones del modo Demo y con borrado individual manteniendo presionado).

### 🎛️ Stream Deck + Reproductor OLED contraíble
- **12 botones en vista normal (`4×3`)** o **18 botones (`6×3`)** al contraer el reproductor a una barra lateral minimalista.
- Reproductor moderno con fondo difuminado, ecualizador animado, carátula y control de volumen integrado.
- **Personalización total desde Windows:** agregá, reordená, coloreá o reemplazá cualquier botón — apps (con **ícono original automático**, incl. WhatsApp), webs, macros de teclado, acciones del celular, **panel Bluetooth nativo en el celular** (indicador visual activo sincronizado con la radio de la PC, lista de dispositivos emparejados, batería real, conectar/desconectar, ON/OFF de radio y acceso al panel de Windows 11) y botones exclusivos para vista contraída.
- **Estética Stealth OLED:** paleta de colores sutil por botón con brillo activo suave pensado para uso nocturno.
- **Lanzador de juegos unificado** (Steam, Xbox, Epic, EA y Ubisoft) con favoritos y detección del juego abierto.
- **Hub de Audio & Mezclador** y controles de energía seguros (*mantener para confirmar*).

### 📡 Control remoto IR para TV y Aire Acondicionado
- Convertí el emisor infrarrojo de tu celular en un **control unificado para TV y aire acondicionado** — funciona **incluso con la PC apagada**.
- **TV:** Power, HDMI, Mute, Info, Volumen, Canal, D-Pad (`▲▼◀▶ OK`), Atrás, Home y Opciones.
- **Aire acondicionado:** Encender/Apagar, temperatura (`16–30°C`), modos (*Frío, Calor, Seco, Ventilador*), velocidad, *Swing*, *Turbo*, *Luz* y **temporizador autónomo** en pasos de 15 min (funciona con la PC apagada y el celular bloqueado).
- **Automatización total:** la TV se apaga únicamente al suspender, reiniciar o apagar la PC (desde la app del celular o desde Windows), y se vuelve a encender al reanudar o prender la PC. Nunca se apaga por desconexiones, reinicios ni reinstalaciones de la app.

### 🎧 Discord Hub en vivo
- Silenciar micrófono, ensordecer o salir de voz en un toque.
- Chips de **canales de voz frecuentes** para entrar directo sin abrir Discord.
- Control de volumen de salida, entrada y **volumen individual por participante**.

### 🎙️ Comandos de Voz (Fase 1A)
- **Activación rápida sin menú:** pasá la mano frente al **sensor de proximidad** del celular o hacé **doble toque** en cualquier barra de sección (`Rendimiento`, `GPU`, `CPU`, `Accesos Rápidos`, `Clima`, etc.).
- **Comandos soportados (es-AR):**
  - **Aire acondicionado (IR):** encender/apagar, temperatura (`16–30°C`), subir/bajar, modos (*frío, calor, seco, ventilador, auto*), velocidad, *turbo/swing/luz/sueño* y temporizador.
  - **TV Philips (IR):** encender/apagar, volumen, mute, canales, HDMI/fuente, menú/inicio, info y atrás.
  - **Apps, Juegos y Botonera:** abrir o cerrar apps integradas y botones personalizados (`"Abrí <app>"` enfoca sin cerrar si ya está abierta; `"Cerrá <app>"` la cierra), abrir el lanzador de juegos o un juego instalado (con **reconocimiento fonético español↔inglés**, coincidencias aproximadas seguras, precarga automática de la biblioteca de juegos y hasta 6 candidatos N-best para títulos como *eFootball*, *f.lux*, *Hollow Knight*, *Hogwarts Legacy*, *The Witcher 2*, etc.), capturas, recorte, portapapeles y escritorio.
  - **Búsquedas Web (Chrome · Monitor 2):** `"Buscá en Google <consulta>"`, `"Googleá <consulta>"`, `"Buscá en YouTube <consulta>"`, `"Buscá en Gemini <consulta>"` y `"Preguntale a Gemini <consulta>"` (siempre se abren en Chrome en el **monitor secundario**). Para el envío automático en Gemini Web, cargá una sola vez la carpeta `chrome-extension-gemini` en `chrome://extensions` (*Modo desarrollador → Cargar descomprimida*).
  - **Audio, Música y Discord:** volumen de PC exacto o relativo, mute, cambio de salida de audio, reproducción multimedia, mute de mic, ensordecer, salir de voz y acceso rápido a hubs.
  - **Fútbol, Clima y Pantallas:** cambiar de pantalla, consultar pronóstico, ver partidos o abrir Modo Estadio de tu equipo favorito.
  - **Celular y Energía PC:** linterna, pantalla apagada, modo noche, brillo, bloquear PC, y **suspender / reiniciar / apagar con confirmación de seguridad (5 s para cancelar)**.
- **Modo autónomo:** los comandos de **Aire, TV, Clima, Fútbol, pantallas y celular** funcionan incluso con la **PC apagada**.
- **Configuración y guía:** activá o desactivá cada disparador y consultá la lista completa de frases desde la pestaña **Voz** (`Ctrl+6`) en la app de PC.

### 🌤️ Reloj, Clima, Fútbol y Modo Cine PiP
- Hora, pronóstico por hora/diario, resultados de fútbol (calendario completo de **Los más grandes** como Boca, San Martín de Tucumán, Inter Miami, etc.), torneos y **Modo Estadio OLED**. Todas las reglas (alertas automáticas de goles, inicio/tiempos, rojas, amarillas, resultado final, festejo de campeón, salto automático a Fútbol, vibración y Modo Estadio) se aplican a cada equipo favorito y se activan o desactivan individualmente desde la app de PC.
- **Modo autónomo:** cuando la PC está apagada, tu escritorio sigue teniendo reloj, clima, fútbol y control IR.
- **Vista Cine (PiP):** seguí un video o stream en el celular mientras usás la pantalla principal.

### ⚡ Diseñado para vivir en tu escritorio
- Conexión estable y automática por **USB / ADB** (también funciona por Wi-Fi o desde Chrome como PWA).
- **Panel de control de escritorio rediseñado:** ventana redimensionable con barra lateral, **3 temas sincronizados PC ↔ celular** (**Matte Slate** técnico con Steel Cobalt, **Moss Carbon** equilibrado en verde salvia y **Midnight Stealth** ultra oscuro nocturno — cambiables desde *Estado* o el menú de la bandeja), barra unificada de cambios sin guardar, atajos (`Ctrl+1..6`, `Ctrl+S`, `Esc`) y **editor visual de Botonera espejo del celular** (`Expandida 4×3` / `Contraída 6×3`) con **arrastrar y soltar (drag-and-drop)** directo para reordenar botones.
- Encendido y apagado automático de pantalla al conectar/desconectar la PC.
- **Modo Demo** integrado y respaldo automático de preferencias.

---

## Instalación rápida

### Requisitos
- **Windows 10 / 11** (.NET Framework 4.x incluido).
- **Celular Android** (recomendado con APK nativo; también funciona en Chrome).
- *(Opcional)* **MSI Afterburner + RTSS** para FPS, **GPU NVIDIA** para métricas avanzadas y **JDK 17 + Android SDK + Gradle** para compilar el APK.

### 3 pasos y listo
1. **Cloná el repositorio:**
   ```powershell
   git clone https://github.com/guillebrito/PCMonitor.git
   cd PCMonitor
   ```
2. **Compilá e instalá todo automáticamente** (servidor PC + APK Android por USB):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1 -Apk -Install -Run
   ```
   *(Usá solo `-Run` si querés iniciar únicamente la app de Windows.)*
3. **Configuralo a tu gusto** desde el ícono de **PCMonitor** en la bandeja de Windows: estado de conexión, **botonera visual drag-and-drop**, reglas automáticas, clima, equipos favoritos, alertas térmicas y simulador demo.

> **Discord (opcional):** creá una app en el [Discord Developer Portal](https://discord.com/developers/applications), agregá `http://localhost` en *OAuth2 → Redirects* y guardá `clientId`, `clientSecret` y `redirectUri` en `discord.json` junto a `PCMonitor.exe`.

> **Atajo útil:** `Ctrl + RePág` / `Ctrl + AvPág` en la PC cambian de pantalla en el celular.

---

## Documentación técnica
Si querés modificar el proyecto, revisar la arquitectura, los protocolos IR o las reglas de compilación, consultá [DEV_NOTES.md](DEV_NOTES.md).
