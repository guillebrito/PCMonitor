# PCMonitor — Sistema de Diseño Unificado (`DESIGN.md`)

> Especificación de producto e ingeniería visual para **Móvil / WebView (`index.html`, `ui/*`)** y **Escritorio WinForms (`src/ui/*.cs`)**.  
> **Estado:** Aprobado (5 decisiones de diseño cerradas en Sección 8).  
> **Invariantes preservados:** ver [DEV_NOTES.md](file:///E:/PCMonitor/DEV_NOTES.md) (C# 5.0 estricto en `.NET 4.x`, escalera de `z-index`, 4 pantallas móviles, reproductor contraíble `pcmon_player_collapsed_v1`, control IR/temporizador de aire y `temp_history.json` con `5m / Día / Sem / Mes`).

---

## 1. Diagnóstico ejecutivo (Auditoría actual Móvil + Escritorio)

Resumen de los defectos concretos detectados en la auditoría de **Escritorio WinForms** y **Móvil / WebView** (`6,751` líneas en `ui/styles.css`, `1,060+` líneas en `index.html`, `src/ui/*.cs`):

| Dimensión | Móvil / WebView (`index.html`, `ui/*`) | Escritorio WinForms (`src/ui/*.cs`) |
| --- | --- | --- |
| **Colores, gradientes y ruido** | `249` hex distintos, `107` gradientes, `121` `box-shadow` activos, `20` `text-shadow`. Pantalla 1 mezcla verde/cian/violeta; Stream Deck asigna **9 neones distintos** (`L2574–L2707`); Fútbol tiene `24` `.comp-tag.*` arcoíris (`L719–L742`). Usa `8` `#000000` y `56` `#FFFFFF`. | Temas neón por defecto (`OLED NEON`: `#00E5FF` + `#00E676`; `CYBER AMBER`: `#F59E0B`; `CRIMSON CARBON`: `#FF3D57`). `Accent`/`Accent2` saturan header, badges, **todos** los títulos de card, bordes de `2px`, `MenuItemBorder` y tags. |
| **Glassmorphism y blur** | `3` reglas `backdrop-filter: blur(...)` (`L1946`, `L2199`, `L6053`) + `filter: blur(22px) saturate(1.3)` en carátula (`L1896`), costosas en Xiaomi Mi A1 WebView. | N/A en GDI+, pero inputs `FixedSingle` y `CheckBox` nativos filtran cromo claro del SO sobre fondo oscuro. |
| **Tipografía descontrolada** | `50` tamaños distintos (bajan hasta `6.8px`–`9.5px`, ilegibles a distancia de escritorio) y `7` pesos (`500`–`950`, **cero** `400` regular: todo en negrita). | `16` tamaños en `25` instancias `Font` (`7.4pt` a `15.5pt`). Micro-etiquetas de `7.4–7.8pt` en listas/badges (`StatusForm.Main.cs:145–163`, `AddButtonDialog.cs:61–68`). |
| **Grilla 8px y radios** | **`411` de `463` (88.8%)** declaraciones `padding`/`margin`/`gap` fuera de la grilla de 8px (incluye `5.5px`, `2.5px`, `-6.5px`). `25` valores distintos de `border-radius` (hasta asimétricos `16px 4px`). | Márgenes (`12/14/16px`), huecos (`4/6/8/12px`) y filas (`24`–`38px`) arbitrarios. **9 alturas** de botón (`22` a `34px`) y radios `0px` rígidos en todo. |
| **Ergonomía y touch targets** | Controles críticos muy por debajo de `44×44px`: `.dots` **`7×7px`**, `.vol-step-btn` `22×22px`, `.vol-btn` `24×24px`, `.f-tab` `~16px`, `.th-pill` `~22px`, `.player-collapse-btn` `26×26px`, `.ir-*` `38–40px`, `.pip-*` `42px`. Acciones en el borde **superior**. | Ventana fija `620×562` **no redimensionable** (`FixedSingle`, sin `MaximizeBox`). Doble fila de pestañas horizontales con gramáticas opuestas (línea inferior vs pill sólida). Botonera `292px` + editor `238px` trunca nombres y tipos (`"builtin"`). |
| **Contenedores anidados** | `35` bordes `>=1.5px`. Cards dentro de cards: `.card > .fps-stats-box / .disk-item`, `.audio-modal-box > .dc-section-card`, `.power-modal-box > .ir-col > .ir-rocker`. `107` líneas con `style=""` en `index.html`. | Form → `NavStripPanel` (1px) → `SubNavPanel` (1px) → `CardPanel` (1–2px) → `Padding(1)` → `BorderStyle.FixedSingle`. |
| **Estados, movimiento y contraste** | `0` skeletons/spinners (solo `"Cargando..."`). **Bug silencioso:** `core.js:L97` llama `showToast(..., 'error')`, pero `showToast(msg)` (`L594`) ignora el 2° argumento. `73/74` transiciones fuera de regla + `23` `@keyframes` infinitos. `#64748b` (`4.11:1`) y `#475569` (`2.58:1`) fallan AA. Sin `prefers-reduced-motion`. | `RefreshInfo()` traga errores (`catch {}`). Sin placeholders, sin empty states en `PresetList`/`ButtonsListBox`, sin dirty guard al cerrar, sin atajos de teclado (`Ctrl+S`, `Esc`, `Ctrl+1..5`). `CheckBox` + botón `danger` duplican `"Quitar regla"`. |
| **Bifurcación de temas y overflow** | `32` overrides `body[data-theme="..."]` que mutan tipografía, radios, scanlines y rayas diagonales. `.bk-grid.cols-3/4` (`640px`/`770px`) desbordan horizontalmente. Portrait bloqueado por `.rotate-overlay`. | `3` paletas con nombres neón y color duro `Color.FromArgb(31,41,55)` en `CardPanel`. `Header` con `AutoSize` colisiona con badges fijos al escalar DPI. |

---

## 2. Principios rectores ("Anti-AI Slop")

Reglas **obligatorias y verificables** en code review para ambas plataformas:

1. **Cero neón, cero gradientes decorativos, cero glassmorphism.**
   - Prohibidos `linear-gradient` / `radial-gradient` / `repeating-linear-gradient` en fondos, barras de progreso, botones o tarjetas.
   - Prohibidos `backdrop-filter: blur(...)`, `filter: blur(...)` en carátulas/paneles, `text-shadow` luminosos y `box-shadow` de halo difuso.
   - Sin texturas artificiales (`scanlines`, rayas de fibra de carbono, corner brackets decorativos `::before`/`::after`).
2. **Separación tonal plana + divisores `1px`.**
   - La jerarquía visual nace de **3 planos tonales mate** (`Base` → `Surface` → `Elevated`) y divisores `1px solid` de bajo contraste.
   - Prohibido anidar tarjetas con borde dentro de tarjetas con borde (máximo **1 nivel** de contenedor visual; adentro se usan filas y divisores `1px`).
3. **Disciplina cromática 60/30/10.**
   - **Un único acento primario** en toda la aplicación. Prohibido el arcoíris por botón en Stream Deck, los 24 colores de liga en Fútbol o mezclar verde/cian/violeta en Telemetría.
   - Colores semánticos (`ok` / `warn` / `error`) reservados **exclusivamente** para estados, alertas o umbrales reales (nunca decoración).
4. **Cero `#000000` y cero `#FFFFFF` puros.**
   - Tanto en fondos como en textos, usar tonos mate ligeramente templados para evitar halación OLED y fatiga visual nocturna.
5. **Tipografía contenida.**
   - Máximo **2 familias**, **4 tamaños** y **2 pesos** (`400` Regular + `600` Semibold). Prohibido poner todo en negrita (`700/800/900`) o usar mayúsculas gritadas en títulos de sección/tarjetas.
6. **Cero emojis decorativos en encabezados, navegación y botones de control.**
   - Reemplazar todos los emojis de chrome (`⏱`, `📋`, `📊`, `🌡️`, `🎨`, etc.) por íconos vectoriales SVG monocromos `16px/20px` (`stroke-width: 1.75`) o íconos nativos de app (`.exe`/`.ico` en Stream Deck, invariante existente). Excepción permitida: contenido generado por el usuario o banderas de datos externos si no tienen SVG local.
7. **Todo control interactivo es accesible y honesto.**
   - Objetivo táctil mínimo **`44×44px`** en móvil, estados `hover / focus-visible / active / disabled` en escritorio, atajos de teclado estándar, y estados explícitos de **vacío, carga y error** en cada vista.
8. **Movimiento funcional y calmo.**
   - Transiciones de `150ms–250ms` con `cubic-bezier(0.2, 0, 0, 1)`. Cero animaciones infinitas decorativas. Respetar `prefers-reduced-motion: reduce`.

---

## 3. Sistema de Color 60/30/10 (HEX exactos + WCAG 2.1 verificado)

Paleta unificada **Matte Slate** (carbón neutro mate de instrumento técnico). Todos los ratios fueron **calculados matemáticamente** según la fórmula de luminancia relativa WCAG 2.1:

### 3.1 Tokens de color

| Proporción | Token CSS | Uso en WinForms (`UiPalette`) | HEX | Función estricta |
| --- | --- | --- | --- | --- |
| **60% Base** | `--bg-base` | `Bg` | `#111317` | Fondo global de ventana / viewport. Mate, sin tinte violeta ni `#000000`. |
| **30% Superficie** | `--bg-surface` | `Surface` | `#181B21` | Sidebar escritorio, cards principales, modales, reproductor. |
| **30% Elevación** | `--bg-elevated` | `Elevated` | `#20242C` | Tiles del Stream Deck, inputs, filas seleccionadas neutras, popovers. |
| **30% Interacción** | `--bg-hover` | `Hover` | `#282D37` | Estado `hover`/`pressed` de controles neutros y filas de lista. |
| **30% Divisores** | `--border-subtle` | `BorderSubtle` | `#2A2F3A` | Divisores horizontales/verticales `1px` y contorno suave de cards (decorativo). |
| **30% Borde medio** | `--border-strong` | `BorderStrong` | `#434C5E` | Separadores de cabecera/footer y bordes de estado activo neutro. |
| **30% Borde UI** | `--border-control` | `BorderControl` | `#677286` | Bordes de inputs, toggles inactivos y botones secundarios (cumple **>= 3:1**). |
| **Texto 1°** | `--text-primary` | `TextPrimary` | `#E6E8ED` | Títulos, métricas principales, labels activos. |
| **Texto 2°** | `--text-secondary` | `TextSecondary` | `#A6AEBD` | Cuerpo secundario, subtítulos, nav inactiva, encabezados de tabla. |
| **Texto 3°** | `--text-muted` | `TextMuted` | `#8B94A6` | Metadatos, placeholders, etiquetas de eje, timestamps. |
| **Texto deshab.** | `--text-disabled` | `TextDisabled` | `#6C7688` | **Solo** controles `disabled` (exentos por WCAG, pero aún legibles). |
| **Texto s/ acento** | `--text-on-accent` | `TextOnAccent` | `#0E1218` | Texto/íconos sobre botones primarios rellenos (`accent`, `ok`, `warn`, `error`). |
| **10% Acento** | `--accent` | `Accent` | `#5A9BF6` | **Único acento (Steel Cobalt):** CTA primario, nav/tab/dot de swipe activo, anillo de foco, barras activas, indicador en vivo del Deck y drop-line de drag-and-drop. |
| **10% Acento hover** | `--accent-hover` | `AccentHover` | `#73ABF8` | Hover de CTA primario y enlaces destacados. |
| **10% Acento press** | `--accent-pressed` | `AccentPressed` | `#4486E4` | Active/pressed de CTA primario. |
| **10% Acento texto** | `--accent-text` | `AccentText` | `#78B0F8` | Texto/enlaces de acento sobre fondos oscuros o `--accent-dim`. |
| **10% Acento sutil** | `--accent-dim` | `AccentDim` | `#1D2D44` | Fondo de item de menú activo, chip seleccionado o estado activo del Deck. |
| **Semántico OK** | `--status-ok` / `--status-ok-bg` | `Ok` / `OkBg` | `#4DB388` / `#162922` | PC online, conexión sana, temperatura normal en alertas, toast `success`. |
| **Semántico Warn** | `--status-warn` / `--status-warn-bg` | `Warn` / `WarnBg` | `#D49B4B` / `#2B2216` | Batería baja, umbral térmico de advertencia, reconexión/timeout, badge `DEMO`, toast `warn`. |
| **Semántico Error** | `--status-error` / `--status-error-bg` / `--status-error-hover-bg` | `Error` / `ErrorBg` / `ErrorHoverBg` | `#E57B84` / `#2E1B1E` / `#3B2226` | PC offline, error de auth/token, sobretemperatura crítica, acción destructiva (`danger`), toast `error`. |

> **Regla de telemetría sin arcoíris:** en Pantalla 1 (FPS / GPU / CPU / RAM / Discos), las **barras y sparklines normales usan `--accent` (`#5A9BF6`)** (y `--border-control` `#677286` para la serie secundaria si coexisten dos curvas, p. ej. CPU vs GPU). Los colores `--status-warn` y `--status-error` **solo se activan** cuando se cruza un umbral real (p. ej. temp >= umbral de alerta o batería baja). En Fútbol, todas las `.comp-tag` usan fondo `--bg-elevated` y texto `--text-secondary` (solo `"EN VIVO"` usa `--status-error` o punto `--accent`).

### 3.2 Matriz de contraste WCAG 2.1 verificada

| Primer plano | HEX | s/ `--bg-base` (`#111317`) | s/ `--bg-surface` (`#181B21`) | s/ `--bg-elevated` (`#20242C`) | s/ `--bg-hover` (`#282D37`) | Resultado |
| --- | --- | :---: | :---: | :---: | :---: | --- |
| `--text-primary` | `#E6E8ED` | **15.17:1** | **14.07:1** | **12.69:1** | **11.26:1** | AAA |
| `--text-secondary` | `#A6AEBD` | **8.33:1** | **7.73:1** | **6.97:1** | **6.19:1** | AA+ / AAA |
| `--text-muted` | `#8B94A6` | **6.10:1** | **5.65:1** | **5.10:1** | **4.53:1** | **AA** (texto chico) |
| `--accent` | `#5A9BF6` | **6.60:1** | **6.12:1** | **5.52:1** | **4.90:1** | **AA** (UI + texto) |
| `--accent-text` | `#78B0F8` | **8.29:1** | **7.69:1** | **6.94:1** | **6.16:1** | AA+ |
| `--status-ok` | `#4DB388` | **7.19:1** | **6.67:1** | **6.01:1** | **5.34:1** | AA |
| `--status-warn` | `#D49B4B` | **7.61:1** | **7.05:1** | **6.36:1** | **5.65:1** | AA |
| `--status-error` | `#E57B84` | **6.64:1** | **6.16:1** | **5.55:1** | **4.93:1** | **AA** (todos los planos) |
| `--border-control` (UI) | `#677286` | **3.83:1** | **3.55:1** | **3.21:1** | — | **AA UI (>= 3.0:1)** |

**Pares especiales verificados:**
- `--text-on-accent` (`#0E1218`) s/ `--accent` (`#5A9BF6`): **6.67:1** · s/ `--accent-hover` (`#73ABF8`): **7.97:1** · s/ `--accent-pressed` (`#4486E4`): **5.16:1**
- `--text-on-accent` (`#0E1218`) s/ `--status-ok`: **7.26:1** · s/ `--status-warn`: **7.68:1** · s/ `--status-error`: **6.70:1**
- `--accent-text` (`#78B0F8`) s/ `--accent-dim` (`#1D2D44`): **6.20:1** · `--text-primary` s/ `--accent-dim`: **11.34:1**
- `--status-ok` s/ `--status-ok-bg` (`#162922`): **5.91:1** · `--status-warn` s/ `--status-warn-bg` (`#2B2216`): **6.40:1**
- `--status-error` s/ `--status-error-bg` (`#2E1B1E`): **5.80:1** · `--status-error` s/ `--status-error-hover-bg` (`#3B2226`): **5.20:1**
- *Referencia defectos corregidos:* legado `#64748b` s/ `#090c12` era **4.11:1** (fail) y `#475569` era **2.58:1** (fail).

### 3.3 Temas legados (`oled` / `amber` / `crimson`) — Decisión resuelta

Anteriormente `ThemeAndControls.cs` y `ui/styles.css` (`32` overrides `body[data-theme="..."]`) mantenían 3 forks estructurales: `amber` cambiaba fuentes a monospace, radios a `4px`, añadía scanlines y brackets; `crimson` cambiaba radios a `16px 4px`, itálicas y rayas de carbono.

**Decisión confirmada (tema único Matte Slate):**
- Se eliminan por completo los temas legados **`amber`** y **`crimson`**, junto con todos los forks estructurales (radios, tipografías, scanlines, diagonales, brackets y neones `#00E5FF`/`#FF3D57`). Los nombres `"OLED NEON"`, `"CYBER AMBER"` y `"CRIMSON CARBON"` quedan retirados.
- La aplicación usa un **único tema: Matte Slate** con acento **Steel Cobalt** (`--accent: #5A9BF6`, hover `#73ABF8`, press `#4486E4`, text `#78B0F8`, dim `#1D2D44`).
- **Arquitectura preparada para futuro:** tanto WebView (`:root` CSS custom properties) como WinForms (`UiPalette`) permanecen **100% basados en tokens**. Si en el futuro se desean nuevos temas o acentos, bastará con sobrescribir ese conjunto reducido de variables sin duplicar estilos ni estructura.

---

## 4. Tipografía estricta

**Regla dura:** Máximo **2 familias**, **4 tamaños**, **2 pesos**. Se eliminan las `50` variantes de `font-size` en CSS y las `16` en WinForms.

### 4.1 Familias

| Rol | WebView CSS (`font-family`) | WinForms (`.NET 4.x`) | Uso |
| --- | --- | --- | --- |
| **UI (Sans)** | `'Inter', 'Segoe UI', system-ui, -apple-system, Roboto, sans-serif` | `"Segoe UI"` | Navegación, títulos, botones, labels, tablas, cuerpo. |
| **Numérica / Mono** | `'Cascadia Mono', 'JetBrains Mono', 'Consolas', monospace` + `font-variant-numeric: tabular-nums;` | `"Consolas"` | Telemetría (FPS, °C, %, GB), relojes, temporizador AC, URLs, hex de color y puertos. |

*(Sin fuentes web externas obligatorias: el APK debe funcionar 100% offline desde `WebViewAssetLoader`, por lo que `Segoe UI`/`Roboto`/`system-ui` y `Consolas`/monospace del sistema son seguros.)*

### 4.2 Escala de 4 tamaños y 2 pesos

| Token | Rol | WebView (`px`) | `line-height` | WinForms (`pt`) | Pesos permitidos | Legibilidad mínima a distancia de escritorio (~60–80 cm) |
| --- | --- | :---: | :---: | :---: | :---: | --- |
| `--text-display` | **Display / Métrica** | `28px` | `1.15` | `20pt` | `600` (`Bold`) | Hero FPS, reloj principal, temperatura destacada, título de página WinForms (opcional: `20pt` en hero y `12.5pt` en headers). |
| `--text-title` | **Título** | `16px` | `1.25` | `12.5pt` | `600` (`Bold`) | Títulos de modal, sección, track activo, nombre de equipo en estadio. |
| `--text-body` | **Cuerpo** | `14px` | `1.4` | `9.5pt` | `400` / `600` | Botones, inputs, filas de lista, nombres de juegos/botones del Deck, navegación. |
| `--text-meta` | **Etiqueta / Meta** | `12px` | `1.35` | `8.5pt` | `400` / `600` | **Piso mínimo absoluto.** Labels secundarios, timestamps, unidades (`°C`, `GB`), ejes de gráfico, badges. |

> **Nota sobre `font-weight`:** En WebView usar **únicamente `400` (Regular) y `600` (Semibold)** — prohibidos `500`, `700`, `800`, `900`, `950`. En WinForms `.NET 4.x`, como `Segoe UI` no expone `Semibold` de forma consistente vía GDI+, usar **`FontStyle.Regular`** y **`FontStyle.Bold`** únicamente.  
> **Prohibido:** cualquier texto `< 12px` en WebView o `< 8.5pt` en WinForms (salvo micro-indicadores gráficos sin texto). Se elimina `user-scalable=no` de `<meta viewport>` en PWA para accesibilidad.

---

## 5. Grilla de 8px, radios y alturas de control

### 5.1 Escala estricta de espaciado (base `8px`)

| Token | Valor | Uso principal |
| --- | :---: | --- |
| `--space-1` | `8px` | Separación interna entre ícono y label, gap entre chips/tiles, padding compacto en landscape `360px`. |
| `--space-2` | `16px` | Padding interno estándar de cards/paneles/modales, gap entre columnas/secciones. |
| `--space-3` | `24px` | Separación entre bloques principales en escritorio, padding de página WinForms, margen interno de diálogo. |
| `--space-4` | `32px` | Separación mayor de secciones en escritorio. |
| `--space-6` | `48px` | Margen vertical amplio en empty states centrados o estado PiP en espera. |

> **Regla sobre `4px`:** NO forma parte de la escala general. Se admite `4px` **única y estrictamente** como micro-ajuste entre un `label` y su `input`/valor directo (pareja indivisible) o entre líneas de un título y subtítulo pegado. Cualquier padding de contenedor, margen entre componentes o gap de grilla debe ser múltiplo de `8px`.

### 5.2 Escala de radios (3 valores exactos)

| Token | Valor | Uso exclusivo |
| --- | :---: | --- |
| `--radius-control` | `8px` | Botones, inputs, selects, chips, tabs de segmento, tiles del Stream Deck, filas activas de sidebar, toasts. |
| `--radius-container` | `12px` | Cards de nivel 1, modales, bottom sheets, contenedores de gráfico, carátula de álbum. |
| `--radius-pill` | `9999px` | **Solo** dots de estado (conexión/live), indicadores/pill de swipe móvil, tracks y thumbs de toggle switches, barras de progreso delgadas (`4px`–`8px`). |

*(Eliminados los otros 22 valores de `border-radius` y las formas asimétricas tipo `16px 4px`.)*

### 5.3 Alturas estándar de controles

| Control | Escritorio (WinForms) | Móvil (WebView / PWA) |
| --- | :---: | :---: |
| Botón primario / secundario / ghost / danger | `32px` (única altura estándar; compactos en tabla: `24px` solo ícono/editar con padding >= `8px`) | **`44px` mínimo** (`48px` para CTA principal en sheets) |
| Input / Select / NumericUpDown | `32px` (todos alineados exactamente a la misma altura) | **`44px` mínimo** |
| Tile de Stream Deck | N/A (en tabla/lista: fila de `40px`) | **`>= 44×44px`** (en rail contraído: `48×44px` dentro de rail `64px`) |
| Botón de ícono (cerrar, vol, refrescar, colapsar) | `32×32px` | **`44×44px`** (hit-box completa; ícono visual `20px`) |
| Navegación entre pantallas | Sidebar `36px` de alto | **Swipe únicamente** + dots/pill planos inferiores (`#2A2F3A` inactivo, `#5A9BF6` activo, sin glow; **sin** barra fija de `48px`) |
| Toggle switch | `36×20px` (hit-box de fila completa `32px`) | `48×28px` (hit-box `44px` de alto) |

---

## 6. Arquitectura adaptativa real (PC vs Móvil)

### 6.1 Escritorio — WinForms (`src/ui/*.cs`, C# 5.0 / `.NET 4.x`)

- **Ventana redimensionable:** `FormBorderStyle.Sizable`, `MaximizeBox = true`, `AutoScaleMode.Dpi`, `MinimumSize = new Size(840, 580)`, tamaño inicial recomendado `960×640`.
- **Navegación consolidada (adiós doble tab horizontal):**
  - Sidebar izquierda fija (`Dock = DockStyle.Left`, ancho **`200px`**, dentro de `196–208px`), fondo `--bg-surface`, borde derecho `1px` `--border-subtle`.
  - **5 secciones directas** (sin sub-tabs anidados): `Estado`, `Clima y Fútbol`, `Botonera`, `Alertas HW`, `Simulador Demo`.
  - Pie de sidebar con estado de conexión (`● Activo · :8099`) y acciones globales discretas (`Ocultar a bandeja`, `Cerrar app`), liberando los `60px` del footer fijo actual (sin selector de tema, al quedar unificado en **Matte Slate**).
- **Host de contenido scrollable:** `Panel` (`Dock = DockStyle.Fill`, `AutoScroll = true`) con columna interna `max-width: 780px` (rango `720–880px`), centrada o alineada a `24px` de padding, usando `TableLayoutPanel` / `FlowLayoutPanel` envueltos en `SuspendLayout()`/`ResumeLayout(true)`.
- **Sin `CardPanel` anidados:** cada vista agrupa secciones mediante título en `12.5pt Bold` `--text-primary`, descripción en `8.5pt Regular` `--text-muted` y un único divisor `1px` `--border-subtle` (máximo un plano `--bg-surface` para bloques de formulario principales).
- **Patrón de guardado unificado:**
  - Switches de comportamiento inmediato (`Iniciar con Windows`, `USB auto`, `Modo Estadio`, `Demo`): guardado instantáneo con feedback discreto `"Guardado"` en barra de estado.
  - Formularios editables (`Clima y Fútbol`, `Botonera`, `Alertas HW`): **una única barra de guardado contextual** visible al detectar cambios (`"Cambios sin guardar"` + `Descartar` + `Guardar cambios`), eliminando los 3 botones `Save*` inconsistentes de Clima y el `Save` sin `Descartar` de Botonera.
  - Guard en `FormClosing` si hay cambios sin guardar al ocultar/cerrar.
- **Botonera — Canvas Visual Espejo del Móvil (Fase 5 / Lote C):** reemplaza la vieja lista truncada `292px` + editor `238px` por un **lienzo interactivo que refleja en tiempo real la Pantalla 2 del celular**:
  - **Toggle segmentado `[ Expandida (4×3) | Contraída (6×3) ]`:** conmuta en vivo entre ambos modos exactos del celular (bloque izquierdo **Reproductor** en modo Expandida o **Rail `64px`** en modo Contraída + grilla **Stream Deck** a la derecha).
  - **Tiles con íconos reales:** cada botón renderiza su ícono extraído real (`.exe`/`.ico`/`.png`, con fallback SVG monocromo) sobre superficie **Matte Slate** (`#20242C`), borde `1px` `--border-subtle`, y una sutil **barra inferior de `3px`** si tiene color personalizado (sin inundar el tile ni usar emoji `"🎨"`).
  - **Drag-and-Drop directo dentro del canvas:** arrastrar cualquier tile para reordenar con un **indicador claro de inserción** (línea/contorno **Steel Cobalt `#5A9BF6`**) y swap/desplazamiento inmediato en `customButtons`.
  - **Tira inferior compacta de botones deshabilitados/ocultos:** muestra los botones fuera de la grilla activa (incluido los filtrados como `Solo al contraer` cuando se edita `Expandida`) y permite **arrastrar ítems hacia adentro o afuera** del canvas.
  - **Panel Inspector derecho (para el tile seleccionado):** `Etiqueta/nombre`, `Target` (app/URL/acción integrada), `Ícono`, `Color` (swatch + campo hex `#RRGGBB`), checkbox/toggle `Solo al contraer`, `Habilitar/Deshabilitar` y `Eliminar` (más apoyo por teclado `Space` / `Delete` / flechas o botones accesibles).
  - **Barra dirty unificada** en cabecera (`"Cambios sin guardar"` + `Descartar` + `Guardar cambios`). Debajo del canvas, las **Reglas automáticas** se listan de forma limpia con un **único** toggle por regla (se elimina el botón `danger` duplicado `"Quitar regla"`).
- **Ergonomía de escritorio:**
  - Atajos globales (`KeyPreview = true`): `Ctrl+1..5` (cambiar vista), `Ctrl+S` (guardar vista activa), `Esc` (ocultar a bandeja o cancelar modal), `Enter` (buscar ciudad en Clima / confirmar en diálogo cuando el foco no está en el filtro), `Space` (toggle habilitado en lista de botones), `Delete` (eliminar botón seleccionado con confirmación).
  - Estados `hover`, `focus` (borde `1px` `--accent` en `FlatInputHost`), `pressed` y `disabled` consistentes. `ToolTip` en controles con ícono.
  - Barra de título oscura Windows 10/11 mediante P/Invoke seguro `DwmSetWindowAttribute(Handle, 20, ...)` dentro de `try/catch` en `OnHandleCreated`.
- **Componentes GDI+ `DoubleBuffered` compatibles con C# 5.0 estricto:**
  - `OptimizedDoubleBuffer | AllPaintingInWmPaint | UserPaint | ResizeRedraw` en `FlatPanel`, `FlatButton`, `FlatToggle`, `FlatInputHost`, `SmoothListBox` (con `MouseMove`/`MouseLeave` para hover de fila) y `NavItemButton`.
  - Uso estricto de `string.Format`, `delegate(...) { }`, null checks explícitos, `using` para `Pen`/`Brush`/`GraphicsPath`/`Font`, **sin** `$""`, `?.`, `=>`, `nameof()` ni `out var`.
- **TrayContext:** mantener 5 ítems limpios + cabecera read-only de estado (`PCMonitor · Activo` / `Pausado`), sin `MenuItemBorder` neón (usar `--bg-hover` y `--border-subtle`), y confirmación al copiar URL.

#### Wireframe — Escritorio WinForms (`960×640`, mínimo `840×580`) — Botonera Visual Mirror

```text
+------------------------------------------------------------------------------+
| PCMonitor                                            [● Online :8099]  _ [] X|
+--------------------+---------------------------------------------------------+
| NAVEGACIÓN         | Botonera                   [• Cambios sin guardar]      |
| [|] Estado         | [ Expandida (4×3) | Contraída (6×3) ]  [+ Nuevo botón]  |
| [ ] Clima y Fútbol |                                  [Descartar] [Guardar]  |
| [ ] Botonera       | ------------------------------------------------------- |
| [ ] Alertas HW     | +-----------------------------+  +-------------------+  |
| [ ] Simulador Demo | | Espejo Pantalla 2 (drag)    |  | Inspector         |  |
|                    | | +------+------------------+ |  | Etiqueta          |  |
|                    | | |Repro | [Gam][Str][YTM]|D| |  | [Stremio        ] |  |
|                    | | |(o    | [Mic][Tsk][Aud][C] |  | Target            |  |
|                    | | |Rail  | [BT ][Cal][Pwr][I] |  | [builtin:stremio] |  |
|                    | | |64px) |  ___  (barra 3px)  |  | Ícono [ico] [Camb]|  |
|                    | | +------+------------------+ |  | Color [■] #5A9BF6 |  |
|                    | |  ^ drop line #5A9BF6        |  | (o==) Solo contr. |  |
|                    | +-----------------------------+  | (==o) Habilitado  |  |
|                    | Ocultos / deshabilitados (drag)  | [Eliminar]        |  |
| ------------------ | [ SWGoH ] [ Notes ] [ Explor. ]  +-------------------+  |
| [ ] Ocultar        |                                                         |
| [ ] Cerrar app     | Reglas automáticas                                      |
|                    | Cierre auto SWGoH/EA (independiente)             (===o) |
+--------------------+---------------------------------------------------------+
```

---

### 6.2 Móvil — WebView Android (~`640×360` horizontal / landscape 16:9)

- **Navegación por swipe únicamente (sin barra inferior de `48px`):**
  - El desplazamiento horizontal por **swipe** cambia entre las 4 pantallas (`Telemetría` · `Control` · `Info` · `PiP`), conservando prácticamente los **`360px` completos** de altura útil en landscape.
  - Los antiguos dots `7×7px` se reemplazan por un **indicador inferior plano minimalista de dots/pill** (`#2A2F3A` inactivo, pill `#5A9BF6` activo, **cero glow**), con área táctil limpia sin consumir `48px` de la pantalla.
- **Todos los targets táctiles >= `44×44px` (donde la grilla horizontal lo permite):**
  - Controles de volumen, siguiente/anterior/play, colapsar/expandir reproductor, cerrar modal, tabs de Fútbol (`flex-wrap: nowrap` con `overflow-x: auto` y scroll snap en vez de recortar), pills de `TempHistory` (`5m / Día / Sem / Mes`), botones IR y controles PiP.
  - En el **rail contraído** de Pantalla 2 (`pcmon_player_collapsed_v1`), se ajusta el ancho de `54px` a **`64px`** (`8px` padding + botón **`48×44px`** + `8px` padding) para garantizar ergonomía táctil real manteniendo la grilla `6×3` y el campo `collapsedOnly`.
- **Cero overflow horizontal:**
  - `.bk-grid.cols-3` y `.bk-grid.cols-4` eliminan `min-width: 640px` / `770px` y usan scroll horizontal contenido o layout apilado compacto.
  - `.games-toolbar`, `.games-launchers` y `.futbol-tabs` permiten `overflow-x: auto` suave con `scrollbar-width: none` o wrap limpio en 2 filas dentro de `max-width: 100%`.
- **Orientación horizontal (landscape) únicamente:**
  - Se **mantiene** `.rotate-overlay` (no se implementa layout portrait responsive).
  - Rediseñada de forma limpia en **Matte Slate**: fondo `#111317` (`--bg-base`), ícono **SVG monocromo nítido** en `--text-secondary` (reemplaza el emoji `📱↻`), título `#E6E8ED` (`16px 600`) y subtítulo `#A6AEBD` (`12px 400`).
- **Escalera de `z-index` (invariante de [DEV_NOTES.md](file:///E:/PCMonitor/DEV_NOTES.md#L35-L45)):** se mantiene sin cambios (`90` modales · `91` `#acTimerModal` · `92` Modo Estadio/Postgame · `95` banners · `96` campeón/final · `110` toast · `120` alertas batería/HW · `130` `.rotate-overlay` · `99995` dim OLED · `99999` `#standbyCurtain`).

#### Wireframe — Móvil Pantalla 1: Telemetría (`640×360` landscape)

```text
+----------------------------------------------------------------------+
|  142 FPS   [Sesiones]              GPU  68%  62°C    CPU  41%  58°C  |
|  1% low 98  ·  12.4 ms             [====-----]       [===------]     |
|  ──────────────────────────        sparkline 1px     sparkline 1px   |
|  VRAM  5.8 / 12 GB  [===---]       ────────────────────────────────  |
|  RAM  14.2 / 32 GB  [===---]       C: 64%  D: 48%   [Hist. T°]       |
|                              ══ • • •                                |
+----------------------------------------------------------------------+
```
*(Indicador inferior plano de swipe: `#5A9BF6` activo, `#2A2F3A` inactivo, cero glow — sin barra fija de `48px`.)*

#### Wireframe — Móvil Pantalla 2: Reproductor + Stream Deck (`640×360`)

*Expandido (Deck `4×3`, filtra `collapsedOnly: true`):*
```text
+-------------------------+--------------------------------------------+
| [Carátula]  Track       |  [ Games ] [ Stremio ] [ YTMusic ] [ Disc ]|
|             Artista     |  [  Mic  ] [ TaskMgr ] [  Audio  ] [ Capt ]|
|  [|<]  [▶]  [>|]  [>]   |  [  BT   ] [  Calc   ] [  Power  ] [  IR  ]|
|  [─]  [═══●───]  [+]    |  (tiles neutros #20242C; activo: borde/    |
|  [«] 44px               |   fondo #1D2D44 + #5A9BF6 — sin arcoíris)  |
|                              • ══ • •                                |
+----------------------------------------------------------------------+
```

*Contraído (rail `64px`, Deck `6×3`, todos los botones habilitados):*
```text
+-------+--------------------------------------------------------------+
| [»]   | [Games] [Strem] [YTMus] [Disc ] [ Mic ] [Task ]              |
| [▶]   | [Audio] [Capt ] [ BT  ] [Calc ] [Notes] [Expl ]              |
| [>|]  | [Pwr  ] [ IR  ] [Mute ] [Scrn ] [Libre] [Libre]              |
| [Vol] | (cada botón >= 44×44px; rail 64px = 8 + 48 + 8px)            |
|                              • ══ • •                                |
+----------------------------------------------------------------------+
```

#### Wireframe — Móvil Pantalla 3: Reloj / Clima / Fútbol (`640×360`)

```text
+------------------------+---------------------------------------------+
|  21:45                 | [Hoy][Tablas][Torneos][Estadio]  (scroll-x) |
|  Vie 24 Dic · 24°C     | ------------------------------------------- |
|  Despejado   H:27 L:16 | Boca   2 - 1   River         EN VIVO  68'   |
|  ────────────────────  | ------------------------------------------- |
|  22h 23°  23h 21° ...  | Racing 0 - 0   Indep.        22:00          |
|  (sin loops CSS inf.)  | ------------------------------------------- |
|                        | Belgrano 1 - 0 Talleres      Final          |
|                              • • ══ •                                |
+----------------------------------------------------------------------+
```

---

## 7. Catálogo de componentes, estados reales y movimiento

### 7.1 Especificación de componentes

| Componente | Especificación visual y de interacción |
| --- | --- |
| **Botones** | Radio `8px`, peso `600`, `14px` (móvil `44px` alto) / `9.5pt` (PC `32px` alto).<br>• **Primary:** fondo `--accent`, texto `--text-on-accent`, hover `--accent-hover`, pressed `--accent-pressed`.<br>• **Secondary:** fondo `--bg-elevated`, borde `1px` `--border-control`, texto `--text-primary`, hover `--bg-hover`.<br>• **Ghost:** fondo transparente, texto `--text-secondary`, hover fondo `--bg-hover` y texto `--text-primary`.<br>• **Danger:** fondo `--status-error-bg`, borde `1px` `--status-error`, texto `--status-error`, hover fondo `--status-error-hover-bg`. *(Solo acciones destructivas reales; Demo `"Roja"` usa estilo `Secondary` con punto indicador `--status-error`.)* |
| **Stream Deck Tiles** | Fondo neutro `--bg-elevated`, borde `1px` `--border-subtle`, radio `8px`, ícono nativo/SVG `20–24px` + label `12px` `400` `--text-primary`. **Sin arcoíris por app.**<br>• **Activo / abierto (`.is-open`):** fondo `--accent-dim`, borde `1px` `--accent`, punto superior de `6px` `--accent` (sin glow).<br>• **Mute activo (`.active-mute`):** fondo `--status-error-bg`, borde `1px` `--status-error`, ícono `--status-error`.<br>• **Color custom del usuario (`.has-color`):** mantener solo un acento discreto (barra inferior `3px` o borde `1px` sutil), sin inundar el fondo. |
| **Filas de telemetría y sparklines** | Sin sub-cajas con borde dentro de `.card`: filas separadas por `1px` `--border-subtle`. Etiqueta `--text-secondary` `12px` izquierda, valor `tabular-nums` `--text-primary` `14px`/`28px` derecha. Barra `6px` `--bg-hover` + relleno `--accent` (sin gradiente; pasa a `--status-warn`/`--status-error` solo sobre umbral). Sparklines SVG planos: trazo `1.5px` `--accent`, relleno sólido `rgba(90,155,246,0.08)` o ninguno, sin halos. |
| **Reproductor multimedia** | **Se elimina `filter: blur(22px)`** y `backdrop-filter`. Fondo limpio `--bg-surface`, carátula nítida `64×64px` (o `72×72px`) con radio `12px`, título `16px` `600`, artista `12px` `--text-secondary`. Controles `>= 44×44px` (`prev`, `play/pause` primary/elevated, `next`, `collapse`), slider con track visual `6px` y área táctil invisible de **`44px` de alto**. |
| **Modales y Bottom Sheets** | **Móvil:** anclados abajo (`bottom sheet` con borde superior `1px` `--border-strong`, radio superior `12px`) o pantalla completa compacta en landscape `360px`, con acciones primarias y botón `Cerrar` **`>= 44px`** accesibles al pulgar. Sin cajas anidadas (`.dc-section-card` / `.ir-col` pasan a divisores `1px`).<br>**Escritorio:** diálogo centrado con overlay `rgba(10,12,16,0.72)`, padding `24px`, `AcceptButton`/`CancelButton` claros. |
| **Inputs, Selects y Toggles** | Fondo `--bg-elevated`, borde `1px` `--border-control`, radio `8px`, altura `32px` (PC) / `44px` (móvil). **Focus:** borde `--accent` + outline `2px` `--accent-dim` (o ring `2px` `--accent` con offset `2px` en WebView). Toggle switch con track `9999px` (`--border-control` off / `--accent` on) y thumb `9999px` (`--text-primary` off / `--text-on-accent` on). |
| **Tablas y Listas** | Sin bordes de celda verticales; filas con divisor inferior `1px` `--border-subtle`. Hover `--bg-hover`, fila seleccionada `--accent-dim` con indicador lateral izquierdo `3px` `--accent`. Columna de números siempre `tabular-nums` alineada a la derecha. |
| **Toast (fix `core.js`)** | Corregir `showToast(msg, type = 'info')` en `ui/core.js:L594` para respetar el 2° argumento (actualmente ignorado en `:L97`). Radio `8px`, borde `1px`, **sin glow**, `z-index: 110`:<br>• `info`: `--bg-elevated` + borde `--border-strong`<br>• `success`: `--status-ok-bg` + borde `--status-ok` + ícono check<br>• `warn`: `--status-warn-bg` + borde `--status-warn` + ícono alerta<br>• `error`: `--status-error-bg` + borde `--status-error` + ícono error (duración `4500ms` para lectura). |

### 7.2 Estados obligatorios (Vacío, Carga, Error)

| Estado | Dónde aplica | Patrón visual |
| --- | --- | --- |
| **Vacío (Empty state)** | Sin juegos recientes/instalados, Discord sin canal de voz, nada reproduciéndose, PC offline (modo standalone), **0 coincidencias** en búsqueda de `AddButtonDialog` / `PresetList` / `ButtonsListBox`. | Bloque centrado con ícono SVG lineal `24px` `--text-muted`, título `14px` `600` `--text-primary`, explicación breve `12px` `--text-secondary` y **1 acción** (ej. `"Limpiar filtro"`, `"Abrir Juegos"`, `"Configurar IP"`). Sin emojis. |
| **Carga (Loading skeletons)** | Reemplaza todos los `<div ...>Cargando...</div>` en Juegos, Discord, Historial térmico, Sesiones y Fútbol. | Barras tonales planas en `--bg-elevated` (radio `8px`, altura acorde al texto/fila real) que imitan la estructura final. Pulso suave opcional de opacidad (`0.55 → 0.9` en `1.2s`, **desactivado** en `prefers-reduced-motion`). Sin spinners pesados. |
| **Error (Inline banner + Retry)** | • **Offline / PC apagada:** banner neutro/warn con última conexión y botón `"Reintentar"` / `"Cambiar IP"`.<br>• **Token inválido (`401/403`):** banner `--status-error-bg` explicando `"Token de API inválido o faltante"` + CTA `"Ingresar token"` (abre `#pcIpModal`).<br>• **Timeout / red:** banner `--status-warn-bg` + botón `"Reintentar"`.<br>• **Desktop `RefreshInfo()`:** nunca silenciar `catch {}`; mostrar estado `Error` en sidebar + mensaje en tarjeta. | Banner horizontal de `1px` borde semántico, radio `8px`, padding `8px 16px`, texto `--text-primary`, CTA compacto (`44px` móvil / `32px` PC). |

### 7.3 Movimiento y transiciones

- **Única curva estándar:** `cubic-bezier(0.2, 0, 0, 1)` (salida rápida y asentamiento seco, sin rebote).
- **Duraciones permitidas:**
  - `150ms`: hover, pressed, foco, toggles, fade de tooltip/chip.
  - `200ms`: apertura/cierre de toast, cambio de tab/segmento, transición de colapso del reproductor.
  - `250ms`: apertura/cierre de modales/bottom sheets y navegación entre pantallas.
- **Animaciones prohibidas / a eliminar:**
  - Loops infinitos decorativos en clima/UI: `anim-rain`, `anim-twinkle`, `champSpin` (`24s`), `demoGlow`, `battCritPulse`, `dcSpeakPulse`, y `transition: all ...`. Reemplazar por indicadores estáticos claros (ej. borde `--status-ok` al hablar en Discord, punto `--accent` sólido en `EN VIVO`, ícono de clima limpio sin partículas animadas).
- **Accesibilidad obligatoria:**
  ```css
  @media (prefers-reduced-motion: reduce) {
    *, *::before, *::after {
      animation-duration: 0.01ms !important;
      animation-iteration-count: 1 !important;
      transition-duration: 0.01ms !important;
      scroll-behavior: auto !important;
    }
  }
  ```

---

## 8. Plan de migración pantalla por pantalla

Orden diseñado para minimizar riesgo y mantener compilación/APK estables en cada fase:

| Fase | Alcance | Archivos principales | Criterio de salida |
| --- | --- | --- | --- |
| **Fase 0 · Tokens y base** | Definir tokens 60/30/10 (**Matte Slate** + **Steel Cobalt `#5A9BF6`**), 4 tamaños, 2 pesos, grilla 8px, radios 8/12/9999, `prefers-reduced-motion`, eliminar por completo los temas legados `amber`/`crimson` (arquitectura basada en tokens), arreglar `showToast(msg, type)` y eliminar `user-scalable=no`. | `ui/styles.css`, `ui/core.js`, `index.html`, `src/ui/ThemeAndControls.cs` | Cero `#000`/`#fff`, cero blur, cero forks `amber`/`crimson`, todos los ratios >= 4.5:1 verificados, `showToast` soporta `info/success/warn/error`. |
| **Fase 1 · Shell móvil + Pantalla 1** | **Swipe únicamente** con dots/pill planos abajo (`#2A2F3A` inactivo, `#5A9BF6` activo, sin glow y **sin** barra fija de `48px`), `.rotate-overlay` rediseñada en Matte Slate con SVG monocromo (`#111317` / `#E6E8ED` / `#A6AEBD`) para uso **horizontal únicamente**, limpieza de Pantalla 1 (sin arcoíris FPS/GPU/CPU, sin sub-cajas con borde). | `index.html`, `ui/styles.css`, `ui/core.js` | Navegación limpia por swipe, 0 overflow en `640×360` landscape, sparklines planos con `--accent`, `.rotate-overlay` sin emoji `📱↻`. |
| **Fase 2 · Pantalla 2 + Deck contraíble** | Reproductor sin `blur(22px)`, controles y slider táctil limpios, Stream Deck tonal neutro (**Matte Slate** sin 9 neones; barra inferior `3px` solo si tiene color custom), rail contraído `64px` (`8 + 48 + 8px`) manteniendo `pcmon_player_collapsed_v1` y `collapsedOnly`. | `index.html`, `ui/styles.css`, `ui/core.js` | Expandido `4×3` y contraído `6×3` intactos, `rail` `64px` (`48×44px` por botón), íconos nativos funcionando y cero halos/glows. |
| **Fase 3 · Pantallas 3 y 4** | Reloj/Clima sin loops infinitos, tabs Fútbol con `overflow-x: auto` y `>= 44px`, `.comp-tag` unificados, fix `min-width` en `.bk-grid.cols-3/4`; PiP Cinema con controles `>= 44px` y empty state limpio. | `index.html`, `ui/styles.css`, `ui/futbol.js`, `ui/core.js` | Sin recortes ni scroll horizontal forzado, `5m / Día / Sem / Mes` y Modo Estadio preservados. |
| **Fase 4 · Modales y overlays** | Bottom sheets/modales planos sin emojis ni anidamiento, skeletons en lugar de `"Cargando..."`, banners de error + retry, estilos inline de `#pcIpModal` pasados a CSS, `#irRemoteModal` y `#acTimerModal` `>= 44px`. | `index.html`, `ui/styles.css`, `ui/modals.js` | Cero `style=""` estructurales, botones `Cerrar`/`IR`/`AC` `>= 44px`, escalera `z-index` intacta. |
| **Fase 5 · Escritorio WinForms (Lote C)** | `StatusForm` redimensionable (`min 840×580`), sidebar `200px` (5 vistas), `DwmSetWindowAttribute` oscuro, `FlatButton`/`FlatToggle`/`FlatInputHost`/`SmoothListBox` C# 5.0, atajos `Ctrl+1..5`/`Ctrl+S`/`Esc`, barra dirty unificada, **Botonera como Visual Mobile-Mirror Canvas interactivo** (toggle `[ Expandida (4×3) | Contraída (6×3) ]`, bloques reales Reproductor / Rail `64px`, íconos `.exe`/`.ico`/`.png` + fallback SVG, Drag-and-Drop directo con drop-line `#5A9BF6`, tira inferior de ocultos/deshabilitados, Inspector derecho y reglas con único toggle sin `"🎨"` ni `"Quitar regla"` duplicado), `AddButtonDialog` con empty state, `TrayContext` limpio. | `src/ui/ThemeAndControls.cs`, `src/ui/StatusForm.Main.cs`, `src/ui/StatusForm.Custom.cs`, `src/ui/StatusForm.Demo.cs`, `src/ui/AddButtonDialog.cs`, `src/ui/TrayContext.cs` | Compila limpio con `csc.exe` `.NET 4.0` (C# 5.0 estricto), espejo `4×3`/`6×3` con Drag-and-Drop funcional y sincronizado con `customButtons`, DPI scaling sin colisiones, cero `catch {}` silenciosos. |
| **Fase 6 · Verificación e instalación** | `node --check ui/*.js`, auditoría automatizada (radios, tamaños, contrastes, targets, `z-index`), `.\build.ps1 -Apk -Install -Run`, prueba manual en Xiaomi Mi A1 (**landscape `640×360`**) y escritorio WinForms, actualización de `README.md`. | `build.ps1` (solo ejecutar), `README.md` | Build verde sin errores, assets espejados en `android/app/src/main/assets/`, listo para revisión de `git status`. |

---

### Decisiones de diseño confirmadas (Resueltas)

1. **Color de acento único — Resuelta:** **Steel Cobalt `#5A9BF6`** (hover `#73ABF8`, press `#4486E4`, text `#78B0F8`, dim `#1D2D44`).
2. **Tema único — Resuelta:** **Matte Slate** únicamente; se eliminan los temas legados `amber` y `crimson` y sus forks estructurales. La arquitectura permanece basada en tokens (`:root` / `UiPalette`) para facilitar nuevos temas a futuro.
3. **Navegación móvil — Resuelta:** **Swipe únicamente** (se descarta la barra inferior de `48px` para no consumir altura útil en landscape `360px`), acompañado por dots/pill planos inferiores (`#2A2F3A` inactivo, `#5A9BF6` activo, cero glow).
4. **Orientación móvil — Resuelta:** **Horizontal (landscape) únicamente**; se conserva `.rotate-overlay` rediseñada en Matte Slate con ícono SVG monocromo en lugar del emoji `📱↻` (fondo `#111317`, texto `#E6E8ED` / `#A6AEBD`).
5. **Botonera de escritorio WinForms (Fase 5 / Lote C) — Resuelta:** **Canvas Visual Espejo del Móvil interactivo** con toggle segmentado `[ Expandida (4×3) | Contraída (6×3) ]`, íconos reales de apps, **Drag-and-Drop directo** con indicador `#5A9BF6`, tira inferior de botones deshabilitados/ocultos, Inspector derecho y barra dirty unificada de Guardar/Descartar.
