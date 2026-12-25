    // ==================== SCREEN 3: CLOCK, WEATHER, FUTBOL ====================
    const DAYS_ES = ['DOM', 'LUN', 'MAR', 'MIÉ', 'JUE', 'VIE', 'SÁB'];
    const MONTHS_ES = ['ENE', 'FEB', 'MAR', 'ABR', 'MAY', 'JUN', 'JUL', 'AGO', 'SEP', 'OCT', 'NOV', 'DIC'];

    function isSameLocalDay(d, ref) {
      if (!d || isNaN(d.getTime())) return false;
      const r = ref || new Date();
      return d.getFullYear() === r.getFullYear() && d.getMonth() === r.getMonth() && d.getDate() === r.getDate();
    }

    function formatMatchTopStatusHtml(ev, st) {
      const state = st && st.state;
      if (state === 'in') {
        return `<span class="live-tag">EN VIVO${st.shortDetail ? ' · ' + escMd(st.shortDetail) : ''}</span>`;
      }
      const dt = new Date(ev.date);
      if (state === 'post') {
        return isSameLocalDay(dt)
          ? `<span class="today-wrap">FINAL · <span class="today-tag">HOY</span></span>`
          : `<span>FINAL · ${dt.getDate()} ${MONTHS_ES[dt.getMonth()]}</span>`;
      }
      const hh = String(dt.getHours()).padStart(2, '0');
      const mm = String(dt.getMinutes()).padStart(2, '0');
      return isSameLocalDay(dt)
        ? `<span class="today-wrap"><span class="today-tag">HOY</span> · ${hh}:${mm}</span>`
        : `<span>${DAYS_ES[dt.getDay()]} ${String(dt.getDate()).padStart(2, '0')}/${String(dt.getMonth() + 1).padStart(2, '0')} ${hh}:${mm}</span>`;
    }

    let lastClockHM = '';
    let lastClockDate = '';
    function updateClock() {
      if (appHidden || document.hidden || currentPageIdx !== 2) return;
      const now = new Date();
      const hh = String(now.getHours()).padStart(2, '0');
      const mm = String(now.getMinutes()).padStart(2, '0');
      const ss = String(now.getSeconds()).padStart(2, '0');
      const hmStr = hh + ':' + mm;
      if (hmStr !== lastClockHM) {
        lastClockHM = hmStr;
        const hmEl = document.getElementById('clockHM');
        if (hmEl) hmEl.textContent = hmStr;
      }
      const secEl = document.getElementById('clockSec');
      if (secEl) secEl.textContent = ':' + ss;
      const dateStr = `${DAYS_ES[now.getDay()]} ${now.getDate()} ${MONTHS_ES[now.getMonth()]}`;
      if (dateStr !== lastClockDate) {
        lastClockDate = dateStr;
        const dEl = document.getElementById('clockDate');
        if (dEl) dEl.textContent = dateStr;
      }
    }
    let clockTimer = null;
    function startClockTimer() {
      if (appHidden || document.hidden) return;
      updateClock();
      if (!clockTimer) {
        clockTimer = setInterval(updateClock, 1000);
      }
    }
    function stopClockTimer() {
      if (clockTimer) {
        clearInterval(clockTimer);
        clockTimer = null;
      }
    }
    startClockTimer();

    function weatherMeta(code, isDay) {
      if (code === 0) return { label: isDay ? 'Despejado' : 'Noche despejada', icon: isDay ? 'sun' : 'moon' };
      if (code <= 2) return { label: 'Algo nublado', icon: 'partly' };
      if (code === 3) return { label: 'Nublado', icon: 'cloud' };
      if (code === 45 || code === 48) return { label: 'Niebla', icon: 'cloud' };
      if (code >= 51 && code <= 67) return { label: 'Lluvia', icon: 'rain' };
      if (code >= 80 && code <= 82) return { label: 'Chaparrones', icon: 'rain' };
      if (code >= 95) return { label: 'Tormenta', icon: 'storm' };
      return { label: 'Variable', icon: 'cloud' };
    }

    function weatherSvg(type, size) {
      if (type === 'sun') return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="#ffb300" stroke-width="2" stroke-linecap="round"><circle cx="12" cy="12" r="5" fill="rgba(255,179,0,0.2)"/><path d="M12 1v2M12 21v2M4.22 4.22l1.42 1.42M18.36 18.36l1.42 1.42M1 12h2M21 12h2M4.22 19.78l1.42-1.42M18.36 5.64l1.42-1.42"/></svg>`;
      if (type === 'moon') return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="#93c5fd" stroke-width="2" stroke-linecap="round"><path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" fill="rgba(147,197,253,0.16)"/></svg>`;
      if (type === 'partly') return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="9" cy="9" r="3.5" stroke="#ffb300"/><path d="M18 19H7a4 4 0 0 1-.5-7.97A5.5 5.5 0 0 1 17.5 11a3.5 3.5 0 0 1 .5 8z" fill="rgba(255,255,255,0.08)"/></svg>`;
      if (type === 'rain') return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="#38bdf8" stroke-width="2" stroke-linecap="round"><path d="M18 15H6a4 4 0 0 1-.5-7.97A5.5 5.5 0 0 1 17 7.5a3.5 3.5 0 0 1 1 7.5z" fill="rgba(56,189,248,0.12)"/><line x1="8" y1="18" x2="7" y2="21"/><line x1="12" y1="18" x2="11" y2="21"/><line x1="16" y1="18" x2="15" y2="21"/></svg>`;
      if (type === 'storm') return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="#ffb300" stroke-width="2" stroke-linecap="round"><path d="M18 14H6a4 4 0 0 1-.5-7.97A5.5 5.5 0 0 1 17 6.5a3.5 3.5 0 0 1 1 7.5z" stroke="#94a3b8" fill="rgba(148,163,184,0.12)"/><polygon points="13 13 9.5 18 12.5 18 11 22 15.5 16.5 12.5 16.5 13 13" fill="#ffb300" stroke="none"/></svg>`;
      return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="#cbd5e1" stroke-width="2" stroke-linecap="round"><path d="M18 17H6a4 4 0 0 1-.5-7.97A5.5 5.5 0 0 1 17 9.5a3.5 3.5 0 0 1 1 7.5z" fill="rgba(203,213,225,0.1)"/></svg>`;
    }

    function getMoonPhaseInfo(dateObj) {
      const refNewMoonUtc = Date.UTC(2000, 0, 6, 18, 14, 0);
      const synodicDays = 29.53058867;
      const daysSince = ((dateObj ? dateObj.getTime() : Date.now()) - refNewMoonUtc) / 86400000;
      let phase = (daysSince / synodicDays) % 1;
      if (phase < 0) phase += 1;

      let name = 'Luna llena';
      if (phase < 0.03 || phase >= 0.97) name = 'Luna nueva';
      else if (phase < 0.22) name = 'Luna creciente';
      else if (phase < 0.28) name = 'Cuarto creciente';
      else if (phase < 0.47) name = 'Gibosa creciente';
      else if (phase < 0.53) name = 'Luna llena';
      else if (phase < 0.72) name = 'Gibosa menguante';
      else if (phase < 0.78) name = 'Cuarto menguante';
      else name = 'Luna menguante';

      return { phase: phase, name: name };
    }

    function buildMoonPhaseSvg(cx, cy, r, dateObj) {
      const info = getMoonPhaseInfo(dateObj);
      const p = info.phase;
      const angle = p * 2 * Math.PI;
      const rx = Math.abs(Math.cos(angle)) * r;

      const x0 = cx.toFixed(2);
      const yTop = (cy - r).toFixed(2);
      const yBot = (cy + r).toFixed(2);
      const rStr = r.toFixed(2);
      const rxStr = rx.toFixed(2);

      let litSvg = '';
      if (p >= 0.025 && p <= 0.975) {
        let litPath = '';
        if (Math.abs(p - 0.5) < 0.025) {
          litPath = `M ${x0} ${yTop} A ${rStr} ${rStr} 0 1 0 ${x0} ${yBot} A ${rStr} ${rStr} 0 1 0 ${x0} ${yTop} Z`;
        } else if (p < 0.5) {
          // Southern Hemisphere waxing: illuminated on the LEFT
          if (rx < 0.35) {
            litPath = `M ${x0} ${yTop} A ${rStr} ${rStr} 0 0 0 ${x0} ${yBot} L ${x0} ${yTop} Z`;
          } else {
            const sweepTerm = p < 0.25 ? 1 : 0;
            litPath = `M ${x0} ${yTop} A ${rStr} ${rStr} 0 0 0 ${x0} ${yBot} A ${rxStr} ${rStr} 0 0 ${sweepTerm} ${x0} ${yTop} Z`;
          }
        } else {
          // Southern Hemisphere waning: illuminated on the RIGHT
          if (rx < 0.35) {
            litPath = `M ${x0} ${yTop} A ${rStr} ${rStr} 0 0 1 ${x0} ${yBot} L ${x0} ${yTop} Z`;
          } else {
            const sweepTerm = p < 0.75 ? 1 : 0;
            litPath = `M ${x0} ${yTop} A ${rStr} ${rStr} 0 0 1 ${x0} ${yBot} A ${rxStr} ${rStr} 0 0 ${sweepTerm} ${x0} ${yTop} Z`;
          }
        }
        litSvg = `
          <defs><clipPath id="moonLitClip"><path d="${litPath}"/></clipPath></defs>
          <path d="${litPath}" fill="#fef08a"/>
          <g clip-path="url(#moonLitClip)" fill="#eab308" opacity="0.28">
            <circle cx="${(cx - r * 0.34).toFixed(1)}" cy="${(cy - r * 0.22).toFixed(1)}" r="${(r * 0.18).toFixed(1)}"/>
            <circle cx="${(cx + r * 0.28).toFixed(1)}" cy="${(cy + r * 0.15).toFixed(1)}" r="${(r * 0.23).toFixed(1)}"/>
            <circle cx="${(cx - r * 0.08).toFixed(1)}" cy="${(cy + r * 0.42).toFixed(1)}" r="${(r * 0.14).toFixed(1)}"/>
          </g>`;
      }

      return `<g class="anim-float">
        <circle cx="${x0}" cy="${cy}" r="${(r * 1.48).toFixed(1)}" fill="rgba(254, 240, 138, 0.11)"/>
        <circle cx="${x0}" cy="${cy}" r="${rStr}" fill="#172033" stroke="rgba(226, 232, 240, 0.22)" stroke-width="0.9"/>
        ${litSvg}
      </g>`;
    }

    function buildNightSkySvg(dimmed) {
      const op = dimmed ? '0.45' : '1';
      return `<g opacity="${op}">
        <g class="anim-twinkle" fill="#e2e8f0">
          <circle cx="24" cy="24" r="1.4"/><circle cx="48" cy="14" r="1.1" fill="#93c5fd"/>
          <circle cx="76" cy="27" r="1.5"/><circle cx="132" cy="17" r="1.2"/>
          <circle cx="151" cy="34" r="1.6" fill="#fef08a"/><circle cx="38" cy="46" r="1.1"/>
        </g>
        ${buildMoonPhaseSvg(186, 25, 13, new Date())}
      </g>`;
    }

    function petReact(ev, pet) {
      if (ev) ev.stopPropagation();
      const box = document.getElementById('wSceneBox');
      if (!box) return;
      const group = box.querySelector('[data-pet="' + pet + '"]');
      if (group) {
        group.classList.remove('pet-hop');
        void group.offsetWidth;
        group.classList.add('pet-hop');
        setTimeout(() => group.classList.remove('pet-hop'), 600);
      }
      const leftPct = pet === 'cat' ? 23 : 77;
      const icons = pet === 'cat' ? ['💖', '🐾', '✨'] : ['💖', '🦴', '🐾'];
      const words = pet === 'cat' ? ['Miau ♥', 'Prrr ♥'] : ['¡Guau! ♥', '¡Woof! ♥'];

      const bubble = document.createElement('span');
      bubble.className = 'pet-bubble';
      bubble.style.left = leftPct + '%';
      bubble.style.bottom = '46px';
      bubble.textContent = words[Math.floor(Math.random() * words.length)];
      box.appendChild(bubble);
      setTimeout(() => bubble.remove(), 1150);

      icons.forEach((ic, idx) => {
        const sp = document.createElement('span');
        sp.className = 'pet-pop';
        sp.style.left = (leftPct + (idx - 1) * 5) + '%';
        sp.style.bottom = (28 + idx * 5) + 'px';
        sp.style.animationDelay = (idx * 75) + 'ms';
        sp.textContent = ic;
        box.appendChild(sp);
        setTimeout(() => sp.remove(), 1100);
      });
    }

    // Calico Cat (Gata tricolor fiel a la foto: pata derecha naranja c/ media blanca, pata izquierda blanca, antifaz negro/atigrado y ojos verde salvia)
    function buildCalicoCatSvg(x, y, mode) {
      const happyEyes = mode === 'hot'
        ? `<path d="M-5.2 -17.8 Q-3.5 -19.5 -1.8 -17.8" stroke="#111827" stroke-width="1.4" stroke-linecap="round"/>
           <path d="M1.8 -17.8 Q3.5 -19.5 5.2 -17.8" stroke="#111827" stroke-width="1.4" stroke-linecap="round"/>`
        : `<!-- Almond sage-green eyes with dark eyeliner & vertical slit pupils -->
           <ellipse cx="-3.6" cy="-17.8" rx="1.95" ry="1.45" fill="#111827"/>
           <ellipse cx="3.6" cy="-17.8" rx="1.95" ry="1.45" fill="#111827"/>
           <ellipse cx="-3.6" cy="-17.8" rx="1.65" ry="1.2" fill="#a3c977"/>
           <ellipse cx="3.6" cy="-17.8" rx="1.65" ry="1.2" fill="#a3c977"/>
           <ellipse cx="-3.6" cy="-17.8" rx="0.45" ry="1.05" fill="#111827"/>
           <ellipse cx="3.6" cy="-17.8" rx="0.45" ry="1.05" fill="#111827"/>
           <circle cx="-4.2" cy="-18.3" r="0.38" fill="#ffffff"/>
           <circle cx="3.0" cy="-18.3" r="0.38" fill="#ffffff"/>`;
      const scarf = mode === 'cold'
        ? `<rect x="-6.4" y="-12.2" width="12.8" height="3.2" rx="1.6" fill="#38bdf8"/>
           <path d="M2.2 -10 L5.4 -4.5 L1.8 -4.5 Z" fill="#0284c7"/>`
        : '';
      return `<g class="pet-click" onclick="petReact(event, 'cat')" transform="translate(${x},${y}) scale(1.14)"><g data-pet="cat">
        <g class="anim-tail">
          <path d="M-4.5 -8.5 C-9.5 -12.5, -11.5 -21, -13.2 -29.5" stroke="#1c1f24" stroke-width="3.3" stroke-linecap="round"/>
          <path d="M-7.2 -12.2 C-9.2 -15, -10.2 -17.5, -11.1 -20" stroke="#d98a3f" stroke-width="3.1" stroke-linecap="round"/>
          <path d="M-10.2 -18.2 C-10.9 -20, -11.4 -21.6, -11.9 -23.2" stroke="#cbd5e1" stroke-width="2.9" stroke-linecap="round"/>
          <path d="M-12.1 -24.5 L-13.3 -29.8" stroke="#111827" stroke-width="3.2" stroke-linecap="round"/>
        </g>
        <!-- Back & shoulder torso with warm ginger-orange coat, black saddle & white chest -->
        <path d="M-7.5 -2.5 C-8.2 -10, -4.5 -14, 0.2 -14 C4.8 -14, 8.2 -10, 7.6 -2.5 Z" fill="#f8fafc" stroke="#cbd5e1" stroke-width="0.45"/>
        <!-- Ginger left flank & shoulder + subtle tabby stripes -->
        <path d="M-7.5 -2.5 C-8.1 -9, -5.2 -13.4, -0.8 -13.6 L-0.4 -6.8 C-3.2 -6.5, -5.8 -4.5, -7.5 -2.5 Z" fill="#de8d3e"/>
        <path d="M-6.6 -8.4 L-3.6 -7.6 M-5.8 -10.8 L-2.8 -10" stroke="#b45309" stroke-width="0.7" stroke-linecap="round" opacity="0.65"/>
        <!-- Bold black saddle patch on upper back/right shoulder -->
        <path d="M-3.4 -13.6 C0.5 -14.2, 5.2 -12.8, 6.2 -9.4 C3.4 -8.2, -0.5 -9.8, -3.4 -13.6 Z" fill="#1c1f24"/>
        <!-- Rear hind leg peek (white) -->
        <ellipse cx="-6.6" cy="-1.2" rx="1.9" ry="1.8" fill="#f1f5f9" stroke="#cbd5e1" stroke-width="0.4"/>
        <!-- Asymmetric Front Legs: Left leg ginger-orange w/ white paw sock; Right leg pure snowy white -->
        <path d="M-5.2 -8.2 L-5.6 -0.6 L-2.1 -0.6 L-1.8 -8.2 Z" fill="#d98a3f"/>
        <path d="M-5.2 -5.2 H-2.2 M-5.4 -3.2 H-2.1" stroke="#b45309" stroke-width="0.65" stroke-linecap="round" opacity="0.65"/>
        <ellipse cx="-3.9" cy="0.1" rx="2.1" ry="1.35" fill="#ffffff" stroke="#cbd5e1" stroke-width="0.45"/>
        <path d="M2.0 -8.2 L2.3 -0.4 L5.8 -0.4 L5.4 -8.2 Z" fill="#ffffff" stroke="#e2e8f0" stroke-width="0.35"/>
        <ellipse cx="4.1" cy="0.2" rx="2.15" ry="1.4" fill="#ffffff" stroke="#cbd5e1" stroke-width="0.45"/>
        <!-- Charcoal-brown ears with soft cream-pink interiors -->
        <polygon points="-7.6,-20.2 -6.8,-27.6 -1.4,-22.6" fill="#383532"/>
        <polygon points="-6.3,-21.2 -5.9,-25.4 -2.7,-22.4" fill="#e5d6c7"/>
        <polygon points="7.6,-20.2 6.8,-27.6 1.4,-22.6" fill="#383532"/>
        <polygon points="6.3,-21.2 5.9,-25.4 2.7,-22.4" fill="#e5d6c7"/>
        <!-- Head: white base, black forehead cap split by orange center blaze, tabby cheeks, crisp white muzzle -->
        <ellipse cx="0" cy="-17.8" rx="7.8" ry="6.2" fill="#ffffff" stroke="#cbd5e1" stroke-width="0.45"/>
        <!-- Marbled brown-orange tabby cheek patches -->
        <path d="M-7.7 -17.6 C-7.5 -14.2, -5.2 -12.6, -2.5 -13.6 C-2.2 -15.8, -4.4 -17.8, -7.7 -17.6 Z" fill="#9e7c5d"/>
        <path d="M7.7 -17.6 C7.5 -14.2, 5.2 -12.6, 2.5 -13.6 C2.2 -15.8, 4.4 -17.8, 7.7 -17.6 Z" fill="#9e7c5d"/>
        <!-- Dark charcoal-black cap over forehead -->
        <path d="M-7.5 -19.2 C-6.2 -23.6, -2.2 -24.2, 0 -24 C2.2 -24.2, 6.2 -23.6, 7.5 -19.2 C4.8 -19.4, 2.2 -20.2, 0 -20.2 C-2.2 -20.2, -4.8 -19.4, -7.5 -19.2 Z" fill="#1e2126"/>
        <!-- Signature warm orange vertical blaze between the eyes -->
        <path d="M-1.5 -22.2 C-0.5 -22.6, 0.8 -22.6, 1.5 -21.8 L1.1 -16.8 C0.4 -16.5, -0.5 -16.5, -1.2 -16.8 Z" fill="#de8d3e"/>
        <!-- Fine dark tabby streaks near eyes/cheeks -->
        <path d="M-6.6 -16.5 L-4.5 -15.8 M6.6 -16.5 L4.5 -15.8" stroke="#1e2126" stroke-width="0.6" stroke-linecap="round" opacity="0.7"/>
        <!-- Crisp white triangular muzzle bridge -->
        <path d="M-3.3 -13.6 Q0 -17.2 3.3 -13.6 Q2.5 -11.6 0 -11.5 Q-2.5 -11.6 -3.3 -13.6 Z" fill="#ffffff"/>
        ${happyEyes}
        <!-- Pink nose, gentle mouth & crisp white whiskers -->
        <polygon points="-1.15,-14.6 1.15,-14.6 0,-13.3" fill="#f9a8d4"/>
        <path d="M-1.6 -12.6 Q0 -11.8 0 -13.2 Q0 -11.8 1.6 -12.6" stroke="#94a3b8" stroke-width="0.75" stroke-linecap="round"/>
        <g stroke="#f8fafc" stroke-width="0.65" stroke-linecap="round" opacity="0.9">
          <line x1="-4.2" y1="-14.4" x2="-10.2" y2="-15.2"/><line x1="-4.2" y1="-13.4" x2="-10.0" y2="-13.2"/><line x1="-4.0" y1="-12.4" x2="-9.4" y2="-11.4"/>
          <line x1="4.2" y1="-14.4" x2="10.2" y2="-15.2"/><line x1="4.2" y1="-13.4" x2="10.0" y2="-13.2"/><line x1="4.0" y1="-12.4" x2="9.4" y2="-11.4"/>
        </g>
        ${scarf}
      </g></g>`;
    }

    // White Shih Tzu (Perrito Shih Tzu crema/blanco fiel a la foto: orejas gris humo con puntas oscuras, cola plumosa crema, collar de cuero marrón con hebilla plateada)
    function buildShihTzuSvg(x, y, mode) {
      const collar = mode === 'cold'
        ? `<rect x="-6.6" y="-11.6" width="13.2" height="3.2" rx="1.6" fill="#ff5c72"/>
           <path d="M-4.6 -9.4 L-6.4 -4 L-2.6 -4 Z" fill="#e11d48"/>`
        : `<!-- Dark brown leather collar & metallic silver buckle -->
           <path d="M-6.4 -11.4 Q0 -8.2 6.4 -11.4 L6.0 -9.0 Q0 -5.8 -6.0 -9.0 Z" fill="#6b3e26" stroke="#4a2917" stroke-width="0.45"/>
           <rect x="-1.9" y="-9.9" width="3.8" height="2.9" rx="0.6" fill="none" stroke="#e2e8f0" stroke-width="0.95"/>
           <line x1="0" y1="-9.9" x2="0" y2="-7.0" stroke="#cbd5e1" stroke-width="0.7"/>`;
      const tongue = mode === 'hot'
        ? `<path d="M-1.1 -13.2 C-1.1 -10.8, 1.1 -10.8, 1.1 -13.2 Z" fill="#fb7185"/>`
        : '';
      return `<g class="pet-click" onclick="petReact(event, 'dog')" transform="translate(${x},${y}) scale(1.14)"><g data-pet="dog">
        <!-- Feathery cream-champagne plume tail curled high -->
        <g class="anim-wag">
          <path d="M5.5 -6.2 C9.5 -7.5, 13.8 -12.5, 13.5 -19.2 C12.2 -17.8, 10.8 -18, 11.4 -21.5 C9.4 -19.5, 7.6 -20.2, 7.2 -22.8 C5.2 -20, 3.8 -16.8, 5.2 -11.5 Z" fill="#f2ece1" stroke="#d8c6ad" stroke-width="0.8" stroke-linejoin="round"/>
          <path d="M6.5 -9.5 C8.8 -12.5, 9.8 -16.5, 9.2 -19.8" stroke="#d8c6ad" stroke-width="1.0" stroke-linecap="round"/>
        </g>
        <!-- Fluffy cream-white rounded torso with champagne-beige shading -->
        <ellipse cx="0" cy="-6.2" rx="8.4" ry="6.4" fill="#f4efe4" stroke="#d8cab6" stroke-width="0.6"/>
        <path d="M-6.6 -7.2 C-4.2 -9.2, -1.6 -8.4, -2.2 -3.6 C-4.8 -2.8, -6.8 -4.2, -6.6 -7.2 Z" fill="#e5dac7"/>
        <ellipse cx="0" cy="-5.2" rx="4.6" ry="4.5" fill="#f8f5ee"/>
        <!-- Fluffy cream paws -->
        <ellipse cx="-3.6" cy="0.2" rx="2.7" ry="1.65" fill="#f8f5ee" stroke="#d8cab6" stroke-width="0.55"/>
        <ellipse cx="3.6" cy="0.2" rx="2.7" ry="1.65" fill="#f8f5ee" stroke="#d8cab6" stroke-width="0.55"/>
        <!-- Signature smoky taupe-gray floppy ears fading to charcoal tips -->
        <path d="M-6.4 -21.2 C-11.2 -19.8, -12.2 -11.5, -8.8 -10.0 C-6.4 -9.2, -5.4 -13.2, -6.0 -18.5 Z" fill="#7d766c" stroke="#57534e" stroke-width="0.55"/>
        <path d="M-10.6 -14.2 C-11.4 -11.6, -9.8 -9.8, -7.8 -10.2 C-7.2 -11.6, -8.4 -13.2, -10.6 -14.2 Z" fill="#3f3c38"/>
        <path d="M-8.8 -18.2 C-9.6 -15.8, -9.4 -13.2, -8.2 -11.2" stroke="#bdb5a8" stroke-width="0.9" stroke-linecap="round"/>
        <path d="M6.4 -21.2 C11.2 -19.8, 12.2 -11.5, 8.8 -10.0 C6.4 -9.2, 5.4 -13.2, 6.0 -18.5 Z" fill="#7d766c" stroke="#57534e" stroke-width="0.55"/>
        <path d="M10.6 -14.2 C11.4 -11.6, 9.8 -9.8, 7.8 -10.2 C7.2 -11.6, 8.4 -13.2, 10.6 -14.2 Z" fill="#3f3c38"/>
        <path d="M8.8 -18.2 C9.6 -15.8, 9.4 -13.2, 8.2 -11.2" stroke="#bdb5a8" stroke-width="0.9" stroke-linecap="round"/>
        <!-- Collar (brown leather + silver buckle) -->
        ${collar}
        <!-- Fluffy rounded cream-white head (no topknot bow) -->
        <ellipse cx="0" cy="-17.6" rx="8.2" ry="6.8" fill="#f7f3ea" stroke="#d8cab6" stroke-width="0.55"/>
        <path d="M-4.8 -23.6 Q-2.2 -25.4 0 -24.2 Q2.2 -25.4 4.8 -23.6" fill="#f7f3ea" stroke="#d8cab6" stroke-width="0.5"/>
        <!-- Dark glossy eyes partly framed by soft cream bangs -->
        <circle cx="-3.3" cy="-18.0" r="1.65" fill="#1a1614"/><circle cx="3.3" cy="-18.0" r="1.65" fill="#1a1614"/>
        <circle cx="-3.8" cy="-18.5" r="0.52" fill="#ffffff"/><circle cx="2.8" cy="-18.5" r="0.52" fill="#ffffff"/>
        <!-- Soft cream forehead wisps -->
        <path d="M-5.8 -21.2 Q-3.2 -18.4 -0.6 -19.2 Q0 -20.5 0 -19.2 Q3.2 -18.4 5.8 -21.2" fill="#f7f3ea" stroke="#e2d9c8" stroke-width="0.55" stroke-linecap="round"/>
        <!-- Subtle warm cinnamon-brown chin/beard tint & fluffy white mustache -->
        <ellipse cx="0" cy="-13.2" rx="3.0" ry="1.9" fill="#b57e5e" opacity="0.65"/>
        <ellipse cx="-3.4" cy="-15.2" rx="3.5" ry="2.2" fill="#f5f0e6" stroke="#e2d9c8" stroke-width="0.45"/>
        <ellipse cx="3.4" cy="-15.2" rx="3.5" ry="2.2" fill="#f5f0e6" stroke="#e2d9c8" stroke-width="0.45"/>
        <!-- Tiny black button nose & mouth -->
        <ellipse cx="0" cy="-16.0" rx="1.65" ry="1.15" fill="#171717"/>
        ${tongue}
        <path d="M-1.8 -14.2 Q0 -13.1 0 -14.8 Q0 -13.1 1.8 -14.2" stroke="#573d31" stroke-width="0.85" stroke-linecap="round"/>
      </g></g>`;
    }

    function buildWeatherCharacter(metaIcon, tempC, windKmh, isDay) {
      const moonInfo = getMoonPhaseInfo(new Date());

      // Reusable human face helper
      const personFace = (hx, hy, sunglasses, chilly) => `
        <rect x="${hx - 2.6}" y="${hy + 9.5}" width="5.2" height="5" rx="2" fill="#f1bfa0"/>
        <!-- Back hair + ears -->
        <circle cx="${hx - 11.4}" cy="${hy + 0.5}" r="2.3" fill="#f1bfa0"/>
        <circle cx="${hx + 11.4}" cy="${hy + 0.5}" r="2.3" fill="#f1bfa0"/>
        <circle cx="${hx}" cy="${hy}" r="11.4" fill="#fbd3b6"/>
        <!-- Hair crown -->
        <path d="M${hx - 11.5} ${hy - 1} C${hx - 12} ${hy - 14.5}, ${hx + 12} ${hy - 14.5}, ${hx + 11.5} ${hy - 1} C${hx + 8.5} ${hy - 7.5}, ${hx + 2} ${hy - 8.5}, ${hx - 3.5} ${hy - 6.5} C${hx - 7} ${hy - 5}, ${hx - 9.8} ${hy - 4}, ${hx - 11.5} ${hy - 1} Z" fill="#2b211c"/>
        <path d="M${hx - 5.5} ${hy - 9.2} Q${hx} ${hy - 11.2} ${hx + 5.8} ${hy - 8.4}" stroke="#4b3a32" stroke-width="1.3" stroke-linecap="round"/>
        <!-- Eyebrows -->
        <path d="M${hx - 6.5} ${hy - 3.8} Q${hx - 4.2} ${hy - 4.8} ${hx - 2} ${hy - 3.8}" stroke="#2b211c" stroke-width="1.15" stroke-linecap="round"/>
        <path d="M${hx + 2} ${hy - 3.8} Q${hx + 4.2} ${hy - 4.8} ${hx + 6.5} ${hy - 3.8}" stroke="#2b211c" stroke-width="1.15" stroke-linecap="round"/>
        ${sunglasses ? `
          <rect x="${hx - 9.5}" y="${hy - 2.6}" width="8.5" height="5.8" rx="2" fill="#0f172a" stroke="#475569" stroke-width="0.9"/>
          <rect x="${hx + 1}" y="${hy - 2.6}" width="8.5" height="5.8" rx="2" fill="#0f172a" stroke="#475569" stroke-width="0.9"/>
          <line x1="${hx - 1}" y1="${hy - 0.3}" x2="${hx + 1}" y2="${hy - 0.3}" stroke="#475569" stroke-width="1.5"/>
          <line x1="${hx - 7.5}" y1="${hy - 1.1}" x2="${hx - 4.2}" y2="${hy - 1.1}" stroke="#38bdf8" stroke-width="1.1" stroke-linecap="round"/>
          <line x1="${hx + 3}" y1="${hy - 1.1}" x2="${hx + 6.3}" y2="${hy - 1.1}" stroke="#38bdf8" stroke-width="1.1" stroke-linecap="round"/>
        ` : `
          <ellipse cx="${hx - 4.2}" cy="${hy - 0.2}" rx="1.5" ry="1.8" fill="#1e293b"/>
          <ellipse cx="${hx + 4.2}" cy="${hy - 0.2}" rx="1.5" ry="1.8" fill="#1e293b"/>
          <circle cx="${hx - 4.7}" cy="${hy - 0.8}" r="0.55" fill="#ffffff"/>
          <circle cx="${hx + 3.7}" cy="${hy - 0.8}" r="0.55" fill="#ffffff"/>
        `}
        <!-- Cheek blush & nose/smile -->
        <ellipse cx="${hx - 6.6}" cy="${hy + 3.2}" rx="2.1" ry="1.1" fill="#fb7185" opacity="${chilly ? '0.52' : '0.28'}"/>
        <ellipse cx="${hx + 6.6}" cy="${hy + 3.2}" rx="2.1" ry="1.1" fill="#fb7185" opacity="${chilly ? '0.52' : '0.28'}"/>
        <path d="M${hx - 0.5} ${hy + 1.8} L${hx + 0.5} ${hy + 2.8}" stroke="#d99a78" stroke-width="1" stroke-linecap="round"/>
        <path d="M${hx - 3.6} ${hy + 4.8} Q${hx} ${hy + 7.6} ${hx + 3.6} ${hy + 4.8}" stroke="#7c2d12" stroke-width="1.4" stroke-linecap="round"/>
      `;

      // 1. Rain / Storm -> Wide glowing umbrella covering person + calico cat + white Shih Tzu
      if (metaIcon === 'rain' || metaIcon === 'storm') {
        const bolt = metaIcon === 'storm'
          ? '<polygon points="186,10 176,27 183,27 179,42 196,21 187,21" fill="#ffb300" opacity="0.95"/>'
          : '';
        const nightSky = !isDay ? buildNightSkySvg(true) : '';
        return {
          cls: 'scene-rain',
          tip: metaIcon === 'storm' ? '¡Tormenta! Paraguas' : 'Llevá paraguas',
          svg: `<svg class="weather-char-svg" viewBox="0 0 220 124" preserveAspectRatio="xMidYMax meet" fill="none">
            ${nightSky}
            <!-- Ground & puddles -->
            <ellipse cx="110" cy="116" rx="98" ry="6.5" fill="rgba(56,189,248,0.12)"/>
            <ellipse cx="32" cy="115" rx="14" ry="2.2" stroke="#38bdf8" stroke-opacity="0.4" stroke-width="1.1"/>
            <ellipse cx="188" cy="115" rx="15" ry="2.4" stroke="#38bdf8" stroke-opacity="0.4" stroke-width="1.1"/>
            <!-- Rain clouds -->
            <path d="M168 23H114a8 8 0 0 1-1.2-15.8A11 11 0 0 1 136 6a8 8 0 0 1 11 4a6.5 6.5 0 0 1 21 13z" fill="rgba(148,163,184,0.18)"/>
            <path d="M84 22H42a7 7 0 0 1-1-13.9A9 9 0 0 1 60 8a6 6 0 0 1 24 14z" fill="rgba(148,163,184,0.14)"/>
            <!-- Animated rain outside umbrella -->
            <g class="anim-rain" stroke="#5A9BF6" stroke-width="1.7" stroke-linecap="round" opacity="0.72">
              <line x1="20" y1="22" x2="14" y2="38"/><line x1="36" y1="54" x2="30" y2="70"/>
              <line x1="68" y1="14" x2="62" y2="28"/><line x1="168" y1="22" x2="162" y2="38"/>
              <line x1="196" y1="36" x2="190" y2="52"/><line x1="22" y1="84" x2="16" y2="100"/>
              <line x1="196" y1="76" x2="190" y2="92"/>
            </g>
            <g class="anim-rain2" stroke="#8B94A6" stroke-width="1.5" stroke-linecap="round" opacity="0.65">
              <line x1="28" y1="36" x2="22" y2="52"/><line x1="48" y1="20" x2="42" y2="34"/>
              <line x1="156" y1="14" x2="150" y2="28"/><line x1="184" y1="54" x2="178" y2="70"/>
              <line x1="206" y1="58" x2="200" y2="74"/><line x1="34" y1="90" x2="28" y2="104"/>
            </g>
            ${bolt}
            <!-- Wide umbrella sheltering everyone -->
            <path d="M44 51 C56 19, 164 19, 176 51 Z" fill="#5A9BF6" fill-opacity="0.22" stroke="#5A9BF6" stroke-width="2.2" stroke-linejoin="round"/>
            <path d="M76 51 C82 30, 96 24, 110 24 C124 24, 138 30, 144 51" stroke="#5A9BF6" stroke-opacity="0.45" stroke-width="1.3"/>
            <line x1="110" y1="19" x2="110" y2="24" stroke="#5A9BF6" stroke-width="2.2" stroke-linecap="round"/>
            <path d="M110 51 L110 78 C110 83, 116.5 83, 116.5 78" stroke="#cbd5e1" stroke-width="2.4" stroke-linecap="round"/>
            <!-- Person in yellow hooded raincoat -->
            ${personFace(96, 52, false, false)}
            <path d="M80 98 L85 66 C85 63.5, 107 63.5, 107 66 L112 98 Z" fill="#fbbf24"/>
            <path d="M90 65 L96 71 L102 65" fill="#f59e0b"/>
            <line x1="96" y1="71" x2="96" y2="98" stroke="#d97706" stroke-width="1.3"/>
            <rect x="87" y="84" width="6" height="5" rx="1.2" fill="#f59e0b"/>
            <rect x="99" y="84" width="6" height="5" rx="1.2" fill="#f59e0b"/>
            <!-- Arms & hands -->
            <path d="M105 70 L111 72" stroke="#f59e0b" stroke-width="4.4" stroke-linecap="round"/>
            <circle cx="111.5" cy="72" r="2.2" fill="#fbd3b6"/>
            <path d="M86 71 L79 83" stroke="#f59e0b" stroke-width="4.4" stroke-linecap="round"/>
            <circle cx="78.5" cy="83.5" r="2.2" fill="#fbd3b6"/>
            <!-- Pants & rain boots -->
            <rect x="88" y="98" width="6.2" height="10" rx="2" fill="#334155"/>
            <rect x="97.8" y="98" width="6.2" height="10" rx="2" fill="#334155"/>
            <path d="M86 108 H94.5 L94.5 113.5 H85.5 C85.5 110.5, 86 108, 86 108 Z" fill="#5A9BF6"/>
            <path d="M97.5 108 H106 L106.5 113.5 H97.5 Z" fill="#5A9BF6"/>
            <!-- Pets cozily sheltered under the umbrella -->
            ${buildCalicoCatSvg(57, 114, 'rain')}
            ${buildShihTzuSvg(151, 114, 'rain')}
          </svg>`
        };
      }
      // 2. Cold (<= 14°C) -> Knit beanie, quilted parka, scarf, cold breath & pets in tiny scarves
      if (tempC <= 14) {
        const nightSky = !isDay ? buildNightSkySvg(false) : `
          <g class="anim-float" fill="#bae6fd" opacity="0.82">
            <circle cx="32" cy="30" r="2.3"/><circle cx="66" cy="54" r="1.8"/><circle cx="158" cy="24" r="2.5"/>
            <circle cx="188" cy="48" r="2"/><circle cx="148" cy="64" r="1.6"/>
          </g>`;
        return {
          cls: 'scene-cold',
          tip: tempC <= 8 ? '¡Helado! Muy abrigado' : 'Fresquito, abrigarse',
          svg: `<svg class="weather-char-svg" viewBox="0 0 220 124" preserveAspectRatio="xMidYMax meet" fill="none">
            <ellipse cx="110" cy="116" rx="98" ry="6.5" fill="rgba(186,230,253,0.16)"/>
            ${nightSky}
            <!-- Cold breath puff -->
            <g class="anim-wind" fill="rgba(224,242,254,0.48)">
              <circle cx="123" cy="50" r="2.6"/><circle cx="130" cy="47" r="3.5"/>
            </g>
            <!-- Head + Knit Pom-pom Beanie -->
            ${personFace(110, 48, false, true)}
            <circle cx="110" cy="22" r="4.8" fill="#ff5c72"/>
            <path d="M97 38 C97 26, 123 26, 123 38 Z" fill="#ff5c72"/>
            <rect x="95.5" y="35.5" width="29" height="5.5" rx="2.7" fill="#f8fafc"/>
            <!-- Cozy Puffer Parka -->
            <rect x="92" y="64" width="36" height="33" rx="11" fill="#6366f1"/>
            <line x1="94" y1="74" x2="126" y2="74" stroke="#4338ca" stroke-width="1.6"/>
            <line x1="94" y1="84" x2="126" y2="84" stroke="#4338ca" stroke-width="1.6"/>
            <line x1="110" y1="65" x2="110" y2="97" stroke="#4338ca" stroke-width="1.5"/>
            <!-- Warm Scarf -->
            <rect x="97.5" y="58" width="25" height="6.8" rx="3.4" fill="#38bdf8"/>
            <path d="M114 63 L121 81 L112 81 Z" fill="#0ea5e9"/>
            <!-- Sleeves & mittens -->
            <path d="M93 69 L84 82" stroke="#4f46e5" stroke-width="5.2" stroke-linecap="round"/>
            <path d="M127 69 L136 82" stroke="#4f46e5" stroke-width="5.2" stroke-linecap="round"/>
            <circle cx="83.5" cy="83" r="3.8" fill="#ff5c72"/><circle cx="136.5" cy="83" r="3.8" fill="#ff5c72"/>
            <!-- Jeans & boots -->
            <rect x="99" y="97" width="8.5" height="12" rx="3" fill="#1e293b"/>
            <rect x="112.5" y="97" width="8.5" height="12" rx="3" fill="#1e293b"/>
            <rect x="97.5" y="108.5" width="10.5" height="5" rx="2.5" fill="#38bdf8"/>
            <rect x="112" y="108.5" width="10.5" height="5" rx="2.5" fill="#38bdf8"/>
            <!-- Pets in matching scarves -->
            ${buildCalicoCatSvg(48, 114, 'cold')}
            ${buildShihTzuSvg(171, 114, 'cold')}
          </svg>`
        };
      }
      // 3. Hot / Sunny (>= 27°C or sunny day) -> Sunglasses, iced drink, happy pets
      if (tempC >= 27 || (metaIcon === 'sun' && isDay)) {
        const sky = !isDay ? buildNightSkySvg(false) : `
          <g class="anim-float">
            <circle cx="182" cy="27" r="13" fill="#ffb300" fill-opacity="0.28" stroke="#ffb300" stroke-width="2.2"/>
            <path d="M182 7v4.5M182 42.5V47M162 27h4.5M197.5 27H202M167.8 12.8l3.2 3.2M193 38l3.2 3.2M196.2 12.8L193 16M171 38l-3.2 3.2" stroke="#ffb300" stroke-width="1.9" stroke-linecap="round"/>
          </g>`;
        return {
          cls: !isDay ? 'scene-night' : 'scene-hot',
          tip: tempC >= 30 ? '¡Mucho calor! Hidratate' : (!isDay ? `Noche cálida · ${moonInfo.name}` : 'Sol + anteojos'),
          svg: `<svg class="weather-char-svg" viewBox="0 0 220 124" preserveAspectRatio="xMidYMax meet" fill="none">
            <ellipse cx="110" cy="116" rx="98" ry="6.5" fill="${!isDay ? 'rgba(129,140,248,0.14)' : 'rgba(255,179,0,0.14)'}"/>
            ${sky}
            ${personFace(104, 46, true, false)}
            <!-- Summer Mint T-shirt -->
            <path d="M89 88 L92 61 C92 58.5, 116 58.5, 116 61 L119 88 Z" fill="#10b981"/>
            <path d="M97 60 Q104 64.5 111 60" stroke="#059669" stroke-width="1.6"/>
            <!-- Arms & Iced Drink -->
            <path d="M92 65 L83 78" stroke="#fbd3b6" stroke-width="4.4" stroke-linecap="round"/>
            <path d="M115 65 L127 72" stroke="#fbd3b6" stroke-width="4.4" stroke-linecap="round"/>
            <path d="M126 62 H137 L135.2 78 H127.8 Z" fill="#38bdf8" fill-opacity="0.88" stroke="#e0f2fe" stroke-width="1.2"/>
            <rect x="128.5" y="64.5" width="3.2" height="3.2" rx="0.6" fill="#ffffff" opacity="0.7"/>
            <rect x="131.8" y="67.5" width="3" height="3" rx="0.6" fill="#ffffff" opacity="0.6"/>
            <line x1="132.5" y1="62" x2="137" y2="52" stroke="#ff5c72" stroke-width="2" stroke-linecap="round"/>
            <!-- Shorts, legs & sneakers -->
            <rect x="91" y="88" width="26" height="10" rx="3" fill="#334155"/>
            <rect x="94.5" y="98" width="5.2" height="11" rx="2" fill="#fbd3b6"/>
            <rect x="108.3" y="98" width="5.2" height="11" rx="2" fill="#fbd3b6"/>
            <rect x="93" y="108.5" width="9" height="4.8" rx="2.4" fill="#f8fafc"/>
            <rect x="106.8" y="108.5" width="9" height="4.8" rx="2.4" fill="#f8fafc"/>
            <!-- Relaxed Calico Cat & Happy Panting White Shih Tzu -->
            ${buildCalicoCatSvg(46, 114, 'hot')}
            ${buildShihTzuSvg(169, 114, 'hot')}
          </svg>`
        };
      }
      // 4. Windy (>= 26 km/h) -> Windbreaker, blowing scarf & gusts
      if (windKmh >= 26) {
        const nightSky = !isDay ? buildNightSkySvg(false) : '';
        return {
          cls: 'scene-wind',
          tip: 'Mucho viento afuera',
          svg: `<svg class="weather-char-svg" viewBox="0 0 220 124" preserveAspectRatio="xMidYMax meet" fill="none">
            <ellipse cx="110" cy="116" rx="98" ry="6.5" fill="rgba(148,163,184,0.12)"/>
            ${nightSky}
            <g class="anim-wind" stroke="#94a3b8" stroke-width="1.8" stroke-linecap="round">
              <path d="M14 30 H64 C71 30, 71 22, 64 22"/>
              <path d="M134 44 H184 C192 44, 192 36, 184 36"/>
            </g>
            <g class="anim-wind2" stroke="#cbd5e1" stroke-width="1.5" stroke-linecap="round" opacity="0.72">
              <path d="M22 60 H68 C74 60, 74 67, 68 67"/>
              <path d="M142 74 H192 C198 74, 198 81, 192 81"/>
            </g>
            ${personFace(104, 48, false, false)}
            <!-- Windbreaker jacket -->
            <path d="M90 97 L93.5 63 C93.5 61, 114.5 61, 114.5 63 L117 97 Z" fill="#0ea5e9"/>
            <line x1="104" y1="62" x2="104" y2="97" stroke="#0369a1" stroke-width="1.4"/>
            <!-- Streaming scarf -->
            <path d="M97 61 Q124 58 152 49" stroke="#ffb300" stroke-width="5.2" stroke-linecap="round"/>
            <path d="M104 63 Q128 65 148 59" stroke="#f59e0b" stroke-width="3.2" stroke-linecap="round"/>
            <!-- Arms -->
            <path d="M92 67 L84 82" stroke="#0284c7" stroke-width="4.4" stroke-linecap="round"/>
            <circle cx="83.5" cy="82.5" r="2.2" fill="#fbd3b6"/>
            <path d="M115 67 L122 82" stroke="#0284c7" stroke-width="4.4" stroke-linecap="round"/>
            <circle cx="122.5" cy="82.5" r="2.2" fill="#fbd3b6"/>
            <!-- Jeans & sneakers -->
            <rect x="94.5" y="97" width="7.2" height="12" rx="2.5" fill="#1e293b"/>
            <rect x="106.3" y="97" width="7.2" height="12" rx="2.5" fill="#1e293b"/>
            <rect x="93" y="108.5" width="9.5" height="4.8" rx="2.4" fill="#e2e8f0"/>
            <rect x="105.5" y="108.5" width="9.5" height="4.8" rx="2.4" fill="#e2e8f0"/>
            ${buildCalicoCatSvg(48, 114, 'wind')}
            ${buildShihTzuSvg(168, 114, 'wind')}
          </svg>`
        };
      }
      // 5. Night -> Real astronomical Lunar Phase + Stars + Hoodie + Pets
      if (!isDay) {
        return {
          cls: 'scene-night',
          tip: moonInfo.name,
          svg: `<svg class="weather-char-svg" viewBox="0 0 220 124" preserveAspectRatio="xMidYMax meet" fill="none">
            <ellipse cx="110" cy="116" rx="98" ry="6.5" fill="rgba(129,140,248,0.14)"/>
            ${buildNightSkySvg(false)}
            ${personFace(108, 48, false, false)}
            <!-- Cozy Pullover Hoodie -->
            <rect x="92" y="63" width="32" height="34" rx="10" fill="#818cf8"/>
            <path d="M98 63 Q108 69 118 63" stroke="#6366f1" stroke-width="2.2" stroke-linecap="round"/>
            <line x1="104" y1="66" x2="104" y2="75" stroke="#f8fafc" stroke-width="1.3" stroke-linecap="round"/>
            <line x1="112" y1="66" x2="112" y2="75" stroke="#f8fafc" stroke-width="1.3" stroke-linecap="round"/>
            <path d="M99 81 H117 L119 92 H97 Z" fill="#6366f1" opacity="0.65"/>
            <!-- Arms resting in hoodie -->
            <path d="M93 68 L88 83 L98 86" stroke="#6366f1" stroke-width="4.6" stroke-linecap="round" stroke-linejoin="round"/>
            <path d="M123 68 L128 83 L118 86" stroke="#6366f1" stroke-width="4.6" stroke-linecap="round" stroke-linejoin="round"/>
            <!-- Jeans & sneakers -->
            <rect x="98" y="97" width="7.8" height="12" rx="2.5" fill="#1e293b"/>
            <rect x="110.2" y="97" width="7.8" height="12" rx="2.5" fill="#1e293b"/>
            <rect x="96.5" y="108.5" width="9.8" height="4.8" rx="2.4" fill="#e2e8f0"/>
            <rect x="109.5" y="108.5" width="9.8" height="4.8" rx="2.4" fill="#e2e8f0"/>
            <!-- Pets stargazing -->
            ${buildCalicoCatSvg(48, 114, 'night')}
            ${buildShihTzuSvg(168, 114, 'night')}
          </svg>`
        };
      }
      // 6. Mild / Cloudy Day -> Layered overshirt + waving cheerfully + both pets
      return {
        cls: 'scene-mild',
        tip: 'Clima ideal',
        svg: `<svg class="weather-char-svg" viewBox="0 0 220 124" preserveAspectRatio="xMidYMax meet" fill="none">
          <ellipse cx="110" cy="116" rx="98" ry="6.5" fill="rgba(90,155,246,0.12)"/>
          <g class="anim-float">
            <path d="M194 34H156a8 8 0 0 1-1-15.8A10 10 0 0 1 174 16a7 7 0 0 1 20 18z" fill="#cbd5e1" fill-opacity="0.18" stroke="#cbd5e1" stroke-opacity="0.45" stroke-width="1.4"/>
            <path d="M74 28H46a6 6 0 0 1-.8-11.9A8 8 0 0 1 60 15a5.5 5.5 0 0 1 14 13z" fill="#cbd5e1" fill-opacity="0.13"/>
          </g>
          ${personFace(108, 47, false, false)}
          <!-- Crisp white tee + steel cobalt overshirt -->
          <rect x="94" y="62" width="28" height="35" rx="9" fill="#5A9BF6" fill-opacity="0.86"/>
          <rect x="102.5" y="62" width="11" height="35" fill="#E6E8ED" opacity="0.92"/>
          <!-- Left arm relaxed, right arm waving -->
          <path d="M94 67 L84 82" stroke="#4486E4" stroke-width="4.6" stroke-linecap="round"/>
          <circle cx="83.5" cy="82.5" r="2.2" fill="#fbd3b6"/>
          <path d="M122 67 L133 56" stroke="#4486E4" stroke-width="4.6" stroke-linecap="round"/>
          <circle cx="134" cy="55" r="2.4" fill="#fbd3b6"/>
          <!-- Jeans & sneakers -->
          <rect x="98" y="97" width="7.8" height="12" rx="2.5" fill="#1e293b"/>
          <rect x="110.2" y="97" width="7.8" height="12" rx="2.5" fill="#1e293b"/>
          <rect x="96.5" y="108.5" width="9.8" height="4.8" rx="2.4" fill="#f8fafc"/>
          <rect x="109.5" y="108.5" width="9.8" height="4.8" rx="2.4" fill="#f8fafc"/>
          <!-- Calico Cat & White Shih Tzu -->
          ${buildCalicoCatSvg(48, 114, 'mild')}
          ${buildShihTzuSvg(168, 114, 'mild')}
        </svg>`
      };
    }

    const HIDDEN_MATCHES_KEY = 'pcmonitor_hidden_matches_v2';
    const FUTBOL_TAB_KEY = 'pcmonitor_futbol_tab';
    const FUTBOL_AUTO_KEY = 'pcmonitor_futbol_auto';
    const FUTBOL_TAB_ORDER = ['arg', 'boca', 'selecciones', 'europa', 'otros'];
    const ALL_FUTBOL_TABS = ['arg', 'boca', 'selecciones', 'europa', 'otros', 'torneos'];
    let lastWidgetsData = null;
    let pendingDeleteMatchId = null;
    let activeFutbolTab = (function () {
      try {
        const s = localStorage.getItem(FUTBOL_TAB_KEY);
        return ALL_FUTBOL_TABS.includes(s) ? s : 'arg';
      } catch (e) { return 'arg'; }
    })();
    let autoRotateOn = (function () {
      try { return localStorage.getItem(FUTBOL_AUTO_KEY) === '1'; } catch (e) { return false; }
    })();
    let autoRotateTimer = null;
    let lastManualFutbolTabAt = 0;

    function getLiveFutbolTabs(w) {
      if (!w) return [];
      return FUTBOL_TAB_ORDER.filter(t => {
        const activeHidden = getHiddenSet(t);
        const evs = collectEventsForTab(w, t).filter(item => !activeHidden.has(item.id));
        return evs.some(item => getEventStatus(item.ev).state === 'in');
      });
    }

    function getAutoRotationPool(w) {
      const liveTabs = getLiveFutbolTabs(w);
      const primaryLive = liveTabs.filter(t => t !== 'otros');
      // If no live games outside OTROS (including when OTROS is the only live tab), rotate normally across all tabs
      if (primaryLive.length === 0) return FUTBOL_TAB_ORDER;
      return liveTabs;
    }

    function syncAutoRotateUI() {
      const btn = document.getElementById('autoRotBtn');
      if (btn) {
        btn.classList.toggle('on', autoRotateOn);
        btn.textContent = '↻';
      }
      if (autoRotateTimer) { clearInterval(autoRotateTimer); autoRotateTimer = null; }
      if (autoRotateOn) {
        autoRotateTimer = setInterval(() => {
          // Skip while hidden or off Screen 3 or while user is browsing TORNEOS
          if (appHidden || document.hidden || currentPageIdx !== 2 || activeFutbolTab === 'torneos') return;
          const pool = getAutoRotationPool(lastWidgetsData);
          if (pool.length === 1) {
            if (activeFutbolTab !== pool[0]) selectFutbolTab(pool[0], false);
            return;
          }
          const curIdx = pool.indexOf(activeFutbolTab);
          const nextTab = curIdx >= 0 ? pool[(curIdx + 1) % pool.length] : pool[0];
          selectFutbolTab(nextTab, false);
        }, 60000);
      }
    }

    function toggleAutoRotate() {
      autoRotateOn = !autoRotateOn;
      try { localStorage.setItem(FUTBOL_AUTO_KEY, autoRotateOn ? '1' : '0'); } catch (e) {}
      if (typeof schedulePrefsBackupUpload === 'function') schedulePrefsBackupUpload();
      if (autoRotateOn && activeFutbolTab !== 'torneos') {
        const liveTabs = getLiveFutbolTabs(lastWidgetsData);
        const primaryLive = liveTabs.filter(t => t !== 'otros');
        if (primaryLive.length > 0 && !liveTabs.includes(activeFutbolTab)) {
          selectFutbolTab(primaryLive[0], false);
        }
      }
      syncAutoRotateUI();
      showToast(autoRotateOn ? 'Rotación automática activada (1 min · prioridad EN VIVO)' : 'Rotación automática pausada');
    }

    let tabSwitchTimer = null;

    function selectFutbolTab(tab, userInitiated) {
      if (!ALL_FUTBOL_TABS.includes(tab)) tab = 'arg';
      const prevTab = activeFutbolTab;
      activeFutbolTab = tab;
      if (userInitiated) lastManualFutbolTabAt = Date.now();
      try { localStorage.setItem(FUTBOL_TAB_KEY, tab); } catch (e) {}
      if (userInitiated && typeof schedulePrefsBackupUpload === 'function') schedulePrefsBackupUpload();
      document.querySelectorAll('#futbolTabs .f-tab').forEach(btn => {
        btn.classList.toggle('active', btn.getAttribute('data-tab') === tab);
      });
      if (userInitiated && autoRotateOn) syncAutoRotateUI();

      const infoGrid = document.getElementById('infoGrid');
      const ml = document.getElementById('matchList');
      const tv = document.getElementById('torneosView');
      const rb = document.getElementById('restoreMatchesBtn');
      const isTorneos = (tab === 'torneos');

      if (infoGrid) infoGrid.classList.toggle('torneos-mode', isTorneos);
      if (ml) ml.style.display = isTorneos ? 'none' : 'flex';
      if (tv) tv.style.display = isTorneos ? 'flex' : 'none';
      if (rb && isTorneos) rb.classList.remove('visible');

      if (!isTorneos && (tab !== prevTab || userInitiated)) {
        matchListUserScrolled = false;
        matchListSavedScrollTop = 0;
      }

      if (isTorneos) {
        if (tabSwitchTimer) { clearTimeout(tabSwitchTimer); tabSwitchTimer = null; }
        renderTorneosView();
        return;
      }

      if (!lastWidgetsData) return;

      if (tab === prevTab && userInitiated) {
        renderFutbolSection(lastWidgetsData);
        return;
      }

      if (tab !== prevTab && prevTab !== 'torneos' && ml) {
        if (tabSwitchTimer) { clearTimeout(tabSwitchTimer); tabSwitchTimer = null; }
        const prevIdx = FUTBOL_TAB_ORDER.indexOf(prevTab);
        const nextIdx = FUTBOL_TAB_ORDER.indexOf(tab);
        const goingRight = (!userInitiated && prevIdx === FUTBOL_TAB_ORDER.length - 1 && nextIdx === 0) ? true : (nextIdx > prevIdx);

        ml.classList.remove('no-anim', 'slide-out-left', 'slide-out-right', 'slide-in-right', 'slide-in-left');
        ml.classList.add(goingRight ? 'slide-out-left' : 'slide-out-right');

        tabSwitchTimer = setTimeout(() => {
          tabSwitchTimer = null;
          renderFutbolSection(lastWidgetsData);
          ml.classList.add('no-anim');
          ml.classList.remove('slide-out-left', 'slide-out-right');
          ml.classList.add(goingRight ? 'slide-in-right' : 'slide-in-left');
          void ml.offsetWidth;
          requestAnimationFrame(() => {
            ml.classList.remove('no-anim');
            ml.classList.remove('slide-in-right', 'slide-in-left');
          });
        }, 165);
      } else {
        renderFutbolSection(lastWidgetsData);
      }
    }

    function loadHiddenMatchesByTab() {
      const map = { arg: new Set(), boca: new Set(), selecciones: new Set(), europa: new Set() };
      try {
        const raw = localStorage.getItem(HIDDEN_MATCHES_KEY);
        if (raw) {
          const obj = JSON.parse(raw);
          FUTBOL_TAB_ORDER.forEach(t => {
            if (obj && Array.isArray(obj[t])) map[t] = new Set(obj[t].map(String));
          });
        }
      } catch (e) {}
      return map;
    }

    let hiddenMatchesByTab = loadHiddenMatchesByTab();

    function getHiddenSet(tab) {
      if (!hiddenMatchesByTab[tab]) hiddenMatchesByTab[tab] = new Set();
      return hiddenMatchesByTab[tab];
    }

    function saveHiddenMatches() {
      try {
        const out = {};
        FUTBOL_TAB_ORDER.forEach(t => {
          out[t] = Array.from(getHiddenSet(t)).slice(-200);
        });
        localStorage.setItem(HIDDEN_MATCHES_KEY, JSON.stringify(out));
        if (typeof schedulePrefsBackupUpload === 'function') schedulePrefsBackupUpload();
      } catch (e) {}
    }

    function openMatchDeleteModal(matchId, label) {
      pendingDeleteMatchId = String(matchId);
      document.getElementById('matchDeleteTitle').textContent = label;
      document.getElementById('matchDeleteModal').classList.add('open');
    }

    function closeMatchDeleteModal() {
      pendingDeleteMatchId = null;
      document.getElementById('matchDeleteModal').classList.remove('open');
    }

    function confirmMatchDelete() {
      if (pendingDeleteMatchId) {
        getHiddenSet(activeFutbolTab).add(pendingDeleteMatchId);
        saveHiddenMatches();
        showToast('Partido eliminado');
      }
      closeMatchDeleteModal();
      if (lastWidgetsData) renderFutbolSection(lastWidgetsData);
    }

    function restoreHiddenMatches() {
      getHiddenSet(activeFutbolTab).clear();
      saveHiddenMatches();
      const tabNames = { arg: 'ARG', boca: 'LOS MÁS GRANDES', selecciones: 'SELECCIONES', europa: 'EUROPA', otros: 'OTROS' };
      showToast('Partidos restaurados (' + (tabNames[activeFutbolTab] || activeFutbolTab) + ')');
      if (lastWidgetsData) renderFutbolSection(lastWidgetsData);
    }

    let currentDetailMatch = null;

    function formatMatchStage(ev, tag) {
      const comp = ev && ev.competitions && ev.competitions[0];
      const slug = ((ev && ev.season && ev.season.slug) || '').toLowerCase();
      const stName = ((ev && ev.seasonType && ev.seasonType.name) || '').toLowerCase();
      const leg = ((comp && comp.leg && comp.leg.displayValue) || '').toLowerCase();
      const notes = (comp && Array.isArray(comp.notes))
        ? comp.notes.map(n => n && n.headline ? n.headline : '').join(' ').toLowerCase()
        : '';
      const raw = `${slug} ${stName} ${notes}`;

      let stage = '';
      if (/semi-?final/.test(raw)) stage = 'SEMIFINAL';
      else if (/quarter-?final/.test(raw)) stage = 'CUARTOS';
      else if (/round[- ]of[- ]16|rd[- ]of[- ]16/.test(raw)) stage = 'OCTAVOS';
      else if (/round[- ]of[- ]32|rd[- ]of[- ]32/.test(raw)) stage = '16AVOS';
      else if (/round[- ]of[- ]64|rd[- ]of[- ]64/.test(raw)) stage = '32AVOS';
      else if (/3rd[- ]place|third[- ]place/.test(raw)) stage = '3° PUESTO';
      else if (/final/.test(raw) || tag === 'RECOPA') stage = 'FINAL';
      else if (/league[- ]phase/.test(raw)) stage = 'FASE LIGA';
      else if (/group/.test(raw)) stage = 'FASE GRUPOS';
      else if (/playoff/.test(raw)) stage = 'PLAYOFFS';
      else if (/qualif/.test(raw)) stage = (tag && tag.startsWith('ELIM.')) ? 'MUNDIAL' : 'ELIMINATORIAS';
      else if (/friendly|amistoso/.test(raw)) stage = tag === 'AMISTOSO' ? 'INTERNACIONAL' : 'AMISTOSO';
      else if (/clausura/.test(raw)) stage = 'CLAUSURA';
      else if (/apertura/.test(raw)) stage = 'APERTURA';
      else if (/^(LPF|PREMIER|LALIGA|SERIE A|BUNDESLIGA|BRASILEIRÃO|PRIMERA NAC\.)$/.test(tag || '')) stage = 'LIGA';

      if (leg.includes('1st') || notes.includes('1st leg')) stage = stage ? (stage + ' · IDA') : 'IDA';
      else if (leg.includes('2nd') || notes.includes('2nd leg')) stage = stage ? (stage + ' · VUELTA') : 'VUELTA';

      return stage;
    }

    function deleteFromDetailModal() {
      const m = currentDetailMatch;
      closeMatchDetailModal();
      if (m) openMatchDeleteModal(m.id, m.label);
    }

    const MD_SUBS_KEY = 'pcmonitor_md_show_subs';
    let mdShowSubs = (function () {
      try {
        const v = localStorage.getItem(MD_SUBS_KEY);
        return v === null ? true : v === '1';
      } catch (e) { return true; }
    })();

    const matchSummaryCache = {};
    const matchSummaryInFlight = {};

    function parseClockOrder(clkStr) {
      if (!clkStr) return 99999;
      const m = String(clkStr).match(/(\d+)(?:\D+(\d+))?/);
      if (!m) return 99999;
      const base = parseInt(m[1], 10) || 0;
      const added = m[2] ? (parseInt(m[2], 10) || 0) : 0;
      return base * 100 + added;
    }

    function formatDetailClockBadge(ev, st, isLive, isPost) {
      if (isLive) {
        let raw = (st && (st.shortDetail || st.detail)) || '';
        if (!raw && ev && ev.status && ev.status.displayClock) raw = ev.status.displayClock + "'";
        const up = String(raw || '').trim().toUpperCase();
        if (up === 'HT' || up === 'HALF TIME' || up === 'HALFTIME') raw = 'ENTRETIEMPO';
        else if (up === 'FT' || up === 'FULL TIME') raw = 'FINAL';
        else if (!raw) raw = 'EN VIVO';
        return { cls: 'live', html: `<span class="md-clock-dot"></span><span>${escMd(raw)}</span>` };
      }
      const dt = new Date(ev.date);
      if (isPost) {
        const lbl = isSameLocalDay(dt) ? 'FINAL · HOY' : `FINAL · ${dt.getDate()} ${MONTHS_ES[dt.getMonth()]}`;
        return { cls: 'post', html: `<span>${escMd(lbl)}</span>` };
      }
      const dayLbl = isSameLocalDay(dt) ? 'HOY' : `${DAYS_ES[dt.getDay()]} ${dt.getDate()}`;
      const timeLbl = `${dayLbl} · ${String(dt.getHours()).padStart(2, '0')}:${String(dt.getMinutes()).padStart(2, '0')}`;
      return { cls: 'pre', html: `<span>${escMd(timeLbl)}</span>` };
    }

    function buildScoreDigitsHtml(home, away, isLive, isPost) {
      if (!isLive && !isPost) {
        return { mainHtml: '<span class="md-score-sep">vs</span>', penHtml: '' };
      }
      const hsRaw = getCompScore(home);
      const asRaw = getCompScore(away);
      const hn = parseInt(hsRaw, 10);
      const an = parseInt(asRaw, 10);
      const hCls = (!isNaN(hn) && !isNaN(an) && hn > an) ? ' class="md-score-win"' : '';
      const aCls = (!isNaN(hn) && !isNaN(an) && an > hn) ? ' class="md-score-win"' : '';
      const mainHtml = `<span${hCls}>${escMd(hsRaw)}</span><span class="md-score-sep">-</span><span${aCls}>${escMd(asRaw)}</span>`;
      const hPen = home && home.shootoutScore !== undefined && home.shootoutScore !== null ? String(home.shootoutScore) : '';
      const aPen = away && away.shootoutScore !== undefined && away.shootoutScore !== null ? String(away.shootoutScore) : '';
      const penHtml = (hPen !== '' && aPen !== '') ? `<div class="md-pen-sub" id="mdPenSub">Penales ${escMd(hPen)} - ${escMd(aPen)}</div>` : '';
      return { mainHtml, penHtml };
    }

    function extractSummarySubsCount(sum) {
      const keyEvs = (sum && Array.isArray(sum.keyEvents)) ? sum.keyEvents : [];
      let cnt = 0;
      for (let i = 0; i < keyEvs.length; i++) {
        const e = keyEvs[i];
        if (e && /substitution|sustituci/i.test((e.type && e.type.text) || '')) cnt++;
      }
      return cnt;
    }

    function updateMatchToolbarUI() {
      const ctx = currentDetailMatch;
      const view = ctx ? ctx.activeView : 'events';
      document.querySelectorAll('#matchDetailModal .md-tab-btn').forEach(btn => {
        btn.classList.toggle('active', btn.getAttribute('data-view') === view);
      });
      const subBtn = document.getElementById('mdSubToggleBtn');
      if (subBtn) {
        subBtn.classList.toggle('on', mdShowSubs);
        const subCnt = (ctx && ctx.summary) ? extractSummarySubsCount(ctx.summary) : 0;
        subBtn.textContent = subCnt > 0 ? `Cambios (${subCnt})` : 'Cambios';
      }
    }

    async function ensureMatchSummary(eventId) {
      if (!/^\d{4,16}$/.test(String(eventId || ''))) return null;
      const ctx = currentDetailMatch;
      const isLive = ctx && ctx.eventId === eventId ? ctx.isLive : false;
      const isPost = ctx && ctx.eventId === eventId ? ctx.isPost : false;
      const ttl = isLive ? 45000 : (isPost ? Infinity : 180000);
      const cached = matchSummaryCache[eventId];
      if (cached && (ttl === Infinity || (Date.now() - cached.ts) < ttl)) {
        if (currentDetailMatch && currentDetailMatch.eventId === eventId) {
          currentDetailMatch.summary = cached.summary;
          currentDetailMatch.summaryLoading = false;
          currentDetailMatch.summaryError = false;
          updateMatchToolbarUI();
          renderMatchDetailContent();
        }
        return cached.summary;
      }

      if (currentDetailMatch && currentDetailMatch.eventId === eventId) {
        currentDetailMatch.summaryLoading = true;
        currentDetailMatch.summaryError = false;
        renderMatchDetailContent();
      }

      if (!matchSummaryInFlight[eventId]) {
        matchSummaryInFlight[eventId] = (async () => {
          let data = null;
          if (IS_NATIVE_APK && pcOfflineMode) {
            data = await fetchStandaloneMatchSummary(eventId);
          } else {
            try {
              const res = await apiFetch('/api/match/summary?event=' + encodeURIComponent(eventId), { cache: 'no-store' });
              data = await res.json();
            } catch (err) {
              if (IS_NATIVE_APK) data = await fetchStandaloneMatchSummary(eventId);
              else throw err;
            }
          }
          if (data && data.ok && data.summary) {
            matchSummaryCache[eventId] = { ts: Date.now(), summary: data.summary };
            return data.summary;
          }
          return null;
        })().finally(() => {
          delete matchSummaryInFlight[eventId];
        });
      }

      try {
        const sum = await matchSummaryInFlight[eventId];
        if (!currentDetailMatch || currentDetailMatch.eventId !== eventId) return sum;
        currentDetailMatch.summaryLoading = false;
        currentDetailMatch.summary = sum;
        currentDetailMatch.summaryError = !sum;
        updateMatchToolbarUI();
        renderMatchDetailContent();
        return sum;
      } catch (e) {
        if (currentDetailMatch && currentDetailMatch.eventId === eventId) {
          currentDetailMatch.summaryLoading = false;
          currentDetailMatch.summaryError = true;
          renderMatchDetailContent();
        }
        return null;
      }
    }

    function setMatchDetailView(view) {
      if (!currentDetailMatch) return;
      if (view !== 'events' && view !== 'stats' && view !== 'lineups') return;
      currentDetailMatch.activeView = view;
      updateMatchToolbarUI();
      if (view !== 'events' && !currentDetailMatch.summary && !currentDetailMatch.summaryLoading) {
        ensureMatchSummary(currentDetailMatch.eventId);
      } else {
        renderMatchDetailContent();
      }
    }

    function toggleMatchSubs() {
      mdShowSubs = !mdShowSubs;
      try { localStorage.setItem(MD_SUBS_KEY, mdShowSubs ? '1' : '0'); } catch (e) {}
      if (typeof schedulePrefsBackupUpload === 'function') schedulePrefsBackupUpload();
      if (!currentDetailMatch) return;
      if (currentDetailMatch.activeView !== 'events') {
        currentDetailMatch.activeView = 'events';
      }
      updateMatchToolbarUI();
      if (mdShowSubs && !currentDetailMatch.summary && !currentDetailMatch.summaryLoading && (currentDetailMatch.isLive || currentDetailMatch.isPost)) {
        ensureMatchSummary(currentDetailMatch.eventId);
      } else {
        renderMatchDetailContent();
      }
    }

    function renderMatchEventsHtml(ctx) {
      let items = ctx.baseTimeline.slice();
      const totalSubsInSummary = ctx.summary ? extractSummarySubsCount(ctx.summary) : 0;

      if (mdShowSubs && ctx.summary && Array.isArray(ctx.summary.keyEvents)) {
        const subs = ctx.summary.keyEvents.filter(e => e && /substitution|sustituci/i.test((e.type && e.type.text) || ''));
        const subItems = subs.map((s, idx) => {
          const clk = (s.clock && s.clock.displayValue) ? s.clock.displayValue : '';
          const tId = s.team ? String(s.team.id || '') : '';
          const tName = (s.team && s.team.displayName) ? s.team.displayName : '';
          let isAway = false;
          if (ctx.awayTeamId && tId === ctx.awayTeamId && tId !== ctx.homeTeamId) isAway = true;
          else if (ctx.homeTeamId && tId === ctx.homeTeamId) isAway = false;
          else if (ctx.aName && tName && tName.toLowerCase().includes(ctx.aName.toLowerCase())) isAway = true;

          const parts = Array.isArray(s.participants) ? s.participants : [];
          const pIn = escMd((parts[0] && parts[0].athlete && (parts[0].athlete.shortName || parts[0].athlete.displayName)) || 'Entra');
          const pOutRaw = (parts[1] && parts[1].athlete && (parts[1].athlete.shortName || parts[1].athlete.displayName)) || '';
          const pOut = pOutRaw ? escMd(pOutRaw) : '';
          const inj = /injury|lesi/i.test(s.text || '') ? ' 🩹' : '';

          const html = isAway
            ? `<div class="md-ev away is-sub"><div class="md-sub-inline away"><span class="md-sub-in">${pIn}${inj} ▲</span>${pOut ? `<span class="md-sub-out">${pOut} ▼</span>` : ''}</div><span class="md-ev-min">${escMd(clk)}</span><span>🔄</span></div>`
            : `<div class="md-ev is-sub"><span>🔄</span><span class="md-ev-min">${escMd(clk)}</span><div class="md-sub-inline"><span class="md-sub-in">▲ ${pIn}${inj}</span>${pOut ? `<span class="md-sub-out">▼ ${pOut}</span>` : ''}</div></div>`;

          return { order: parseClockOrder(clk), seq: 1000 + idx, html: html };
        });
        items = items.concat(subItems);
      }

      items.sort((a, b) => (a.order - b.order) || (a.seq - b.seq));
      let html = items.map(x => x.html).join('');

      if (mdShowSubs && ctx.summaryLoading) {
        html += '<div class="sk-stack"><div class="sk-line"></div><div class="sk-line sm"></div></div>';
      } else if (!items.length) {
        const msg = (!ctx.isLive && !ctx.isPost)
          ? 'El partido aún no comenzó'
          : (!mdShowSubs && totalSubsInSummary > 0
              ? 'Sin goles ni tarjetas (activá Cambios para ver sustituciones)'
              : 'Sin goles, tarjetas ni sustituciones registradas en ESPN');
        html = `<div class="md-empty-msg">${msg}</div>`;
      }
      return `<div class="md-events">${html}</div>`;
    }

    function renderMatchStatsHtml(ctx) {
      if (ctx.summaryLoading) return '<div class="sk-stack"><div class="sk-line lg"></div><div class="sk-line"></div><div class="sk-line sm"></div></div>';
      if (!ctx.summary) {
        return `<div class="md-empty-msg">${ctx.isLive || ctx.isPost ? 'No hay estadísticas disponibles para este partido' : 'Las estadísticas estarán disponibles cuando comience el partido'}</div>`;
      }
      const teams = (ctx.summary.boxscore && Array.isArray(ctx.summary.boxscore.teams)) ? ctx.summary.boxscore.teams : [];
      if (teams.length < 2) {
        return '<div class="md-empty-msg">ESPN no publicó estadísticas para este encuentro</div>';
      }
      const hTeam = teams.find(t => t.homeAway === 'home' || (t.team && String(t.team.id) === ctx.homeTeamId)) || teams[0];
      const aTeam = teams.find(t => t !== hTeam && (t.homeAway === 'away' || (t.team && String(t.team.id) === ctx.awayTeamId))) || teams[1];

      const mapStats = (teamObj) => {
        const m = {};
        const arr = (teamObj && Array.isArray(teamObj.statistics)) ? teamObj.statistics : [];
        arr.forEach(s => { if (s && s.name) m[s.name] = s.displayValue; });
        return m;
      };
      const hm = mapStats(hTeam);
      const am = mapStats(aTeam);

      const spec = [
        { key: 'possessionPct', label: 'Posesión', isPct: true },
        { key: 'totalShots', label: 'Remates totales' },
        { key: 'shotsOnTarget', label: 'Remates al arco' },
        { key: 'wonCorners', label: 'Tiros de esquina' },
        { key: 'foulsCommitted', label: 'Faltas' },
        { key: 'offsides', label: 'Fuera de juego' },
        { key: 'saves', label: 'Atajadas' },
        { key: 'totalPasses', label: 'Pases' },
        { key: 'passPct', label: 'Precisión de pases', isPct: true, ratioFrom: ['accuratePasses', 'totalPasses'] },
        { key: 'blockedShots', label: 'Remates bloqueados' },
        { key: 'totalTackles', label: 'Entradas' },
        { key: 'yellowCards', label: 'Tarjetas amarillas' },
        { key: 'redCards', label: 'Tarjetas rojas' }
      ];

      const parseStat = (map, def) => {
        if (def.ratioFrom) {
          const num = parseFloat(map[def.ratioFrom[0]]);
          const den = parseFloat(map[def.ratioFrom[1]]);
          if (!isNaN(num) && !isNaN(den) && den > 0) {
            const p = Math.round((num / den) * 100);
            return { num: p, txt: p + '%' };
          }
        }
        const raw = map[def.key];
        if (raw === undefined || raw === null || raw === '') return null;
        let v = parseFloat(String(raw).replace('%', ''));
        if (isNaN(v)) return { num: 0, txt: String(raw) };
        if (def.isPct) {
          if (v > 0 && v <= 1 && !String(raw).includes('%') && def.key !== 'possessionPct') {
            v = v * 100;
          }
          const r = Math.round(v * 10) / 10;
          return { num: r, txt: (Number.isInteger(r) ? String(r) : r.toFixed(1)) + '%' };
        }
        return { num: v, txt: String(raw) };
      };

      const rows = [];
      spec.forEach(def => {
        const hv = parseStat(hm, def);
        const av = parseStat(am, def);
        if (!hv && !av) return;
        const hVal = hv || { num: 0, txt: '0' };
        const aVal = av || { num: 0, txt: '0' };
        let hBar = 0, aBar = 0;
        if (def.isPct) {
          hBar = Math.max(0, Math.min(100, hVal.num));
          aBar = Math.max(0, Math.min(100, aVal.num));
        } else {
          const sum = hVal.num + aVal.num;
          if (sum > 0) {
            hBar = Math.round((hVal.num / sum) * 100);
            aBar = 100 - hBar;
          }
        }
        const hLead = hVal.num > aVal.num ? ' lead' : '';
        const aLead = aVal.num > hVal.num ? ' lead' : '';
        rows.push(`
          <div class="md-stat-row">
            <div class="md-stat-head">
              <span class="md-stat-val${hLead}">${escMd(hVal.txt)}</span>
              <span class="md-stat-lbl">${escMd(def.label)}</span>
              <span class="md-stat-val away${aLead}">${escMd(aVal.txt)}</span>
            </div>
            <div class="md-stat-bar">
              <div class="md-stat-half home"><div class="md-stat-fill home" style="width:${hBar}%;"></div></div>
              <div class="md-stat-half"><div class="md-stat-fill away" style="width:${aBar}%;"></div></div>
            </div>
          </div>`);
      });

      if (!rows.length) {
        return '<div class="md-empty-msg">ESPN no publicó estadísticas para este encuentro</div>';
      }
      return `<div class="md-stats-list">${rows.join('')}</div>`;
    }

    function translatePosAbbr(abbr) {
      const p = String(abbr || '').toUpperCase().replace(/-.+$/, '');
      if (p === 'G' || p === 'GK') return 'ARQ';
      if (p === 'D' || p === 'LB' || p === 'RB' || p === 'CB' || p === 'CD' || p === 'LWB' || p === 'RWB' || p === 'SW') return 'DEF';
      if (p === 'M' || p === 'CM' || p === 'DM' || p === 'CDM' || p === 'AM' || p === 'CAM' || p === 'LM' || p === 'RM') return 'MED';
      if (p === 'F' || p === 'A' || p === 'ST' || p === 'CF' || p === 'LW' || p === 'RW' || p === 'SS') return 'DEL';
      return p.slice(0, 3) || '--';
    }

    function renderLineupColumnHtml(rosterEntry, fallbackName, fallbackLogo) {
      const tObj = (rosterEntry && rosterEntry.team) || {};
      const tName = escMd(tObj.shortDisplayName || tObj.displayName || fallbackName || '');
      const tLogo = safeHttpUrl((tObj.logos && tObj.logos[0] && tObj.logos[0].href) ? tObj.logos[0].href : (fallbackLogo || ''));
      const form = (rosterEntry && rosterEntry.formation) ? `<span class="md-lu-form">${escMd(rosterEntry.formation)}</span>` : '';
      const list = (rosterEntry && Array.isArray(rosterEntry.roster)) ? rosterEntry.roster : [];

      const starters = list.filter(p => p && p.starter).sort((a, b) => (Number(a.formationPlace) || 99) - (Number(b.formationPlace) || 99));
      const bench = list.filter(p => p && !p.starter);

      const renderPlayer = (p) => {
        const ath = p.athlete || {};
        const name = escMd(ath.shortName || ath.displayName || 'Jugador');
        const num = escMd(p.jersey !== undefined && p.jersey !== null && p.jersey !== '' ? p.jersey : '·');
        const pos = escMd(translatePosAbbr(p.position && p.position.abbreviation));

        let badges = '';
        let goals = 0, yc = 0, rc = 0;
        if (Array.isArray(p.plays)) {
          p.plays.forEach(pl => {
            if (!pl) return;
            if (pl.scoringPlay && !pl.ownGoal) goals++;
            if (pl.yellowCard) yc++;
            if (pl.redCard) rc++;
          });
        }
        if (goals > 0) badges += goals > 1 ? `⚽×${goals}` : '⚽';
        if (yc > 0) badges += '🟨';
        if (rc > 0) badges += '🟥';
        if (p.subbedOut) badges += '<span style="color:#f87171;">▼</span>';
        else if (p.subbedIn) badges += '<span style="color:#4ade80;">▲</span>';

        return `<div class="md-lu-player"><span class="md-lu-num">${num}</span><span class="md-lu-pos">${pos}</span><span class="md-lu-name">${name}</span>${badges ? `<span class="md-lu-badges">${badges}</span>` : ''}</div>`;
      };

      let bodyHtml = '';
      if (!list.length) {
        bodyHtml = '<div class="md-empty-msg" style="padding:10px 4px;">Sin datos</div>';
      } else {
        if (starters.length) {
          bodyHtml += '<div class="md-lu-sec-title">TITULARES</div>' + starters.map(renderPlayer).join('');
        }
        if (bench.length) {
          bodyHtml += '<div class="md-lu-sec-title">SUPLENTES</div>' + bench.map(renderPlayer).join('');
        }
      }

      return `
        <div class="md-lu-col">
          <div class="md-lu-head">
            <div class="md-lu-team">${tLogo ? `<img src="${escMd(tLogo)}" alt=""/>` : ''}<span>${tName}</span></div>
            ${form}
          </div>
          ${bodyHtml}
        </div>`;
    }

    function renderMatchLineupsHtml(ctx) {
      if (ctx.summaryLoading) return '<div class="sk-stack"><div class="sk-line lg"></div><div class="sk-line"></div><div class="sk-line sm"></div></div>';
      if (!ctx.summary) {
        return `<div class="md-empty-msg">${ctx.isLive || ctx.isPost ? 'Alineaciones no disponibles para este partido' : 'Las alineaciones suelen publicarse cerca del inicio'}</div>`;
      }
      const rosters = Array.isArray(ctx.summary.rosters) ? ctx.summary.rosters : [];
      if (!rosters.length) {
        return '<div class="md-empty-msg">ESPN no publicó alineaciones para este encuentro</div>';
      }
      const hRos = rosters.find(r => r.homeAway === 'home' || (r.team && String(r.team.id) === ctx.homeTeamId)) || rosters[0];
      const aRos = rosters.find(r => r !== hRos && (r.homeAway === 'away' || (r.team && String(r.team.id) === ctx.awayTeamId))) || rosters[1];
      return `<div class="md-lineups-grid">${renderLineupColumnHtml(hRos, ctx.hName, ctx.hLogoUrl)}${renderLineupColumnHtml(aRos, ctx.aName, ctx.aLogoUrl)}</div>`;
    }

    function renderMatchDetailContent() {
      const ctx = currentDetailMatch;
      const box = document.getElementById('mdContentArea');
      if (!ctx || !box) return;
      if (ctx.activeView === 'stats') {
        box.innerHTML = renderMatchStatsHtml(ctx);
      } else if (ctx.activeView === 'lineups') {
        box.innerHTML = renderMatchLineupsHtml(ctx);
      } else {
        box.innerHTML = renderMatchEventsHtml(ctx);
      }
    }

    function syncOpenMatchDetailHeader(w) {
      const modal = document.getElementById('matchDetailModal');
      if (!modal || !modal.classList.contains('open') || !currentDetailMatch || !w || !w.futbolLists) return;
      const evId = currentDetailMatch.eventId;
      let foundEv = null;
      const keys = Object.keys(w.futbolLists);
      for (let k = 0; k < keys.length && !foundEv; k++) {
        const arr = w.futbolLists[keys[k]];
        if (!Array.isArray(arr)) continue;
        for (let i = 0; i < arr.length && !foundEv; i++) {
          const evs = arr[i] && arr[i].data && arr[i].data.events;
          if (!Array.isArray(evs)) continue;
          for (let j = 0; j < evs.length; j++) {
            if (String(evs[j].id || '') === evId) { foundEv = evs[j]; break; }
          }
        }
      }
      if (!foundEv) return;
      const comp = foundEv.competitions && foundEv.competitions[0];
      if (!comp || !comp.competitors || comp.competitors.length < 2) return;
      const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
      const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
      const st = getEventStatus(foundEv);
      const isLive = st.state === 'in';
      const isPost = st.state === 'post';
      currentDetailMatch.isLive = isLive;
      currentDetailMatch.isPost = isPost;

      const scoreObj = buildScoreDigitsHtml(home, away, isLive, isPost);
      const digitsEl = document.getElementById('mdScoreDigits');
      if (digitsEl) digitsEl.innerHTML = scoreObj.mainHtml;
      const penEl = document.getElementById('mdPenSub');
      if (penEl) penEl.outerHTML = scoreObj.penHtml || '<div class="md-pen-sub" id="mdPenSub" style="display:none;"></div>';

      const clk = formatDetailClockBadge(foundEv, st, isLive, isPost);
      const badgeEl = document.getElementById('mdClockBadge');
      if (badgeEl) {
        badgeEl.className = 'md-clock-badge ' + clk.cls;
        badgeEl.innerHTML = clk.html;
      }
    }

    function openMatchDetailModal(item, allowDelete) {
      const canDelete = (allowDelete !== false);
      const ev = item.ev;
      const comp = ev.competitions && ev.competitions[0];
      if (!comp || !comp.competitors || comp.competitors.length < 2) return;
      const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
      const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
      const homeTeamId = home.team ? String(home.team.id || '') : '';
      const awayTeamId = away.team ? String(away.team.id || '') : '';
      const st = getEventStatus(ev);
      const isLive = st.state === 'in';
      const isPost = st.state === 'post';

      const tagEl = document.getElementById('mdCompTag');
      tagEl.textContent = item.tag;
      tagEl.className = 'comp-tag ' + (item.cls || 'lpf');

      const stageTxt = formatMatchStage(ev, item.tag);
      document.getElementById('mdStatusTxt').textContent = stageTxt || (isLive ? 'PARTIDO EN VIVO' : (isPost ? 'FINALIZADO' : 'PRÓXIMO'));

      const hLogoUrl = safeHttpUrl(getCompLogo(home));
      const aLogoUrl = safeHttpUrl(getCompLogo(away));
      const hLogo = hLogoUrl ? `<img src="${escMd(hLogoUrl)}" alt=""/>` : '';
      const aLogo = aLogoUrl ? `<img src="${escMd(aLogoUrl)}" alt=""/>` : '';
      const hName = (home.team && (home.team.shortDisplayName || home.team.displayName)) || 'Local';
      const aName = (away.team && (away.team.shortDisplayName || away.team.displayName)) || 'Visitante';
      const evIdStr = String(ev.id || '');

      const venueObj = comp.venue;
      let venueTxt = '';
      if (venueObj && venueObj.fullName) {
        const city = (venueObj.address && venueObj.address.city) ? (', ' + venueObj.address.city) : '';
        venueTxt = `🏟️ ${venueObj.fullName}${city}`;
      }
      const venueTopEl = document.getElementById('mdVenueTop');
      if (venueTopEl) venueTopEl.textContent = venueTxt;

      const details = Array.isArray(comp.details) ? comp.details : [];
      const baseTimeline = details.map((dt, idx) => {
        const clk = (dt.clock && dt.clock.displayValue) ? dt.clock.displayValue : '';
        const tId = dt.team ? String(dt.team.id || '') : '';
        const isAway = awayTeamId && tId === awayTeamId && tId !== homeTeamId;
        const ath = (dt.athletesInvolved && dt.athletesInvolved[0] && dt.athletesInvolved[0].displayName) || '';
        const typeTxt = (dt.type && dt.type.text) || '';
        let icon = '•';
        if (dt.scoringPlay) icon = dt.ownGoal ? '⚽ (EC)' : (dt.penaltyKick ? '⚽ (P)' : '⚽');
        else if (dt.redCard || /red/i.test(typeTxt)) icon = '🟥';
        else if (dt.yellowCard || /yellow/i.test(typeTxt)) icon = '🟨';
        const label = escMd(ath ? `${ath}` : typeTxt);
        const html = isAway
          ? `<div class="md-ev away"><span>${label}</span><span class="md-ev-min">${escMd(clk)}</span><span>${icon}</span></div>`
          : `<div class="md-ev"><span>${icon}</span><span class="md-ev-min">${escMd(clk)}</span><span>${label}</span></div>`;
        return { order: parseClockOrder(clk), seq: idx, html: html };
      });
      baseTimeline.sort((a, b) => (a.order - b.order) || (a.seq - b.seq));

      const cachedEntry = matchSummaryCache[evIdStr];
      const hasValidCache = cachedEntry && (isPost || (Date.now() - cachedEntry.ts) < (isLive ? 45000 : 180000));

      currentDetailMatch = {
        id: item.id,
        eventId: evIdStr,
        label: `${hName} vs ${aName}`,
        item: item,
        homeTeamId,
        awayTeamId,
        hName,
        aName,
        hLogoUrl,
        aLogoUrl,
        isLive,
        isPost,
        baseTimeline,
        summary: hasValidCache ? cachedEntry.summary : null,
        summaryLoading: false,
        summaryError: false,
        activeView: 'events'
      };

      const scoreObj = buildScoreDigitsHtml(home, away, isLive, isPost);
      const clkObj = formatDetailClockBadge(ev, st, isLive, isPost);
      const delBtnHtml = canDelete
        ? `<button class="md-del-btn" onclick="deleteFromDetailModal()">Eliminar</button>`
        : '';

      document.getElementById('mdBody').innerHTML = `
        <div class="md-scoreboard">
          <div class="md-team">${hLogo}<span class="md-team-name">${escMd(hName)}</span></div>
          <div class="md-score-center">
            <div class="md-score-digits" id="mdScoreDigits">${scoreObj.mainHtml}</div>
            ${scoreObj.penHtml || '<div class="md-pen-sub" id="mdPenSub" style="display:none;"></div>'}
            <div class="md-clock-badge ${clkObj.cls}" id="mdClockBadge">${clkObj.html}</div>
          </div>
          <div class="md-team away">${aLogo}<span class="md-team-name">${escMd(aName)}</span></div>
        </div>
        <div class="md-scroll" ontouchstart="event.stopPropagation()" ontouchmove="event.stopPropagation()">
          <div id="mdContentArea"></div>
        </div>
        <div class="md-bottom-bar">
          <div class="md-toolbar">
            <button class="md-tab-btn active" data-view="events" onclick="setMatchDetailView('events')">Eventos</button>
            <button class="md-tab-btn" data-view="stats" onclick="setMatchDetailView('stats')">Estadísticas</button>
            <button class="md-tab-btn" data-view="lineups" onclick="setMatchDetailView('lineups')">Alineaciones</button>
            <button class="md-sub-toggle${mdShowSubs ? ' on' : ''}" id="mdSubToggleBtn" onclick="toggleMatchSubs()">Cambios</button>
          </div>
          ${delBtnHtml}
        </div>`;

      updateMatchToolbarUI();
      if (typeof syncMdWatchBtnUI === 'function') syncMdWatchBtnUI();
      renderMatchDetailContent();
      document.getElementById('matchDetailModal').classList.add('open');

      const canFetchSubsOnOpen = (isLive || isPost) && mdShowSubs && /^\d{4,16}$/.test(evIdStr);
      if (canFetchSubsOnOpen && !currentDetailMatch.summary) {
        ensureMatchSummary(evIdStr);
      }
    }

    function closeMatchDetailModal() {
      document.getElementById('matchDetailModal').classList.remove('open');
    }

    function openHourlyModal() {
      const w = lastWidgetsData;
      const modal = document.getElementById('hourlyModal');
      const grid = document.getElementById('hourlyGrid');
      const titleEl = document.getElementById('hourlyTitle');
      if (titleEl) titleEl.textContent = (w && w.city ? w.city + ' · ' : '') + 'Próximas 12 horas';
      grid.innerHTML = '';

      if (!w || !w.weather || !w.weather.hourly || !Array.isArray(w.weather.hourly.time)) {
        grid.innerHTML = '<div style="grid-column:1/-1; text-align:center; color:var(--muted); padding:14px;">Sin datos horarios todavía</div>';
        modal.classList.add('open');
        return;
      }

      const hr = w.weather.hourly;
      const curTime = (w.weather.current && typeof w.weather.current.time === 'string') ? w.weather.current.time : '';
      let nowPrefix = '';
      if (/^\d{4}-\d{2}-\d{2}T\d{2}/.test(curTime)) {
        nowPrefix = curTime.slice(0, 13) + ':00';
      } else {
        const nowD = new Date();
        nowPrefix = `${nowD.getFullYear()}-${String(nowD.getMonth() + 1).padStart(2, '0')}-${String(nowD.getDate()).padStart(2, '0')}T${String(nowD.getHours()).padStart(2, '0')}:00`;
      }
      let startIdx = hr.time.findIndex(t => (t || '') >= nowPrefix);
      if (startIdx < 0) startIdx = 0;
      const endIdx = Math.min(hr.time.length, startIdx + 12);
      for (let i = startIdx; i < endIdx; i++) {
        const tStr = hr.time[i] || '';
        const hhmm = tStr.includes('T') ? tStr.split('T')[1].slice(0, 5) : tStr;
        const tmp = Math.round(hr.temperature_2m[i]);
        const prob = Array.isArray(hr.precipitation_probability) ? Math.round(hr.precipitation_probability[i] || 0) : 0;
        const code = Array.isArray(hr.weather_code) ? hr.weather_code[i] : 0;
        const day = Array.isArray(hr.is_day) ? hr.is_day[i] === 1 : true;
        const meta = weatherMeta(code, day);

        const cell = document.createElement('div');
        cell.className = 'hr-cell';
        cell.innerHTML = `
          <span class="hr-time">${i === startIdx ? 'AHORA' : hhmm}</span>
          ${weatherSvg(meta.icon, 20)}
          <span class="hr-temp">${tmp}°</span>
          <span class="hr-rain${prob >= 30 ? ' wet' : ''}">💧 ${prob}%</span>`;
        grid.appendChild(cell);
      }
      modal.classList.add('open');
    }

    function closeHourlyModal() {
      document.getElementById('hourlyModal').classList.remove('open');
    }

    let selectedForecastDayIdx = 0;
    const DAYS_FULL_ES = ['Domingo', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado'];

    function openDayForecastModal(dayIdx) {
      const w = lastWidgetsData;
      const modal = document.getElementById('dayForecastModal');
      const tabsEl = document.getElementById('dfTabs');
      const bodyEl = document.getElementById('dfBody');
      const titleEl = document.getElementById('dfTitle');
      if (!modal || !tabsEl || !bodyEl) return;

      if (titleEl) titleEl.textContent = (w && w.city ? w.city + ' · ' : '') + 'Pronóstico por Día';
      const daily = w && w.weather && w.weather.daily;
      const times = daily && Array.isArray(daily.time) ? daily.time : [];
      if (!times.length) {
        tabsEl.innerHTML = '';
        bodyEl.innerHTML = '<div style="text-align:center; color:var(--muted); padding:20px;">Sin pronóstico extendido disponible todavía</div>';
        modal.classList.add('open');
        return;
      }

      const idx = Math.max(0, Math.min(times.length - 1, Number(dayIdx) || 0));
      selectedForecastDayIdx = idx;

      tabsEl.innerHTML = times.map((dStr, i) => {
        const parts = dStr.split('-');
        const dt = new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2]));
        const lbl = i === 0 ? 'HOY' : (i === 1 ? 'MAÑ' : `${DAYS_ES[dt.getDay()]} ${dt.getDate()}`);
        return `<button class="df-tab${i === idx ? ' active' : ''}" onclick="openDayForecastModal(${i})">${lbl}</button>`;
      }).join('');

      const dStr = times[idx];
      const parts = dStr.split('-');
      const dt = new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2]));
      const dayLabel = idx === 0
        ? `Hoy · ${dt.getDate()} ${MONTHS_ES[dt.getMonth()]}`
        : (idx === 1 ? `Mañana · ${dt.getDate()} ${MONTHS_ES[dt.getMonth()]}` : `${DAYS_FULL_ES[dt.getDay()]} ${dt.getDate()} ${MONTHS_ES[dt.getMonth()]}`);

      const code = Array.isArray(daily.weather_code) ? daily.weather_code[idx] : 0;
      const meta = weatherMeta(code, true);
      const tMax = Math.round((daily.temperature_2m_max && daily.temperature_2m_max[idx]) || 0);
      const tMin = Math.round((daily.temperature_2m_min && daily.temperature_2m_min[idx]) || 0);
      const stMax = daily.apparent_temperature_max ? Math.round(daily.apparent_temperature_max[idx] || 0) : tMax;
      const stMin = daily.apparent_temperature_min ? Math.round(daily.apparent_temperature_min[idx] || 0) : tMin;
      const rainProb = daily.precipitation_probability_max ? Math.round(daily.precipitation_probability_max[idx] || 0) : 0;
      const rainMm = daily.precipitation_sum ? Number(daily.precipitation_sum[idx] || 0) : 0;
      const windMax = daily.wind_speed_10m_max ? Math.round(daily.wind_speed_10m_max[idx] || 0) : 0;
      const uvMax = daily.uv_index_max ? Number(daily.uv_index_max[idx] || 0) : 0;
      const srRaw = daily.sunrise && daily.sunrise[idx] ? String(daily.sunrise[idx]) : '';
      const ssRaw = daily.sunset && daily.sunset[idx] ? String(daily.sunset[idx]) : '';
      const srTxt = srRaw.includes('T') ? srRaw.split('T')[1].slice(0, 5) : '--:--';
      const ssTxt = ssRaw.includes('T') ? ssRaw.split('T')[1].slice(0, 5) : '--:--';

      const uvColor = uvMax >= 8 ? 'var(--red)' : (uvMax >= 6 ? 'var(--amber)' : (uvMax >= 3 ? '#fde047' : 'var(--fps)'));
      const rainColor = rainProb >= 40 ? '#38bdf8' : 'var(--text)';

      // Extract hourly intervals: Hoy = current hour through 00:00 of next day; other days = 00:00 .. next day 00:00
      const hr = w && w.weather && w.weather.hourly;
      let hoursHtml = '';
      if (hr && Array.isArray(hr.time)) {
        const nextDayStr = times[idx + 1] || '';
        const nextMidnight = nextDayStr ? (nextDayStr + 'T00:00') : '';
        const curTime = (w && w.weather && w.weather.current && typeof w.weather.current.time === 'string') ? w.weather.current.time : '';
        const pad2 = n => (n < 10 ? '0' : '') + n;
        const nowHourStr = /^\d{4}-\d{2}-\d{2}T\d{2}/.test(curTime)
          ? curTime.slice(11, 13)
          : pad2(new Date().getHours());
        const startTs = (idx === 0)
          ? (dStr + 'T' + nowHourStr + ':00')
          : (dStr + 'T00:00');
        const endTs = nextMidnight || (dStr + 'T23:00');
        const slots = [];
        for (let h = 0; h < hr.time.length; h++) {
          const ts = hr.time[h] || '';
          if (ts < startTs || ts > endTs) continue;
          const isNextDayMidnight = (nextMidnight && ts === nextMidnight);
          const isNowSlot = (idx === 0 && ts === startTs);
          const hhStr = ts.slice(11, 13);
          const hhNum = parseInt(hhStr, 10);
          const hTmp = Math.round(hr.temperature_2m[h]);
          const hProb = Array.isArray(hr.precipitation_probability) ? Math.round(hr.precipitation_probability[h] || 0) : 0;
          const hCode = Array.isArray(hr.weather_code) ? hr.weather_code[h] : 0;
          const hDay = Array.isArray(hr.is_day) ? hr.is_day[h] === 1 : (hhNum >= 6 && hhNum <= 19);
          const hMeta = weatherMeta(hCode, hDay);
          const labelTxt = isNowSlot ? 'AHORA' : (isNextDayMidnight ? '00:00' : `${hhStr}:00`);
          const extraCls = isNowSlot ? ' is-now' : (isNextDayMidnight ? ' is-nextday' : '');
          slots.push(`<div class="hr-cell${extraCls}">
            <span class="hr-time">${labelTxt}</span>
            ${weatherSvg(hMeta.icon, 18)}
            <span class="hr-temp">${hTmp}°</span>
            <span class="hr-rain${hProb >= 30 ? ' wet' : ''}">💧 ${hProb}%</span>
          </div>`);
        }
        if (slots.length) {
          hoursHtml = `<div class="df-hours-hdr">Evolución del día (cada 1 h)</div><div class="df-hours-grid" ontouchstart="event.stopPropagation()" ontouchmove="event.stopPropagation()">${slots.join('')}</div>`;
        }
      }

      bodyEl.innerHTML = `
        <div class="df-hero">
          <div class="df-hero-left">
            ${weatherSvg(meta.icon, 36)}
            <div>
              <div class="df-hero-date">${dayLabel}</div>
              <div class="df-hero-desc">${escMd(meta.label)}</div>
            </div>
          </div>
          <div class="df-hero-right">
            <div class="df-hero-temps">${tMax}° <span>/ ${tMin}°</span></div>
            <div class="df-hero-st">ST ${stMax}° / ${stMin}°</div>
          </div>
        </div>
        <div class="df-stats-grid">
          <div class="df-stat">
            <span class="df-stat-k">💧 Lluvia</span>
            <span class="df-stat-v" style="color:${rainColor};">${rainProb}%</span>
            <span class="df-stat-s">${rainMm.toFixed(1)} mm</span>
          </div>
          <div class="df-stat">
            <span class="df-stat-k">💨 Viento máx</span>
            <span class="df-stat-v">${windMax}</span>
            <span class="df-stat-s">km/h</span>
          </div>
          <div class="df-stat">
            <span class="df-stat-k">☀️ UV máx</span>
            <span class="df-stat-v" style="color:${uvColor};">${uvMax.toFixed(1)}</span>
            <span class="df-stat-s">${uvMax >= 8 ? 'Muy alto' : (uvMax >= 6 ? 'Alto' : (uvMax >= 3 ? 'Moderado' : 'Bajo'))}</span>
          </div>
          <div class="df-stat">
            <span class="df-stat-k">🌅 Sol</span>
            <span class="df-stat-v" style="font-size:11px;">${srTxt}</span>
            <span class="df-stat-s">🌇 ${ssTxt}</span>
          </div>
        </div>
        ${hoursHtml}`;

      modal.classList.add('open');
      requestAnimationFrame(() => {
        const act = tabsEl.querySelector('.df-tab.active');
        if (act && act.scrollIntoView) act.scrollIntoView({ behavior: 'smooth', inline: 'center', block: 'nearest' });
      });
    }

    function closeDayForecastModal() {
      document.getElementById('dayForecastModal').classList.remove('open');
    }

    let goalTimer = null;
    const knownLiveScores = new Map();
    let scoresBootstrapped = false;

    const WATCHED_MATCHES_KEY = 'pcmonitor_watched_matches_v1';
    const UNWATCHED_AUTO_KEY = 'pcmonitor_unwatched_auto_v1';
    const watchedMatchIds = new Set((function () {
      try {
        const arr = JSON.parse(localStorage.getItem(WATCHED_MATCHES_KEY) || '[]');
        return Array.isArray(arr) ? arr.map(String).slice(-30) : [];
      } catch (e) { return []; }
    })());
    const unwatchedAutoMatchIds = new Set((function () {
      try {
        const arr = JSON.parse(localStorage.getItem(UNWATCHED_AUTO_KEY) || '[]');
        return Array.isArray(arr) ? arr.map(String).slice(-40) : [];
      } catch (e) { return []; }
    })());
    const knownWatchedCardKeys = new Map();
    const knownWatchedPhases = new Map();
    const finalShownIds = new Set();
    const matchFinalQueue = [];
    let currentFinalOverlayId = null;
    let specialAlertTimer = null;

    function saveWatchedMatches() {
      try {
        localStorage.setItem(WATCHED_MATCHES_KEY, JSON.stringify(Array.from(watchedMatchIds).slice(-30)));
        if (typeof schedulePrefsBackupUpload === 'function') schedulePrefsBackupUpload();
      } catch (e) {}
    }

    function saveUnwatchedAutoMatches() {
      try {
        localStorage.setItem(UNWATCHED_AUTO_KEY, JSON.stringify(Array.from(unwatchedAutoMatchIds).slice(-40)));
        if (typeof schedulePrefsBackupUpload === 'function') schedulePrefsBackupUpload();
      } catch (e) {}
    }

    // ---- Configurable rules for "Los más grandes" (prefs.favFootballRules -> localStorage pcmon_fav_rules_v1) ----
    const FAV_RULES_KEY = 'pcmon_fav_rules_v1';
    const DEFAULT_FAV_RULES = {
      autoAlerts: true,
      goals: true,
      kickoff: true,
      redCards: true,
      yellowCards: true,
      finalOverlay: true,
      championOverlay: true,
      goalJumpScreen: true,
      vibration: true,
      autoStadium: false
    };
    function loadFavFootballRules() {
      const merged = Object.assign({}, DEFAULT_FAV_RULES);
      try {
        const raw = localStorage.getItem(FAV_RULES_KEY);
        if (raw) {
          const parsed = JSON.parse(raw);
          if (parsed && typeof parsed === 'object') {
            Object.keys(DEFAULT_FAV_RULES).forEach(k => {
              if (typeof parsed[k] === 'boolean') merged[k] = parsed[k];
            });
          }
        }
      } catch (e) {}
      return merged;
    }
    let favFootballRules = loadFavFootballRules();
    function saveFavFootballRules() {
      try { localStorage.setItem(FAV_RULES_KEY, JSON.stringify(favFootballRules)); } catch (e) {}
    }
    function footballVibrate(level, pattern) {
      if (!favFootballRules.vibration) return;
      nativeVibrate(level, pattern);
    }

    function teamMatchesFavNorm(teamId, teamNameNorm, favNorm) {
      if (!favNorm) return false;
      const id = String(teamId || '');
      const nm = String(teamNameNorm || '');
      if (favNorm.includes('boca') && id === '5') return true;
      if (favNorm.includes('san martin') && favNorm.includes('tucum')) {
        if (id === '17814' || /san martin.*tucum|san martin\s*\(t\)/.test(nm)) return true;
      }
      if (favNorm.includes('inter miami') && id === '20232') return true;
      if (favNorm === 'argentina' && id === '202') return true;
      if (favNorm.includes('river') && id === '16') return true;
      if (favNorm.includes('independiente') && id === '11') return true;
      if (favNorm.includes('racing') && id === '15') return true;
      if (favNorm.includes('san lorenzo') && id === '18') return true;
      if ((favNorm.includes('atletico tucuman') || favNorm.includes('atl tucuman')) && id === '10481') return true;
      if (favNorm.includes('real madrid') && id === '86') return true;
      if (favNorm.includes('barcelona') && id === '83') return true;
      if ((favNorm === 'brasil' || favNorm === 'brazil') && id === '205') return true;
      if ((favNorm === 'espana' || favNorm === 'spain') && id === '164') return true;
      if (favNorm.length >= 3 && nm && (nm === favNorm || nm.includes(favNorm))) return true;
      return false;
    }

    // ---- Configurable default alert teams (always synced from "Los más grandes") ----
    const ALERT_TEAMS_KEY = 'pcmon_alert_teams';
    const DEFAULT_ALERT_TEAMS = ['Boca Juniors', 'San Martín de Tucumán', 'Argentina'];
    function loadAlertTeams() {
      try {
        const raw = localStorage.getItem(ALERT_TEAMS_KEY);
        if (raw) {
          const parsed = JSON.parse(raw);
          if (Array.isArray(parsed)) return parsed.map(t => String(t || '').trim()).filter(Boolean);
        }
      } catch (e) {}
      return DEFAULT_ALERT_TEAMS.slice();
    }
    let alertTeamsList = loadAlertTeams();
    function evMatchesTeamList(ev, rawList) {
      const norm = (rawList || []).map(t => normTeamText(t)).filter(Boolean);
      if (!norm.length) return false;
      const comp = ev && ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors)) return false;
      return comp.competitors.some(c => {
        const id = c && c.team && String(c.team.id || '');
        const nm = normTeamText((c && c.team && (c.team.displayName || c.team.shortDisplayName)) || '');
        return norm.some(fav => teamMatchesFavNorm(id, nm, fav));
      });
    }
    function isDefaultWatchedMatch(ev) {
      if (!favFootballRules.autoAlerts) return false;
      return isConfiguredFavMatch(ev);
    }

    function detectSpecialMatchTeam(ev) {
      const comp = ev && ev.competitions && ev.competitions[0];
      const comps = comp && Array.isArray(comp.competitors) ? comp.competitors : [];
      if (comps.length < 2) return null;
      const home = comps.find(c => c.homeAway === 'home') || comps[0];
      const away = comps.find(c => c.homeAway === 'away') || comps[1];
      const checkNamed = (cm, isHome) => {
        const tm = (cm && cm.team) || {};
        const t = detectSpecialTeamTheme(tm.id, tm.shortDisplayName || tm.displayName);
        if (t !== 'default') {
          return { theme: t, teamComp: cm, oppComp: isHome ? away : home, isHome: isHome, teamName: tm.shortDisplayName || tm.displayName || '' };
        }
        return null;
      };
      const named = checkNamed(home, true) || checkNamed(away, false);
      if (named) return named;

      const checkFav = (cm, isHome) => {
        const tm = (cm && cm.team) || {};
        const id = String(tm.id || '');
        const nm = normTeamText(tm.displayName || tm.shortDisplayName || '');
        if (configuredFavTeamsNorm.some(fav => teamMatchesFavNorm(id, nm, fav))) {
          return { theme: 'fav', teamComp: cm, oppComp: isHome ? away : home, isHome: isHome, teamName: tm.shortDisplayName || tm.displayName || 'Favorito' };
        }
        return null;
      };
      return checkFav(home, true) || checkFav(away, false);
    }

    function isMatchWatched(id, ev) {
      const sid = String(id || '');
      if (!sid) return false;
      if (watchedMatchIds.has(sid)) return true;
      if (ev) {
        const st = (getEventStatus(ev).state) || 'pre';
        if ((st === 'pre' || st === 'in') && !unwatchedAutoMatchIds.has(sid) && !finalShownIds.has(sid) && isDefaultWatchedMatch(ev)) {
          return true;
        }
      }
      return false;
    }

    function getMatchLivePhase(ev) {
      const stObj = (ev && ev.status) || {};
      const st = getEventStatus(ev);
      const state = st.state || 'pre';
      if (state === 'pre') return 'pre';
      if (state === 'post') return 'post';

      const comp = ev && ev.competitions && ev.competitions[0];
      const compSt = (comp && comp.status) || {};
      const period = Number(stObj.period || compSt.period || 0);
      const stName = String(st.name || '').toUpperCase();
      const detail = String(st.shortDetail || st.description || stObj.displayClock || '').toUpperCase().trim();
      const minsMatch = detail.match(/^(\d+)/);
      const mins = minsMatch ? parseInt(minsMatch[1], 10) : NaN;

      if (stName.includes('SHOOTOUT') || /PENAL|SHOOT/.test(detail) || period >= 5) return 'PEN';
      if (stName.includes('END_OF_REGULATION') || (stName.includes('HALFTIME') && period === 2)) return 'ET_BREAK';
      if (stName.includes('HALFTIME') && period >= 3) return 'ET_HT';
      if (stName.includes('HALFTIME') || detail === 'HT' || detail === 'ENTRETIEMPO') return 'HT';
      if (period === 3 || stName.includes('FIRST_HALF_ET') || (/\bET\b/.test(detail) && !isNaN(mins) && mins <= 105)) return 'ET1';
      if (period === 4 || stName.includes('SECOND_HALF_ET') || (/\bET\b/.test(detail) && !isNaN(mins) && mins > 105)) return 'ET2';
      if (period === 2 || stName.includes('SECOND_HALF')) return '2H';
      if (period === 1 || stName.includes('FIRST_HALF')) return '1H';
      if (!isNaN(mins)) {
        if (mins > 105) return 'ET2';
        if (mins > 90) return 'ET1';
        if (mins >= 46 && !detail.includes('45+')) return '2H';
      }
      return '1H';
    }

    function extractCardEvents(comp, homeTeamId, awayTeamId, hName, aName) {
      const details = (comp && Array.isArray(comp.details)) ? comp.details : [];
      const comps = (comp && Array.isArray(comp.competitors)) ? comp.competitors : [];
      const home = comps.find(c => c.homeAway === 'home') || comps[0] || {};
      const away = comps.find(c => c.homeAway === 'away') || comps[1] || {};
      const cards = [];
      for (let i = 0; i < details.length; i++) {
        const dt = details[i];
        if (!dt) continue;
        const typeTxt = (dt.type && dt.type.text) ? String(dt.type.text) : '';
        const isRed = !!(dt.redCard || /\bred\b|roja/i.test(typeTxt));
        const isYellow = !isRed && !!(dt.yellowCard || /\byellow\b|amarilla/i.test(typeTxt));
        if (!isRed && !isYellow) continue;
        const clk = (dt.clock && dt.clock.displayValue) ? String(dt.clock.displayValue) : '';
        const tId = dt.team ? String(dt.team.id || '') : '';
        const isAway = awayTeamId && tId === awayTeamId && tId !== homeTeamId;
        const player = (dt.athletesInvolved && dt.athletesInvolved[0] && (dt.athletesInvolved[0].shortName || dt.athletesInvolved[0].displayName)) || '';
        const tComp = isAway ? away : home;
        const teamName = (tComp && tComp.team && (tComp.team.shortDisplayName || tComp.team.displayName)) || (isAway ? aName : hName) || '';
        const crestUrl = getCompLogo(tComp);
        const key = `${tId}|${isRed ? 'R' : 'Y'}|${clk}|${player}`;
        cards.push({ key, isRed, isAway, teamName, crestUrl, player, clock: clk });
      }
      return cards;
    }

    function seedWatchedSnapshot(item) {
      if (!item || !item.ev) return;
      const ev = item.ev;
      const comp = ev.competitions && ev.competitions[0];
      const st = (getEventStatus(ev).state) || 'pre';
      knownMatchStates.set(item.id, st);
      knownWatchedPhases.set(item.id, getMatchLivePhase(ev));
      if (!comp || !Array.isArray(comp.competitors) || comp.competitors.length < 2) return;
      const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
      const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
      const hs = parseInt(getCompScore(home), 10) || 0;
      const as = parseInt(getCompScore(away), 10) || 0;
      knownLiveScores.set(item.id, { h: hs, a: as });
      const hId = home.team ? String(home.team.id || '') : '';
      const aId = away.team ? String(away.team.id || '') : '';
      const cards = extractCardEvents(comp, hId, aId, '', '');
      knownWatchedCardKeys.set(item.id, new Set(cards.map(c => c.key)));
    }

    function syncMdWatchBtnUI() {
      const btn = document.getElementById('mdWatchBtn');
      const ctx = currentDetailMatch;
      if (!btn || !ctx) return;
      const ev = ctx.item && ctx.item.ev;
      const active = isMatchWatched(ctx.id, ev);
      if (ctx.isPost && !active) {
        btn.style.display = 'none';
        return;
      }
      btn.style.display = 'inline-flex';
      btn.classList.toggle('on', active);
      btn.textContent = active ? 'Activo' : 'Alertas';
    }

    function toggleWatchMatch(item) {
      if (!item || !item.id) return false;
      const sid = String(item.id);
      const ev = item.ev;
      const st = (ev && getEventStatus(ev).state) || 'pre';
      const isPost = (st === 'post');
      const currently = isMatchWatched(sid, ev);
      if (!currently && isPost) {
        showToast('Este partido ya finalizó');
        return false;
      }
      if (currently) {
        watchedMatchIds.delete(sid);
        knownWatchedCardKeys.delete(sid);
        knownWatchedPhases.delete(sid);
        if (ev && isDefaultWatchedMatch(ev)) {
          unwatchedAutoMatchIds.add(sid);
          saveUnwatchedAutoMatches();
        }
        saveWatchedMatches();
        syncMdWatchBtnUI();
        if (lastWidgetsData) renderFutbolSection(lastWidgetsData);
        showToast('Notificaciones especiales desactivadas');
      } else {
        unwatchedAutoMatchIds.delete(sid);
        saveUnwatchedAutoMatches();
        watchedMatchIds.add(sid);
        saveWatchedMatches();
        seedWatchedSnapshot(item);
        syncMdWatchBtnUI();
        if (lastWidgetsData) renderFutbolSection(lastWidgetsData);
        showToast('Notificaciones especiales activadas', 'success');
      }
      return true;
    }

    function toggleWatchCurrentMatch() {
      const ctx = currentDetailMatch;
      if (!ctx) return;
      toggleWatchMatch(ctx.item || { id: ctx.id, ev: null });
    }

    function closeSpecialMatchAlert() {
      clearTimeout(specialAlertTimer);
      const b = document.getElementById('specialMatchBanner');
      if (b) b.classList.remove('show');
    }

    function showSpecialMatchAlert(opts) {
      const b = document.getElementById('specialMatchBanner');
      if (!b || !opts) return;
      closeGoalAlert();
      const kind = opts.kind || 'goal';
      b.classList.remove('sm-goal', 'sm-yellow', 'sm-red', 'sm-kickoff');
      b.classList.add('sm-' + kind);

      const crestEl = document.getElementById('smCrest');
      if (crestEl) {
        const safeCrest = safeHttpUrl(opts.crestUrl);
        if (safeCrest) {
          crestEl.innerHTML = `<img src="${escMd(safeCrest)}" alt=""/>`;
          crestEl.classList.add('has-img');
        } else {
          crestEl.innerHTML = '';
          crestEl.classList.remove('has-img');
        }
      }
      document.getElementById('smPill').textContent = opts.pill || '🔔 ALERTA';
      document.getElementById('smTeams').textContent = opts.teamsTxt || '';
      document.getElementById('smSub').textContent = opts.subTxt || '';

      b.classList.add('show');
      if (kind === 'goal') footballVibrate('special_goal', [440]);
      else if (kind === 'yellow') footballVibrate('special_yellow', [85]);
      else if (kind === 'red') footballVibrate('special_red', [90, 90, 90]);
      else if (kind === 'kickoff') footballVibrate('special_kickoff', [75]);

      clearTimeout(specialAlertTimer);
      const dur = (kind === 'goal' || kind === 'red') ? 10500 : 7500;
      specialAlertTimer = setTimeout(() => b.classList.remove('show'), dur);
    }

    function syncFinalDismissText() {
      const el = document.getElementById('mfDismiss');
      if (!el) return;
      if (matchFinalQueue.length > 0) {
        el.classList.add('has-queue');
        el.textContent = `Tocá en cualquier lugar para ver el siguiente (${matchFinalQueue.length} más)`;
      } else {
        el.classList.remove('has-queue');
        el.textContent = 'Tocá en cualquier lugar de la pantalla para cerrar';
      }
    }

    function closeMatchFinalOverlay() {
      const ov = document.getElementById('matchFinalOverlay');
      if (matchFinalQueue.length > 0) {
        const nextItem = matchFinalQueue.shift();
        currentFinalOverlayId = nextItem.id || null;
        renderMatchFinalOverlay(nextItem);
        syncFinalDismissText();
        return;
      }
      currentFinalOverlayId = null;
      if (ov) ov.classList.remove('show');
    }

    function renderMatchFinalOverlay(item) {
      if (!item || !item.ev) return;
      const ev = item.ev;
      const comp = ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors) || comp.competitors.length < 2) return;
      const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
      const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
      const homeTeamId = home.team ? String(home.team.id || '') : '';
      const awayTeamId = away.team ? String(away.team.id || '') : '';
      const hName = (home.team && (home.team.shortDisplayName || home.team.displayName)) || 'Local';
      const aName = (away.team && (away.team.shortDisplayName || away.team.displayName)) || 'Visitante';
      const hLogo = getCompLogo(home);
      const aLogo = getCompLogo(away);
      const hs = parseInt(getCompScore(home), 10) || 0;
      const as = parseInt(getCompScore(away), 10) || 0;
      const hPen = (home.shootoutScore !== undefined && home.shootoutScore !== null) ? parseInt(home.shootoutScore, 10) : NaN;
      const aPen = (away.shootoutScore !== undefined && away.shootoutScore !== null) ? parseInt(away.shootoutScore, 10) : NaN;

      let winner = comp.competitors.find(c => c.winner === true) || null;
      if (!winner) {
        if (!isNaN(hPen) && !isNaN(aPen) && hPen !== aPen) winner = hPen > aPen ? home : away;
        else if (hs !== as) winner = hs > as ? home : away;
      }

      const stageTxt = formatMatchStage(ev, item.tag);
      const cardEl = document.getElementById('mfCard');
      const badgeEl = document.getElementById('mfBadge');
      const crestsEl = document.getElementById('mfWinnerCrests');
      const titleEl = document.getElementById('mfWinnerTitle');
      const motifEl = document.getElementById('mfMotif');

      if (cardEl) {
        cardEl.classList.remove('mf-theme-boca', 'mf-theme-smt', 'mf-theme-arg', 'mf-theme-miami', 'mf-theme-fav', 'mf-res-win', 'mf-res-draw', 'mf-res-loss');
      }

      const fav = detectSpecialMatchTeam(ev);
      if (fav && cardEl) {
        const res = (winner === fav.teamComp) ? 'win' : (winner ? 'loss' : 'draw');
        cardEl.classList.add('mf-theme-' + fav.theme, 'mf-res-' + res);
        const oppName = (fav.oppComp && fav.oppComp.team && (fav.oppComp.team.shortDisplayName || fav.oppComp.team.displayName)) || 'Rival';
        const favCrest = getCompLogo(fav.teamComp);
        const favUp = String(fav.teamName || 'Favorito').toUpperCase();

        const themeCopy = {
          boca: {
            win:  { badge: '💙💛 ¡GANÓ BOCA! 💙💛', title: '¡VICTORIA XENEIZE!', motif: '🏟️ LA BOMBONERA DE FIESTA · ¡DALE BOOO!' },
            draw: { badge: '💙💛 EMPATE DE BOCA', title: `EMPATE ANTE ${oppName.toUpperCase()}`, motif: 'SE REPARTIERON PUNTOS · ¡VAMOS BOCA!' },
            loss: { badge: 'FINAL DEL PARTIDO · BOCA', title: `DERROTA ANTE ${oppName.toUpperCase()}`, motif: 'A LEVANTAR CABEZA · ¡SIEMPRE BOCA!' }
          },
          smt: {
            win:  { badge: '❤️🤍 ¡GANÓ EL SANTO! ❤️🤍', title: '¡VICTORIA CIRUJA!', motif: '🏟️ LA CIUDADELA DE FIESTA · ¡VAMOS SAN MARTÍN!' },
            draw: { badge: '❤️🤍 EMPATE DEL SANTO', title: `EMPATE ANTE ${oppName.toUpperCase()}`, motif: 'PUNTO SUMADO · ¡DALE CIRUJA!' },
            loss: { badge: 'FINAL DEL PARTIDO · SAN MARTÍN', title: `DERROTA ANTE ${oppName.toUpperCase()}`, motif: 'A SEGUIR PELEANDO · ¡ARRIBA EL SANTO!' }
          },
          arg: {
            win:  { badge: '🇦🇷 ☀️ ¡GANÓ ARGENTINA! ☀️ 🇦🇷', title: '¡TRIUNFO ALBICELESTE!', motif: '⭐⭐⭐ ¡VAMOS ARGENTINA CARAJO!' },
            draw: { badge: '🇦🇷 EMPATE DE ARGENTINA', title: `EMPATE ANTE ${oppName.toUpperCase()}`, motif: 'IGUALDAD FINAL DE LA SCALONETA' },
            loss: { badge: 'FINAL DEL PARTIDO · ARGENTINA', title: `DERROTA ANTE ${oppName.toUpperCase()}`, motif: 'FINAL DEL ENCUENTRO · ¡VAMOS SELECCIÓN!' }
          },
          miami: {
            win:  { badge: '🩷🖤 ¡GANÓ INTER MIAMI! 🩷🖤', title: '¡VICTORIA DE LAS GARZAS!', motif: '🏟️ CHASE STADIUM DE FIESTA · ¡VAMOS MIAMI!' },
            draw: { badge: '🩷🖤 EMPATE DE INTER MIAMI', title: `EMPATE ANTE ${oppName.toUpperCase()}`, motif: 'SE REPARTIERON PUNTOS · ¡VAMOS INTER!' },
            loss: { badge: 'FINAL DEL PARTIDO · INTER MIAMI', title: `DERROTA ANTE ${oppName.toUpperCase()}`, motif: 'A SEGUIR PELEANDO · ¡VAMOS MIAMI!' }
          },
          fav: {
            win:  { badge: `⭐ ¡GANÓ ${favUp}!`, title: `¡VICTORIA DE ${favUp}!`, motif: '🏟️ FINAL DEL PARTIDO · LOS MÁS GRANDES' },
            draw: { badge: `⭐ EMPATE DE ${favUp}`, title: `EMPATE ANTE ${oppName.toUpperCase()}`, motif: 'SE REPARTIERON PUNTOS' },
            loss: { badge: `FINAL DEL PARTIDO · ${favUp}`, title: `DERROTA ANTE ${oppName.toUpperCase()}`, motif: 'FINAL DEL ENCUENTRO' }
          }
        };
        const cfg = themeCopy[fav.theme][res];
        if (badgeEl) badgeEl.textContent = [cfg.badge, item.tag, stageTxt].filter(Boolean).join(' · ');
        const safeFavCrest = safeHttpUrl(favCrest);
        if (crestsEl) crestsEl.innerHTML = safeFavCrest ? `<img src="${escMd(safeFavCrest)}" alt=""/>` : '';
        if (titleEl) {
          titleEl.className = 'mf-winner-title';
          titleEl.textContent = cfg.title;
        }
        if (motifEl) {
          motifEl.style.display = 'block';
          motifEl.textContent = cfg.motif;
        }
      } else {
        if (badgeEl) badgeEl.textContent = ['🏁 FINAL DEL PARTIDO', item.tag, stageTxt].filter(Boolean).join(' · ');
        if (winner) {
          const wLogo = safeHttpUrl(getCompLogo(winner));
          const wName = (winner.team && (winner.team.shortDisplayName || winner.team.displayName)) || 'Ganador';
          if (crestsEl) crestsEl.innerHTML = wLogo ? `<img src="${escMd(wLogo)}" alt=""/>` : '';
          if (titleEl) {
            titleEl.className = 'mf-winner-title';
            titleEl.textContent = `🏆 GANADOR · ${wName}`;
          }
        } else {
          const safeHLogo = safeHttpUrl(hLogo);
          const safeALogo = safeHttpUrl(aLogo);
          if (crestsEl) {
            crestsEl.innerHTML = `${safeHLogo ? `<img src="${escMd(safeHLogo)}" alt=""/>` : ''}${safeALogo ? `<img src="${escMd(safeALogo)}" alt=""/>` : ''}`;
          }
          if (titleEl) {
            titleEl.className = 'mf-winner-title is-draw';
            titleEl.textContent = '🤝 EMPATE FINAL';
          }
        }
        if (motifEl) motifEl.style.display = 'none';
      }

      const hWinCls = winner === home ? ' class="win"' : '';
      const aWinCls = winner === away ? ' class="win"' : '';
      const penHtml = (!isNaN(hPen) && !isNaN(aPen)) ? `<div class="mf-pen">Penales ${hPen} - ${aPen}</div>` : '';
      const scoreRowEl = document.getElementById('mfScoreRow');
      const safeHScoreLogo = safeHttpUrl(hLogo);
      const safeAScoreLogo = safeHttpUrl(aLogo);
      if (scoreRowEl) {
        scoreRowEl.innerHTML = `
          <div class="mf-team">${safeHScoreLogo ? `<img src="${escMd(safeHScoreLogo)}" alt=""/>` : ''}<span>${escMd(hName)}</span></div>
          <div class="mf-score-box">
            <div class="mf-score-digits"><span${hWinCls}>${hs}</span> - <span${aWinCls}>${as}</span></div>
            ${penHtml}
          </div>
          <div class="mf-team away">${safeAScoreLogo ? `<img src="${escMd(safeAScoreLogo)}" alt=""/>` : ''}<span>${escMd(aName)}</span></div>`;
      }

      const details = Array.isArray(comp.details) ? comp.details : [];
      const hGoals = [];
      const aGoals = [];
      details.filter(dt => dt && dt.scoringPlay).sort((a, b) => {
        const ca = (a.clock && a.clock.displayValue) || '';
        const cb = (b.clock && b.clock.displayValue) || '';
        return parseClockOrder(ca) - parseClockOrder(cb);
      }).forEach(dt => {
        const tId = dt.team ? String(dt.team.id || '') : '';
        const isAwayGoal = awayTeamId && tId === awayTeamId && tId !== homeTeamId;
        const clk = (dt.clock && dt.clock.displayValue) ? dt.clock.displayValue : '';
        const ply = (dt.athletesInvolved && dt.athletesInvolved[0] && (dt.athletesInvolved[0].shortName || dt.athletesInvolved[0].displayName)) || 'Gol';
        const tag = dt.ownGoal ? ' (EC)' : (dt.penaltyKick ? ' (P)' : '');
        const line = `<div class="mf-goal-item">⚽ ${escMd(ply + tag)} <span class="min">${escMd(clk)}</span></div>`;
        if (isAwayGoal) aGoals.push(line);
        else hGoals.push(line);
      });

      const goalsGridEl = document.getElementById('mfGoalsGrid');
      if (goalsGridEl) {
        goalsGridEl.innerHTML = `
          <div class="mf-goals-col">
            <div class="mf-goals-hdr">${escMd(hName)}</div>
            ${hGoals.length ? hGoals.join('') : '<div class="mf-goal-empty">Sin goles</div>'}
          </div>
          <div class="mf-goals-col away">
            <div class="mf-goals-hdr">${escMd(aName)}</div>
            ${aGoals.length ? aGoals.join('') : '<div class="mf-goal-empty">Sin goles</div>'}
          </div>`;
      }
      syncFinalDismissText();
    }

    function enqueueMatchFinalOverlay(item) {
      const ov = document.getElementById('matchFinalOverlay');
      if (!ov || !item || !item.ev) return;
      const itemId = item.id ? String(item.id) : ('tmp_' + Date.now());
      if (ov.classList.contains('show')) {
        if (currentFinalOverlayId === itemId || matchFinalQueue.some(q => String(q.id || '') === itemId)) {
          return;
        }
        matchFinalQueue.push(item);
        syncFinalDismissText();
        footballVibrate('special_final', [420, 140, 460]);
        return;
      }
      currentFinalOverlayId = itemId;
      closeGoalAlert();
      closeSpecialMatchAlert();
      renderMatchFinalOverlay(item);
      ov.classList.add('show');
      footballVibrate('special_final', [420, 140, 460]);
    }

    window.testSpecialAlert = function (kind) {
      const mkEv = (id1, n1, l1, s1, w1, id2, n2, l2, s2, w2, tag, goals) => ({
        id: 'test_' + kind + '_' + Math.random().toString(36).slice(2, 6),
        tag: tag || 'LPF',
        ev: {
          competitions: [{
            competitors: [
              { homeAway: 'home', score: String(s1), winner: !!w1, team: { id: id1, shortDisplayName: n1, logo: l1 } },
              { homeAway: 'away', score: String(s2), winner: !!w2, team: { id: id2, shortDisplayName: n2, logo: l2 } }
            ],
            details: goals || []
          }]
        }
      });
      if (kind === 'queue') {
        enqueueMatchFinalOverlay(mkEv('5','Boca Juniors','https://a.espncdn.com/i/teamlogos/soccer/500/5.png',2,true,'16','River Plate','https://a.espncdn.com/i/teamlogos/soccer/500/16.png',0,false,'LPF',[{scoringPlay:true,team:{id:'5'},clock:{displayValue:"19'"},athletesInvolved:[{shortName:'Cavani'}]},{scoringPlay:true,team:{id:'5'},clock:{displayValue:"78'"},athletesInvolved:[{shortName:'Merentiel'}]}]));
        enqueueMatchFinalOverlay(mkEv('202','Argentina','https://a.espncdn.com/i/teamlogos/countries/500/arg.png',3,true,'205','Brasil','https://a.espncdn.com/i/teamlogos/countries/500/bra.png',1,false,'ELIM. SUD.',[{scoringPlay:true,team:{id:'202'},clock:{displayValue:"12'"},athletesInvolved:[{shortName:'Julián Álvarez'}]},{scoringPlay:true,team:{id:'202'},clock:{displayValue:"54'"},athletesInvolved:[{shortName:'Enzo Fernández'}]},{scoringPlay:true,team:{id:'202'},clock:{displayValue:"82'"},athletesInvolved:[{shortName:'Messi'}]}]));
        return;
      }
      if (kind === 'boca-win' || kind === 'boca-draw' || kind === 'boca-loss') {
        const r = kind.split('-')[1];
        enqueueMatchFinalOverlay(mkEv('5','Boca Juniors','https://a.espncdn.com/i/teamlogos/soccer/500/5.png',r==='win'?2:1,r==='win','16','River Plate','https://a.espncdn.com/i/teamlogos/soccer/500/16.png',r==='loss'?2:1,r==='loss','LPF',[{scoringPlay:true,team:{id:'5'},clock:{displayValue:"22'"},athletesInvolved:[{shortName:'Merentiel'}]}]));
        return;
      }
      if (kind === 'smt-win' || kind === 'smt-draw' || kind === 'smt-loss') {
        const r = kind.split('-')[1];
        enqueueMatchFinalOverlay(mkEv('17814','San Martín (T)','https://a.espncdn.com/i/teamlogos/soccer/500/17814.png',r==='win'?2:0,r==='win','19','Atlético Tucumán','https://a.espncdn.com/i/teamlogos/soccer/500/19.png',r==='loss'?1:0,r==='loss','PRIMERA NAC.',[{scoringPlay:true,team:{id:'17814'},clock:{displayValue:"33'"},athletesInvolved:[{shortName:'Arias'}]}]));
        return;
      }
      if (kind === 'arg-win' || kind === 'arg-draw' || kind === 'arg-loss') {
        const r = kind.split('-')[1];
        enqueueMatchFinalOverlay(mkEv('202','Argentina','https://a.espncdn.com/i/teamlogos/countries/500/arg.png',r==='win'?3:1,r==='win','205','Brasil','https://a.espncdn.com/i/teamlogos/countries/500/bra.png',r==='loss'?2:1,r==='loss','ELIM. SUD.',[{scoringPlay:true,team:{id:'202'},clock:{displayValue:"41'"},athletesInvolved:[{shortName:'Messi'}]}]));
        return;
      }
      if (kind === 'final' || kind === 'draw') {
        const isDraw = kind === 'draw';
        enqueueMatchFinalOverlay(mkEv('86','Real Madrid','https://a.espncdn.com/i/teamlogos/soccer/500/86.png',isDraw?1:2,!isDraw,'83','Barcelona','https://a.espncdn.com/i/teamlogos/soccer/500/83.png',1,false,'LALIGA',[{scoringPlay:true,team:{id:'86'},clock:{displayValue:"19'"},athletesInvolved:[{shortName:'Vinícius'}]},{scoringPlay:true,team:{id:'83'},clock:{displayValue:"44'"},athletesInvolved:[{shortName:'Yamal'}]}]));
        return;
      }
      const samples = {
        kickoff: { kind: 'kickoff', pill: '🏟️ ¡ARRANCÓ!', teamsTxt: 'Boca Juniors vs River Plate', subTxt: 'LPF · Pitazo inicial', crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/5.png' },
        '2h':    { kind: 'kickoff', pill: '⏱️ ¡2° TIEMPO!', teamsTxt: 'Boca Juniors 1 - 0 River Plate', subTxt: 'LPF · Comenzó el segundo tiempo', crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/5.png' },
        et1:     { kind: 'kickoff', pill: '⏱️ ¡SUPLEMENTARIO!', teamsTxt: 'Argentina 2 - 2 Francia', subTxt: 'MUNDIAL · Inicio 1° tiempo complementario', crestUrl: 'https://a.espncdn.com/i/teamlogos/countries/500/arg.png' },
        et2:     { kind: 'kickoff', pill: '⏱️ ¡2° SUPLEMENTARIO!', teamsTxt: 'Argentina 2 - 2 Francia', subTxt: 'MUNDIAL · Inicio 2° tiempo complementario', crestUrl: 'https://a.espncdn.com/i/teamlogos/countries/500/arg.png' },
        yellow:  { kind: 'yellow',  pill: '🟨 AMARILLA', teamsTxt: 'Boca Juniors 1 - 0 River Plate', subTxt: "Paredes · 38' · Boca Juniors", crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/5.png' },
        red:     { kind: 'red',     pill: '🟥 ¡ROJA!', teamsTxt: 'Boca Juniors 1 - 1 River Plate', subTxt: "Díaz · 74' · River Plate", crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/16.png' },
        goal:    { kind: 'goal',    pill: '⚽ ¡GOL!', teamsTxt: 'Boca Juniors 2 - 1 River Plate', subTxt: "LPF · Zeballos 88'", crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/5.png' }
      };
      showSpecialMatchAlert(samples[kind] || samples.goal);
    };

    function showGoalAlert(teamsTxt, subTxt, theme, crestUrl, teamLabel) {
      const banner = document.getElementById('goalBanner');
      if (!banner) return;
      const pill = document.getElementById('goalPill');
      const crest = document.getElementById('goalCrest');
      const fx = document.getElementById('goalFx');

      banner.classList.remove('theme-boca', 'theme-smt', 'theme-arg', 'theme-miami', 'theme-fav');
      let colors = ['#5A9BF6', '#4DB388'];
      if (theme === 'boca') {
        banner.classList.add('theme-boca');
        pill.textContent = '💙💛 ¡GOOOL DE BOCA!';
        colors = ['#facc15', '#0033a0', '#fef08a'];
      } else if (theme === 'smt') {
        banner.classList.add('theme-smt');
        pill.textContent = '❤️🤍 ¡GOOOL DEL SANTO!';
        colors = ['#ef4444', '#ffffff', '#fca5a5'];
      } else if (theme === 'arg') {
        banner.classList.add('theme-arg');
        pill.textContent = '🇦🇷 ⭐⭐⭐ ¡ARGENTINA!';
        colors = ['#38bdf8', '#ffffff', '#facc15'];
      } else if (theme === 'miami') {
        banner.classList.add('theme-miami');
        pill.textContent = '🩷🖤 ¡GOOOL DE INTER MIAMI!';
        colors = ['#F472B6', '#18181B', '#FBCFE8'];
      } else if (theme === 'fav') {
        banner.classList.add('theme-fav');
        pill.textContent = `⭐ ¡GOL DE ${String(teamLabel || 'FAVORITO').toUpperCase()}!`;
        colors = ['#5A9BF6', '#93C5FD', '#E2E8F0'];
      } else {
        pill.textContent = '⚽ ¡GOL!';
      }

      if (crest) {
        const safeCrest = safeHttpUrl(crestUrl);
        if (safeCrest) {
          crest.innerHTML = `<img src="${escMd(safeCrest)}" alt=""/>`;
          crest.classList.add('has-img');
        } else {
          crest.innerHTML = '';
          crest.classList.remove('has-img');
        }
      }

      if (fx) {
        if (theme && theme !== 'default') {
          let pHtml = '';
          for (let i = 0; i < 14; i++) {
            const left = 4 + ((i * 7) % 92);
            const delay = (i % 5) * 0.16;
            const col = colors[i % colors.length];
            pHtml += `<i style="left:${left}%; background:${col}; animation-delay:${delay}s;"></i>`;
          }
          fx.innerHTML = pHtml;
        } else {
          fx.innerHTML = '';
        }
      }

      document.getElementById('goalTeams').textContent = teamsTxt;
      document.getElementById('goalSub').textContent = subTxt;
      banner.classList.add('show');
      if (theme === 'boca' || theme === 'arg' || theme === 'smt' || theme === 'miami' || theme === 'fav') {
        footballVibrate('goal', [90, 40, 120, 40, 160]);
      }
      clearTimeout(goalTimer);
      goalTimer = setTimeout(() => banner.classList.remove('show'), theme && theme !== 'default' ? 9000 : 7500);
    }

    function closeGoalAlert() {
      clearTimeout(goalTimer);
      const banner = document.getElementById('goalBanner');
      if (banner) banner.classList.remove('show');
    }

    const CHAMP_CELEBRATED_KEY = 'pcmonitor_champ_celebrated_v1';
    const knownMatchStates = new Map();
    const celebratedChampIds = new Set((function () {
      try {
        const arr = JSON.parse(localStorage.getItem(CHAMP_CELEBRATED_KEY) || '[]');
        return Array.isArray(arr) ? arr.slice(-60) : [];
      } catch (e) { return []; }
    })());
    let championTimer = null;

    function detectSpecialTeamTheme(teamId, teamName) {
      const id = String(teamId || '');
      const name = String(teamName || '').trim();
      if (id === '5' || /boca/i.test(name)) return 'boca';
      if (id === '17814' || /san mart[ií]n.*tucum|san mart[ií]n\s*\(t\)/i.test(name)) return 'smt';
      if (id === '202' || /^argentina$/i.test(name)) return 'arg';
      if (id === '20232' || /inter miami/i.test(name)) return 'miami';
      return 'default';
    }

    function getTrophySlugForEvent(ev, tag) {
      const leagueSlug = ev && ev.league && ev.league.slug ? String(ev.league.slug).toLowerCase() : '';
      if (leagueSlug && typeof TROPHY_IMG_SLUGS !== 'undefined' && TROPHY_IMG_SLUGS.has(leagueSlug)) return leagueSlug;
      const byTag = {
        'LPF': 'arg.1',
        'COPA ARG.': 'arg.copa',
        'LIBERTADORES': 'conmebol.libertadores',
        'SUDAMERICANA': 'conmebol.sudamericana',
        'MUNDIAL': 'fifa.world',
        'COPA AMÉRICA': 'conmebol.america',
        'EUROCOPA': 'uefa.euro',
        'FINALISSIMA': 'global.finalissima',
        'CHAMPIONS': 'uefa.champions',
        'EUROPA LG': 'uefa.europa'
      };
      return byTag[tag] || leagueSlug || 'arg.1';
    }

    function isTitleFinalEvent(ev, tag) {
      const comp = ev && ev.competitions && ev.competitions[0];
      const slug = ((ev && ev.season && ev.season.slug) || '').toLowerCase();
      const stName = ((ev && ev.seasonType && ev.seasonType.name) || '').toLowerCase();
      const leg = ((comp && comp.leg && comp.leg.displayValue) || '').toLowerCase();
      const notes = (comp && Array.isArray(comp.notes))
        ? comp.notes.map(n => n && n.headline ? n.headline : '').join(' ').toLowerCase()
        : '';
      const raw = `${slug} ${stName} ${notes}`;
      if (leg.includes('1st') || notes.includes('1st leg')) return false;
      if (/semi-?final|quarter-?final|round[- ]of|3rd[- ]place|third[- ]place/.test(raw)) return false;
      return /\bfinal\b|championship/.test(raw) || tag === 'RECOPA' || tag === 'FINALISSIMA';
    }

    function closeChampionCelebration() {
      clearTimeout(championTimer);
      const ov = document.getElementById('championOverlay');
      if (ov) ov.classList.remove('show');
    }

    function showChampionCelebration(opts) {
      const ov = document.getElementById('championOverlay');
      if (!ov || !opts) return;
      const teamName = opts.teamName || 'Campeón';
      let theme = opts.theme || detectSpecialTeamTheme(opts.teamId, teamName);
      if (theme === 'default') {
        const wNorm = normTeamText(teamName);
        if (configuredFavTeamsNorm.some(fav => teamMatchesFavNorm(opts.teamId, wNorm, fav))) {
          theme = 'fav';
        }
      }
      const trophySlug = opts.trophySlug || 'arg.1';
      const tourneyTxt = [opts.tournamentName || 'Campeón', opts.scoreLine || ''].filter(Boolean).join(' · ');

      const cfgMap = {
        boca: {
          badge: '💙💛 ¡BOCA CAMPEÓN! 💙💛',
          motif: '🏟️ LA BOMBONERA DE FIESTA · ⭐ ¡DALE CAMPEÓN, DALE BOOO! ⭐',
          colors: ['#facc15', '#0033a0', '#fef08a', '#60a5fa']
        },
        arg: {
          badge: '🇦🇷 ☀️ ¡ARGENTINA CAMPEÓN! ☀️ 🇦🇷',
          motif: '⭐⭐⭐ ¡MUCHACHOS, OTRA VEZ CAMPEONES! · ¡VAMOS ARGENTINA! 🏆',
          colors: ['#38bdf8', '#ffffff', '#facc15', '#7dd3fc']
        },
        smt: {
          badge: '❤️🤍 ¡EL SANTO CAMPEÓN! ❤️🤍',
          motif: '🏟️ LA CIUDADELA DE FIESTA · ¡DALE CIRUJA CAMPEÓN! 🔥',
          colors: ['#ef4444', '#ffffff', '#fca5a5', '#f87171']
        },
        miami: {
          badge: '🩷🖤 ¡INTER MIAMI CAMPEÓN! 🩷🖤',
          motif: '🏟️ ¡CAMPEÓN EN MIAMI! ⭐',
          colors: ['#F472B6', '#18181B', '#FBCFE8', '#FFFFFF']
        },
        fav: {
          badge: `⭐ ¡${String(teamName).toUpperCase()} CAMPEÓN! ⭐`,
          motif: '🏆 ¡TU EQUIPO ES CAMPEÓN! ⭐',
          colors: ['#5A9BF6', '#93C5FD', '#FACC15', '#FFFFFF']
        },
        default: {
          badge: '🏆 ¡CAMPEÓN! 🏆',
          motif: '✨ NUEVO CAMPEÓN CORONADO ✨',
          colors: ['#facc15', '#fef08a', '#f59e0b', '#ffffff']
        }
      };
      const cfg = cfgMap[theme] || cfgMap.default;

      ov.classList.remove('theme-boca', 'theme-arg', 'theme-smt', 'theme-miami', 'theme-fav');
      if (theme !== 'default') ov.classList.add('theme-' + theme);

      document.getElementById('champBadge').textContent = cfg.badge;
      document.getElementById('champTeam').textContent = teamName;
      document.getElementById('champTourney').textContent = tourneyTxt;
      document.getElementById('champMotif').textContent = cfg.motif;

      const trophyEl = document.getElementById('champTrophy');
      if (trophyEl) {
        trophyEl.innerHTML = typeof buildTrophyHtml === 'function'
          ? buildTrophyHtml(trophySlug, opts.tournamentName || '')
          : '';
      }

      const crestEl = document.getElementById('champCrest');
      if (crestEl) {
        const safeChampCrest = safeHttpUrl(opts.crestUrl);
        if (safeChampCrest) {
          crestEl.innerHTML = `<img src="${escMd(safeChampCrest)}" alt=""/>`;
          crestEl.classList.remove('empty');
        } else {
          crestEl.innerHTML = '';
          crestEl.classList.add('empty');
        }
      }

      const fxEl = document.getElementById('champFx');
      if (fxEl) {
        let fxHtml = '';
        for (let i = 0; i < 28; i++) {
          const left = 2 + ((i * 37) % 96);
          const delay = ((i % 7) * 0.28).toFixed(2);
          const dur = (3.4 + (i % 5) * 0.45).toFixed(2);
          const sway = ((i % 2 === 0 ? 1 : -1) * (18 + (i % 4) * 10)) + 'px';
          const w = 6 + (i % 3) * 3;
          const h = 10 + (i % 3) * 4;
          const col = cfg.colors[i % cfg.colors.length];
          fxHtml += `<i class="champ-piece" style="left:${left}%;width:${w}px;height:${h}px;background:${col};animation-delay:-${delay}s;--dur:${dur}s;--sway:${sway};"></i>`;
        }
        for (let s = 0; s < 8; s++) {
          const sx = 8 + ((s * 43) % 84);
          const sy = 10 + ((s * 29) % 76);
          const sc = cfg.colors[s % cfg.colors.length];
          const tw = (1.4 + (s % 3) * 0.4).toFixed(1);
          fxHtml += `<span class="champ-star" style="left:${sx}%;top:${sy}%;color:${sc};--tw:${tw}s;">★</span>`;
        }
        fxEl.innerHTML = fxHtml;
      }

      ov.classList.add('show');
      footballVibrate('champion', [120, 60, 120, 60, 260, 80, 320]);
      clearTimeout(championTimer);
      championTimer = setTimeout(closeChampionCelebration, theme !== 'default' ? 20000 : 15000);
    }

    window.testChampionCelebration = function (theme) {
      const presets = {
        boca: {
          theme: 'boca',
          teamId: '5',
          teamName: 'Boca Juniors',
          crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/5.png',
          tournamentName: 'Copa Libertadores',
          trophySlug: 'conmebol.libertadores',
          scoreLine: '2 - 0 Final'
        },
        arg: {
          theme: 'arg',
          teamId: '202',
          teamName: 'Argentina',
          crestUrl: 'https://a.espncdn.com/i/teamlogos/countries/500/arg.png',
          tournamentName: 'Mundial FIFA',
          trophySlug: 'fifa.world',
          scoreLine: '3 - 3 (4-2 Pen.)'
        },
        smt: {
          theme: 'smt',
          teamId: '17814',
          teamName: 'San Martín (T)',
          crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/17814.png',
          tournamentName: 'Primera Nacional',
          trophySlug: 'arg.1',
          scoreLine: '2 - 1 Final'
        },
        default: {
          theme: 'default',
          teamId: '',
          teamName: 'Real Madrid',
          crestUrl: 'https://a.espncdn.com/i/teamlogos/soccer/500/86.png',
          tournamentName: 'Champions League',
          trophySlug: 'uefa.champions',
          scoreLine: '2 - 0 Final'
        }
      };
      showChampionCelebration(presets[theme] || presets.boca);
    };

    function checkLiveGoalAlerts(w) {
      const seen = new Set();
      const allLive = [];
      const allDedupEvents = [];
      const tabsByEventId = new Map();
      FUTBOL_TAB_ORDER.forEach(tab => {
        const hidden = getHiddenSet(tab);
        collectEventsForTab(w, tab).forEach(item => {
          const st = getEventStatus(item.ev);
          if (st && st.state === 'in') {
            if (!hidden.has(item.id)) {
              if (!tabsByEventId.has(item.id)) tabsByEventId.set(item.id, []);
              tabsByEventId.get(item.id).push(tab);
            }
          }
          if (!seen.has(item.id)) {
            seen.add(item.id);
            allDedupEvents.push(item);
            if (st && st.state === 'in') allLive.push(item);
          }
        });
      });

      let goalTabToFocus = null;
      let shouldJumpScreenForGoal = false;
      const goalFiredMatchIds = new Set();
      const browsingTorneosHere = (currentPageIdx === 2 && activeFutbolTab === 'torneos');
      allLive.forEach(item => {
        const comp = item.ev.competitions && item.ev.competitions[0];
        if (!comp || !comp.competitors || comp.competitors.length < 2) return;
        const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
        const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
        const hs = parseInt(getCompScore(home), 10) || 0;
        const as = parseInt(getCompScore(away), 10) || 0;

        if (scoresBootstrapped && knownLiveScores.has(item.id)) {
          const prev = knownLiveScores.get(item.id);
          if (hs > prev.h || as > prev.a) {
            goalFiredMatchIds.add(item.id);
            const hName = (home.team && (home.team.shortDisplayName || home.team.displayName)) || 'Local';
            const aName = (away.team && (away.team.shortDisplayName || away.team.displayName)) || 'Visitante';
            const scoringComp = (hs > prev.h) ? home : away;
            const scoringTeam = (hs > prev.h) ? hName : aName;
            const scId = scoringComp.team ? String(scoringComp.team.id || '') : '';
            const crestUrl = getCompLogo(scoringComp);

            const theme = detectSpecialTeamTheme(scId, scoringTeam);
            const scoringIsFav = configuredFavTeamsNorm.some(fav => teamMatchesFavNorm(scId, normTeamText(scoringTeam), fav));
            const effectiveTheme = theme !== 'default' ? theme : (scoringIsFav ? 'fav' : 'default');
            const details = Array.isArray(comp.details) ? comp.details.filter(dt => dt.scoringPlay) : [];
            const lastGoal = details.length ? details[details.length - 1] : null;
            const scorer = (lastGoal && lastGoal.athletesInvolved && lastGoal.athletesInvolved[0] && lastGoal.athletesInvolved[0].displayName) || scoringTeam;
            const min = (lastGoal && lastGoal.clock && lastGoal.clock.displayValue) || ((getEventStatus(item.ev).shortDetail) || '');

            if (isMatchWatched(item.id, item.ev)) {
              if (favFootballRules.goals) {
                const goalPill = theme === 'boca' ? '💙💛 ¡GOL DE BOCA!'
                  : (theme === 'smt' ? '❤️🤍 ¡GOL DEL SANTO!'
                  : (theme === 'arg' ? '🇦🇷 ¡GOL ARGENTINA!'
                  : (theme === 'miami' ? '🩷🖤 ¡GOL INTER MIAMI!'
                  : (scoringIsFav ? `⭐ ¡GOL DE ${String(scoringTeam).toUpperCase()}!` : '⚽ ¡GOL!'))));
                showSpecialMatchAlert({
                  kind: 'goal',
                  pill: goalPill,
                  teamsTxt: `${hName} ${hs} - ${as} ${aName}`,
                  subTxt: `${item.tag} · ${scorer} ${min}`.trim(),
                  crestUrl: crestUrl
                });
              }
              if (favFootballRules.goalJumpScreen) {
                const matchTabs = tabsByEventId.get(item.id) || [];
                const focusableTabs = matchTabs.filter(t => t !== 'otros');
                shouldJumpScreenForGoal = true;
                if (!browsingTorneosHere) {
                  if (focusableTabs.includes('boca')) goalTabToFocus = 'boca';
                  else if (focusableTabs.includes(activeFutbolTab)) goalTabToFocus = activeFutbolTab;
                  else if (focusableTabs.length > 0) goalTabToFocus = focusableTabs[0];
                }
              }
            } else {
              if (favFootballRules.goals) {
                const goalFlavors = {
                  boca: '🏟️ LA BOMBONERA · ¡DALE BOOO!',
                  smt: '🏟️ LA CIUDADELA · ¡VAMOS CIRUJA!',
                  arg: '🏆 CAMPEONES DEL MUNDO · ¡MUCHACHOS!',
                  miami: '🏟️ CHASE STADIUM · ¡VAMOS MIAMI!'
                };
                const flavor = goalFlavors[theme] || '';
                const subLine = flavor ? `${flavor} · ${scorer} ${min}`.trim() : `${item.tag} · ${scorer} ${min}`.trim();
                showGoalAlert(`${hName} ${hs} - ${as} ${aName}`, subLine, effectiveTheme, crestUrl, scoringTeam);
              }

              if (favFootballRules.goalJumpScreen) {
                const matchTabs = tabsByEventId.get(item.id) || [];
                const focusableTabs = matchTabs.filter(t => t !== 'otros');
                if (focusableTabs.length > 0) {
                  shouldJumpScreenForGoal = true;
                  if (!browsingTorneosHere) {
                    let chosenTab = focusableTabs[0];
                    if (focusableTabs.includes(activeFutbolTab)) chosenTab = activeFutbolTab;
                    else if (focusableTabs.includes('boca')) chosenTab = 'boca';
                    goalTabToFocus = chosenTab;
                  }
                }
              }
            }
          }
        }
        knownLiveScores.set(item.id, { h: hs, a: as });
      });

      // Watched-match kickoff, period starts (2H / ET / PEN), yellow/red cards, final whistle overlay & champion celebration
      let watchedListCleaned = false;
      allDedupEvents.forEach(item => {
        const curState = (getEventStatus(item.ev).state) || 'pre';
        const prevState = knownMatchStates.get(item.id);
        const curPhase = getMatchLivePhase(item.ev);
        const hasPrevPhase = knownWatchedPhases.has(item.id);
        const prevPhase = knownWatchedPhases.get(item.id);
        const wasAutoWatched = (prevState === 'in' && curState === 'post' && !unwatchedAutoMatchIds.has(String(item.id)) && !finalShownIds.has(item.id) && isDefaultWatchedMatch(item.ev));
        const watched = isMatchWatched(item.id, item.ev) || wasAutoWatched;

        if (watched) {
          const comp = item.ev.competitions && item.ev.competitions[0];
          const comps = comp && Array.isArray(comp.competitors) ? comp.competitors : [];
          const home = comps.find(c => c.homeAway === 'home') || comps[0] || {};
          const away = comps.find(c => c.homeAway === 'away') || comps[1] || {};
          const hId = home.team ? String(home.team.id || '') : '';
          const aId = away.team ? String(away.team.id || '') : '';
          const hName = (home.team && (home.team.shortDisplayName || home.team.displayName)) || 'Local';
          const aName = (away.team && (away.team.shortDisplayName || away.team.displayName)) || 'Visitante';
          const hs = parseInt(getCompScore(home), 10) || 0;
          const as = parseInt(getCompScore(away), 10) || 0;

          if (!hasPrevPhase) {
            // Seed silently on first observation (including auto-watched favorites)
            knownWatchedPhases.set(item.id, curPhase);
          } else if (scoresBootstrapped && prevPhase !== curPhase && curState === 'in' && !goalFiredMatchIds.has(item.id)) {
            if (prevPhase === 'pre' && curPhase === '1H') {
              if (favFootballRules.kickoff) {
                showSpecialMatchAlert({
                  kind: 'kickoff',
                  pill: '🏟️ ¡ARRANCÓ!',
                  teamsTxt: `${hName} vs ${aName}`,
                  subTxt: `${item.tag} · Pitazo inicial`,
                  crestUrl: getCompLogo(home)
                });
              }
              seedWatchedSnapshot(item);
            } else if ((prevPhase === 'HT' || prevPhase === '1H') && curPhase === '2H') {
              if (favFootballRules.kickoff) {
                showSpecialMatchAlert({
                  kind: 'kickoff',
                  pill: '⏱️ ¡2° TIEMPO!',
                  teamsTxt: `${hName} ${hs} - ${as} ${aName}`,
                  subTxt: `${item.tag} · Comenzó el segundo tiempo`,
                  crestUrl: getCompLogo(home)
                });
              }
            } else if ((prevPhase === '2H' || prevPhase === 'ET_BREAK') && curPhase === 'ET1') {
              if (favFootballRules.kickoff) {
                showSpecialMatchAlert({
                  kind: 'kickoff',
                  pill: '⏱️ ¡SUPLEMENTARIO!',
                  teamsTxt: `${hName} ${hs} - ${as} ${aName}`,
                  subTxt: `${item.tag} · Inicio 1° tiempo complementario`,
                  crestUrl: getCompLogo(home)
                });
              }
            } else if ((prevPhase === 'ET1' || prevPhase === 'ET_HT') && curPhase === 'ET2') {
              if (favFootballRules.kickoff) {
                showSpecialMatchAlert({
                  kind: 'kickoff',
                  pill: '⏱️ ¡2° SUPLEMENTARIO!',
                  teamsTxt: `${hName} ${hs} - ${as} ${aName}`,
                  subTxt: `${item.tag} · Inicio 2° tiempo complementario`,
                  crestUrl: getCompLogo(home)
                });
              }
            } else if (curPhase === 'PEN' && prevPhase !== 'PEN') {
              if (favFootballRules.kickoff) {
                showSpecialMatchAlert({
                  kind: 'kickoff',
                  pill: '🎯 ¡PENALES!',
                  teamsTxt: `${hName} ${hs} - ${as} ${aName}`,
                  subTxt: `${item.tag} · Definición por penales`,
                  crestUrl: getCompLogo(home)
                });
              }
            }
          }

          if (curState === 'in' && comp) {
            const cards = extractCardEvents(comp, hId, aId, hName, aName);
            if (!knownWatchedCardKeys.has(item.id)) {
              knownWatchedCardKeys.set(item.id, new Set(cards.map(c => c.key)));
            } else if (scoresBootstrapped) {
              const seenCards = knownWatchedCardKeys.get(item.id);
              const newCards = [];
              cards.forEach(c => {
                if (!seenCards.has(c.key)) {
                  seenCards.add(c.key);
                  newCards.push(c);
                }
              });
              const allowedCards = newCards.filter(c => c.isRed ? favFootballRules.redCards : favFootballRules.yellowCards);
              if (allowedCards.length > 0 && !goalFiredMatchIds.has(item.id)) {
                const pick = allowedCards.find(c => c.isRed) || allowedCards[0];
                showSpecialMatchAlert({
                  kind: pick.isRed ? 'red' : 'yellow',
                  pill: pick.isRed ? '🟥 ¡ROJA!' : '🟨 AMARILLA',
                  teamsTxt: `${hName} ${hs} - ${as} ${aName}`,
                  subTxt: [pick.player || pick.teamName, pick.clock, pick.teamName].filter(Boolean).join(' · '),
                  crestUrl: pick.crestUrl
                });
              }
            }
          }

          if (scoresBootstrapped && prevState === 'in' && curState === 'post' && !finalShownIds.has(item.id)) {
            const isTitleFinal = isTitleFinalEvent(item.ev, item.tag);
            finalShownIds.add(item.id);
            if (!isTitleFinal) {
              celebratedChampIds.add(item.id);
              if (favFootballRules.finalOverlay) {
                enqueueMatchFinalOverlay(item);
              }
            }
            watchedMatchIds.delete(String(item.id));
            knownWatchedCardKeys.delete(item.id);
            knownWatchedPhases.delete(item.id);
            watchedListCleaned = true;
          }
        }
        if (curState !== 'post') knownWatchedPhases.set(item.id, curPhase);

        if (favFootballRules.championOverlay && scoresBootstrapped && prevState === 'in' && curState === 'post' && !celebratedChampIds.has(item.id) && isTitleFinalEvent(item.ev, item.tag)) {
          const comp = item.ev.competitions && item.ev.competitions[0];
          const comps = comp && Array.isArray(comp.competitors) ? comp.competitors : [];
          if (comps.length >= 2) {
            const home = comps.find(c => c.homeAway === 'home') || comps[0];
            const away = comps.find(c => c.homeAway === 'away') || comps[1];
            let winner = comps.find(c => c.winner === true) || null;
            const hs = parseInt(getCompScore(home), 10) || 0;
            const as = parseInt(getCompScore(away), 10) || 0;
            const hPen = home.shootoutScore !== undefined ? parseInt(home.shootoutScore, 10) : NaN;
            const aPen = away.shootoutScore !== undefined ? parseInt(away.shootoutScore, 10) : NaN;
            if (!winner) {
              if (!isNaN(hPen) && !isNaN(aPen) && hPen !== aPen) winner = hPen > aPen ? home : away;
              else if (hs !== as) winner = hs > as ? home : away;
            }
            if (winner) {
              celebratedChampIds.add(item.id);
              try {
                localStorage.setItem(CHAMP_CELEBRATED_KEY, JSON.stringify(Array.from(celebratedChampIds).slice(-60)));
              } catch (e) {}
              const wTeam = winner.team || {};
              const wName = wTeam.shortDisplayName || wTeam.displayName || 'Campeón';
              const wId = String(wTeam.id || '');
              const penTxt = (!isNaN(hPen) && !isNaN(aPen)) ? ` (${hPen}-${aPen} pen.)` : '';
              const hAbbr = (home.team && (home.team.abbreviation || home.team.shortDisplayName)) || '';
              const aAbbr = (away.team && (away.team.abbreviation || away.team.shortDisplayName)) || '';
              const tName = (item.ev.league && (item.ev.league.shortName || item.ev.league.name)) || item.tag || 'Final';
              showChampionCelebration({
                teamName: wName,
                teamId: wId,
                crestUrl: getCompLogo(winner),
                tournamentName: tName,
                trophySlug: getTrophySlugForEvent(item.ev, item.tag),
                scoreLine: `${hAbbr} ${hs} - ${as} ${aAbbr}${penTxt}`.trim()
              });
            }
          }
        }
        knownMatchStates.set(item.id, curState);
      });
      if (watchedListCleaned) {
        saveWatchedMatches();
        syncMdWatchBtnUI();
      }
      scoresBootstrapped = true;

      if (shouldJumpScreenForGoal) {
        triggerGoalScreenJump();
      }

      if (goalTabToFocus && !browsingTorneosHere) {
        if (goalTabToFocus !== activeFutbolTab) {
          selectFutbolTab(goalTabToFocus, false);
          if (autoRotateOn) syncAutoRotateUI();
          return true;
        }
        if (autoRotateOn) syncAutoRotateUI();
      }
      return false;
    }

    const COMP_TAG_CLASSES = {
      'LPF': 'lpf', 'COPA ARG.': 'copa', 'TROFEO CAMP.': 'rec', 'SUPERCOPA': 'rec', 'SUPERCOPA INT.': 'rec',
      'COPA LPF': 'copa', 'MUNDIAL CL.': 'lib', 'LIBERTADORES': 'lib', 'SUDAMERICANA': 'sud', 'RECOPA': 'rec', 'BRASILEIRÃO': 'bra',
      'PRIMERA NAC.': 'smt', 'SAN MARTÍN': 'smt',
      'FA CUP': 'facup', 'COPA REY': 'coparey', 'COPPA ITA': 'coppaita', 'MLS': 'mls', 'PORTUGAL': 'por', 'SAUDÍ': 'ksa',
      'CHAMPIONS': 'ucl', 'EUROPA LG': 'uel', 'PREMIER': 'epl', 'LALIGA': 'esp',
      'SERIE A': 'ita', 'BUNDESLIGA': 'ger',
      'MUNDIAL': 'sel', 'COPA AMÉRICA': 'sel', 'ELIM. SUD.': 'sel', 'ELIM. UEFA': 'sel',
      'NATIONS': 'sel', 'EUROCOPA': 'sel', 'AMISTOSO': 'sel', 'BOCA': 'lib'
    };

    const AUTO_LEAGUE_TAG_MAP = {
      'arg.1': 'LPF',
      'arg.copa': 'COPA ARG.',
      'arg.trofeo_de_la_campeones': 'TROFEO CAMP.',
      'arg.supercopa': 'SUPERCOPA',
      'arg.supercopa.internacional': 'SUPERCOPA INT.',
      'arg.copa_lpf': 'COPA LPF',
      'conmebol.libertadores': 'LIBERTADORES',
      'conmebol.sudamericana': 'SUDAMERICANA',
      'conmebol.recopa': 'RECOPA',
      'fifa.cwc': 'MUNDIAL CL.',
      'usa.1': 'MLS',
      'concacaf.champions': 'CONCACAF',
      'concacaf.leagues.cup': 'LEAGUES CUP',
      'club.friendly': 'AMISTOSO',
      'fifa.friendly': 'AMISTOSO'
    };

    function isArg1TeamMatch(ev, arg1Set) {
      if (!arg1Set || !arg1Set.size) return false;
      const comp = ev && ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors)) return false;
      return comp.competitors.some(c => c && c.team && arg1Set.has(String(c.team.id || '')));
    }

    function isStaleCupArchiveMatch(ev) {
      const st = getEventStatus(ev);
      if (st.state !== 'post' || !ev || !ev.date) return false;
      const ts = new Date(ev.date).getTime();
      if (isNaN(ts)) return false;
      return (Date.now() - ts) > (45 * 86400000);
    }

    function deriveAutoLeagueTag(ev) {
      const lg = ev && ev.league ? ev.league : null;
      const slug = lg && lg.slug ? String(lg.slug).toLowerCase() : '';
      if (slug && AUTO_LEAGUE_TAG_MAP[slug]) return AUTO_LEAGUE_TAG_MAP[slug];
      if (slug.includes('trofeo')) return 'TROFEO CAMP.';
      if (slug.includes('supercopa') && slug.includes('int')) return 'SUPERCOPA INT.';
      if (slug.includes('supercopa')) return 'SUPERCOPA';
      if (slug.includes('friendly') || slug.includes('amist')) return 'AMISTOSO';
      let raw = (lg && (lg.abbreviation || lg.name)) || 'COPA ARG.';
      raw = String(raw).replace(/^Argentine\s+/i, '').trim().toUpperCase();
      return raw.length > 14 ? raw.slice(0, 14).trim() : raw;
    }

    function getEventStatus(ev) {
      if (ev && ev.status && ev.status.type) return ev.status.type;
      const comp = ev && ev.competitions && ev.competitions[0];
      if (comp && comp.status && comp.status.type) return comp.status.type;
      return {};
    }

    function getCompScore(c) {
      if (!c || c.score === undefined || c.score === null) return '0';
      if (typeof c.score === 'object') return c.score.displayValue || String(c.score.value || '0');
      return String(c.score);
    }

    function getCompLogo(c) {
      if (!c || !c.team) return '';
      if (c.team.logo) return c.team.logo;
      if (Array.isArray(c.team.logos) && c.team.logos.length > 0) return c.team.logos[0].href || '';
      return '';
    }

    function isBocaMatch(ev) {
      const comp = ev && ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors)) return false;
      return comp.competitors.some(c => {
        const id = c && c.team && String(c.team.id || '');
        const nm = ((c && c.team && (c.team.displayName || c.team.shortDisplayName)) || '').toLowerCase();
        return id === '5' || nm.includes('boca');
      });
    }

    function isSanMartinTucMatch(ev) {
      const comp = ev && ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors)) return false;
      return comp.competitors.some(c => {
        const id = c && c.team && String(c.team.id || '');
        const nm = ((c && c.team && (c.team.displayName || c.team.shortDisplayName)) || '').toLowerCase();
        return id === '17814' || /san mart[ií]n.*tucum|san mart[ií]n\s*\(t\)/i.test(nm);
      });
    }

    function isArgentinaMatch(ev) {
      const comp = ev && ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors)) return false;
      return comp.competitors.some(c => {
        const id = c && c.team && String(c.team.id || '');
        const nm = ((c && c.team && (c.team.displayName || c.team.shortDisplayName)) || '').trim().toLowerCase();
        return id === '202' || nm === 'argentina';
      });
    }

    const FAV_TEAMS_KEY = 'pcmon_fav_teams';
    const DEFAULT_FAV_TEAMS = ['Boca Juniors', 'San Martín de Tucumán', 'Argentina'];
    let lastPrefsSleepSec = -1;

    function normTeamText(s) {
      return String(s || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim();
    }

    function loadConfiguredFavTeams() {
      try {
        const raw = localStorage.getItem(FAV_TEAMS_KEY);
        if (raw) {
          const parsed = JSON.parse(raw);
          if (Array.isArray(parsed) && parsed.length) return parsed;
        }
      } catch (e) {}
      return DEFAULT_FAV_TEAMS.slice();
    }

    let configuredFavTeams = loadConfiguredFavTeams();
    let configuredFavTeamsNorm = configuredFavTeams.map(normTeamText).filter(Boolean);

    function applyServerPrefs(prefs) {
      if (!prefs || typeof prefs !== 'object') return;
      if (typeof prefs.disconnectSleepSeconds === 'number' && prefs.disconnectSleepSeconds !== lastPrefsSleepSec) {
        lastPrefsSleepSec = prefs.disconnectSleepSeconds;
        if (window.PCMonitorNative && typeof window.PCMonitorNative.setDisconnectSleepSeconds === 'function') {
          try { window.PCMonitorNative.setDisconnectSleepSeconds(prefs.disconnectSleepSeconds); } catch (e) {}
        }
      }
      if (Array.isArray(prefs.favoriteTeams)) {
        const clean = prefs.favoriteTeams.map(t => String(t || '').trim()).filter(Boolean);
        const oldSig = configuredFavTeams.join('|');
        const newSig = clean.join('|');
        if (newSig !== oldSig) {
          configuredFavTeams = clean;
          configuredFavTeamsNorm = clean.map(normTeamText).filter(Boolean);
          try { localStorage.setItem(FAV_TEAMS_KEY, JSON.stringify(clean)); } catch (e) {}
          if (typeof lastWidgetsData !== 'undefined' && lastWidgetsData && typeof renderFutbolSection === 'function') {
            renderFutbolSection(lastWidgetsData);
          }
        }
      }
      if (Array.isArray(prefs.customButtons) && typeof applyCustomButtons === 'function') {
        applyCustomButtons(prefs.customButtons);
      }
      if (Array.isArray(prefs.alertTeams)) {
        const cleanAlert = prefs.alertTeams.map(t => String(t || '').trim()).filter(Boolean);
        if (cleanAlert.join('|') !== alertTeamsList.join('|')) {
          alertTeamsList = cleanAlert;
          try { localStorage.setItem(ALERT_TEAMS_KEY, JSON.stringify(cleanAlert)); } catch (e) {}
          if (typeof lastWidgetsData !== 'undefined' && lastWidgetsData && typeof renderFutbolSection === 'function') {
            renderFutbolSection(lastWidgetsData);
          }
        }
      }
      if (prefs.favFootballRules && typeof prefs.favFootballRules === 'object') {
        const prevAutoAlerts = favFootballRules.autoAlerts;
        let rulesChanged = false;
        Object.keys(DEFAULT_FAV_RULES).forEach(k => {
          if (typeof prefs.favFootballRules[k] === 'boolean' && favFootballRules[k] !== prefs.favFootballRules[k]) {
            favFootballRules[k] = prefs.favFootballRules[k];
            rulesChanged = true;
          }
        });
        if (rulesChanged) saveFavFootballRules();
        autoStadiumFavoritesOn = !!favFootballRules.autoStadium;
        if (favFootballRules.autoAlerts !== prevAutoAlerts && typeof lastWidgetsData !== 'undefined' && lastWidgetsData && typeof renderFutbolSection === 'function') {
          renderFutbolSection(lastWidgetsData);
        }
      } else if (typeof prefs.autoStadiumFavorites === 'boolean') {
        autoStadiumFavoritesOn = prefs.autoStadiumFavorites;
        if (favFootballRules.autoStadium !== prefs.autoStadiumFavorites) {
          favFootballRules.autoStadium = prefs.autoStadiumFavorites;
          saveFavFootballRules();
        }
      }
      if (prefs.hwAlerts && typeof prefs.hwAlerts === 'object') hwAlertCfg = prefs.hwAlerts;
      if (!prefs.weatherAuto && prefs.weatherCity) {
        try {
          const raw = localStorage.getItem(GEO_CACHE_KEY);
          const cur = raw ? JSON.parse(raw) : null;
          const manualLat = (prefs.weatherLat !== undefined && prefs.weatherLat !== null && String(prefs.weatherLat).trim() !== '') ? String(prefs.weatherLat).trim() : '';
          const manualLon = (prefs.weatherLon !== undefined && prefs.weatherLon !== null && String(prefs.weatherLon).trim() !== '') ? String(prefs.weatherLon).trim() : '';
          const nextLat = manualLat || (cur && cur.lat) || '-26.816';
          const nextLon = manualLon || (cur && cur.lon) || '-65.2154';
          if (!cur || cur.city !== prefs.weatherCity || (manualLat && String(cur.lat) !== manualLat) || (manualLon && String(cur.lon) !== manualLon)) {
            localStorage.setItem(GEO_CACHE_KEY, JSON.stringify({
              city: prefs.weatherCity,
              lat: nextLat,
              lon: nextLon,
              ts: Date.now()
            }));
          }
        } catch (e) {}
      }
    }

    // ---- Auto-activate Stadium Mode for favorite live matches ----
    let autoStadiumFavoritesOn = false;
    let hwAlertCfg = null;
    const autoStadiumTriggeredIds = new Set();
    function checkAutoStadiumFavorites(w) {
      if (!(autoStadiumFavoritesOn || favFootballRules.autoStadium) || !w || typeof openStadiumById !== 'function') return;
      if (typeof stadiumMatchId !== 'undefined' && stadiumMatchId) return;
      FUTBOL_TAB_ORDER.forEach(tab => {
        if (stadiumMatchId) return;
        collectEventsForTab(w, tab).forEach(item => {
          if (stadiumMatchId) return;
          const st = getEventStatus(item.ev);
          if (!st || st.state !== 'in') return;
          if (autoStadiumTriggeredIds.has(item.id)) return;
          if (!isConfiguredFavMatch(item.ev)) return;
          autoStadiumTriggeredIds.add(item.id);
          showToast('Modo Estadio automático activado');
          openStadiumById(item.id);
        });
      });
    }

    function isConfiguredFavMatch(ev) {
      if (!configuredFavTeamsNorm.length) return false;
      const comp = ev && ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors)) return false;
      return comp.competitors.some(c => {
        const id = c && c.team && String(c.team.id || '');
        const nm = normTeamText((c && c.team && (c.team.displayName || c.team.shortDisplayName)) || '');
        return configuredFavTeamsNorm.some(fav => teamMatchesFavNorm(id, nm, fav));
      });
    }

    function isFavClubMatch(ev) {
      return isConfiguredFavMatch(ev);
    }

    function isCanceledOrInvalidMatch(ev) {
      const st = getEventStatus(ev);
      const txt = ((st.name || '') + ' ' + (st.shortDetail || '') + ' ' + (st.description || '')).toLowerCase();
      if (/cancel|postpon|abandon|suspend/.test(txt)) return true;
      if (st.state === 'post' && ev && ev.date) {
        const ts = new Date(ev.date).getTime();
        if (!isNaN(ts) && (ts - Date.now()) > 86400000) return true;
      }
      return false;
    }

    const MARQUEE_OTHER_TEAMS_RE = /inter miami|al[- ]nassr|al[- ]hilal|al[- ]ittihad|flamengo|palmeiras|botafogo|são paulo|sao paulo|corinthians|atletico mineiro|atlético mineiro|fluminense|cruzeiro|benfica|porto|sporting|arsenal|liverpool|manchester|chelsea|tottenham|real madrid|barcelona|atlético madrid|atletico madrid|inter milan|ac milan|milan|juventus|napoli|roma|américa|america|chivas|tigres|monterrey/i;

    function scoreInterestingMatch(item) {
      const ev = item.ev;
      const comp = ev.competitions && ev.competitions[0];
      if (!comp || !Array.isArray(comp.competitors) || comp.competitors.length < 2) return 0;
      const st = getEventStatus(ev);
      const state = st.state || '';
      const nowMs = Date.now();
      const evMs = new Date(ev.date).getTime() || nowMs;
      const diffHours = (evMs - nowMs) / 3600000;

      let pts = 0;
      if (state === 'in') pts += 60;
      else if (state === 'pre') {
        if (diffHours >= -0.5 && diffHours <= 6) pts += 42;
        else if (diffHours <= 24) pts += 34;
        else if (diffHours <= 72) pts += 26;
        else if (diffHours <= 168) pts += 18;
        else pts += 10;
      } else if (state === 'post') {
        if (diffHours >= -18) pts += 8;
        else if (diffHours >= -48) pts += 2;
        else pts -= 12;
      }

      const h = comp.competitors[0];
      const a = comp.competitors[1];
      const hs = parseInt(getCompScore(h), 10) || 0;
      const as = parseInt(getCompScore(a), 10) || 0;
      const totalGoals = hs + as;
      if (state === 'in') {
        if (totalGoals >= 4) pts += 25;
        else if (totalGoals >= 3) pts += 16;
        if (Math.abs(hs - as) <= 1) pts += 25;
      } else if (state === 'post') {
        if (totalGoals >= 4) pts += 10;
        else if (totalGoals >= 3) pts += 6;
      }

      const hName = ((h.team && h.team.displayName) || '');
      const aName = ((a.team && a.team.displayName) || '');
      const names = hName + ' ' + aName;
      const hMarquee = MARQUEE_OTHER_TEAMS_RE.test(hName);
      const aMarquee = MARQUEE_OTHER_TEAMS_RE.test(aName);
      if (hMarquee || aMarquee) pts += 40;
      if (hMarquee && aMarquee) pts += 35;
      if (/inter miami|benfica|palmeiras|flamengo|botafogo|al[- ]nassr/i.test(names)) pts += 15;

      const sSlug = String((ev.season && ev.season.slug) || '').toLowerCase();
      if (/final|semi|quarter|cuartos/.test(sSlug)) pts += 35;
      if (Array.isArray(comp.details) && comp.details.some(d => d && (d.redCard || /red/i.test((d.type && d.type.text) || '')))) pts += 15;
      if (item.tag === 'FA CUP' || item.tag === 'COPA REY' || item.tag === 'COPPA ITA') pts += 12;

      return pts;
    }

    function collectEventsForTab(w, tab) {
      const lists = w && w.futbolLists ? w.futbolLists : null;
      const arg1Set = new Set(Array.isArray(w && w.arg1TeamIds) ? w.arg1TeamIds.map(String) : []);
      const seenIds = new Set();
      const out = [];

      const pushGroup = (groups, filterFn) => {
        if (!Array.isArray(groups)) return;
        groups.forEach(group => {
          if (group && group.data && Array.isArray(group.data.events)) {
            const needArg1 = !!(group.arg1Only && (tab === 'arg' || tab === 'boca'));
            group.data.events.forEach(ev => {
              if (needArg1 && !isArg1TeamMatch(ev, arg1Set) && !(tab === 'boca' && isConfiguredFavMatch(ev))) return;
              if (filterFn && !filterFn(ev)) return;
              if (isCanceledOrInvalidMatch(ev)) return;
              if ((tab === 'arg' || tab === 'boca') && group.tag !== 'LPF' && group.tag !== 'BOCA' && group.tag !== 'SAN MARTÍN' && group.tag !== 'FAV' && isStaleCupArchiveMatch(ev)) return;
              const id = String(ev.id || (ev.date + '_' + (ev.name || '')));
              if (seenIds.has(id)) return;
              seenIds.add(id);
              let tag = group.tag;
              if (tag === 'AUTO' || tag === 'FAV') {
                tag = deriveAutoLeagueTag(ev);
              } else if ((tag === 'BOCA' || tag === 'SAN MARTÍN') && ev.league && ev.league.abbreviation) {
                tag = ev.league.slug === 'arg.2' ? 'PRIMERA NAC.' : ev.league.abbreviation.toUpperCase();
              }
              out.push({ id: id, tag: tag, cls: COMP_TAG_CLASSES[tag] || 'lpf', ev: ev });
            });
          }
        });
      };

      if (lists) {
        if (tab === 'boca') {
          // Pull all user-configured "LOS MÁS GRANDES" teams across every available league
          pushGroup(lists.arg, isConfiguredFavMatch);
          pushGroup(lists.boca, isConfiguredFavMatch);
          pushGroup(lists.selecciones, isConfiguredFavMatch);
          pushGroup(lists.europa, isConfiguredFavMatch);
          pushGroup(lists.otros, isConfiguredFavMatch);
        } else if (tab === 'otros') {
          // Exclude any event already displayed on primary tabs
          const primaryIds = new Set();
          ['arg', 'boca', 'selecciones', 'europa'].forEach(pt => {
            collectEventsForTab(w, pt).forEach(x => primaryIds.add(x.id));
          });
          pushGroup(lists.otros, ev => !primaryIds.has(String(ev.id || (ev.date + '_' + (ev.name || '')))));
          out.forEach(item => { item.interestScore = scoreInterestingMatch(item); });
        } else {
          pushGroup(lists[tab], null);
        }
      }
      return out;
    }

    // ==================== TORNEOS CENTER (FULL-WIDTH STANDINGS, FIXTURE, LEADERS) ====================
    const TORNEOS_CATALOG = [
      // 1. Torneos Argentinos
      { slug: 'arg.1',                 tag: 'LPF',          cls: 'lpf',     name: 'Liga Profesional',       region: 'Torneos Argentinos',    sub: 'Anual · Zonas · Llaves',     accent: '#38bdf8' },
      { slug: 'arg.copa',              tag: 'COPA ARG.',    cls: 'copa',    name: 'Copa Argentina',         region: 'Torneos Argentinos',    sub: 'Llaves y Final',             accent: '#34d399' },
      // 2. CONMEBOL
      { slug: 'conmebol.libertadores', tag: 'LIBERTADORES', cls: 'lib',     name: 'Copa Libertadores',      region: 'CONMEBOL',              sub: 'Grupos · Llaves · Goles',    accent: '#fbbf24' },
      { slug: 'conmebol.sudamericana', tag: 'SUDAMERICANA', cls: 'sud',     name: 'Copa Sudamericana',      region: 'CONMEBOL',              sub: 'Grupos · Llaves · Goles',    accent: '#c084fc' },
      { slug: 'bra.1',                 tag: 'BRASILEIRÃO',  cls: 'bra',     name: 'Brasileirão',            region: 'CONMEBOL · Brasil',     sub: 'Posiciones · Goleadores',    accent: '#4ade80' },
      // 3. Selecciones
      { slug: 'fifa.world',            tag: 'MUNDIAL',      cls: 'mundial', name: 'Mundial 2026',           region: 'Selecciones',           sub: 'Grupos · Llaves · Final',    accent: '#fde047' },
      { slug: 'conmebol.america',      tag: 'COPA AMÉRICA', cls: 'america', name: 'Copa América',           region: 'Selecciones',           sub: 'Grupos · Llaves · Final',    accent: '#7dd3fc' },
      { slug: 'uefa.euro',             tag: 'EUROCOPA',     cls: 'euro',    name: 'Eurocopa',               region: 'Selecciones',           sub: 'Grupos · Llaves · Final',    accent: '#93c5fd' },
      { slug: 'global.finalissima',    tag: 'FINALISSIMA',  cls: 'fin',     name: 'Finalissima',            region: 'Selecciones',           sub: 'Argentina vs España',        accent: '#f9a8d4' },
      { slug: 'fifa.worldq.conmebol',  tag: 'ELIM. SUD.',   cls: 'sel',     name: 'Eliminatorias CONMEBOL', region: 'Selecciones',           sub: 'Tabla · Argentina · Goles',  accent: '#6ee7b7' },
      // 4. Torneos Europeos
      { slug: 'uefa.champions',        tag: 'CHAMPIONS',    cls: 'ucl',     name: 'Champions League',       region: 'Torneos Europeos',      sub: 'Tabla 36 · Goleadores',      accent: '#60a5fa' },
      { slug: 'uefa.europa',           tag: 'EUROPA LG',    cls: 'uel',     name: 'Europa League',          region: 'Torneos Europeos',      sub: 'Tabla · Llaves · Goles',     accent: '#fb923c' },
      // 5. Ligas Europeas
      { slug: 'eng.1',                 tag: 'PREMIER',      cls: 'epl',     name: 'Premier League',         region: 'Ligas Europeas · ING',  sub: 'Posiciones · Goleadores',    accent: '#d8b4fe' },
      { slug: 'esp.1',                 tag: 'LALIGA',       cls: 'esp',     name: 'LaLiga EA Sports',       region: 'Ligas Europeas · ESP',  sub: 'Posiciones · Goleadores',    accent: '#fca5a5' },
      { slug: 'ita.1',                 tag: 'SERIE A',      cls: 'ita',     name: 'Serie A',                region: 'Ligas Europeas · ITA',  sub: 'Posiciones · Goleadores',    accent: '#7dd3fc' },
      { slug: 'ger.1',                 tag: 'BUNDESLIGA',   cls: 'ger',     name: 'Bundesliga',             region: 'Ligas Europeas · ALE',  sub: 'Posiciones · Goleadores',    accent: '#fde047' }
    ];

    const leagueDataCache = {};
    let selectedLeagueSlug = null;
    let selectedLeagueSub = 'standings';
    let selectedLeagueGroupIdx = 0;
    let selectedFixtureView = 'bracket';

    function renderTorneosView() {
      const tv = document.getElementById('torneosView');
      if (!tv) return;
      if (!selectedLeagueSlug) {
        renderTorneosCatalog();
      } else {
        renderLeagueDetail();
      }
    }

    function renderTorneosCatalog() {
      const tv = document.getElementById('torneosView');
      if (!tv) return;
      tv.innerHTML = `<div class="torneos-grid">${TORNEOS_CATALOG.map(t => `
        <button class="torneo-card" style="--tc:${safeCssColor(t.accent)};" onclick="openTorneo('${escMd(t.slug)}')">
          <span class="torneo-region">${escMd(t.region)}</span>
          <span class="torneo-name">${escMd(t.name)}</span>
          <span class="torneo-sub">${escMd(t.sub)}</span>
        </button>`).join('')}</div>`;
    }

    function getEffectiveStandingsGroups(data) {
      const base = (data && data.standings && Array.isArray(data.standings.children)) ? data.standings.children : [];
      if (!data || data.slug !== 'arg.1') return base;
      const renamed = base.map((g, i) => ({
        ...g,
        name: (g && g.name) ? g.name.replace(/^Group\s+/i, 'Zona ') : ('Zona ' + (i + 1))
      }));
      const annual = buildAnnualStandingsGroup(data);
      return annual ? [annual, ...renamed] : renamed;
    }

    const LEAGUE_CACHE_LIVE_TTL_MS = 2 * 60 * 1000;
    const LEAGUE_CACHE_IDLE_TTL_MS = 10 * 60 * 1000;
    const LEAGUE_CACHE_FAIL_TTL_MS = 10 * 1000;

    function leagueHasLiveMatch(data) {
      const boards = data && Array.isArray(data.scoreboards) ? data.scoreboards : [];
      for (let i = 0; i < boards.length; i++) {
        const evs = boards[i] && Array.isArray(boards[i].events) ? boards[i].events : [];
        if (evs.some(ev => ev && getEventStatus(ev).state === 'in')) return true;
      }
      return false;
    }

    function isLeagueCacheFresh(entry) {
      if (!entry || !entry.data || typeof entry.ts !== 'number') return false;
      const age = Date.now() - entry.ts;
      if (!entry.data.ok) return age < LEAGUE_CACHE_FAIL_TTL_MS;
      const ttl = leagueHasLiveMatch(entry.data) ? LEAGUE_CACHE_LIVE_TTL_MS : LEAGUE_CACHE_IDLE_TTL_MS;
      return age < ttl;
    }

    async function openTorneo(slug) {
      selectedLeagueSlug = slug;
      selectedLeagueGroupIdx = 0;
      selectedLeagueSub = 'standings';
      selectedFixtureView = 'bracket';

      const cached = leagueDataCache[slug];
      if (cached && cached.data && !cached.data.ok && !isLeagueCacheFresh(cached)) {
        delete leagueDataCache[slug];
      }
      const activeCached = leagueDataCache[slug];
      if (activeCached && activeCached.data && activeCached.data.ok) {
        const groups = getEffectiveStandingsGroups(activeCached.data);
        if (!groups.length) selectedLeagueSub = 'fixture';
      }
      renderLeagueDetail();

      if (isLeagueCacheFresh(activeCached)) return;

      try {
        let data = null;
        if (IS_NATIVE_APK && pcOfflineMode) {
          data = await fetchStandaloneLeague(slug);
        } else {
          try {
            const res = await apiFetch('/api/league?slug=' + encodeURIComponent(slug), { cache: 'no-store' });
            data = await res.json();
          } catch (err) {
            if (IS_NATIVE_APK) data = await fetchStandaloneLeague(slug);
            else throw err;
          }
        }
        if (data && data.ok) {
          leagueDataCache[slug] = { ts: Date.now(), data: data };
          if (selectedLeagueSlug === slug) {
            const groups = getEffectiveStandingsGroups(data);
            if (!groups.length) selectedLeagueSub = 'fixture';
          }
        } else if (!activeCached || !activeCached.data || !activeCached.data.ok) {
          leagueDataCache[slug] = { ts: Date.now(), data: { ok: false } };
        }
      } catch (e) {
        if (!activeCached || !activeCached.data || !activeCached.data.ok) {
          leagueDataCache[slug] = { ts: Date.now(), data: { ok: false } };
        }
      }
      if (selectedLeagueSlug === slug && activeFutbolTab === 'torneos') {
        renderLeagueDetail();
      }
    }

    function closeTorneo() {
      selectedLeagueSlug = null;
      renderTorneosCatalog();
    }

    function selectLeagueSubTab(sub) {
      selectedLeagueSub = sub;
      renderLeagueDetail();
    }

    function selectLeagueGroup(idx) {
      selectedLeagueGroupIdx = idx;
      renderLeagueDetail();
    }

    function setFixtureView(view) {
      selectedFixtureView = view;
      renderLeagueDetail();
    }

    function getStatVal(statsArr, abbr, fallback) {
      if (!Array.isArray(statsArr)) return fallback !== undefined ? fallback : '0';
      const found = statsArr.find(s => s && s.abbreviation === abbr);
      return found && found.displayValue !== undefined ? found.displayValue : (fallback !== undefined ? fallback : '0');
    }

    function getStatNum(statsArr, abbr) {
      if (!Array.isArray(statsArr)) return 0;
      const found = statsArr.find(s => s && s.abbreviation === abbr);
      if (!found) return 0;
      if (typeof found.value === 'number' && isFinite(found.value)) return found.value;
      const n = parseFloat(found.displayValue);
      return isNaN(n) ? 0 : n;
    }

    function buildAnnualStandingsGroup(data) {
      const clausuraGroups = (data && data.standings && Array.isArray(data.standings.children)) ? data.standings.children : [];
      const aperturaGroups = (data && data.standingsApertura && Array.isArray(data.standingsApertura.children)) ? data.standingsApertura.children : [];
      if (!clausuraGroups.length && !aperturaGroups.length) return null;

      const byTeam = new Map();
      const ingest = (groups) => {
        groups.forEach(g => {
          const entries = (g && g.standings && Array.isArray(g.standings.entries)) ? g.standings.entries : [];
          entries.forEach(e => {
            const tm = e && e.team;
            if (!tm) return;
            const key = String(tm.id || tm.displayName || '');
            if (!key) return;
            let rec = byTeam.get(key);
            if (!rec) {
              rec = { team: tm, note: null, gp: 0, w: 0, d: 0, l: 0, f: 0, a: 0, gd: 0, p: 0 };
              byTeam.set(key, rec);
            }
            if (e.note && !rec.note) rec.note = e.note;
            rec.gp += getStatNum(e.stats, 'GP');
            rec.w  += getStatNum(e.stats, 'W');
            rec.d  += getStatNum(e.stats, 'D');
            rec.l  += getStatNum(e.stats, 'L');
            rec.f  += getStatNum(e.stats, 'F');
            rec.a  += getStatNum(e.stats, 'A');
            rec.gd += getStatNum(e.stats, 'GD');
            rec.p  += getStatNum(e.stats, 'P');
          });
        });
      };
      ingest(aperturaGroups);
      ingest(clausuraGroups);
      if (!byTeam.size) return null;

      const list = Array.from(byTeam.values()).sort((x, y) => {
        if (y.p !== x.p) return y.p - x.p;
        if (y.gd !== x.gd) return y.gd - x.gd;
        if (y.f !== x.f) return y.f - x.f;
        return String(x.team.displayName || '').localeCompare(String(y.team.displayName || ''));
      });

      const entries = list.map((rec, idx) => ({
        team: rec.team,
        note: null,
        stats: [
          { abbreviation: 'R',  displayValue: String(idx + 1) },
          { abbreviation: 'GP', displayValue: String(rec.gp) },
          { abbreviation: 'W',  displayValue: String(rec.w) },
          { abbreviation: 'D',  displayValue: String(rec.d) },
          { abbreviation: 'L',  displayValue: String(rec.l) },
          { abbreviation: 'F',  displayValue: String(rec.f) },
          { abbreviation: 'A',  displayValue: String(rec.a) },
          { abbreviation: 'GD', displayValue: String(rec.gd > 0 ? '+' + rec.gd : rec.gd) },
          { abbreviation: 'P',  displayValue: String(rec.p) }
        ]
      }));

      return { name: 'Tabla Anual', standings: { entries } };
    }

    function renderStandingsHtml(data, groupIdx) {
      const groups = getEffectiveStandingsGroups(data);
      if (!groups.length) {
        return '<div style="text-align:center; color:var(--muted); padding:26px; font-size:12.5px;">Esta competición se disputa por eliminación directa (no tiene tabla de posiciones). Revisá la solapa <strong>Fixture</strong>.</div>';
      }
      const idx = Math.min(groupIdx, groups.length - 1);
      const grp = groups[idx];
      const entries = (grp && grp.standings && Array.isArray(grp.standings.entries)) ? grp.standings.entries : [];
      if (!entries.length) {
        return '<div style="text-align:center; color:var(--muted); padding:24px; font-size:12.5px;">Sin tabla cargada aún.</div>';
      }

      const legendMap = new Map();
      const rowsHtml = entries.map((e, i) => {
        const tm = e.team || {};
        const tmId = String(tm.id || '');
        const isFav = tmId === '5' || tmId === '202' || /boca|argentina/i.test(tm.displayName || '');
        const logo = safeHttpUrl((Array.isArray(tm.logos) && tm.logos[0] && tm.logos[0].href) ? tm.logos[0].href : (tm.logo || ''));
        const noteColor = safeCssColor((e.note && e.note.color) ? e.note.color : '');
        const noteDesc = (e.note && e.note.description) ? e.note.description : '';
        if (noteColor && noteDesc && !legendMap.has(noteDesc)) legendMap.set(noteDesc, noteColor);

        const rank = getStatVal(e.stats, 'R', String(i + 1));
        const gp = getStatVal(e.stats, 'GP');
        const w  = getStatVal(e.stats, 'W');
        const d  = getStatVal(e.stats, 'D');
        const l  = getStatVal(e.stats, 'L');
        const gf = getStatVal(e.stats, 'F');
        const gc = getStatVal(e.stats, 'A');
        const gd = getStatVal(e.stats, 'GD');
        const pts = getStatVal(e.stats, 'P');
        const borderStyle = noteColor ? `style="box-shadow: inset 3px 0 0 ${noteColor};"` : '';

        return `<tr class="${isFav ? 'is-fav' : ''}">
          <td ${borderStyle}>${escMd(rank)}</td>
          <td class="left"><div class="st-team-cell">${logo ? `<img src="${escMd(logo)}" alt=""/>` : ''}<span>${escMd(tm.shortDisplayName || tm.displayName || 'Equipo')}</span></div></td>
          <td>${escMd(gp)}</td><td>${escMd(w)}</td><td>${escMd(d)}</td><td>${escMd(l)}</td>
          <td>${escMd(gf)}</td><td>${escMd(gc)}</td><td>${escMd(gd)}</td>
          <td class="st-pts">${escMd(pts)}</td>
        </tr>`;
      }).join('');

      let legendHtml = '';
      if (legendMap.size > 0) {
        legendHtml = '<div class="st-legend">' + Array.from(legendMap.entries()).map(([desc, col]) =>
          `<span class="st-leg-item"><span class="st-leg-dot" style="background:${safeCssColor(col)};"></span>${escMd(desc)}</span>`
        ).join('') + '</div>';
      }

      return `<table class="st-table">
        <thead><tr>
          <th>#</th><th class="left">EQUIPO</th><th>PJ</th><th>G</th><th>E</th><th>P</th><th>GF</th><th>GC</th><th>DG</th><th>PTS</th>
        </tr></thead>
        <tbody>${rowsHtml}</tbody>
      </table>${legendHtml}`;
    }

    const TROPHY_IMG_SLUGS = new Set([
      'arg.1', 'arg.copa', 'conmebol.libertadores', 'conmebol.sudamericana',
      'fifa.world', 'conmebol.america', 'uefa.euro', 'global.finalissima',
      'uefa.champions', 'uefa.europa'
    ]);

    function buildTrophyHtml(slug, name) {
      if (TROPHY_IMG_SLUGS.has(slug)) {
        const altTxt = escMd(name || 'Trofeo');
        return `<img class="bk-trophy-img" src="/trophies/${slug}.png?v=2" alt="${altTxt}" loading="eager" onerror="this.outerHTML=buildTrophySvg('${slug}')">`;
      }
      return buildTrophySvg(slug);
    }

    function buildTrophySvg(slug) {
      const colA = slug === 'global.finalissima' ? '#f9a8d4' : '#38bdf8';
      return `<svg width="56" height="68" viewBox="0 0 64 74" aria-hidden="true">
        <defs>
          <linearGradient id="argCup" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stop-color="#fef08a"/><stop offset="55%" stop-color="#facc15"/><stop offset="100%" stop-color="#b45309"/>
          </linearGradient>
        </defs>
        <rect x="20" y="60" width="24" height="7" rx="2" fill="#0f172a" stroke="${colA}" stroke-width="1"/>
        <path d="M28 60 L36 60 L35 45 L29 45 Z" fill="url(#argCup)"/>
        <path d="M19 14 L45 14 C44 33, 38 44, 32 45 C26 44, 20 33, 19 14 Z" fill="url(#argCup)"/>
        <path d="M19 18 C11 19, 12 31, 22 33 M45 18 C53 19, 52 31, 42 33" fill="none" stroke="#fde047" stroke-width="2.4" stroke-linecap="round"/>
      </svg>`;
    }

    function classifyKoRound(ev, slug) {
      let sSlug = String((ev && ev.season && ev.season.slug) || '').toLowerCase();
      if (slug === 'global.finalissima') return 'F';
      if (slug === 'arg.1') {
        sSlug = sSlug.replace(/^(apertura|clausura)-+/, '');
      }
      if (/3rd-place|third-place/.test(sSlug)) return '3RD';
      if (/^(final|championship)$/.test(sSlug)) return 'F';
      if (/semifinal/.test(sSlug)) return 'SF';
      if (/quarterfinal/.test(sSlug)) return 'QF';
      if (/round-of-16|16th-final/.test(sSlug)) return 'R16';
      if (/round-of-32|32nd-final/.test(sSlug)) return 'R32';
      if (/round-of-64|64th-final/.test(sSlug)) return 'R64';
      return null;
    }

    function extractKnockoutBracket(events, slug) {
      if (!Array.isArray(events) || !events.length) return null;

      let pool = events;
      if (slug === 'arg.1') {
        const hasClausuraKo = events.some(ev => {
          const ss = String((ev && ev.season && ev.season.slug) || '').toLowerCase();
          return /^clausura-+(round-of|quarterfinal|semifinal|final|championship)/.test(ss);
        });
        pool = events.filter(ev => {
          const ss = String((ev && ev.season && ev.season.slug) || '').toLowerCase();
          return hasClausuraKo ? ss.startsWith('clausura-') : ss.startsWith('apertura-');
        });
      }

      const byRound = { R64: [], R32: [], R16: [], QF: [], SF: [], '3RD': [], F: [] };
      pool.forEach(ev => {
        const r = classifyKoRound(ev, slug);
        if (r && byRound[r]) byRound[r].push(ev);
      });

      const order = ['R32', 'R16', 'QF', 'SF', '3RD', 'F'];
      const totalKo = order.reduce((acc, k) => acc + byRound[k].length, 0);
      if (!totalKo) return null;

      // Merge 1 or 2-legged events into tie objects
      const mergeRoundTies = (evList) => {
        const tieMap = new Map();
        evList.forEach(ev => {
          const comp = ev.competitions && ev.competitions[0];
          const comps = comp && Array.isArray(comp.competitors) ? comp.competitors : [];
          if (comps.length < 2) return;
          const c0 = comps[0], c1 = comps[1];
          const id0 = String((c0.team && c0.team.id) || c0.id || 'tbd0');
          const id1 = String((c1.team && c1.team.id) || c1.id || 'tbd1');
          const hasRealIds = !/^tbd|^$/i.test(id0) && !/^tbd|^$/i.test(id1) && id0 !== id1 && id0 !== '0' && id1 !== '0';
          const key = hasRealIds ? [id0, id1].sort().join('|') : ('ev_' + (ev.id || Math.random()));
          if (!tieMap.has(key)) {
            tieMap.set(key, { key, events: [], leg1: ev });
          }
          tieMap.get(key).events.push(ev);
        });

        return Array.from(tieMap.values()).map(group => {
          group.events.sort((a, b) => (new Date(a.date).getTime() || 0) - (new Date(b.date).getTime() || 0));
          const ev1 = group.events[0];
          const evLast = group.events[group.events.length - 1];
          const comp1 = ev1.competitions[0];
          const h1 = comp1.competitors.find(c => c.homeAway === 'home') || comp1.competitors[0];
          const a1 = comp1.competitors.find(c => c.homeAway === 'away') || comp1.competitors[1];

          const tA = {
            id: String((h1.team && h1.team.id) || ''),
            name: (h1.team && (h1.team.shortDisplayName || h1.team.abbreviation || h1.team.displayName)) || 'Por definir',
            logo: getCompLogo(h1),
            score: 0,
            hasScore: false,
            winner: false,
            shootout: ''
          };
          const tB = {
            id: String((a1.team && a1.team.id) || ''),
            name: (a1.team && (a1.team.shortDisplayName || a1.team.abbreviation || a1.team.displayName)) || 'Por definir',
            logo: getCompLogo(a1),
            score: 0,
            hasScore: false,
            winner: false,
            shootout: ''
          };

          let anyLive = false;
          let allPost = true;
          group.events.forEach(ev => {
            const st = getEventStatus(ev).state || 'pre';
            if (st === 'in') anyLive = true;
            if (st !== 'post') allPost = false;
            const c = ev.competitions && ev.competitions[0];
            if (!c || !c.competitors) return;
            c.competitors.forEach(cm => {
              const cid = String((cm.team && cm.team.id) || '');
              const target = (cid && cid === tA.id) ? tA : ((cid && cid === tB.id) ? tB : null);
              if (!target) return;
              if (st === 'in' || st === 'post') {
                const sc = parseInt(getCompScore(cm), 10);
                if (!isNaN(sc)) {
                  target.score += sc;
                  target.hasScore = true;
                }
              }
              if (ev === evLast && cm.winner === true) target.winner = true;
              if (ev === evLast && cm.shootoutScore !== undefined && cm.shootoutScore !== null) {
                target.shootout = String(cm.shootoutScore);
              }
            });
          });

          if (allPost && !tA.winner && !tB.winner && tA.hasScore && tB.hasScore) {
            if (tA.score > tB.score) tA.winner = true;
            else if (tB.score > tA.score) tB.winner = true;
          }

          const dtLast = new Date(evLast.date);
          let subTxt = '';
          if (anyLive) subTxt = 'EN VIVO';
          else if (allPost) subTxt = group.events.length > 1 ? 'Global' : 'Final';
          else if (!isNaN(dtLast.getTime())) subTxt = isSameLocalDay(dtLast) ? '<span class="bk-today">HOY</span>' : `${dtLast.getDate()} ${MONTHS_ES[dtLast.getMonth()]}`;

          const primaryEv = group.events.find(e => (getEventStatus(e).state === 'in')) || evLast;
          return {
            tA,
            tB,
            state: anyLive ? 'in' : (allPost ? 'post' : 'pre'),
            subTxt,
            primaryEv,
            dateMs: new Date(ev1.date).getTime() || 0
          };
        }).sort((x, y) => x.dateMs - y.dateMs);
      };

      const ties = {
        R32: mergeRoundTies(byRound.R32),
        R16: mergeRoundTies(byRound.R16),
        QF:  mergeRoundTies(byRound.QF),
        SF:  mergeRoundTies(byRound.SF),
        '3RD': mergeRoundTies(byRound['3RD']),
        F:   mergeRoundTies(byRound.F)
      };

      // Decide visible symmetric outer depth based on available ties
      const activeRounds = [];
      if (ties.R32.length > 0) activeRounds.push('R32');
      if (ties.R16.length > 0 || activeRounds.length) activeRounds.push('R16');
      if (ties.QF.length > 0  || activeRounds.length) activeRounds.push('QF');
      if (ties.SF.length > 0  || activeRounds.length) activeRounds.push('SF');

      const tieHasTeam = (tie, id) => id && ((tie.tA && tie.tA.id === id) || (tie.tB && tie.tB.id === id));
      const fillPairsFromRound = (parentSlots, sourceTies) => {
        const used = new Set();
        const out = new Array(parentSlots.length * 2).fill(null);
        // Match known team paths backwards so winners flow seamlessly into next column
        parentSlots.forEach((pTie, idx) => {
          if (!pTie) return;
          const idA = pTie.tA && pTie.tA.id;
          const idB = pTie.tB && pTie.tB.id;
          if (idA) {
            const i = sourceTies.findIndex((s, si) => !used.has(si) && tieHasTeam(s, idA));
            if (i >= 0) { out[idx * 2] = sourceTies[i]; used.add(i); }
          }
          if (idB) {
            const i = sourceTies.findIndex((s, si) => !used.has(si) && tieHasTeam(s, idB));
            if (i >= 0) { out[idx * 2 + 1] = sourceTies[i]; used.add(i); }
          }
        });
        // Fill remaining unfilled slots sequentially with leftover ties
        let cursor = 0;
        for (let k = 0; k < out.length; k++) {
          if (!out[k]) {
            while (cursor < sourceTies.length && used.has(cursor)) cursor++;
            if (cursor < sourceTies.length) {
              out[k] = sourceTies[cursor];
              used.add(cursor);
            }
          }
        }
        return out;
      };

      const finalTie = ties.F[0] || null;
      const thirdTie = ties['3RD'][0] || null;

      let leftCols = [];
      let rightCols = [];
      if (activeRounds.length > 0) {
        // Seed SF left/right from Final teams if known, else split SF list evenly
        let sfLeft = [null], sfRight = [null];
        if (ties.SF.length > 0) {
          if (finalTie && finalTie.tA.id && finalTie.tB.id) {
            const idxL = ties.SF.findIndex(s => tieHasTeam(s, finalTie.tA.id));
            const idxR = ties.SF.findIndex((s, i) => i !== idxL && tieHasTeam(s, finalTie.tB.id));
            if (idxL >= 0) sfLeft[0] = ties.SF[idxL];
            if (idxR >= 0) sfRight[0] = ties.SF[idxR];
            ties.SF.forEach((s, i) => {
              if (i !== idxL && i !== idxR) {
                if (!sfLeft[0]) sfLeft[0] = s;
                else if (!sfRight[0]) sfRight[0] = s;
              }
            });
          } else {
            sfLeft[0] = ties.SF[0] || null;
            sfRight[0] = ties.SF[1] || null;
          }
        }

        // Work from inner SF outwards to R32
        const roundSlotsLeft = { SF: sfLeft };
        const roundSlotsRight = { SF: sfRight };
        const innerToOuter = activeRounds.slice().reverse(); // e.g. ['SF', 'QF', 'R16', 'R32']
        for (let i = 1; i < innerToOuter.length; i++) {
          const prevKey = innerToOuter[i - 1];
          const curKey = innerToOuter[i];
          // Split available ties from curKey so left takes matching first, right takes matching next
          const allCur = ties[curKey] || [];
          const leftMatched = fillPairsFromRound(roundSlotsLeft[prevKey], allCur);
          const usedOnLeft = new Set(leftMatched.filter(Boolean));
          const remainingCur = allCur.filter(t => !usedOnLeft.has(t));
          const rightMatched = fillPairsFromRound(roundSlotsRight[prevKey], remainingCur);
          roundSlotsLeft[curKey] = leftMatched;
          roundSlotsRight[curKey] = rightMatched;
        }

        const roundTitles = { R32: '16avos', R16: 'Octavos', QF: 'Cuartos', SF: 'Semifinales' };
        leftCols = activeRounds.map(rk => ({ key: rk, label: roundTitles[rk] || rk, slots: roundSlotsLeft[rk] || [] }));
        rightCols = activeRounds.slice().reverse().map(rk => ({ key: rk, label: roundTitles[rk] || rk, slots: roundSlotsRight[rk] || [] }));
      }

      let champion = null;
      if (finalTie && finalTie.state === 'post') {
        if (finalTie.tA.winner) champion = finalTie.tA;
        else if (finalTie.tB.winner) champion = finalTie.tB;
      }

      return { leftCols, rightCols, finalTie, thirdTie, champion };
    }

    function renderBracketMatchCard(tie, isFinal, meta) {
      if (!tie) {
        return `<div class="bk-match is-tbd${isFinal ? ' is-final' : ''}">
          <div class="bk-team-row"><span class="bk-team-left"><span class="bk-team-name">Por definir</span></span><span class="bk-score">-</span></div>
          <div class="bk-team-row"><span class="bk-team-left"><span class="bk-team-name">Por definir</span></span><span class="bk-score">-</span></div>
        </div>`;
      }

      if (!window._leagueBracketItems) window._leagueBracketItems = [];
      const bIdx = window._leagueBracketItems.length;
      window._leagueBracketItems.push({ id: String(tie.primaryEv.id || bIdx), tag: meta.tag, cls: meta.cls, ev: tie.primaryEv });

      const row = (t) => {
        const scTxt = t.hasScore ? (t.score + (t.shootout ? `(${t.shootout})` : '')) : '-';
        const safeLogo = safeHttpUrl(t.logo);
        return `<div class="bk-team-row${t.winner ? ' bk-win' : ''}">
          <span class="bk-team-left">${safeLogo ? `<img src="${escMd(safeLogo)}" alt=""/>` : ''}<span class="bk-team-name">${escMd(t.name)}</span></span>
          <span class="bk-score">${escMd(scTxt)}</span>
        </div>`;
      };

      const cls = ['bk-match', tie.state === 'in' ? 'is-live' : '', isFinal ? 'is-final' : ''].filter(Boolean).join(' ');
      return `<div class="${cls}" onclick="openMatchDetailModal(window._leagueBracketItems[${bIdx}], false)">
        ${row(tie.tA)}
        ${row(tie.tB)}
        ${tie.subTxt ? `<div class="bk-match-sub">${escMd(tie.subTxt)}</div>` : ''}
      </div>`;
    }

    function renderBracketColumn(col, sideCls, meta) {
      const hasPairs = col.slots.length >= 2;
      let inner = '';
      if (hasPairs) {
        for (let i = 0; i < col.slots.length; i += 2) {
          inner += `<div class="bk-pair">
            <div class="bk-slot">${renderBracketMatchCard(col.slots[i], false, meta)}</div>
            <div class="bk-slot">${renderBracketMatchCard(col.slots[i + 1], false, meta)}</div>
          </div>`;
        }
      } else {
        inner = `<div class="bk-slot">${renderBracketMatchCard(col.slots[0], false, meta)}</div>`;
      }
      return `<div class="bk-col ${sideCls}">
        <div class="bk-col-hdr">${col.label}</div>
        <div class="bk-col-body">${inner}</div>
      </div>`;
    }

    function renderLeagueBracketHtml(bracket, meta) {
      window._leagueBracketItems = [];
      if (bracket.champion) {
        let finalScore = '';
        if (bracket.finalTie) {
          const ft = bracket.finalTie;
          finalScore = `${ft.tA.name} ${ft.tA.score} - ${ft.tB.score} ${ft.tB.name}`;
        }
        window._currentBracketChamp = {
          teamName: bracket.champion.name,
          teamId: bracket.champion.id,
          crestUrl: bracket.champion.logo || '',
          tournamentName: meta.name || '',
          trophySlug: meta.slug,
          scoreLine: finalScore
        };
      } else {
        window._currentBracketChamp = null;
      }
      const champLogo = bracket.champion ? safeHttpUrl(bracket.champion.logo) : '';
      const champHtml = bracket.champion
        ? `<div class="bk-champ-box clickable" onclick="if(window._currentBracketChamp) showChampionCelebration(window._currentBracketChamp)" title="Ver festejo de campeón">${champLogo ? `<img src="${escMd(champLogo)}" alt=""/>` : ''}<span>${escMd(bracket.champion.name)}</span></div>`
        : `<div class="bk-champ-box tbd">Por definir</div>`;

      const leftHtml = bracket.leftCols.map(c => renderBracketColumn(c, 'side-left', meta)).join('');
      const rightHtml = bracket.rightCols.map(c => renderBracketColumn(c, 'side-right', meta)).join('');

      const thirdHtml = bracket.thirdTie ? `
        <div class="bk-center-block">
          <div class="bk-3rd-label">TERCER LUGAR</div>
          ${renderBracketMatchCard(bracket.thirdTie, false, meta)}
        </div>` : '';

      const seasonTag = new Date().getFullYear();
      return `<div class="bracket-wrap">
        <div class="bk-head">
          <span class="bk-title">ELIMINATORIAS · ${escMd(meta.name.toUpperCase())}</span>
          <div class="bk-toggle">
            <button class="bk-tog-btn active" onclick="setFixtureView('bracket')">Llaves</button>
            <button class="bk-tog-btn" onclick="setFixtureView('list')">Lista</button>
          </div>
        </div>
        <div class="bk-scroll">
          <div class="bk-grid cols-${bracket.leftCols.length}">
            ${leftHtml}
            <div class="bk-center">
              <div class="bk-center-block">
                <div class="bk-champ-label">CAMPEÓN</div>
                ${champHtml}
              </div>
              <div class="bk-trophy-wrap">${buildTrophyHtml(meta.slug, meta.name)}</div>
              <div class="bk-center-block">
                <div class="bk-champ-label" style="color:var(--muted);">FINAL</div>
                ${renderBracketMatchCard(bracket.finalTie, true, meta)}
              </div>
              ${thirdHtml}
            </div>
            ${rightHtml}
          </div>
        </div>
      </div>`;
    }

    function renderLeagueFixtureHtml(data, meta) {
      const boards = data && Array.isArray(data.scoreboards) ? data.scoreboards : [];
      const seen = new Set();
      const events = [];
      boards.forEach(b => {
        if (b && Array.isArray(b.events)) {
          b.events.forEach(ev => {
            if (!ev || isCanceledOrInvalidMatch(ev)) return;
            const id = String(ev.id || (ev.date + '_' + (ev.name || '')));
            if (seen.has(id)) return;
            seen.add(id);
            events.push(ev);
          });
        }
      });

      if (!events.length) {
        return '<div style="text-align:center; color:var(--muted); padding:24px; font-size:12.5px;">No hay partidos programados o recientes disponibles.</div>';
      }

      const bracket = extractKnockoutBracket(events, meta.slug);
      if (bracket && selectedFixtureView === 'bracket') {
        return renderLeagueBracketHtml(bracket, meta);
      }

      // Live first -> Upcoming soonest -> Finished most recent
      const rank = ev => {
        const st = getEventStatus(ev).state || '';
        return st === 'in' ? 0 : (st === 'pre' ? 1 : 2);
      };
      events.sort((a, b) => {
        const r = rank(a) - rank(b);
        if (r !== 0) return r;
        const ta = new Date(a.date).getTime() || 0;
        const tb = new Date(b.date).getTime() || 0;
        return rank(a) === 2 ? (tb - ta) : (ta - tb);
      });

      window._leagueFixtureItems = events.slice(0, 48).map(ev => ({
        id: String(ev.id || ''),
        tag: meta.tag,
        cls: meta.cls,
        ev: ev
      }));

      const toggleHdr = bracket ? `<div class="bk-head" style="margin-bottom:6px;">
        <span class="bk-title" style="color:var(--muted);">PARTIDOS · ${escMd(meta.name.toUpperCase())}</span>
        <div class="bk-toggle">
          <button class="bk-tog-btn" onclick="setFixtureView('bracket')">Llaves</button>
          <button class="bk-tog-btn active" onclick="setFixtureView('list')">Lista</button>
        </div>
      </div>` : '';

      return toggleHdr + '<div class="ld-fixture-list">' + window._leagueFixtureItems.map((item, idx) => {
        const ev = item.ev;
        const comp = ev.competitions && ev.competitions[0];
        if (!comp || !comp.competitors || comp.competitors.length < 2) return '';
        const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
        const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
        const st = getEventStatus(ev);
        const isLive = st.state === 'in';
        const isPost = st.state === 'post';

        let statusHtml = formatMatchTopStatusHtml(ev, st);

        const scoreTxt = (isLive || isPost) ? `${getCompScore(home)} - ${getCompScore(away)}` : 'vs';
        const hLogoUrl = safeHttpUrl(getCompLogo(home));
        const aLogoUrl = safeHttpUrl(getCompLogo(away));
        const hLogo = hLogoUrl ? `<img class="m-logo" src="${escMd(hLogoUrl)}" alt=""/>` : '';
        const aLogo = aLogoUrl ? `<img class="m-logo" src="${escMd(aLogoUrl)}" alt=""/>` : '';
        const hName = (home.team && (home.team.shortDisplayName || home.team.displayName)) || 'Local';
        const aName = (away.team && (away.team.shortDisplayName || away.team.displayName)) || 'Visitante';
        const stageTxt = formatMatchStage(ev, meta.tag);

        return `<div class="match-item${isLive ? ' live' : (isPost ? ' finished' : '')}" onclick="openMatchDetailModal(window._leagueFixtureItems[${idx}], false)">
          <div class="match-top">
            ${statusHtml}
            ${stageTxt ? `<span class="stage-tag">${escMd(stageTxt)}</span>` : ''}
          </div>
          <div class="match-teams">
            <div class="m-team">${hLogo}<span>${escMd(hName)}</span></div>
            <div class="m-score">${escMd(scoreTxt)}</div>
            <div class="m-team away"><span>${escMd(aName)}</span>${aLogo}</div>
          </div>
        </div>`;
      }).join('') + '</div>';
    }

    function renderLeadersHtml(data, statName) {
      const statsArr = data && data.statistics && Array.isArray(data.statistics.stats) ? data.statistics.stats : [];
      const cat = statsArr.find(s => s && s.name === statName);
      const leaders = cat && Array.isArray(cat.leaders) ? cat.leaders : [];
      if (!leaders.length) {
        return '<div style="text-align:center; color:var(--muted); padding:24px; font-size:12.5px;">Sin estadísticas cargadas para esta competición.</div>';
      }

      return '<div class="leaders-list">' + leaders.slice(0, 16).map((l, idx) => {
        const ath = l.athlete || {};
        const tm = l.team || ath.team || {};
        const name = ath.displayName || ath.shortName || 'Jugador';
        const tmName = tm.shortDisplayName || tm.displayName || '';
        const disp = l.displayValue || '';
        const sub = [tmName, disp].filter(Boolean).join(' · ');
        const val = (l.value !== undefined && l.value !== null) ? Math.round(l.value) : disp;

        return `<div class="ldr-row">
          <div class="ldr-left">
            <span class="ldr-rank">${idx + 1}</span>
            <div class="ldr-info">
              <span class="ldr-name">${escMd(name)}</span>
              <span class="ldr-sub">${escMd(sub)}</span>
            </div>
          </div>
          <span class="ldr-val">${escMd(val)}</span>
        </div>`;
      }).join('') + '</div>';
    }

    function renderLeagueDetail() {
      const tv = document.getElementById('torneosView');
      if (!tv || !selectedLeagueSlug) return;
      const meta = TORNEOS_CATALOG.find(t => t.slug === selectedLeagueSlug) || { slug: selectedLeagueSlug, tag: 'TORNEO', cls: 'lpf', name: selectedLeagueSlug };
      const cachedLeague = leagueDataCache[selectedLeagueSlug];
      const data = cachedLeague && cachedLeague.data ? cachedLeague.data : null;

      const subTabsHtml = `
        <div class="ld-subtabs">
          <button class="ld-subtab${selectedLeagueSub === 'standings' ? ' active' : ''}" onclick="selectLeagueSubTab('standings')">Posiciones</button>
          <button class="ld-subtab${selectedLeagueSub === 'fixture' ? ' active' : ''}" onclick="selectLeagueSubTab('fixture')">Fixture</button>
          <button class="ld-subtab${selectedLeagueSub === 'goalsLeaders' ? ' active' : ''}" onclick="selectLeagueSubTab('goalsLeaders')">Goleadores</button>
          <button class="ld-subtab${selectedLeagueSub === 'assistsLeaders' ? ' active' : ''}" onclick="selectLeagueSubTab('assistsLeaders')">Asistencias</button>
        </div>`;

      let groupsHtml = '';
      let bodyHtml = '';

      if (!data) {
        bodyHtml = '<div class="sk-stack"><div class="sk-line lg"></div><div class="sk-line"></div><div class="sk-line sm"></div></div>';
      } else if (!data.ok) {
        bodyHtml = '<div style="text-align:center; color:var(--red); padding:32px; font-size:13px;">No se pudieron cargar los datos de este torneo.</div>';
      } else {
        if (selectedLeagueSub === 'standings') {
          const groups = getEffectiveStandingsGroups(data);
          if (groups.length > 1) {
            groupsHtml = '<div class="ld-groups">' + groups.map((g, idx) =>
              `<button class="ld-grp-btn${idx === selectedLeagueGroupIdx ? ' active' : ''}" onclick="selectLeagueGroup(${idx})">${escMd(g.name || ('Grupo ' + (idx + 1)))}</button>`
            ).join('') + '</div>';
          }
          bodyHtml = renderStandingsHtml(data, selectedLeagueGroupIdx);
        } else if (selectedLeagueSub === 'fixture') {
          bodyHtml = renderLeagueFixtureHtml(data, meta);
        } else {
          bodyHtml = renderLeadersHtml(data, selectedLeagueSub);
        }
      }

      const isBracketView = bodyHtml.indexOf('class="bracket-wrap"') >= 0;
      tv.innerHTML = `
        <div class="ld-bar">
          <div class="ld-left">
            <button class="ld-back" onclick="closeTorneo()">← Torneos</button>
            <span class="comp-tag ${String(meta.cls || '').replace(/[^a-z0-9_-]/gi, '')}">${escMd(meta.tag)}</span>
            <span class="ld-title">${escMd(meta.name)}</span>
          </div>
          ${subTabsHtml}
        </div>
        ${groupsHtml}
        <div class="ld-content${isBracketView ? ' has-bracket' : ''}">${bodyHtml}</div>`;

      if (isBracketView) {
        requestAnimationFrame(() => {
          const sc = tv.querySelector('.bk-scroll');
          if (sc && sc.scrollWidth > sc.clientWidth) {
            sc.scrollLeft = Math.round((sc.scrollWidth - sc.clientWidth) / 2);
          }
        });
      }
    }

    syncAutoRotateUI();
    selectFutbolTab(activeFutbolTab, false);

    let lastRenderedFutbolTab = '';
    let matchListUserScrolled = false;
    let matchListSavedScrollTop = 0;
    let isProgrammaticMatchScroll = false;
    let matchListScrollBound = false;
    let matchListAnchorIdx = 0;

    function syncMatchListScrollAnchor() {
      const ml = document.getElementById('matchList');
      if (!ml || !ml.children.length) return;
      isProgrammaticMatchScroll = true;
      if (matchListUserScrolled) {
        ml.scrollTop = matchListSavedScrollTop;
      } else {
        const idx = Math.max(0, Math.min(ml.children.length - 1, matchListAnchorIdx));
        const anchorEl = ml.children[idx];
        ml.scrollTop = anchorEl ? Math.max(0, anchorEl.offsetTop) : 0;
      }
      requestAnimationFrame(() => { isProgrammaticMatchScroll = false; });
    }

    let lastMatchListSig = '';
    let futbolRenderDirty = false;
    let activeMatchLpTimer = null;

    function flushFutbolRenderIfDirty() {
      if (!futbolRenderDirty) return;
      futbolRenderDirty = false;
      if (lastWidgetsData) renderFutbolSection(lastWidgetsData);
    }

    function renderFutbolSection(w) {
      const ml = document.getElementById('matchList');
      if (!ml) return;

      if (!matchListScrollBound) {
        matchListScrollBound = true;
        ml.addEventListener('scroll', () => {
          if (isProgrammaticMatchScroll) return;
          matchListUserScrolled = true;
          matchListSavedScrollTop = ml.scrollTop;
          lastManualFutbolTabAt = Date.now();
        }, { passive: true });
      }

      if (currentPageIdx !== 2) {
        futbolRenderDirty = true;
        return;
      }
      futbolRenderDirty = false;

      // Update live indicator dot on every tab
      const liveTabs = getLiveFutbolTabs(w);
      const primaryLive = liveTabs.filter(t => t !== 'otros');
      FUTBOL_TAB_ORDER.forEach(t => {
        const btn = document.querySelector(`#futbolTabs .f-tab[data-tab="${t}"]`);
        if (btn) btn.classList.toggle('has-live', liveTabs.includes(t));
      });

      if (activeFutbolTab === 'torneos') return;

      if (activeFutbolTab !== lastRenderedFutbolTab) {
        lastRenderedFutbolTab = activeFutbolTab;
        lastMatchListSig = '';
        matchListUserScrolled = false;
        matchListSavedScrollTop = 0;
      }

      if (autoRotateOn && primaryLive.length > 0 && !liveTabs.includes(activeFutbolTab) && (Date.now() - lastManualFutbolTabAt > 60000)) {
        selectFutbolTab(primaryLive[0], false);
        syncAutoRotateUI();
        return;
      }

      const allEvents = collectEventsForTab(w, activeFutbolTab);

      const activeHidden = getHiddenSet(activeFutbolTab);
      const restoreBtn = document.getElementById('restoreMatchesBtn');
      if (restoreBtn) {
        restoreBtn.classList.toggle('visible', activeHidden.size > 0);
      }

      const visibleEvents = allEvents.filter(item => !activeHidden.has(item.id));

      if (!visibleEvents.length) {
        const emptySig = activeFutbolTab + '|empty|' + activeHidden.size;
        if (emptySig === lastMatchListSig && ml.children.length > 0) return;
        lastMatchListSig = emptySig;
        clearTimeout(activeMatchLpTimer);
        activeMatchLpTimer = null;
        matchListAnchorIdx = 0;
        ml.innerHTML = '<div style="font-size:12px; color:var(--muted); text-align:center; margin:auto; padding:24px 8px;">Sin partidos para mostrar en esta lista</div>';
        return;
      }

      const buildChronologicalAnchorList = (items, opts) => {
        const maxPre = (opts && opts.maxPre) || 24;
        const maxPost = (opts && opts.maxPost) || 24;
        const preferFuture = !!(opts && opts.preferFuture);
        const liveList = [];
        const upcomingList = [];
        const finishedList = [];
        items.forEach(item => {
          const st = getEventStatus(item.ev).state || '';
          if (st === 'in') liveList.push(item);
          else if (st === 'pre') upcomingList.push(item);
          else finishedList.push(item);
        });

        upcomingList.sort((a, b) => (new Date(a.ev.date).getTime() || 0) - (new Date(b.ev.date).getTime() || 0));
        finishedList.sort((a, b) => (new Date(b.ev.date).getTime() || 0) - (new Date(a.ev.date).getTime() || 0));

        const chosenLive = liveList.slice().sort((a, b) => (new Date(b.ev.date).getTime() || 0) - (new Date(a.ev.date).getTime() || 0));
        const chosenPre = upcomingList.slice(0, maxPre).sort((a, b) => (new Date(b.ev.date).getTime() || 0) - (new Date(a.ev.date).getTime() || 0));
        const chosenPost = finishedList.slice(0, maxPost); // already descending

        // Keep exact default 6-card visible window centered around live/now, scrollable up (future) & down (past)
        const rem = Math.max(0, 6 - chosenLive.length);
        let visPre = preferFuture
          ? 0
          : Math.min(chosenPre.length, Math.ceil(rem / 2));
        let visPost = preferFuture
          ? Math.min(chosenPost.length, rem >= 4 ? 1 : 0)
          : Math.min(chosenPost.length, Math.floor(rem / 2));
        if (preferFuture) {
          visPre = Math.min(chosenPre.length, rem - visPost);
        }
        let def = rem - (visPre + visPost);
        if (def > 0 && chosenPre.length > visPre) {
          const add = Math.min(def, chosenPre.length - visPre);
          visPre += add;
          def -= add;
        }
        if (def > 0 && chosenPost.length > visPost) {
          visPost += Math.min(def, chosenPost.length - visPost);
        }
        matchListAnchorIdx = Math.max(0, chosenPre.length - visPre);
        return chosenPre.concat(chosenLive, chosenPost);
      };

      let topMatches = [];
      if (activeFutbolTab === 'otros') {
        const oLive = [];
        const oPre = [];
        const oPost = [];
        visibleEvents.forEach(item => {
          const st = getEventStatus(item.ev).state || '';
          if (st === 'in') oLive.push(item);
          else if (st === 'pre') oPre.push(item);
          else oPost.push(item);
        });
        oLive.sort((a, b) => (b.interestScore || 0) - (a.interestScore || 0));
        oPre.sort((a, b) => {
          const isDiff = (b.interestScore || 0) - (a.interestScore || 0);
          if (isDiff !== 0) return isDiff;
          return (new Date(a.ev.date).getTime() || 0) - (new Date(b.ev.date).getTime() || 0);
        });
        oPost.sort((a, b) => {
          const isDiff = (b.interestScore || 0) - (a.interestScore || 0);
          if (isDiff !== 0) return isDiff;
          return (new Date(b.ev.date).getTime() || 0) - (new Date(a.ev.date).getTime() || 0);
        });
        topMatches = buildChronologicalAnchorList(oLive.concat(oPre.slice(0, 12), oPost.slice(0, 3)), {
          maxPre: 12,
          maxPost: 3,
          preferFuture: true
        });
      } else {
        topMatches = buildChronologicalAnchorList(visibleEvents);
      }

      const sigParts = [activeFutbolTab, activeHidden.size];
      for (let i = 0; i < topMatches.length; i++) {
        const item = topMatches[i];
        const ev = item.ev;
        const comp = ev.competitions && ev.competitions[0];
        if (!comp || !comp.competitors || comp.competitors.length < 2) continue;
        const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
        const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
        const st = getEventStatus(ev);
        const sc = (st.state === 'in' || st.state === 'post') ? (getCompScore(home) + '-' + getCompScore(away)) : 'vs';
        const watchedFlag = isMatchWatched(item.id, ev) ? 1 : 0;
        const todayFlag = isSameLocalDay(new Date(ev.date)) ? 1 : 0;
        sigParts.push(item.id + ':' + (st.state || '') + ':' + (st.shortDetail || '') + ':' + sc + ':' + watchedFlag + ':' + todayFlag);
      }
      const nextSig = sigParts.join('|');
      if (nextSig === lastMatchListSig && ml.children.length > 0) return;
      lastMatchListSig = nextSig;

      clearTimeout(activeMatchLpTimer);
      activeMatchLpTimer = null;
      ml.innerHTML = '';
      topMatches.forEach(item => {
        const ev = item.ev;
        const comp = ev.competitions && ev.competitions[0];
        if (!comp || !comp.competitors || comp.competitors.length < 2) return;
        const home = comp.competitors.find(c => c.homeAway === 'home') || comp.competitors[0];
        const away = comp.competitors.find(c => c.homeAway === 'away') || comp.competitors[1];
        const st = getEventStatus(ev);
        const isLive = st.state === 'in';
        const isPost = st.state === 'post';

        const statusHtml = formatMatchTopStatusHtml(ev, st);

        const scoreTxt = (isLive || isPost) ? `${getCompScore(home)} - ${getCompScore(away)}` : 'vs';
        const hLogoUrl = safeHttpUrl(getCompLogo(home));
        const aLogoUrl = safeHttpUrl(getCompLogo(away));
        const hLogo = hLogoUrl ? `<img class="m-logo" src="${escMd(hLogoUrl)}" alt=""/>` : '';
        const aLogo = aLogoUrl ? `<img class="m-logo" src="${escMd(aLogoUrl)}" alt=""/>` : '';
        const hName = (home.team && (home.team.shortDisplayName || home.team.displayName)) || 'Local';
        const aName = (away.team && (away.team.shortDisplayName || away.team.displayName)) || 'Visitante';

        const stageTxt = formatMatchStage(ev, item.tag);
        const watched = isMatchWatched(item.id, ev);
        const safeCls = String(item.cls || '').replace(/[^a-z0-9_-]/gi, '');
        const card = document.createElement('div');
        card.className = 'match-item' + (isLive ? ' live' : (isPost ? ' finished' : '')) + (watched ? ' watched' : '');
        card.innerHTML = `
          <div class="match-top">
            ${statusHtml}
            <div class="match-top-right">
              ${isLive ? `<button class="match-stadium-btn" title="Modo Estadio" data-stadium-id="${escMd(item.id)}">🏟️</button>` : ''}
              ${watched ? '<span class="watch-bell-tag" title="Alertas especiales activas">🔔</span>' : ''}
              ${stageTxt ? `<span class="stage-tag">${escMd(stageTxt)}</span>` : ''}
              <span class="comp-tag ${safeCls}">${escMd(item.tag)}</span>
            </div>
          </div>
          <div class="match-teams">
            <div class="m-team">${hLogo}<span>${escMd(hName)}</span></div>
            <div class="m-score">${escMd(scoreTxt)}</div>
            <div class="m-team away"><span>${escMd(aName)}</span>${aLogo}</div>
          </div>`;
        const stadiumBtn = card.querySelector('.match-stadium-btn');
        if (stadiumBtn) {
          stadiumBtn.addEventListener('click', (e) => {
            e.stopPropagation();
            openStadiumById(stadiumBtn.getAttribute('data-stadium-id') || item.id);
          });
        }

        // Long-press (>= 550 ms) toggles special match alerts; normal tap opens match modal
        let lpTimer = null;
        let lpPressVisualTimer = null;
        let lpTriggered = false;
        let lpStartX = 0, lpStartY = 0;
        let lastTouchTs = 0;

        const clearLp = () => {
          clearTimeout(lpTimer);
          if (activeMatchLpTimer === lpTimer) activeMatchLpTimer = null;
          lpTimer = null;
          clearTimeout(lpPressVisualTimer); lpPressVisualTimer = null;
          card.classList.remove('pressing');
        };
        const beginLp = (x, y) => {
          clearLp();
          lpTriggered = false;
          lpStartX = x; lpStartY = y;
          lpPressVisualTimer = setTimeout(() => card.classList.add('pressing'), 150);
          clearTimeout(activeMatchLpTimer);
          lpTimer = setTimeout(() => {
            if (activeMatchLpTimer === lpTimer) activeMatchLpTimer = null;
            lpTriggered = true;
            card.classList.remove('pressing');
            nativeVibrate('special_kickoff', [55]);
            toggleWatchMatch(item);
          }, 550);
          activeMatchLpTimer = lpTimer;
        };

        card.addEventListener('touchstart', (e) => {
          lastTouchTs = Date.now();
          if (e.touches && e.touches[0]) {
            beginLp(e.touches[0].clientX, e.touches[0].clientY);
          }
        }, { passive: true });
        card.addEventListener('touchmove', (e) => {
          if (!lpTimer || !e.touches || !e.touches[0]) return;
          if (Math.abs(e.touches[0].clientX - lpStartX) > 12 || Math.abs(e.touches[0].clientY - lpStartY) > 12) {
            clearLp();
          }
        }, { passive: true });
        card.addEventListener('touchend', () => {
          lastTouchTs = Date.now();
          clearTimeout(lpTimer);
          if (activeMatchLpTimer === lpTimer) activeMatchLpTimer = null;
          lpTimer = null;
          clearTimeout(lpPressVisualTimer); lpPressVisualTimer = null;
          card.classList.remove('pressing');
        }, { passive: true });
        card.addEventListener('touchcancel', clearLp, { passive: true });

        card.addEventListener('mousedown', (e) => {
          if (Date.now() - lastTouchTs < 800 || e.button !== 0) return;
          beginLp(e.clientX, e.clientY);
        });
        card.addEventListener('mousemove', (e) => {
          if (!lpTimer || Date.now() - lastTouchTs < 800) return;
          if (Math.abs(e.clientX - lpStartX) > 12 || Math.abs(e.clientY - lpStartY) > 12) {
            clearLp();
          }
        });
        card.addEventListener('mouseup', () => {
          if (Date.now() - lastTouchTs < 800) return;
          clearTimeout(lpTimer);
          if (activeMatchLpTimer === lpTimer) activeMatchLpTimer = null;
          lpTimer = null;
          clearTimeout(lpPressVisualTimer); lpPressVisualTimer = null;
          card.classList.remove('pressing');
        });
        card.addEventListener('mouseleave', clearLp);
        card.addEventListener('contextmenu', (e) => e.preventDefault());
        card.onclick = () => {
          if (lpTriggered) {
            lpTriggered = false;
            return;
          }
          openMatchDetailModal(item);
        };
        ml.appendChild(card);
      });
      syncMatchListScrollAnchor();
      if (ml.clientHeight === 0) {
        requestAnimationFrame(() => syncMatchListScrollAnchor());
      }
    }

    let lastWidgetsUpdatedAt = 0;
    let lastWeatherRenderKey = '';
    let widgetsPollTimer = null;

    function renderWidgets(w) {
      if (!w || !w.ready) return;
      lastWidgetsData = w;

      // 1. Weather (only redraw DOM/SVG when weather data actually changes so animations never reset every 5s)
      if (w.city) document.getElementById('wCity').textContent = w.city;
      if (w.weather && w.weather.current) {
        const cur = w.weather.current;
        const wKey = [
          w.city || '', cur.time || '', cur.temperature_2m, cur.apparent_temperature,
          cur.relative_humidity_2m, cur.wind_speed_10m, cur.weather_code, cur.is_day
        ].join('|');
        if (wKey !== lastWeatherRenderKey) {
          lastWeatherRenderKey = wKey;
          const meta = weatherMeta(cur.weather_code, cur.is_day === 1);
          document.getElementById('wIcon').innerHTML = weatherSvg(meta.icon, 40);
          document.getElementById('wTemp').textContent = Math.round(cur.temperature_2m) + '°C';
          document.getElementById('wDesc').textContent = meta.label;
          document.getElementById('wFeels').textContent = Math.round(cur.apparent_temperature) + '°';
          document.getElementById('wHum').textContent = Math.round(cur.relative_humidity_2m) + '%';
          document.getElementById('wWind').textContent = Math.round(cur.wind_speed_10m) + ' km/h';

          const charScene = buildWeatherCharacter(meta.icon, cur.temperature_2m, cur.wind_speed_10m, cur.is_day === 1);
          document.getElementById('wCharWrap').innerHTML = charScene.svg;
          document.getElementById('wTip').textContent = charScene.tip;
          const sceneBox = document.getElementById('wSceneBox');
          if (sceneBox) sceneBox.className = 'weather-scene ' + (charScene.cls || '');

          if (w.weather.daily && w.weather.daily.time) {
            const fc = document.getElementById('wForecast');
            fc.innerHTML = '';
            for (let i = 0; i < Math.min(3, w.weather.daily.time.length); i++) {
              const dStr = w.weather.daily.time[i];
              const parts = dStr.split('-');
              const dt = new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2]));
              const lbl = i === 0 ? 'HOY' : (i === 1 ? 'MAÑ' : DAYS_ES[dt.getDay()]);
              const m = weatherMeta(w.weather.daily.weather_code[i], true);
              const mn = Math.round(w.weather.daily.temperature_2m_min[i]);
              const mx = Math.round(w.weather.daily.temperature_2m_max[i]);
              const div = document.createElement('div');
              div.className = 'fc-day';
              div.title = 'Ver detalle del día';
              div.onclick = () => openDayForecastModal(i);
              div.innerHTML = `<span class="d-lbl">${lbl}</span>${weatherSvg(m.icon, 18)}<span class="d-tmp">${mx}° <span class="d-min">${mn}°</span></span>`;
              fc.appendChild(div);
            }
          }
        }
      }

      // 2. Check live Goal alerts across all competitions, then render active tab
      const goalSwitchedTab = checkLiveGoalAlerts(w);
      if (!goalSwitchedTab) renderFutbolSection(w);
      syncOpenMatchDetailHeader(w);
      try { checkAutoStadiumFavorites(w); } catch (e) {}
      if (typeof syncStadiumOverlay === 'function') syncStadiumOverlay(w);
    }

    // ==================== STANDALONE ANDROID MODE (OPEN-METEO + ESPN VIA NATIVE HTTP) ====================
    const GEO_CACHE_KEY = 'pcmonitor_geo_v1';
    const standaloneState = {
      inFlight: false,
      weatherTs: 0,
      weather: null,
      fullSweepTs: 0,
      historyTs: 0,
      argSlugs: ['arg.1', 'arg.copa', 'arg.trofeo_de_la_campeones', 'arg.supercopa', 'arg.supercopa.internacional', 'arg.copa_lpf', 'conmebol.libertadores', 'conmebol.sudamericana', 'conmebol.recopa', 'fifa.cwc', 'club.friendly'],
      argTags:  ['LPF', 'COPA ARG.', 'TROFEO CAMP.', 'SUPERCOPA', 'SUPERCOPA INT.', 'COPA LPF', 'LIBERTADORES', 'SUDAMERICANA', 'RECOPA', 'MUNDIAL CL.', 'AMISTOSO'],
      argData:  [null, null, null, null, null, null, null, null, null, null, null],
      argLive:  [false, false, false, false, false, false, false, false, false, false, false],
      arg1TeamIds: [],
      arg1TeamsTs: 0,
      argHistory: [],
      arg2Board: null,
      arg2Live: false,
      bocaLpfSchedule: null,
      bocaAllFixtures: null,
      smtArg2Schedule: null,
      smtAllFixtures: null,
      extraFavSchedules: [],
      selSlugs: ['fifa.world', 'conmebol.america', 'fifa.worldq.conmebol', 'fifa.worldq.uefa', 'uefa.nations', 'uefa.euro', 'fifa.friendly'],
      selTags:  ['MUNDIAL', 'COPA AMÉRICA', 'ELIM. SUD.', 'ELIM. UEFA', 'NATIONS', 'EUROCOPA', 'AMISTOSO'],
      selData:  [null, null, null, null, null, null, null],
      selLive:  [false, false, false, false, false, false, false],
      selHistory: [],
      eurSlugs: ['uefa.champions', 'uefa.europa', 'eng.1', 'esp.1', 'ita.1', 'ger.1'],
      eurTags:  ['CHAMPIONS', 'EUROPA LG', 'PREMIER', 'LALIGA', 'SERIE A', 'BUNDESLIGA'],
      eurData:  [null, null, null, null, null, null],
      eurLive:  [false, false, false, false, false, false],
      eurHistory: [],
      otrosSlugs: ['bra.1', 'eng.fa', 'esp.copa_del_rey', 'ita.coppa_italia', 'usa.1', 'por.1', 'ksa.1'],
      otrosTags:  ['BRASILEIRÃO', 'FA CUP', 'COPA REY', 'COPPA ITA', 'MLS', 'PORTUGAL', 'SAUDÍ'],
      otrosData:  [null, null, null, null, null, null, null],
      otrosLive:  [false, false, false, false, false, false, false],
      otrosHistory: []
    };

    async function mapLimit(items, limit, fn) {
      const results = new Array(items.length);
      let idx = 0;
      const workers = Array.from({ length: Math.min(limit, items.length) }, async () => {
        while (idx < items.length) {
          const cur = idx++;
          results[cur] = await fn(items[cur], cur);
        }
      });
      await Promise.all(workers);
      return results;
    }

    function boardHasLiveEvent(board) {
      if (!board || !Array.isArray(board.events)) return false;
      for (let i = 0; i < board.events.length; i++) {
        const ev = board.events[i];
        const comp = ev && ev.competitions && ev.competitions[0];
        const st = (comp && comp.status && comp.status.type && comp.status.type.state) ||
                   (ev && ev.status && ev.status.type && ev.status.type.state) || '';
        if (String(st).toLowerCase() === 'in') return true;
      }
      return false;
    }

    function fmtYmd(dt) {
      const y = dt.getFullYear();
      const m = String(dt.getMonth() + 1).padStart(2, '0');
      const d = String(dt.getDate()).padStart(2, '0');
      return '' + y + m + d;
    }

    function extractCalendarDatesFromBoard(board, maxPast, maxFuture) {
      const out = [];
      try {
        const leagues = board && Array.isArray(board.leagues) ? board.leagues : [];
        const cal = leagues[0] && Array.isArray(leagues[0].calendar) ? leagues[0].calendar : [];
        if (!cal.length) return out;
        const todayKey = fmtYmd(new Date());
        const past = [];
        const future = [];
        cal.forEach(item => {
          const s = typeof item === 'string' ? item : (item && (item.value || item.startDate || item.date) || '');
          const m = String(s).match(/^(\d{4})-(\d{2})-(\d{2})/);
          if (!m) return;
          const ymd = m[1] + m[2] + m[3];
          if (ymd < todayKey) {
            if (!past.includes(ymd)) past.push(ymd);
          } else {
            if (!future.includes(ymd)) future.push(ymd);
          }
        });
        past.slice(Math.max(0, past.length - maxPast)).forEach(x => out.push(x));
        future.slice(0, maxFuture).forEach(x => out.push(x));
      } catch (e) {}
      return out;
    }

    async function ensureStandaloneGeo() {
      const defGeo = { city: 'San Miguel de Tucumán', lat: '-26.816', lon: '-65.2154', ts: 0 };
      let cached = null;
      try {
        const raw = localStorage.getItem(GEO_CACHE_KEY);
        if (raw) cached = JSON.parse(raw);
      } catch (e) {}
      if (cached && cached.lat && cached.lon && (Date.now() - (cached.ts || 0)) < 86400000) {
        return cached;
      }
      try {
        const g = await nativeHttpJson('https://ipwho.is/');
        if (g && g.success !== false && g.latitude !== undefined && g.longitude !== undefined) {
          const next = {
            city: g.city || defGeo.city,
            lat: String(g.latitude),
            lon: String(g.longitude),
            ts: Date.now()
          };
          try { localStorage.setItem(GEO_CACHE_KEY, JSON.stringify(next)); } catch (e) {}
          return next;
        }
      } catch (e) {}
      try {
        const g2 = await nativeHttpJson('https://get.geojs.io/v1/ip/geo.json');
        if (g2 && g2.latitude !== undefined && g2.longitude !== undefined) {
          const next = {
            city: g2.city || defGeo.city,
            lat: String(g2.latitude),
            lon: String(g2.longitude),
            ts: Date.now()
          };
          try { localStorage.setItem(GEO_CACHE_KEY, JSON.stringify(next)); } catch (e) {}
          return next;
        }
      } catch (e) {}
      return cached && cached.lat ? cached : defGeo;
    }

    async function safeNativeJson(url) {
      try { return await nativeHttpJson(url); } catch (e) { return null; }
    }

    function buildStandaloneWidgetsPayload(city) {
      const s = standaloneState;
      let hasLive = s.arg2Live ||
        s.argLive.some(Boolean) ||
        s.selLive.some(Boolean) ||
        s.eurLive.some(Boolean) ||
        s.otrosLive.some(Boolean);
      return {
        ready: true,
        updatedAt: Date.now(),
        hasLive: hasLive,
        city: city || 'San Miguel de Tucumán',
        arg1TeamIds: s.arg1TeamIds || [],
        weather: s.weather,
        futbolLists: {
          arg: s.argSlugs.map((slug, i) => ({ tag: s.argTags[i], arg1Only: slug === 'club.friendly' || slug === 'fifa.cwc', data: s.argData[i] })).concat(s.argHistory),
          boca: [
            { tag: 'BOCA', data: s.bocaAllFixtures },
            { tag: 'LPF', data: s.bocaLpfSchedule },
            { tag: 'PRIMERA NAC.', data: s.arg2Board },
            { tag: 'SAN MARTÍN', data: s.smtAllFixtures },
            { tag: 'PRIMERA NAC.', data: s.smtArg2Schedule }
          ].concat(Array.isArray(s.extraFavSchedules) ? s.extraFavSchedules : []),
          selecciones: s.selSlugs.map((_, i) => ({ tag: s.selTags[i], data: s.selData[i] })).concat(s.selHistory),
          europa: s.eurSlugs.map((_, i) => ({ tag: s.eurTags[i], data: s.eurData[i] })).concat(s.eurHistory),
          otros: s.otrosSlugs.map((_, i) => ({ tag: s.otrosTags[i], data: s.otrosData[i] })).concat(s.otrosHistory)
        }
      };
    }

    async function fetchStandaloneHistoryAndTeams() {
      const s = standaloneState;
      const [bLpf, bFix, sArg2, sFix] = await Promise.all([
        safeNativeJson('https://site.api.espn.com/apis/site/v2/sports/soccer/arg.1/teams/5/schedule'),
        safeNativeJson('https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/5/schedule?fixture=true'),
        safeNativeJson('https://site.api.espn.com/apis/site/v2/sports/soccer/arg.2/teams/17814/schedule'),
        safeNativeJson('https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/17814/schedule?fixture=true')
      ]);
      if (bLpf) s.bocaLpfSchedule = bLpf;
      if (bFix) s.bocaAllFixtures = bFix;
      if (sArg2) s.smtArg2Schedule = sArg2;
      if (sFix) s.smtAllFixtures = sFix;

      const extraFavSpecs = [];
      const seenFavIds = new Set();
      const pushFavSpec = (lg, id) => { if (!seenFavIds.has(id)) { seenFavIds.add(id); extraFavSpecs.push({ lg, id }); } };
      (configuredFavTeamsNorm || []).forEach(key => {
        if (!key || key.length < 3) return;
        if (key.includes('boca') || (key.includes('san martin') && key.includes('tucum'))) return;
        if (key.includes('inter miami')) pushFavSpec('usa.1', '20232');
        else if (key.includes('river')) pushFavSpec('arg.1', '16');
        else if (key.includes('independiente')) pushFavSpec('arg.1', '11');
        else if (key.includes('racing')) pushFavSpec('arg.1', '15');
        else if (key.includes('san lorenzo')) pushFavSpec('arg.1', '18');
        else if (key.includes('atletico tucuman') || key.includes('atl tucuman')) pushFavSpec('arg.1', '10481');
        else if (key.includes('real madrid')) pushFavSpec('esp.1', '86');
        else if (key.includes('barcelona')) pushFavSpec('esp.1', '83');
        else if (key === 'argentina') pushFavSpec('all', '202');
        else if (key === 'brasil' || key === 'brazil') pushFavSpec('all', '205');
        else if (key === 'espana' || key === 'spain') pushFavSpec('all', '164');
      });
      if (extraFavSpecs.length) {
        const favUrls = [];
        extraFavSpecs.forEach(sp => {
          favUrls.push(`https://site.api.espn.com/apis/site/v2/sports/soccer/all/teams/${sp.id}/schedule?fixture=true`);
          if (sp.lg && sp.lg !== 'all') {
            favUrls.push(`https://site.api.espn.com/apis/site/v2/sports/soccer/${sp.lg}/teams/${sp.id}/schedule`);
          }
        });
        const favRes = await mapLimit(favUrls, 4, u => safeNativeJson(u));
        const nextExtra = favRes.filter(d => d && Array.isArray(d.events) && d.events.length).map(d => ({ tag: 'FAV', data: d }));
        if (nextExtra.length) s.extraFavSchedules = nextExtra;
      } else {
        s.extraFavSchedules = [];
      }

      const histTasks = [];
      const pastCounts =   [6, 2, 1, 1, 1, 2, 2, 2, 1, 2, 2];
      const futureCounts = [4, 3, 2, 2, 2, 3, 2, 2, 3, 2, 4];
      s.argSlugs.forEach((slug, c) => {
        if (!s.argData[c]) return;
        extractCalendarDatesFromBoard(s.argData[c], pastCounts[c], futureCounts[c]).forEach(ymd => {
          histTasks.push({ list: 'arg', tag: s.argTags[c], arg1Only: slug === 'club.friendly' || slug === 'fifa.cwc', url: `https://site.api.espn.com/apis/site/v2/sports/soccer/${slug}/scoreboard?dates=${ymd}` });
        });
      });
      if (s.selData[6]) {
        extractCalendarDatesFromBoard(s.selData[6], 3, 5).forEach(ymd => {
          histTasks.push({ list: 'sel', tag: 'AMISTOSO', url: `https://site.api.espn.com/apis/site/v2/sports/soccer/fifa.friendly/scoreboard?dates=${ymd}` });
        });
      }
      for (let c = 2; c < s.eurSlugs.length; c++) {
        if (!s.eurData[c]) continue;
        extractCalendarDatesFromBoard(s.eurData[c], 0, 3).forEach(ymd => {
          histTasks.push({ list: 'eur', tag: s.eurTags[c], url: `https://site.api.espn.com/apis/site/v2/sports/soccer/${s.eurSlugs[c]}/scoreboard?dates=${ymd}` });
        });
      }
      for (let c = 0; c < s.otrosSlugs.length; c++) {
        if (!s.otrosData[c]) continue;
        extractCalendarDatesFromBoard(s.otrosData[c], 0, 5).forEach(ymd => {
          histTasks.push({ list: 'otros', tag: s.otrosTags[c], url: `https://site.api.espn.com/apis/site/v2/sports/soccer/${s.otrosSlugs[c]}/scoreboard?dates=${ymd}` });
        });
      }
      const nowLocal = new Date();
      for (let offset = 0; offset <= 14; offset++) {
        const dt = new Date(nowLocal.getFullYear(), nowLocal.getMonth(), nowLocal.getDate() + offset);
        const dow = dt.getDay();
        const ymd = fmtYmd(dt);
        if (dow === 2 || dow === 3) {
          histTasks.push({ list: 'eur', tag: 'CHAMPIONS', url: `https://site.api.espn.com/apis/site/v2/sports/soccer/uefa.champions/scoreboard?dates=${ymd}` });
        }
        if (dow === 4) {
          histTasks.push({ list: 'eur', tag: 'EUROPA LG', url: `https://site.api.espn.com/apis/site/v2/sports/soccer/uefa.europa/scoreboard?dates=${ymd}` });
        }
      }

      const fetched = await mapLimit(histTasks, 6, async (t) => {
        const d = await safeNativeJson(t.url);
        return (d && Array.isArray(d.events) && d.events.length) ? { list: t.list, tag: t.tag, arg1Only: !!t.arg1Only, data: d } : null;
      });
      const newArg = [], newSel = [], newEur = [], newOtros = [];
      fetched.forEach(item => {
        if (!item) return;
        if (item.list === 'arg') newArg.push({ tag: item.tag, arg1Only: !!item.arg1Only, data: item.data });
        else if (item.list === 'sel') newSel.push({ tag: item.tag, data: item.data });
        else if (item.list === 'eur') newEur.push({ tag: item.tag, data: item.data });
        else if (item.list === 'otros') newOtros.push({ tag: item.tag, data: item.data });
      });
      if (newArg.length) s.argHistory = newArg;
      if (newSel.length) s.selHistory = newSel;
      if (newEur.length) s.eurHistory = newEur;
      if (newOtros.length) s.otrosHistory = newOtros;
      s.historyTs = Date.now();
    }

    async function fetchStandaloneWidgets() {
      const s = standaloneState;
      if (s.inFlight) return null;
      s.inFlight = true;
      try {
        const geo = await ensureStandaloneGeo();
        const tasks = [];
        const doFullSweep = (s.fullSweepTs === 0 || (Date.now() - s.fullSweepTs) >= 90000);
        const onlyLive = !doFullSweep;

        if (!s.arg1TeamIds.length || (Date.now() - s.arg1TeamsTs) >= 21600000) {
          tasks.push(safeNativeJson('https://site.api.espn.com/apis/site/v2/sports/soccer/arg.1/teams?limit=50').then(tj => {
            try {
              const arr = tj && tj.sports && tj.sports[0] && tj.sports[0].leagues && tj.sports[0].leagues[0] && tj.sports[0].leagues[0].teams;
              if (Array.isArray(arr) && arr.length) {
                s.arg1TeamIds = arr.map(x => x && x.team && String(x.team.id || '')).filter(Boolean);
                s.arg1TeamsTs = Date.now();
              }
            } catch (e) {}
          }));
        }

        if (!s.weather || (Date.now() - s.weatherTs) >= 600000) {
          const wUrl = `https://api.open-meteo.com/v1/forecast?latitude=${encodeURIComponent(geo.lat)}&longitude=${encodeURIComponent(geo.lon)}&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day&hourly=temperature_2m,precipitation_probability,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,apparent_temperature_max,apparent_temperature_min,precipitation_probability_max,precipitation_sum,wind_speed_10m_max,uv_index_max,sunrise,sunset&timezone=auto&forecast_days=7`;
          tasks.push(safeNativeJson(wUrl).then(w => {
            if (w && w.current) { s.weather = w; s.weatherTs = Date.now(); }
          }));
        }

        const boardJobs = [];
        const queueGroup = (slugs, dataArr, liveArr) => {
          slugs.forEach((slug, i) => {
            if (onlyLive && !liveArr[i]) return;
            boardJobs.push(async () => {
              const d = await safeNativeJson(`https://site.api.espn.com/apis/site/v2/sports/soccer/${slug}/scoreboard`);
              if (d) dataArr[i] = d;
              liveArr[i] = boardHasLiveEvent(dataArr[i]);
            });
          });
        };
        queueGroup(s.argSlugs, s.argData, s.argLive);
        queueGroup(s.selSlugs, s.selData, s.selLive);
        queueGroup(s.eurSlugs, s.eurData, s.eurLive);
        queueGroup(s.otrosSlugs, s.otrosData, s.otrosLive);
        if (!onlyLive || s.arg2Live) {
          boardJobs.push(async () => {
            const d = await safeNativeJson('https://site.api.espn.com/apis/site/v2/sports/soccer/arg.2/scoreboard');
            if (d) s.arg2Board = d;
            s.arg2Live = !!(s.arg2Board && Array.isArray(s.arg2Board.events) && s.arg2Board.events.some(ev =>
              boardHasLiveEvent({ events: [ev] }) && JSON.stringify(ev).includes('"17814"')
            ));
          });
        }

        tasks.push(mapLimit(boardJobs, 6, fn => fn()));
        await Promise.all(tasks);
        if (doFullSweep) s.fullSweepTs = Date.now();

        const immediatePayload = buildStandaloneWidgetsPayload(geo.city);
        const needHistory = (s.historyTs === 0 || (Date.now() - s.historyTs) >= 900000);
        if (needHistory) {
          // Render live boards immediately on first cold start, then backfill history & team schedules in background
          if (s.historyTs === 0 && immediatePayload.ready) {
            lastWidgetsUpdatedAt = immediatePayload.updatedAt;
            renderWidgets(immediatePayload);
          }
          await fetchStandaloneHistoryAndTeams();
          return buildStandaloneWidgetsPayload(geo.city);
        }
        return immediatePayload;
      } finally {
        s.inFlight = false;
      }
    }

    async function fetchStandaloneLeague(slug) {
      const allowed = new Set([
        'arg.1', 'arg.copa', 'conmebol.libertadores', 'conmebol.sudamericana', 'bra.1',
        'fifa.world', 'conmebol.america', 'uefa.euro', 'global.finalissima', 'fifa.worldq.conmebol',
        'uefa.champions', 'uefa.europa', 'eng.1', 'esp.1', 'ita.1', 'ger.1'
      ]);
      if (!allowed.has(String(slug || '').toLowerCase())) {
        return { ok: false, error: 'Torneo no soportado' };
      }
      const [standings, standingsApertura, statistics, mainBoard] = await Promise.all([
        safeNativeJson(`https://site.api.espn.com/apis/v2/sports/soccer/${slug}/standings`),
        slug === 'arg.1' ? safeNativeJson('https://site.api.espn.com/apis/v2/sports/soccer/arg.1/standings?seasontype=1') : Promise.resolve(null),
        safeNativeJson(`https://site.api.espn.com/apis/site/v2/sports/soccer/${slug}/statistics`),
        safeNativeJson(`https://site.api.espn.com/apis/site/v2/sports/soccer/${slug}/scoreboard`)
      ]);

      const extraBoards = [];
      const fullCup = ['arg.copa', 'conmebol.libertadores', 'conmebol.sudamericana', 'fifa.world', 'conmebol.america', 'uefa.euro'].includes(slug);
      if (fullCup && mainBoard && mainBoard.season && mainBoard.season.year) {
        const yJson = await safeNativeJson(`https://site.api.espn.com/apis/site/v2/sports/soccer/${slug}/scoreboard?dates=${mainBoard.season.year}&limit=250`);
        if (yJson && Array.isArray(yJson.events) && yJson.events.length) extraBoards.push(yJson);
      }
      if (!extraBoards.length && mainBoard) {
        const past = slug === 'arg.1' ? 9 : 2;
        const future = slug === 'arg.1' ? 4 : 3;
        const dates = extractCalendarDatesFromBoard(mainBoard, past, future);
        const resArr = await mapLimit(dates, 5, ymd => safeNativeJson(`https://site.api.espn.com/apis/site/v2/sports/soccer/${slug}/scoreboard?dates=${ymd}`));
        resArr.forEach(d => { if (d && Array.isArray(d.events) && d.events.length) extraBoards.push(d); });
      }
      if (!extraBoards.length && (slug === 'uefa.champions' || slug === 'uefa.europa')) {
        const isUcl = slug === 'uefa.champions';
        const nowLocal = new Date();
        const dates = [];
        for (let offset = 0; offset <= 14; offset++) {
          const dt = new Date(nowLocal.getFullYear(), nowLocal.getMonth(), nowLocal.getDate() + offset);
          const dow = dt.getDay();
          const matchDay = isUcl ? (dow === 2 || dow === 3) : (dow === 4);
          if (matchDay) dates.push(fmtYmd(dt));
        }
        const resArr = await mapLimit(dates, 5, ymd => safeNativeJson(`https://site.api.espn.com/apis/site/v2/sports/soccer/${slug}/scoreboard?dates=${ymd}`));
        resArr.forEach(d => { if (d && Array.isArray(d.events) && d.events.length) extraBoards.push(d); });
      }

      return {
        ok: true,
        slug: slug,
        standings: standings,
        standingsApertura: standingsApertura,
        statistics: statistics,
        scoreboards: [mainBoard].concat(extraBoards)
      };
    }

    async function fetchStandaloneMatchSummary(eventId) {
      if (!/^\d{4,16}$/.test(String(eventId || ''))) {
        return { ok: false, error: 'ID inválido' };
      }
      const raw = await safeNativeJson('https://site.api.espn.com/apis/site/v2/sports/soccer/all/summary?event=' + encodeURIComponent(eventId));
      if (!raw) return { ok: false, error: 'Sin datos' };
      return { ok: true, summary: raw };
    }

    let widgetsInFlight = false;

    async function pollWidgets() {
      if (appHidden || document.hidden || widgetsInFlight) return;
      widgetsInFlight = true;
      let hasLive = false;
      let usedStandalone = false;
      let widgetsTimer = null;
      try {
        let w = null;
        if (IS_NATIVE_APK && pcOfflineMode) {
          usedStandalone = true;
          w = await fetchStandaloneWidgets();
        } else {
          try {
            const fetchOpts = { cache: 'no-store' };
            if (typeof AbortController !== 'undefined') {
              const ac = new AbortController();
              widgetsTimer = setTimeout(() => { try { ac.abort(); } catch (_) {} }, 10000);
              fetchOpts.signal = ac.signal;
            }
            const res = await apiFetch('/api/widgets', fetchOpts);
            if (widgetsTimer) { clearTimeout(widgetsTimer); widgetsTimer = null; }
            if (res.ok) w = await res.json();
            else throw new Error('HTTP ' + res.status);
          } catch (err) {
            if (widgetsTimer) { clearTimeout(widgetsTimer); widgetsTimer = null; }
            if (IS_NATIVE_APK) {
              usedStandalone = true;
              w = await fetchStandaloneWidgets();
            }
          }
        }
        if (w) {
          hasLive = !!(w && w.hasLive);
          if (w.ready && w.updatedAt !== lastWidgetsUpdatedAt) {
            lastWidgetsUpdatedAt = w.updatedAt;
            renderWidgets(w);
          }
        }
      } catch (e) {
      } finally {
        if (widgetsTimer) { clearTimeout(widgetsTimer); widgetsTimer = null; }
        widgetsInFlight = false;
      }
      clearTimeout(widgetsPollTimer);
      if (appHidden || document.hidden) return;
      const isEco = (typeof ecoModeOn !== 'undefined' && ecoModeOn);
      const nextMs = usedStandalone
        ? (hasLive ? (isEco ? 14000 : 10000) : (isEco ? 75000 : 60000))
        : (hasLive ? (currentPageIdx === 2 ? 5000 : 7000) : (isEco ? 45000 : 35000));
      widgetsPollTimer = setTimeout(pollWidgets, nextMs);
    }

    pollWidgets();

