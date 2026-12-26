    // ==================== VOICE COMMANDS (PHASE 1A · es-AR) ====================
    const VOICE_PROX_KEY = 'pcmon_voice_proximity_v1';
    const VOICE_DTAP_KEY = 'pcmon_voice_doubletap_v1';
    const VOICE_DTAP_MAX_MS = 380;
    const VOICE_DTAP_MOVE_PX = 32;
    const VOICE_DTAP_DEDUP_MS = 800;
    const VOICE_IGNORE_SELECTOR = 'button, a, input, select, #connBadge1, #connBadge2, .f-tab, .batt-pill, .hdr-action-btn, .sess-open-btn, .restore-matches-btn, .auto-rot-btn';

    function loadVoiceBoolPref(key, fallback) {
      try {
        const raw = localStorage.getItem(key);
        if (raw === null || raw === undefined || raw === '') return fallback;
        return raw === '1' || raw === 'true';
      } catch (e) {
        return fallback;
      }
    }

    function saveVoiceBoolPref(key, val) {
      try {
        localStorage.setItem(key, val ? '1' : '0');
      } catch (e) {}
    }

    let voiceProximityEnabled = loadVoiceBoolPref(VOICE_PROX_KEY, true);
    let voiceDoubleTapEnabled = loadVoiceBoolPref(VOICE_DTAP_KEY, true);
    let voiceOverlayHideTimer = null;
    let voiceDangerTimer = null;
    let voiceDangerAction = null;
    let voiceDangerLabel = '';
    let voiceDangerRemaining = 0;
    let voiceWebRec = null;
    let voiceLastSource = '';
    let voiceIsListening = false;

    function pushVoiceTriggersToNative() {
      if (IS_NATIVE_APK && window.PCMonitorNative && typeof window.PCMonitorNative.setVoiceTriggers === 'function') {
        try {
          window.PCMonitorNative.setVoiceTriggers(!!voiceProximityEnabled, !!voiceDoubleTapEnabled);
        } catch (e) {}
      }
    }

    function syncVoiceTriggersFromStorage() {
      voiceProximityEnabled = loadVoiceBoolPref(VOICE_PROX_KEY, true);
      voiceDoubleTapEnabled = loadVoiceBoolPref(VOICE_DTAP_KEY, true);
      pushVoiceTriggersToNative();
    }

    function applyServerVoiceConfig(cfg) {
      if (!cfg || typeof cfg !== 'object') return;
      let changed = false;
      if (typeof cfg.proximity === 'boolean' && cfg.proximity !== voiceProximityEnabled) {
        voiceProximityEnabled = cfg.proximity;
        saveVoiceBoolPref(VOICE_PROX_KEY, voiceProximityEnabled);
        changed = true;
      }
      if (typeof cfg.doubleTap === 'boolean' && cfg.doubleTap !== voiceDoubleTapEnabled) {
        voiceDoubleTapEnabled = cfg.doubleTap;
        saveVoiceBoolPref(VOICE_DTAP_KEY, voiceDoubleTapEnabled);
        changed = true;
      }
      if (changed) pushVoiceTriggersToNative();
    }

    // Push saved trigger settings immediately on boot (works offline too)
    pushVoiceTriggersToNative();

    // ==================== VOICE OVERLAY UI & DANGER COUNTDOWN ====================
    function clearVoiceTimers() {
      if (voiceOverlayHideTimer) {
        clearTimeout(voiceOverlayHideTimer);
        voiceOverlayHideTimer = null;
      }
    }

    function clearVoiceDangerCountdown() {
      if (voiceDangerTimer) {
        clearInterval(voiceDangerTimer);
        voiceDangerTimer = null;
      }
      voiceDangerAction = null;
      voiceDangerLabel = '';
      voiceDangerRemaining = 0;
    }

    function setVoiceOverlayState(mode, statusText, transcriptText, cancelText, autoHideMs) {
      const ov = document.getElementById('voiceOverlay');
      const st = document.getElementById('voiceStatus');
      const tr = document.getElementById('voiceTranscript');
      const btn = document.getElementById('voiceCancelBtn');
      if (!ov) return;
      clearVoiceTimers();
      ov.classList.remove('is-listening', 'is-ok', 'is-error', 'is-danger');
      if (mode === 'idle') {
        ov.classList.remove('show');
        return;
      }
      if (mode === 'listening') ov.classList.add('is-listening');
      else if (mode === 'ok') ov.classList.add('is-ok');
      else if (mode === 'error') ov.classList.add('is-error');
      else if (mode === 'danger') ov.classList.add('is-danger');

      if (st) st.textContent = statusText || '';
      if (tr) tr.textContent = transcriptText || '';
      if (btn) {
        btn.textContent = cancelText || 'Cerrar';
        btn.style.display = (mode === 'ok' && !cancelText) ? 'none' : '';
      }
      ov.classList.add('show');
      if (autoHideMs && autoHideMs > 0) {
        voiceOverlayHideTimer = setTimeout(function () {
          voiceOverlayHideTimer = null;
          if (!voiceDangerTimer && !voiceIsListening) {
            ov.classList.remove('show', 'is-listening', 'is-ok', 'is-error', 'is-danger');
          }
        }, autoHideMs);
      }
    }

    function startVoiceDangerCountdown(actionId, verbLabel) {
      clearVoiceDangerCountdown();
      clearVoiceTimers();
      if (typeof pcOfflineMode !== 'undefined' && pcOfflineMode) {
        return { ok: false, message: 'La PC está apagada o sin conexión' };
      }
      voiceDangerAction = actionId;
      voiceDangerLabel = verbLabel;
      voiceDangerRemaining = 5;

      const fill = document.getElementById('voiceDangerFill');
      if (fill) {
        fill.style.transition = 'none';
        fill.style.width = '100%';
        void fill.offsetWidth;
        fill.style.transition = 'width 950ms linear';
      }

      const renderTick = function () {
        const msg = voiceDangerLabel + ' en ' + voiceDangerRemaining + 's · Tocá para cancelar';
        setVoiceOverlayState('danger', 'Confirmación de energía', msg, 'Cancelar', 0);
        if (fill) {
          const pct = Math.max(0, ((voiceDangerRemaining - 1) / 5) * 100);
          fill.style.width = pct + '%';
        }
      };

      renderTick();
      voiceDangerTimer = setInterval(function () {
        voiceDangerRemaining -= 1;
        if (voiceDangerRemaining <= 0) {
          const runAct = voiceDangerAction;
          const runLbl = voiceDangerLabel;
          clearVoiceDangerCountdown();
          if (isPcOfflineNow()) {
            setVoiceOverlayState('error', 'Cancelado', 'La PC se desconectó · acción cancelada', 'Cerrar', 2600);
            return;
          }
          setVoiceOverlayState('ok', 'Ejecutando', runLbl + '...', '', 2000);
          if (runAct && typeof execPower === 'function') {
            execPower(runAct);
          }
          return;
        }
        renderTick();
      }, 1000);

      return { ok: true, danger: true, message: verbLabel + ' en 5s' };
    }

    function cancelVoiceOverlay() {
      if (voiceDangerTimer) {
        clearVoiceDangerCountdown();
        setVoiceOverlayState('ok', 'Cancelado', 'Acción de energía cancelada', '', 1500);
        nativeVibrate('voice_soft', [18]);
        return;
      }
      voicePendingGamesSeq++;
      voiceIsListening = false;
      if (IS_NATIVE_APK && window.PCMonitorNative && typeof window.PCMonitorNative.stopVoiceCommand === 'function') {
        try { window.PCMonitorNative.stopVoiceCommand(); } catch (e) {}
      }
      if (voiceWebRec) {
        try { voiceWebRec.abort(); } catch (e) {}
        voiceWebRec = null;
      }
      setVoiceOverlayState('idle', '', '', '', 0);
    }

    // ==================== TEXT NORMALIZATION & SPANISH NUMBERS ====================
    const ES_UNITS = {
      cero: 0, uno: 1, dos: 2, tres: 3, cuatro: 4, cinco: 5,
      seis: 6, siete: 7, ocho: 8, nueve: 9, diez: 10,
      once: 11, doce: 12, trece: 13, catorce: 14, quince: 15,
      dieciseis: 16, diecisiete: 17, dieciocho: 18, diecinueve: 19,
      veinte: 20, veintiuno: 21, veintiun: 21, veintidos: 22, veintitres: 23,
      veinticuatro: 24, veinticinco: 25, veintiseis: 26, veintisiete: 27,
      veintiocho: 28, veintinueve: 29
    };
    const ES_TENS = {
      treinta: 30, cuarenta: 40, cincuenta: 50, sesenta: 60,
      setenta: 70, ochenta: 80, noventa: 90
    };

    function stripDiacritics(s) {
      let out = String(s || '').toLowerCase();
      try {
        out = out.normalize('NFD').replace(/[\u0300-\u036f]/g, '');
      } catch (e) {
        out = out
          .replace(/[áàäâ]/g, 'a')
          .replace(/[éèëê]/g, 'e')
          .replace(/[íìïî]/g, 'i')
          .replace(/[óòöô]/g, 'o')
          .replace(/[úùüû]/g, 'u')
          .replace(/ñ/g, 'n');
      }
      return out;
    }

    function convertSpanishNumberWords(s) {
      let out = ' ' + s + ' ';
      // Common duration idioms first
      out = out.replace(/\buna hora y media\b/g, '90 minutos');
      out = out.replace(/\bdos horas y media\b/g, '150 minutos');
      out = out.replace(/\btres horas y media\b/g, '210 minutos');
      out = out.replace(/\bmedia hora\b/g, '30 minutos');
      out = out.replace(/\bcuarto de hora\b/g, '15 minutos');
      out = out.replace(/\bun cuarto de hora\b/g, '15 minutos');
      out = out.replace(/\bcien\b/g, '100');
      out = out.replace(/\bciento\b/g, '100');

      // Compound tens: "treinta y cinco" -> "35"
      out = out.replace(/\b(treinta|cuarenta|cincuenta|sesenta|setenta|ochenta|noventa)\s+y\s+(uno|un|dos|tres|cuatro|cinco|seis|siete|ocho|nueve)\b/g, function (_, t, u) {
        const uv = (u === 'un') ? 1 : ES_UNITS[u];
        return String(ES_TENS[t] + uv);
      });

      // Standalone tens
      out = out.replace(/\b(treinta|cuarenta|cincuenta|sesenta|setenta|ochenta|noventa)\b/g, function (_, t) {
        return String(ES_TENS[t]);
      });

      // 0..29
      out = out.replace(/\b(cero|uno|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez|once|doce|trece|catorce|quince|dieciseis|diecisiete|dieciocho|diecinueve|veinte|veintiuno|veintiun|veintidos|veintitres|veinticuatro|veinticinco|veintiseis|veintisiete|veintiocho|veintinueve)\b/g, function (_, w) {
        return String(ES_UNITS[w]);
      });

      // Contextual "un"/"una" -> "1" only before unit words
      out = out.replace(/\b(un|una)\s+(hora|horas|minuto|minutos|grado|grados|canal|canales|punto|puntos|paso|pasos|vez|veces)\b/g, '1 $2');
      return out.trim().replace(/\s+/g, ' ');
    }

    function normalizeVoiceText(raw) {
      let s = stripDiacritics(raw);
      s = s.replace(/por\s+ciento/g, '%');
      s = s.replace(/°/g, ' ');
      s = s.replace(/[^a-z0-9%\s]/g, ' ');
      s = s.replace(/\s+/g, ' ').trim();
      s = convertSpanishNumberWords(s);
      return s;
    }

    function clampInt(n, lo, hi) {
      const v = Math.round(Number(n));
      if (isNaN(v)) return lo;
      return Math.max(lo, Math.min(hi, v));
    }

    // ==================== CATEGORY HELPERS ====================
    function isPcOfflineNow() {
      return (typeof pcOfflineMode !== 'undefined' && !!pcOfflineMode);
    }

    function offlineErrResult(what) {
      return { ok: false, message: 'PC apagada · ' + (what || 'requiere conexión') };
    }

    function sendTvIrRepeat(cmd, count) {
      const n = clampInt(count || 1, 1, 5);
      if (typeof sendIrTvCmd !== 'function') {
        return { ok: false, message: 'Control IR no disponible' };
      }
      if (!IS_NATIVE_APK || !window.PCMonitorNative || typeof window.PCMonitorNative.sendTvIr !== 'function') {
        return { ok: false, message: 'Disponible solo en la App Android (IR)' };
      }
      sendIrTvCmd(cmd, null);
      for (let i = 1; i < n; i++) {
        (function (step) {
          setTimeout(function () {
            try { sendIrTvCmd(cmd, null); } catch (e) {}
          }, step * 170);
        })(i);
      }
      return { ok: true };
    }

    function applyVoiceAcState(powerOn, msg) {
      if (typeof acState === 'undefined' || !acState) {
        return { ok: false, message: 'Estado del aire no disponible' };
      }
      if (typeof saveAcState === 'function') saveAcState();
      if (typeof renderAcRemoteUI === 'function') renderAcRemoteUI();
      if (!IS_NATIVE_APK || !window.PCMonitorNative || typeof window.PCMonitorNative.sendAcGreeFull !== 'function') {
        return { ok: false, message: 'Disponible solo en la App Android (IR)' };
      }
      if (typeof transmitAcState === 'function') {
        transmitAcState(!!powerOn, null, msg || '');
      }
      return { ok: true, message: msg || (powerOn ? 'Aire encendido' : 'Aire apagado') };
    }

    function scheduleVoiceAcTimer(action, totalMinutes) {
      if (!IS_NATIVE_APK || !window.PCMonitorNative || typeof window.PCMonitorNative.setAcTimer !== 'function') {
        return { ok: false, message: 'Timer disponible solo en App Android (IR)' };
      }
      const mins = clampInt(totalMinutes, 1, 720);
      try {
        const raw = window.PCMonitorNative.setAcTimer(
          action, mins,
          acState.mode, acState.temp, acState.fan,
          !!acState.swing, !!acState.turbo, !!acState.light, !!acState.xfan
        );
        const res = JSON.parse(raw || '{}');
        if (res && res.ok) {
          if (typeof refreshAcTimerBadge === 'function') refreshAcTimerBadge();
          if (typeof renderAcTimerModal === 'function') renderAcTimerModal();
          const verb = action === 'on' ? 'Encender' : 'Apagar';
          const eta = (typeof fmtAcClock === 'function' && res.triggerAt) ? (' (' + fmtAcClock(res.triggerAt) + ')') : '';
          return { ok: true, message: 'Timer aire: ' + verb + ' en ' + mins + 'm' + eta };
        }
        return { ok: false, message: (res && res.message) ? res.message : 'No se pudo programar el timer' };
      } catch (e) {
        return { ok: false, message: 'Error al programar el timer del aire' };
      }
    }

    function cancelVoiceAcTimer() {
      if (!IS_NATIVE_APK || !window.PCMonitorNative || typeof window.PCMonitorNative.cancelAcTimer !== 'function') {
        return { ok: false, message: 'Timer disponible solo en App Android (IR)' };
      }
      try {
        window.PCMonitorNative.cancelAcTimer();
        if (typeof refreshAcTimerBadge === 'function') refreshAcTimerBadge();
        if (typeof renderAcTimerModal === 'function') renderAcTimerModal();
        return { ok: true, message: 'Temporizador del aire cancelado' };
      } catch (e) {
        return { ok: false, message: 'No se pudo cancelar el timer' };
      }
    }

    function setVoicePcVolume(pct) {
      if (isPcOfflineNow()) return offlineErrResult('no se puede cambiar el volumen');
      const v = clampInt(pct, 0, 100);
      const slider = document.getElementById('volSlider');
      const valEl = document.getElementById('volVal');
      if (slider) slider.value = String(v);
      if (valEl) valEl.textContent = v + '%';
      if (typeof updateVolSliderFill === 'function') updateVolSliderFill(v);
      apiFetch('/api/volume?level=' + encodeURIComponent(String(v)), { method: 'POST' }).catch(function () {});
      return { ok: true, message: 'Volumen PC al ' + v + '%' };
    }

    function setVoicePcMute(wantMute) {
      if (isPcOfflineNow()) return offlineErrResult('no se puede silenciar la PC');
      const curMuted = !!(typeof lastStatsData !== 'undefined' && lastStatsData && lastStatsData.audio && lastStatsData.audio.muted);
      if (wantMute === true && curMuted) return { ok: true, message: 'La PC ya está silenciada' };
      if (wantMute === false && !curMuted) return { ok: true, message: 'El audio de la PC ya está activo' };
      apiFetch('/api/volume/mute', { method: 'POST' })
        .then(function (r) { return r.json(); })
        .then(function (d) {
          if (d && typeof d.muted === 'boolean' && typeof updateVolMuteUI === 'function') {
            updateVolMuteUI(d.muted);
          }
        })
        .catch(function () {});
      const label = (wantMute === true) ? 'PC silenciada' : ((wantMute === false) ? 'Audio PC activado' : (curMuted ? 'Audio PC activado' : 'PC silenciada'));
      return { ok: true, message: label };
    }

    function setVoiceMicMute(wantMute) {
      if (isPcOfflineNow()) return offlineErrResult('no se puede cambiar el micrófono');
      const curMuted = !!(typeof lastStatsData !== 'undefined' && lastStatsData && lastStatsData.audio && lastStatsData.audio.micMuted);
      if (wantMute === true && curMuted) return { ok: true, message: 'Micrófono ya silenciado' };
      if (wantMute === false && !curMuted) return { ok: true, message: 'Micrófono ya activo' };
      runAction('mutemic');
      return { ok: true, message: (wantMute === true) ? 'Micrófono silenciado' : ((wantMute === false) ? 'Micrófono activado' : 'Alternando micrófono') };
    }

    const VOICE_APP_ALIASES = {
      stremio: ['stremio', 'estremio', 'stremiu', 'estremiu', 'peliculas', 'series'],
      discord: ['discord', 'discor', 'discorc', 'discort'],
      ytmusic: ['yt music', 'ytmusic', 'youtube music', 'youtube musica', 'musica youtube', 'yutu music', 'i t music', 'y t music', 'music'],
      whatsapp: ['whatsapp', 'whatsapp web', 'wasap', 'guasa', 'guasap', 'wsp', 'wp', 'mensajes'],
      taskmgr: ['tareas', 'administrador de tareas', 'task manager', 'taskmgr', 'procesos'],
      explorer: ['explorador', 'explorador de archivos', 'archivos', 'carpetas', 'mi pc'],
      calc: ['calculadora', 'calc'],
      notepad: ['bloc de notas', 'notepad', 'notas', 'editor'],
      settings: ['ajustes', 'configuracion', 'settings', 'opciones windows'],
      bluetooth: ['bluetooth', 'bt', 'bluetooh', 'blutu', 'blutut', 'blutuz', 'blue tooth'],
      screenshot: ['captura', 'captura de pantalla', 'screenshot', 'print'],
      snip: ['recorte', 'recortes', 'herramienta de recorte', 'snip'],
      clipboard: ['portapapeles', 'clipboard'],
      desktop: ['escritorio', 'mostrar escritorio', 'desktop'],
      games: ['juegos', 'juego', 'biblioteca', 'biblioteca de juegos', 'games'],
      audiohub: ['audio hub', 'hub de audio', 'mezclador', 'salidas de audio', 'mixer'],
      power: ['energia', 'menu de energia', 'apagado'],
      chrome: ['chrome', 'google chrome', 'navegador', 'internet', 'crom', 'crome'],
      spotify: ['spotify', 'espotifai', 'spotifai', 'spotifi'],
      youtube: ['youtube', 'you tube', 'yt', 'yutu', 'yutub', 'yutube'],
      twitch: ['twitch', 'tuich', 'twich'],
      downloads: ['descargas', 'downloads'],
      swgoh: ['swgoh', 'star wars', 'estar wars', 'galaxy of heroes', 'sw goh', 'eswgoh'],
      steam: ['steam', 'estim', 'stim'],
      xbox: ['xbox', 'exbox', 'ekisbox', 'game pass', 'gamepass'],
      epic: ['epic', 'epic games', 'epik'],
      ea: ['ea', 'ea app', 'origin'],
      ubisoft: ['ubisoft', 'uplay'],
      pip: ['vista cine', 'modo cine', 'pip', 'imagen en imagen'],
      switchaudio: ['salida de audio', 'cambiar audio', 'switch audio'],
      flux: ['flux', 'f lux', 'eflux', 'flax', 'ef lux'],
      antigravity: ['antigravity', 'anti gravity', 'antigravedad', 'anti gravedad', 'anti graviti']
    };

    const VOICE_GAME_ALIASES = {
      efootball: ['efootball', 'e football', 'e futbol', 'efutbol', 'i futbol', 'ifutbol', 'y futbol', 'yfutbol', 'i football', 'y football', 'es futbol', 'en futbol', 'el futbol', 'football', 'pes', 'pro evolution', 'pro evolution soccer'],
      ageofempires: ['age of empires', 'age of empire', 'age of empires 2', 'eich of empires', 'eish of empires', 'esh of empires', 'aoe', 'aoe 2', 'age'],
      hogwartslegacy: ['hogwarts', 'hogwarts legacy', 'howards', 'howard', 'howards legacy', 'joguarts', 'joguar', 'hoguar', 'harry potter'],
      hollowknightsilksong: ['hollow knight', 'hollow knight silksong', 'silksong', 'silk song', 'silsong', 'sil song', 'holo nait', 'jolo nait', 'hollow night', 'hollow'],
      projectzomboid: ['project zomboid', 'proyect zomboid', 'proyecto zomboid', 'zomboid', 'somboid', 'zomboi', 'project somboid'],
      shapez2: ['shapez', 'shapez 2', 'shapes', 'shapes 2', 'sheips', 'sheips 2', 'chapes', 'shapez factory'],
      slaythespire: ['slay the spire', 'slay spire', 'sley de spair', 'sley the spire', 'spire', 'spair'],
      swgoh: ['swgoh', 'star wars', 'estar wars', 'galaxy of heroes', 'galaxia de heroes', 'star wars galaxy', 'sw goh', 'eswgoh'],
      morrowind: ['morrowind', 'morowind', 'morowin', 'elder scrolls', 'elder scroll', 'elder scrolls 3'],
      thewitcher2: ['the witcher', 'the witcher 2', 'witcher', 'witcher 2', 'wicher', 'wicher 2', 'de wicher', 'guicher', 'wisher'],
      vampiresurvivors: ['vampire survivors', 'vampire survivor', 'vampir survivor', 'vampires', 'vampiros', 'vampire', 'bampair'],
      deeprockgalactic: ['deep rock', 'deep rock galactic', 'dip rock', 'dip roc', 'deep rock survivor', 'rock galactic'],
      deepcorp: ['deep corp', 'dip corp', 'deep core', 'dip cor'],
      findtheneedle: ['find the needle', 'fain de nidel', 'needle', 'nidel'],
      noasteroids: ['no asteroids', 'asteroids', 'asteroides', 'no asteroides'],
      planbterraform: ['plan b', 'plan b terraform', 'plan be', 'terraform'],
      balatro: ['balatro', 'baladro', 'valatro'],
      brotato: ['brotato', 'brotado', 'potato'],
      counterstrike: ['counter strike', 'counter', 'caunter', 'cs', 'cs2', 'csgo', 'cs go'],
      minecraft: ['minecraft', 'maincraft', 'maincra', 'maincraf'],
      fortnite: ['fortnite', 'fornait', 'fornite', 'fortnait'],
      valorant: ['valorant', 'balorant', 'valo'],
      gta: ['gta', 'gta 5', 'gta v', 'grand theft auto'],
      leagueoflegends: ['league of legends', 'lol', 'liga de leyendas', 'lig of leyends'],
      rocketleague: ['rocket league', 'roket lig', 'rocket', 'roket'],
      eafc: ['ea fc', 'fc 24', 'fc 25', 'fc 26', 'fifa'],
      eldenring: ['elden ring', 'elden'],
      cyberpunk: ['cyberpunk', 'ciberpunk', 'cyberpunk 2077', 'saiberpunk'],
      skyrim: ['skyrim', 'eskairim', 'skairim'],
      fallout: ['fallout', 'folaut', 'falaut'],
      stardewvalley: ['stardew valley', 'stardew', 'estardiu', 'stardiu'],
      terraria: ['terraria', 'teraria'],
      hades: ['hades', 'ades'],
      cuphead: ['cuphead', 'capjed', 'kapjed'],
      celeste: ['celeste'],
      baldursgate: ['baldurs gate', 'baldur', 'baldurs', 'bg3'],
      residentevil: ['resident evil', 'resident', 'residen evil'],
      palworld: ['palworld', 'pal world', 'palguorld'],
      helldivers: ['helldivers', 'helldivers 2', 'jeldaibers']
    };

    const VOICE_GENERIC_TOKENS = {
      the: true, of: true, de: true, la: true, el: true, los: true, las: true,
      edition: true, definitive: true, enhanced: true, web: true, app: true,
      game: true, games: true, factory: true
    };

    const VOICE_PHONETIC_WORDS = [
      [/\bfootball\b/g, 'futbol'],
      [/\bknight\b/g, 'nait'],
      [/\bnight\b/g, 'nait'],
      [/\blight\b/g, 'lait'],
      [/\bfight\b/g, 'fait'],
      [/\bright\b/g, 'rait'],
      [/\bhigh\b/g, 'jai'],
      [/\bhollow\b/g, 'olo'],
      [/\b(?:hogwarts|howards|joguarts)\b/g, 'oguarts'],
      [/\b(?:witcher|wicher|guicher|wisher)\b/g, 'uicher'],
      [/\bwitch\b/g, 'uich'],
      [/\bwatch\b/g, 'uoch'],
      [/\b(?:slay|sley)\b/g, 'slei'],
      [/\b(?:spire|spair)\b/g, 'spair'],
      [/\b(?:vampire|bampair)\b/g, 'bampair'],
      [/\b(?:survivors|survivor)\b/g, 'surbaibor'],
      [/\b(?:zomboid|somboid|zomboi)\b/g, 'somboid'],
      [/\b(?:project|proyect|proyecto)\b/g, 'proyekt'],
      [/\b(?:shapez|shapes|sheips|chapes)\b/g, 'sheip'],
      [/\b(?:deep|dip)\b/g, 'dip'],
      [/\b(?:rock|roc)\b/g, 'rok'],
      [/\b(?:needle|nidel)\b/g, 'nidel'],
      [/\b(?:find|fain)\b/g, 'fain'],
      [/\b(?:legacy|legasi)\b/g, 'legasi'],
      [/\b(?:gravity|graviti|gravedad)\b/g, 'grabiti'],
      [/\b(?:factory|faktori)\b/g, 'faktori'],
      [/\b(?:empires|empire|empair)\b/g, 'empair'],
      [/\b(?:age|eich|eish|esh)\b/g, 'eich'],
      [/\b(?:morrowind|morowind|morowin)\b/g, 'morouind'],
      [/\b(?:scrolls|scroll)\b/g, 'skrol'],
      [/\b(?:silksong|silsong)\b/g, 'silksong'],
      [/\b(?:asteroids|asteroides)\b/g, 'asteroid'],
      [/\b(?:bluetooth|blutu|blutut|blutuz)\b/g, 'blutut'],
      [/\b(?:whatsapp|wasap|guasa|guasap)\b/g, 'uasap'],
      [/\b(?:youtube|yutu|yutub|yutube)\b/g, 'yutub'],
      [/\b(?:music|musica|miusik)\b/g, 'miusik'],
      [/\b(?:chrome|crom|crome)\b/g, 'krom'],
      [/\b(?:spotify|espotifai|spotifai|spotifi)\b/g, 'spotifai'],
      [/\b(?:twitch|tuich|twich)\b/g, 'tuich'],
      [/\b(?:steam|estim|stim)\b/g, 'stim'],
      [/\b(?:xbox|exbox|ekisbox)\b/g, 'eksboks'],
      [/\b(?:minecraft|maincraft|maincra)\b/g, 'mainkraft'],
      [/\b(?:fortnite|fornait|fornite)\b/g, 'fornait'],
      [/\b(?:counter|caunter)\b/g, 'kaunter'],
      [/\b(?:flux|flax|eflux)\b/g, 'fluks']
    ];

    function normalizeRomanNumerals(norm) {
      let out = String(norm || '').trim();
      if (!out) return '';
      const map = { ii: '2', iii: '3', iv: '4', vi: '6' };
      const re = /\b([a-z0-9]+)\s+(ii|iii|iv|vi)\b/g;
      out = out.replace(re, function (_, prev, rom) { return prev + ' ' + map[rom]; });
      out = out.replace(re, function (_, prev, rom) { return prev + ' ' + map[rom]; });
      return out;
    }

    function compactVoiceKey(norm) {
      return String(norm || '').replace(/\s+/g, '');
    }

    function phoneticVoiceText(norm) {
      let s = normalizeRomanNumerals(norm);
      if (!s) return '';
      for (let i = 0; i < VOICE_PHONETIC_WORDS.length; i++) {
        s = s.replace(VOICE_PHONETIC_WORDS[i][0], VOICE_PHONETIC_WORDS[i][1]);
      }
      const parts = s.split(/\s+/);
      const out = [];
      for (let i = 0; i < parts.length; i++) {
        let t = parts[i];
        if (!t) continue;
        t = t.replace(/^es([bcdfghjklmnpqrstvwxyz])/, '$1');
        t = t.replace(/ph/g, 'f');
        t = t.replace(/ck/g, 'k');
        t = t.replace(/qu/g, 'k');
        t = t.replace(/c(?=[ei])/g, 's');
        t = t.replace(/c/g, 'k');
        t = t.replace(/th/g, 't');
        t = t.replace(/sh/g, 's');
        t = t.replace(/oo/g, 'u');
        t = t.replace(/ee/g, 'i');
        t = t.replace(/ea/g, 'i');
        t = t.replace(/ow/g, 'o');
        t = t.replace(/v/g, 'b');
        t = t.replace(/z/g, 's');
        t = t.replace(/y/g, 'i');
        t = t.replace(/w/g, 'u');
        t = t.replace(/h/g, '');
        t = t.replace(/([a-z])\1+/g, '$1');
        if (t) out.push(t);
      }
      return out.join(' ');
    }

    function boundedEditDistance(a, b, maxDist) {
      const la = a.length;
      const lb = b.length;
      if (Math.abs(la - lb) > maxDist) return maxDist + 1;
      if (la === 0) return lb <= maxDist ? lb : maxDist + 1;
      if (lb === 0) return la <= maxDist ? la : maxDist + 1;
      let prev = new Array(lb + 1);
      let curr = new Array(lb + 1);
      for (let j = 0; j <= lb; j++) prev[j] = j;
      for (let i = 1; i <= la; i++) {
        curr[0] = i;
        let rowMin = curr[0];
        const ca = a.charCodeAt(i - 1);
        for (let j = 1; j <= lb; j++) {
          const cost = (ca === b.charCodeAt(j - 1)) ? 0 : 1;
          const del = prev[j] + 1;
          const ins = curr[j - 1] + 1;
          const sub = prev[j - 1] + cost;
          let v = del < ins ? del : ins;
          if (sub < v) v = sub;
          curr[j] = v;
          if (v < rowMin) rowMin = v;
        }
        if (rowMin > maxDist) return maxDist + 1;
        const tmp = prev;
        prev = curr;
        curr = tmp;
      }
      return prev[lb] <= maxDist ? prev[lb] : maxDist + 1;
    }

    function isVoicePlayVerb(verb) {
      return verb === 'juga' || verb === 'jugar' || verb === 'juega';
    }

    function scoreVoiceSingleQuery(qNorm, cNorm, cCompact, cPhon, cPhonCompact, cTokens, cPhonTokens, aliases, verb) {
      if (!qNorm) return 0;
      const qCompact = compactVoiceKey(qNorm);
      const qPhon = phoneticVoiceText(qNorm);
      const qPhonCompact = compactVoiceKey(qPhon);
      const qTokens = qNorm.split(/\s+/).filter(Boolean);
      const qPhonTokens = qPhon ? qPhon.split(/\s+/).filter(Boolean) : [];
      let best = 0;

      if (cNorm && qNorm === cNorm) return 100;
      if (cCompact && qCompact && qCompact === cCompact) best = Math.max(best, 98);

      if (Array.isArray(aliases)) {
        for (let i = 0; i < aliases.length; i++) {
          const alNorm = normalizeRomanNumerals(normalizeVoiceText(aliases[i]));
          if (!alNorm) continue;
          const alCompact = compactVoiceKey(alNorm);
          if (qNorm === alNorm || (qCompact && alCompact && qCompact === alCompact)) {
            best = Math.max(best, 95);
            break;
          }
        }
      }

      if (cPhonCompact && qPhonCompact && qPhonCompact === cPhonCompact) {
        best = Math.max(best, 92);
      }

      // Contiguous phonetic token span match (min 2 tokens or 1 token of length >= 5)
      if (qPhonTokens.length > 0 && cPhonTokens.length >= qPhonTokens.length) {
        const spanOk = (qPhonTokens.length >= 2) || (qPhonTokens[0].length >= 5);
        if (spanOk) {
          for (let start = 0; start <= cPhonTokens.length - qPhonTokens.length; start++) {
            let allEq = true;
            for (let k = 0; k < qPhonTokens.length; k++) {
              if (cPhonTokens[start + k] !== qPhonTokens[k]) {
                allEq = false;
                break;
              }
            }
            if (allEq) {
              best = Math.max(best, 88);
              break;
            }
          }
        }
      }

      // Contextual "jugá al fútbol" -> eFootball
      if (isVoicePlayVerb(verb) && qNorm === 'futbol' && cCompact.indexOf('efootball') !== -1) {
        best = Math.max(best, 82);
      }

      // Prefix match (normalized or compact, >= 3 chars)
      if (qCompact.length >= 3 && ((cNorm && cNorm.indexOf(qNorm) === 0) || (cCompact && cCompact.indexOf(qCompact) === 0))) {
        best = Math.max(best, 80);
      }

      // Exact single distinctive token match (length >= 4)
      if (qTokens.length === 1 && qTokens[0].length >= 4 && !VOICE_GENERIC_TOKENS[qTokens[0]]) {
        for (let i = 0; i < cTokens.length; i++) {
          if (cTokens[i] === qTokens[0] && !VOICE_GENERIC_TOKENS[cTokens[i]]) {
            best = Math.max(best, 75);
            break;
          }
        }
      }
      if (best < 75 && qPhonTokens.length === 1 && qPhonTokens[0].length >= 4 && !VOICE_GENERIC_TOKENS[qTokens[0] || '']) {
        for (let i = 0; i < cPhonTokens.length; i++) {
          if (cPhonTokens[i] === qPhonTokens[0]) {
            best = Math.max(best, 75);
            break;
          }
        }
      }

      // Substring match (normalized / compact / phonetic, >= 4 chars)
      if (qCompact.length >= 4) {
        if ((cNorm && cNorm.indexOf(qNorm) !== -1) ||
            (cCompact && cCompact.indexOf(qCompact) !== -1) ||
            (cPhonCompact && qPhonCompact.length >= 4 && cPhonCompact.indexOf(qPhonCompact) !== -1)) {
          best = Math.max(best, 72);
        }
      }
      if (cCompact.length >= 4 && ((cNorm && qNorm.indexOf(cNorm) !== -1) || qCompact.indexOf(cCompact) !== -1)) {
        best = Math.max(best, 72);
      }

      // Bounded Levenshtein fuzzy matching (only len >= 4)
      if (best < 74 && qCompact.length >= 4) {
        const fuzzyTargets = [];
        if (cCompact) fuzzyTargets.push([qCompact, cCompact]);
        if (qPhonCompact && cPhonCompact) fuzzyTargets.push([qPhonCompact, cPhonCompact]);
        for (let i = 0; i < cTokens.length; i++) {
          if (cTokens[i].length >= 4 && !VOICE_GENERIC_TOKENS[cTokens[i]]) {
            fuzzyTargets.push([qCompact, cTokens[i]]);
          }
          if (i + 1 < cTokens.length) {
            const pair = cTokens[i] + cTokens[i + 1];
            if (pair.length >= 4) fuzzyTargets.push([qCompact, pair]);
          }
        }
        for (let i = 0; i < cPhonTokens.length; i++) {
          if (cPhonTokens[i].length >= 4 && qPhonCompact) {
            fuzzyTargets.push([qPhonCompact, cPhonTokens[i]]);
          }
          if (i + 1 < cPhonTokens.length && qPhonCompact) {
            const pPair = cPhonTokens[i] + cPhonTokens[i + 1];
            if (pPair.length >= 4) fuzzyTargets.push([qPhonCompact, pPair]);
          }
        }
        for (let i = 0; i < fuzzyTargets.length; i++) {
          const a = fuzzyTargets[i][0];
          const b = fuzzyTargets[i][1];
          const refLen = Math.max(a.length, b.length);
          if (refLen < 4) continue;
          const maxDist = refLen <= 5 ? 1 : (refLen <= 9 ? 2 : Math.min(3, Math.floor(refLen * 0.28)));
          const dist = boundedEditDistance(a, b, maxDist);
          if (dist <= maxDist) {
            const fScore = Math.max(62, 74 - dist * 4);
            if (fScore > best) best = fScore;
          }
        }
      }

      return best;
    }

    function scoreVoiceCandidate(queryNorm, rawBeforeArticle, candTitle, aliasList, verb) {
      const cNorm = normalizeRomanNumerals(normalizeVoiceText(candTitle || ''));
      const cCompact = compactVoiceKey(cNorm);
      const cPhon = phoneticVoiceText(cNorm);
      const cPhonCompact = compactVoiceKey(cPhon);
      const cTokens = cNorm ? cNorm.split(/\s+/).filter(Boolean) : [];
      const cPhonTokens = cPhon ? cPhon.split(/\s+/).filter(Boolean) : [];

      const q1 = normalizeRomanNumerals(queryNorm || '');
      let best = scoreVoiceSingleQuery(q1, cNorm, cCompact, cPhon, cPhonCompact, cTokens, cPhonTokens, aliasList, verb);

      const q2 = normalizeRomanNumerals(rawBeforeArticle || '');
      if (q2 && q2 !== q1) {
        const s2 = scoreVoiceSingleQuery(q2, cNorm, cCompact, cPhon, cPhonCompact, cTokens, cPhonTokens, aliasList, verb);
        if (s2 > best) best = s2;
      }

      return best >= 60 ? best : 0;
    }

    function collectUniqueAliases(lists) {
      const out = [];
      const seen = {};
      for (let i = 0; i < lists.length; i++) {
        const arr = lists[i];
        if (!Array.isArray(arr)) continue;
        for (let j = 0; j < arr.length; j++) {
          const item = String(arr[j] || '').trim();
          if (item && !seen[item]) {
            seen[item] = true;
            out.push(item);
          }
        }
      }
      return out;
    }

    function collectButtonAliases(btn) {
      const bid = String(btn.id || '').toLowerCase();
      const strippedBid = bid.replace(/^(?:preset|custom|macro)_/, '');
      const lblCompact = compactVoiceKey(normalizeRomanNumerals(normalizeVoiceText(btn.label || '')));
      return collectUniqueAliases([
        VOICE_APP_ALIASES[bid],
        VOICE_APP_ALIASES[strippedBid],
        lblCompact ? VOICE_APP_ALIASES[lblCompact] : null
      ]);
    }

    function collectGameAliases(game) {
      const titleCompact = compactVoiceKey(normalizeRomanNumerals(normalizeVoiceText(game.title || '')));
      const idCompact = compactVoiceKey(stripDiacritics(String(game.id || '')).replace(/[^a-z0-9]/g, ' '));
      const matchedLists = [];
      const keys = Object.keys(VOICE_GAME_ALIASES);
      for (let i = 0; i < keys.length; i++) {
        const k = keys[i];
        if ((titleCompact && titleCompact.indexOf(k) !== -1) || (idCompact && idCompact.indexOf(k) !== -1)) {
          matchedLists.push(VOICE_GAME_ALIASES[k]);
        }
      }
      return collectUniqueAliases(matchedLists);
    }

    function executeDeckButtonMatch(btn, mode) {
      const key = String(btn.id || '');
      const kind = String(btn.kind || '').toLowerCase();
      const actMode = (mode === 'close') ? 'close' : 'open';
      const label = String(btn.label || key);

      if (actMode === 'close') {
        if (key === 'games') {
          if (typeof closeGamesModal === 'function') closeGamesModal();
          return { ok: true, message: 'Cerrando Juegos' };
        }
        if (key === 'audiohub') {
          if (typeof closeAudioHubModal === 'function') closeAudioHubModal();
          return { ok: true, message: 'Cerrando Audio Hub' };
        }
        if (key === 'bluetooth') {
          if (typeof closeBluetoothModal === 'function') closeBluetoothModal();
          return { ok: true, message: 'Cerrando Bluetooth' };
        }
        if (key === 'power') {
          if (typeof closePowerModal === 'function') closePowerModal();
          return { ok: true, message: 'Cerrando Energía' };
        }
        if (key === 'discordvoice') {
          if (typeof closeDiscordModal === 'function') closeDiscordModal();
          return { ok: true, message: 'Cerrando Discord' };
        }
        if (key.indexOf('phone_') === 0) {
          return { ok: false, message: 'No puedo cerrar ' + label };
        }
        if (isPcOfflineNow()) return offlineErrResult('no puedo cerrar ' + label);
        if (typeof runAction === 'function') {
          const p = runAction(key, 'close');
          if (p && typeof p.then === 'function') {
            p.then(function (d) {
              if (d && d.message && !voiceIsListening && !voiceDangerTimer) {
                setVoiceOverlayState(d.ok === false ? 'error' : 'ok', d.ok === false ? 'No disponible' : 'Listo', d.message, '', 2400);
              }
            });
          }
          return { ok: true, message: 'Cerrando ' + label };
        }
        return { ok: false, message: 'No se pudo cerrar ' + label };
      }

      if (key === 'games') {
        if (typeof openGamesModal === 'function') openGamesModal();
        return { ok: true, message: 'Abriendo Juegos' };
      }
      if (key === 'discordvoice') {
        if (typeof openDiscordModal === 'function') openDiscordModal();
        return { ok: true, message: 'Abriendo Discord' };
      }
      if (key === 'audiohub') {
        if (typeof openAudioHubModal === 'function') openAudioHubModal();
        return { ok: true, message: 'Abriendo Audio Hub' };
      }
      if (key === 'bluetooth') {
        if (typeof openBluetoothModal === 'function') openBluetoothModal();
        return { ok: true, message: 'Abriendo Bluetooth' };
      }
      if (key === 'power') {
        if (typeof openPowerModal === 'function') openPowerModal();
        return { ok: true, message: 'Abriendo Energía' };
      }
      if (key === 'pip') {
        if (typeof pipAvailable !== 'undefined' && pipAvailable) {
          goPage(3);
          return { ok: true, message: 'Abriendo modo cine (PiP)' };
        }
        return { ok: false, message: 'No hay PiP activo en Chrome' };
      }
      if (key.indexOf('phone_') === 0 && typeof handlePhoneDeckAction === 'function') {
        handlePhoneDeckAction(key, document.getElementById('btn-' + key));
        return { ok: true, message: label };
      }
      if (isPcOfflineNow()) return offlineErrResult('no puedo abrir ' + label);
      if (typeof runAction === 'function') {
        const p = runAction(key, 'open');
        if (p && typeof p.then === 'function') {
          p.then(function (d) {
            if (d && d.message && !voiceIsListening && !voiceDangerTimer) {
              setVoiceOverlayState(d.ok === false ? 'error' : 'ok', d.ok === false ? 'No disponible' : 'Listo', d.message, '', 2400);
            }
          });
        }
        return { ok: true, message: 'Abriendo ' + label };
      }
      if (kind === 'url' || kind === 'app') {
        return { ok: false, message: 'No se pudo ejecutar ' + label };
      }
      return { ok: false, message: 'Acción no disponible' };
    }

    function findCustomButtonMatch(targetNorm, rawBeforeArticle, verb) {
      if (!targetNorm || typeof lastCustomButtonsList === 'undefined' || !Array.isArray(lastCustomButtonsList)) {
        return null;
      }
      let bestBtn = null;
      let bestScore = 0;
      for (let i = 0; i < lastCustomButtonsList.length; i++) {
        const b = lastCustomButtonsList[i];
        if (!b || !b.id || b.enabled === false) continue;
        const k = String(b.id).toLowerCase();
        const kind = String(b.kind || '').toLowerCase();
        if (kind === 'free' || k.indexOf('free_') === 0) continue;
        const aliases = collectButtonAliases(b);
        aliases.push(k);
        const s = scoreVoiceCandidate(targetNorm, rawBeforeArticle, b.label || k, aliases, verb);
        if (s > bestScore) {
          bestScore = s;
          bestBtn = b;
        }
      }
      return bestBtn ? { btn: bestBtn, score: bestScore } : null;
    }

    function findCustomButtonByVoiceTarget(targetNorm) {
      const hit = findCustomButtonMatch(targetNorm, '', '');
      return hit ? hit.btn : null;
    }

    function getVoiceGamesList() {
      if (typeof gamesLibraryData !== 'undefined' && gamesLibraryData && Array.isArray(gamesLibraryData.games)) {
        return gamesLibraryData.games;
      }
      if (typeof window !== 'undefined' && Array.isArray(window.lastGamesList)) {
        return window.lastGamesList;
      }
      return null;
    }

    function findVoiceGameMatch(targetNorm, rawBeforeArticle, verb) {
      if (!targetNorm || targetNorm.length < 2) return null;
      const games = getVoiceGamesList();
      if (!games || !games.length) return null;

      let bestGame = null;
      let bestScore = 0;
      for (let i = 0; i < games.length; i++) {
        const g = games[i];
        if (!g || !g.id || !g.title) continue;
        const aliases = collectGameAliases(g);
        const score = scoreVoiceCandidate(targetNorm, rawBeforeArticle, g.title, aliases, verb);
        if (score > bestScore) {
          bestScore = score;
          bestGame = g;
        }
      }
      return bestGame ? { game: bestGame, score: bestScore } : null;
    }

    function findVoiceGameByTarget(targetNorm) {
      const hit = findVoiceGameMatch(targetNorm, '', '');
      return hit ? hit.game : null;
    }

    function findBuiltinAppByVoiceTarget(targetNorm, rawBeforeArticle) {
      if (!targetNorm) return null;
      const builtinKeys = Object.keys(VOICE_APP_ALIASES);
      let bestKey = null;
      let bestScore = 0;
      for (let i = 0; i < builtinKeys.length; i++) {
        const bk = builtinKeys[i];
        const s = scoreVoiceCandidate(targetNorm, rawBeforeArticle, bk, VOICE_APP_ALIASES[bk], '');
        if (s >= 80 && s > bestScore) {
          bestScore = s;
          bestKey = bk;
        }
      }
      return bestKey ? { id: bestKey, score: bestScore } : null;
    }

    const VOICE_TEAM_ALIASES = {
      'boca': ['boca', 'boca juniors', 'xeneize', 'cabj'],
      'river': ['river', 'river plate', 'millonario', 'carp'],
      'san martin': ['san martin', 'san martin tucuman', 'san martin de tucuman', 'ciruja', 'santo'],
      'atletico tucuman': ['atletico tucuman', 'atl tucuman', 'decano', 'tucuman'],
      'inter miami': ['inter miami', 'miami', 'messi'],
      'argentina': ['argentina', 'seleccion', 'seleccion argentina', 'albiceleste', 'scaloneta'],
      'racing': ['racing', 'racing club', 'academia'],
      'independiente': ['independiente', 'rojo', 'cai'],
      'san lorenzo': ['san lorenzo', 'ciclon', 'cuervo'],
      'barcelona': ['barcelona', 'barsa', 'barca', 'fcb'],
      'real madrid': ['real madrid', 'madrid', 'merengue']
    };

    function expandTeamQueries(rawTeamNorm) {
      const queries = [rawTeamNorm];
      const keys = Object.keys(VOICE_TEAM_ALIASES);
      for (let i = 0; i < keys.length; i++) {
        const canon = keys[i];
        const list = VOICE_TEAM_ALIASES[canon];
        let matched = (rawTeamNorm === canon || rawTeamNorm.indexOf(canon) !== -1);
        if (!matched) {
          for (let j = 0; j < list.length; j++) {
            if (rawTeamNorm === list[j] || rawTeamNorm.indexOf(list[j]) !== -1) {
              matched = true;
              break;
            }
          }
        }
        if (matched) {
          if (queries.indexOf(canon) === -1) queries.push(canon);
          for (let j = 0; j < list.length; j++) {
            if (queries.indexOf(list[j]) === -1) queries.push(list[j]);
          }
        }
      }
      return queries;
    }

    function findMatchByVoiceTeam(rawTeamNorm) {
      if (!rawTeamNorm || typeof lastWidgetsData === 'undefined' || !lastWidgetsData || !lastWidgetsData.futbolLists) {
        return null;
      }
      const queries = expandTeamQueries(rawTeamNorm);
      const lists = lastWidgetsData.futbolLists;
      const tabKeys = Object.keys(lists);
      const seen = {};
      const candidates = [];

      for (let t = 0; t < tabKeys.length; t++) {
        const groups = lists[tabKeys[t]];
        if (!Array.isArray(groups)) continue;
        for (let i = 0; i < groups.length; i++) {
          const grp = groups[i];
          const evs = grp && grp.data && grp.data.events;
          if (!Array.isArray(evs)) continue;
          for (let j = 0; j < evs.length; j++) {
            const ev = evs[j];
            if (!ev || !ev.id) continue;
            const idStr = String(ev.id);
            if (seen[idStr]) continue;
            const comp = ev.competitions && ev.competitions[0];
            if (!comp || !comp.competitors || comp.competitors.length < 2) continue;
            const teamNames = [];
            for (let c = 0; c < comp.competitors.length; c++) {
              const tm = comp.competitors[c] && comp.competitors[c].team;
              if (tm) {
                teamNames.push(normalizeVoiceText(tm.displayName || ''));
                teamNames.push(normalizeVoiceText(tm.shortDisplayName || ''));
                teamNames.push(normalizeVoiceText(tm.name || ''));
              }
            }
            let hit = false;
            for (let q = 0; q < queries.length && !hit; q++) {
              const qStr = queries[q];
              if (!qStr || qStr.length < 3) continue;
              for (let n = 0; n < teamNames.length; n++) {
                if (teamNames[n] && teamNames[n].indexOf(qStr) !== -1) {
                  hit = true;
                  break;
                }
              }
            }
            if (hit) {
              seen[idStr] = true;
              const st = (typeof getEventStatus === 'function') ? getEventStatus(ev) : { state: 'pre' };
              const ts = new Date(ev.date || 0).getTime() || 0;
              candidates.push({
                id: idStr,
                tag: grp.tag || 'PARTIDO',
                cls: String(grp.tag || 'lpf').toLowerCase().replace(/[^a-z0-9]/g, ''),
                ev: ev,
                state: st.state || 'pre',
                ts: ts
              });
            }
          }
        }
      }
      if (!candidates.length) return null;
      const now = Date.now();
      // Prioritize: live > upcoming soonest > most recent finished
      candidates.sort(function (a, b) {
        const rank = function (st) { return st === 'in' ? 0 : (st === 'pre' ? 1 : 2); };
        const rd = rank(a.state) - rank(b.state);
        if (rd !== 0) return rd;
        if (a.state === 'pre') return Math.abs(a.ts - now) - Math.abs(b.ts - now);
        return b.ts - a.ts;
      });
      return candidates[0];
    }

    function setVoiceFlashlight(wantOn) {
      if (!IS_NATIVE_APK || !window.PCMonitorNative || typeof window.PCMonitorNative.toggleFlashlight !== 'function') {
        return { ok: false, message: 'Linterna disponible solo en App Android' };
      }
      try {
        const hasState = typeof window.PCMonitorNative.isFlashlightOn === 'function';
        const curOn = hasState ? !!window.PCMonitorNative.isFlashlightOn() : null;
        if (wantOn === true && curOn === true) return { ok: true, message: 'Linterna ya encendida' };
        if (wantOn === false && curOn === false) return { ok: true, message: 'Linterna ya apagada' };
        const nextOn = !!window.PCMonitorNative.toggleFlashlight();
        const btnEl = document.getElementById('btn-phone_flashlight');
        if (btnEl) btnEl.classList.toggle('is-open', nextOn);
        return { ok: true, message: nextOn ? 'Linterna encendida' : 'Linterna apagada' };
      } catch (e) {
        return { ok: false, message: 'No se pudo controlar la linterna' };
      }
    }

    // ==================== COMPREHENSIVE COMMAND ROUTER ====================
    // Returns { matched: true, run: function() -> { ok, message, danger? } } or null
    function matchVoiceCommand(rawText) {
      const s = normalizeVoiceText(rawText);
      if (!s) return null;

      let m = null;

      // ---------- CATEGORY 1: AIRE ACONDICIONADO (IR · OFFLINE) ----------
      if (/\bcancel\w*\s+(el\s+)?(temporizador|timer)(\s+del?\s+aire)?\b/.test(s) || /\b(saca|quita|borra)\w*\s+(el\s+)?(temporizador|timer)\b/.test(s)) {
        return { matched: true, run: function () { return cancelVoiceAcTimer(); } };
      }

      m = s.match(/\b(apag|prend|encend)\w*\s+(?:el\s+)?aire(?:\s+(?:acondicionado|philco))?\s+en\s+(\d{1,3})\s*(minutos?|min|horas?|hs?|h)\b/);
      if (m) {
        const act = m[1].indexOf('apag') === 0 ? 'off' : 'on';
        const qty = parseInt(m[2], 10);
        const unit = m[3];
        const mins = (unit.indexOf('h') === 0) ? qty * 60 : qty;
        return { matched: true, run: function () { return scheduleVoiceAcTimer(act, mins); } };
      }

      const mentionsAc = /\b(aire|acondicionado|philco)\b/.test(s);
      if (mentionsAc) {
        // Explicit power off AC
        if (/\b(apag|corta|desactiva)\w*\s+(el\s+)?(aire|acondicionado|philco)\b/.test(s) || /\b(aire|philco)\s+(off|apagado|apagar)\b/.test(s)) {
          return {
            matched: true,
            run: function () { return applyVoiceAcState(false, 'Aire apagado'); }
          };
        }

        // AC fan speed
        const fanMatch = s.match(/\b(?:ventilador|fan|velocidad)\s+(auto|automatico|bajo|baja|minimo|medio|media|normal|alto|alta|maximo)\b/);
        if (fanMatch) {
          const fWord = fanMatch[1];
          const fanIdx = (fWord === 'auto' || fWord === 'automatico') ? 0
            : ((fWord === 'bajo' || fWord === 'baja' || fWord === 'minimo') ? 1
            : ((fWord === 'medio' || fWord === 'media' || fWord === 'normal') ? 2 : 3));
          return {
            matched: true,
            run: function () {
              acState.fan = fanIdx;
              acState.turbo = false;
              const fName = (typeof AC_FAN_NAMES !== 'undefined' && AC_FAN_NAMES[fanIdx]) ? AC_FAN_NAMES[fanIdx] : String(fanIdx);
              return applyVoiceAcState(true, 'Aire Fan: ' + fName);
            }
          };
        }

        // Detect AC toggle flags (turbo, swing, luz/light, sueño/sleep) — can combine with temp/mode
        const flagMatch = s.match(/\b(turbo|swing|aletas?|oscila\w*|luz|light|display|pantalla|sueno|sleep|dormir)\b/);
        const flagForceOn = /\b(activa|prende|enciende|pone|pon|habilita|on)\b/.test(s);
        const flagForceOff = /\b(desactiva|apaga|saca|quita|deshabilita|off)\b/.test(s);
        const resolveAcFlagKey = function (fw) {
          if (fw === 'turbo') return 'turbo';
          if (fw === 'swing' || fw.indexOf('alet') === 0 || fw.indexOf('oscila') === 0) return 'swing';
          if (fw === 'luz' || fw === 'light' || fw === 'display' || fw === 'pantalla') return 'light';
          return 'sleep';
        };
        const acFlagLabels = { turbo: 'Turbo', swing: 'Swing', light: 'Luz', sleep: 'Sueño' };

        // AC temp up / down (delta 1..5)
        const acStepUp = /\b(subi|subir|aumenta|aumentar|mas)\b/.test(s);
        const acStepDown = /\b(baja|bajar|disminui|disminuir|menos)\b/.test(s);
        if ((acStepUp || acStepDown) && !/\b(1[6-9]|2[0-9]|30)\b/.test(s)) {
          const dMatch = s.match(/\b([1-5])\s*(grados?)?\b/);
          const step = dMatch ? parseInt(dMatch[1], 10) : 1;
          const delta = acStepUp ? step : -step;
          return {
            matched: true,
            run: function () {
              acState.temp = clampInt(acState.temp + delta, 16, 30);
              return applyVoiceAcState(true, 'Aire: ' + acState.temp + '°C');
            }
          };
        }

        // AC mode & temperature (reject explicit out-of-range temps instead of falling through)
        const anyTempNumMatch = s.match(/\b(\d{1,3})\b/);
        const tempMatch = s.match(/\b(1[6-9]|2[0-9]|30)\b/);
        if (anyTempNumMatch && !tempMatch) {
          const badTemp = parseInt(anyTempNumMatch[1], 10);
          return {
            matched: true,
            run: function () {
              return { ok: false, message: 'Temperatura del aire fuera de rango (16–30°C): ' + badTemp + '°C' };
            }
          };
        }

        let modeCode = null;
        if (/\b(frio|cool|refrigeracion)\b/.test(s)) modeCode = 1;
        else if (/\b(calor|heat|calefaccion)\b/.test(s)) modeCode = 4;
        else if (/\b(seco|dry|deshumidif\w*)\b/.test(s)) modeCode = 2;
        else if (/\b(ventilador|vent|fan)\b/.test(s)) modeCode = 3;
        else if (/\b(auto|automatico)\b/.test(s)) modeCode = 0;

        if (tempMatch || modeCode !== null || flagMatch) {
          const newTemp = tempMatch ? parseInt(tempMatch[1], 10) : null;
          return {
            matched: true,
            run: function () {
              if (modeCode !== null) {
                acState.mode = modeCode;
                if (modeCode !== 1 && modeCode !== 4) acState.turbo = false;
              }
              if (newTemp !== null) acState.temp = clampInt(newTemp, 16, 30);
              let flagSuffix = '';
              if (flagMatch) {
                const fKey = resolveAcFlagKey(flagMatch[1]);
                const nextVal = (newTemp !== null || modeCode !== null || flagForceOn) ? (flagForceOff ? false : true) : (flagForceOff ? false : !acState[fKey]);
                acState[fKey] = nextVal;
                if (fKey === 'turbo' && nextVal && acState.mode !== 1 && acState.mode !== 4) acState.mode = 1;
                flagSuffix = ' · ' + (acFlagLabels[fKey] || fKey) + ' ' + (nextVal ? 'ON' : 'OFF');
              }
              const mName = (typeof AC_MODE_NAMES !== 'undefined' && AC_MODE_NAMES[acState.mode]) ? AC_MODE_NAMES[acState.mode] : 'Frío';
              if (!newTemp && modeCode === null && flagMatch) {
                const fKeyOnly = resolveAcFlagKey(flagMatch[1]);
                return applyVoiceAcState(true, 'Aire ' + (acFlagLabels[fKeyOnly] || fKeyOnly) + ': ' + (acState[fKeyOnly] ? 'ON' : 'OFF'));
              }
              return applyVoiceAcState(true, 'Aire ON · ' + mName + ' ' + acState.temp + '°C' + flagSuffix);
            }
          };
        }

        // Generic power on AC
        if (/\b(prend|encend|activa|pone|pon)\w*\s+(el\s+)?(aire|acondicionado|philco)\b/.test(s) || /\b(aire|philco)\s+(on|encendido|prender)\b/.test(s)) {
          return {
            matched: true,
            run: function () {
              const mName = (typeof AC_MODE_NAMES !== 'undefined' && AC_MODE_NAMES[acState.mode]) ? AC_MODE_NAMES[acState.mode] : 'Frío';
              return applyVoiceAcState(true, 'Aire ON · ' + mName + ' ' + acState.temp + '°C');
            }
          };
        }
      }

      // ---------- CATEGORY 2: TELEVISIÓN PHILIPS (IR · OFFLINE) ----------
      const mentionsTv = /\b(tele|tv|televisor|television|philips)\b/.test(s);
      if (mentionsTv) {
        if (/\b(prend|encend)\w*\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('on', 1); return r.ok ? { ok: true, message: 'TV: Encender' } : r; } };
        }
        if (/\b(apag)\w*\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('rc6_off', 1); return r.ok ? { ok: true, message: 'TV: Apagar' } : r; } };
        }
        if (/\b(alterna|power|toggle)\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('toggle', 1); return r.ok ? { ok: true, message: 'TV: Power' } : r; } };
        }
        if (/\b(silenci|mute|mut)\w*\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('tv_mute', 1); return r.ok ? { ok: true, message: 'TV: Silenciar' } : r; } };
        }
        if (/\b(hdmi|fuente|source|entrada)\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('tv_source', 1); return r.ok ? { ok: true, message: 'TV: Fuente / HDMI' } : r; } };
        }
        if (/\b(menu|inicio|home)\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('tv_home', 1); return r.ok ? { ok: true, message: 'TV: Inicio / Menú' } : r; } };
        }
        if (/\b(info|informacion)\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('tv_info', 1); return r.ok ? { ok: true, message: 'TV: Info' } : r; } };
        }
        if (/\b(atras|volver|back)\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('tv_back', 1); return r.ok ? { ok: true, message: 'TV: Atrás' } : r; } };
        }
        if (/\b(opciones|ajustes|options)\b/.test(s)) {
          return { matched: true, run: function () { const r = sendTvIrRepeat('tv_options', 1); return r.ok ? { ok: true, message: 'TV: Opciones' } : r; } };
        }
        if (/\b(canal|ch)\b/.test(s)) {
          const isPrev = /\b(anterior|previo|baja|abajo|menos)\b/.test(s);
          const cmd = isPrev ? 'ch_down' : 'ch_up';
          const lbl = isPrev ? 'TV: Canal anterior' : 'TV: Canal siguiente';
          return { matched: true, run: function () { const r = sendTvIrRepeat(cmd, 1); return r.ok ? { ok: true, message: lbl } : r; } };
        }
        const tvUp = /\b(subi|subir|mas|aumenta)\b/.test(s);
        const tvDown = /\b(baja|bajar|menos|disminui)\b/.test(s);
        if (tvUp || tvDown) {
          const repMatch = s.match(/\b([1-5])\b/);
          const reps = repMatch ? parseInt(repMatch[1], 10) : 1;
          const cmd = tvUp ? 'vol_up' : 'vol_down';
          const lbl = tvUp ? ('TV: Subir volumen ×' + reps) : ('TV: Bajar volumen ×' + reps);
          return { matched: true, run: function () { const r = sendTvIrRepeat(cmd, reps); return r.ok ? { ok: true, message: lbl } : r; } };
        }
      }

      // Direct TV-only keywords without saying "tele"
      if (/^(cambia(r)?\s+a\s+)?(hdmi|fuente|source)(\s+\d)?$/.test(s)) {
        return { matched: true, run: function () { const r = sendTvIrRepeat('tv_source', 1); return r.ok ? { ok: true, message: 'TV: Fuente / HDMI' } : r; } };
      }
      if (/\b(canal\s+(siguiente|proximo|arriba|mas)|subi(r)?\s+(el\s+)?canal|cambia(r)?\s+(de\s+)?canal)\b/.test(s)) {
        return { matched: true, run: function () { const r = sendTvIrRepeat('ch_up', 1); return r.ok ? { ok: true, message: 'TV: Canal siguiente' } : r; } };
      }
      if (/\b(canal\s+(anterior|previo|abajo|menos)|baja(r)?\s+(el\s+)?canal)\b/.test(s)) {
        return { matched: true, run: function () { const r = sendTvIrRepeat('ch_down', 1); return r.ok ? { ok: true, message: 'TV: Canal anterior' } : r; } };
      }

      // ---------- CATEGORY 6A: CELULAR (OFFLINE) ----------
      if (/\blinterna\b/.test(s)) {
        const wantOn = /\b(prend|encend|activa)\w*\b/.test(s) ? true : (/\b(apag|desactiva)\w*\b/.test(s) ? false : null);
        return { matched: true, run: function () { return setVoiceFlashlight(wantOn); } };
      }
      if (/\b(apag|dormi|suspend)\w*\s+(la\s+)?pantalla(\s+del?\s+celular)?\b/.test(s) || /^(standby|descanso)$/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (IS_NATIVE_APK && window.PCMonitorNative && typeof window.PCMonitorNative.enterStandbySleep === 'function') {
              try { window.PCMonitorNative.enterStandbySleep(); } catch (e) {}
              if (typeof window.__onStandbyBlackout === 'function') window.__onStandbyBlackout(true);
              return { ok: true, message: 'Pantalla en standby' };
            }
            if (typeof handlePhoneDeckAction === 'function') {
              handlePhoneDeckAction('phone_screenoff', null);
              return { ok: true, message: 'Apagando pantalla' };
            }
            return { ok: false, message: 'No disponible' };
          }
        };
      }
      if (/\b(modo noche|atenuado|atenuar|dim)\b/.test(s)) {
        const wantOn = /\b(prend|activa|encend|on)\w*\b/.test(s) ? true : (/\b(apag|desactiva|quita|off)\w*\b/.test(s) ? false : null);
        return {
          matched: true,
          run: function () {
            if (typeof toggleOledDim !== 'function') return { ok: false, message: 'No disponible' };
            if (wantOn === true && typeof oledDimOn !== 'undefined' && oledDimOn) return { ok: true, message: 'Modo noche ya activo' };
            if (wantOn === false && typeof oledDimOn !== 'undefined' && !oledDimOn) return { ok: true, message: 'Modo noche ya desactivado' };
            toggleOledDim();
            const dimBtn = document.getElementById('btn-phone_dim');
            if (dimBtn) dimBtn.classList.toggle('is-open', !!oledDimOn);
            return { ok: true, message: oledDimOn ? 'Modo noche activado' : 'Modo noche desactivado' };
          }
        };
      }
      if (/\b(modo eco|modo ahorro|ahorro de bateria)\b/.test(s)) {
        const wantOn = /\b(prend|activa|encend|on)\w*\b/.test(s) ? true : (/\b(apag|desactiva|quita|off)\w*\b/.test(s) ? false : null);
        return {
          matched: true,
          run: function () {
            if (typeof toggleEcoMode !== 'function') return { ok: false, message: 'No disponible' };
            if (wantOn === true && typeof ecoModeOn !== 'undefined' && ecoModeOn) return { ok: true, message: 'Modo Eco ya activo' };
            if (wantOn === false && typeof ecoModeOn !== 'undefined' && !ecoModeOn) return { ok: true, message: 'Modo Eco ya desactivado' };
            toggleEcoMode();
            const ecoBtn = document.getElementById('btn-phone_eco');
            if (ecoBtn) ecoBtn.classList.toggle('is-open', !!ecoModeOn);
            return { ok: true, message: ecoModeOn ? 'Modo Eco activado' : 'Modo Eco desactivado' };
          }
        };
      }
      if (/\bbrillo\b/.test(s)) {
        if (/\b(auto|automatico)\b/.test(s)) {
          return {
            matched: true,
            run: function () {
              if (typeof setHardwareBrightness === 'function') setHardwareBrightness(-1);
              return { ok: true, message: 'Brillo automático' };
            }
          };
        }
        const bPct = s.match(/\b(\d{1,3})\s*%?\b/);
        if (bPct) {
          const pct = clampInt(parseInt(bPct[1], 10), 5, 100);
          return {
            matched: true,
            run: function () {
              if (typeof setHardwareBrightness === 'function') setHardwareBrightness(pct / 100);
              return { ok: true, message: 'Brillo al ' + pct + '%' };
            }
          };
        }
        if (/\b(subi|subir|mas|aumenta)\b/.test(s)) {
          return {
            matched: true,
            run: function () {
              const cur = (typeof userBrightnessPref === 'number' && userBrightnessPref >= 0) ? userBrightnessPref : 0.5;
              const next = Math.min(1, cur + 0.2);
              if (typeof setHardwareBrightness === 'function') setHardwareBrightness(next);
              return { ok: true, message: 'Brillo al ' + Math.round(next * 100) + '%' };
            }
          };
        }
        if (/\b(baja|bajar|menos|disminui)\b/.test(s)) {
          return {
            matched: true,
            run: function () {
              const cur = (typeof userBrightnessPref === 'number' && userBrightnessPref >= 0) ? userBrightnessPref : 0.5;
              const next = Math.max(0.05, cur - 0.2);
              if (typeof setHardwareBrightness === 'function') setHardwareBrightness(next);
              return { ok: true, message: 'Brillo al ' + Math.round(next * 100) + '%' };
            }
          };
        }
      }

      // ---------- CATEGORY 6B: ENERGÍA PC (LOCK IMMEDIATE · DANGEROUS 5s COUNTDOWN) ----------
      if (/\b(bloquea|bloquear|lock)\w*\s+(la\s+)?(pc|compu|computadora|windows|pantalla)\b/.test(s) && !/\bcelular\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('no se puede bloquear la PC');
            runAction('lock');
            return { ok: true, message: 'Bloqueando PC' };
          }
        };
      }
      const hasPowerDelay = /\ben\s+\d+\s*(seg|segundos?|min|minutos?|h|hs|horas?)\b/.test(s) || /\ben\s+(un\s+rato|media\s+hora)\b/.test(s);
      if (/\b(suspend|dormi)\w*\s+(la\s+)?(pc|compu|computadora)\b/.test(s)) {
        if (hasPowerDelay) {
          return { matched: true, run: function () { return { ok: false, message: 'No soporto temporizador para energía de la PC' }; } };
        }
        return { matched: true, run: function () { return startVoiceDangerCountdown('sleep', 'Suspendiendo PC'); } };
      }
      if (/\breinici\w*\s+(la\s+)?(pc|compu|computadora)\b/.test(s)) {
        if (hasPowerDelay) {
          return { matched: true, run: function () { return { ok: false, message: 'No soporto temporizador para energía de la PC' }; } };
        }
        return { matched: true, run: function () { return startVoiceDangerCountdown('restart', 'Reiniciando PC'); } };
      }
      if (/\bapag\w*\s+(la\s+)?(pc|compu|computadora)\b/.test(s)) {
        if (hasPowerDelay) {
          return { matched: true, run: function () { return { ok: false, message: 'No soporto temporizador para energía de la PC' }; } };
        }
        return { matched: true, run: function () { return startVoiceDangerCountdown('shutdown', 'Apagando PC'); } };
      }

      // ---------- CATEGORY 5: FÚTBOL, CLIMA & PANTALLAS (OFFLINE) ----------
      // Explicit match / stadium lookup
      m = s.match(/^(?:ver\s+|mostra\w*\s+|abri\w*\s+)?(modo estadio|estadio|partido de|como va|como salio|como juega|cuando juega)\s+(.+)$/);
      if (m) {
        const wantStadium = m[1].indexOf('estadio') !== -1;
        let teamQ = m[2].replace(/^(?:de|del|el|la|a|los|las)\s+/g, '').trim();
        if (teamQ) {
          return {
            matched: true,
            run: function () {
              const found = findMatchByVoiceTeam(teamQ);
              if (!found) {
                goPage(2);
                return { ok: false, message: 'No encontré partido de "' + teamQ + '"' };
              }
              goPage(2);
              if (wantStadium && typeof openStadiumById === 'function') {
                openStadiumById(found.id);
                return { ok: true, message: 'Modo estadio · ' + found.tag };
              }
              if (typeof openMatchDetailModal === 'function') {
                openMatchDetailModal(found, false);
                return { ok: true, message: 'Abriendo partido · ' + found.tag };
              }
              return { ok: true, message: 'Partido encontrado' };
            }
          };
        }
      }

      if (/\b(pronostico|proximas horas|por hora|lluvia)\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            goPage(2);
            if (typeof openHourlyModal === 'function') openHourlyModal();
            return { ok: true, message: 'Mostrando pronóstico' };
          }
        };
      }
      if (/\b(anda|andate|ir|pasa|mostra|ve|ver)\b.*\b(rendimiento|fps|hardware|metricas|cpu|gpu|pantalla 1)\b/.test(s) || /^(rendimiento|fps|pantalla 1)$/.test(s)) {
        return { matched: true, run: function () { goPage(0); return { ok: true, message: 'Pantalla: Rendimiento' }; } };
      }
      if (/\b(anda|andate|ir|pasa|mostra|ve|ver)\b.*\b(botonera|accesos|stream deck|deck|pantalla 2)\b/.test(s) || /^(botonera|accesos|pantalla 2)$/.test(s)) {
        return { matched: true, run: function () { goPage(1); return { ok: true, message: 'Pantalla: Botonera' }; } };
      }
      if (/\b(anda|andate|ir|pasa|mostra|ve|ver)\b.*\b(clima|tiempo|futbol|partidos|pantalla 3)\b/.test(s) || /^(clima|tiempo|futbol|partidos|pantalla 3)$/.test(s)) {
        return { matched: true, run: function () { goPage(2); return { ok: true, message: 'Pantalla: Clima y Fútbol' }; } };
      }
      if (/\b(vista cine|modo cine|pip|imagen en imagen|pantalla 4)\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (typeof pipAvailable !== 'undefined' && pipAvailable) {
              goPage(3);
              return { ok: true, message: 'Pantalla: Modo Cine (PiP)' };
            }
            return { ok: false, message: 'No hay PiP activo en Chrome' };
          }
        };
      }

      // ---------- CATEGORY 4: AUDIO, MÚSICA & DISCORD (PC) ----------
      // Discord specific actions
      if (/\b(ensordece\w*|desensordece\w*|deafen)\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('Discord no disponible');
            if (typeof discordVoiceAction === 'function') discordVoiceAction('deafen');
            return { ok: true, message: 'Alternando ensordecer en Discord' };
          }
        };
      }
      if (/\b(sali|salir|desconecta|colga)\w*\s+(de\s+)?(voz|discord|llamada|canal)\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('Discord no disponible');
            if (typeof discordVoiceAction === 'function') discordVoiceAction('leave');
            return { ok: true, message: 'Saliendo del canal de voz' };
          }
        };
      }
      if (/\bdiscord\s+hub\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('Discord no disponible');
            if (typeof openDiscordModal === 'function') openDiscordModal();
            return { ok: true, message: 'Abriendo Discord Hub' };
          }
        };
      }
      if (/\b(hub de audio|audio hub|mezclador)\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('Audio Hub no disponible');
            if (typeof openAudioHubModal === 'function') openAudioHubModal();
            return { ok: true, message: 'Abriendo Hub de Audio' };
          }
        };
      }

      // Switch audio output
      if (/\b(cambia|cambiar|alterna|switch)\w*\s+(la\s+)?(salida\s+de\s+)?audio\b/.test(s) || /^(auriculares|parlantes)$/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('no se puede cambiar salida de audio');
            runAction('switchaudio');
            return { ok: true, message: 'Cambiando salida de audio' };
          }
        };
      }

      // Mute / unmute microphone
      if (/\b(mic|microfono)\b/.test(s)) {
        const wantMute = /\b(mutea|mute|silencia|apaga|desactiva)\w*\b/.test(s) ? true
          : (/\b(desmutea|unmute|activa|prende|encend)\w*\b/.test(s) ? false : null);
        return { matched: true, run: function () { return setVoiceMicMute(wantMute); } };
      }

      // PC Volume exact %
      m = s.match(/\bvolumen\s+(?:al|en|a)?\s*(\d{1,3})\s*%?\b/);
      if (m) {
        const pct = parseInt(m[1], 10);
        return { matched: true, run: function () { return setVoicePcVolume(pct); } };
      }

      // PC Volume step up / down
      if (/\bvolumen\b/.test(s) && /\b(subi|subir|aumenta|aumentar|mas|baja|bajar|disminui|disminuir|menos)\b/.test(s)) {
        const isUp = /\b(subi|subir|aumenta|aumentar|mas)\b/.test(s);
        const stepM = s.match(/\b(\d{1,2})\b/);
        const deltaMag = stepM ? clampInt(parseInt(stepM[1], 10), 1, 50) : 10;
        const delta = isUp ? deltaMag : -deltaMag;
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('no se puede cambiar el volumen');
            if (typeof stepVolume === 'function') stepVolume(delta);
            return { ok: true, message: (isUp ? 'Subiendo' : 'Bajando') + ' volumen (' + (delta > 0 ? '+' : '') + delta + '%)' };
          }
        };
      }

      // Mute / unmute PC
      if (/\b(desilenci|desmut)\w*(\s+(la\s+)?(pc|compu|computadora|audio|sonido))?\b/.test(s)) {
        return { matched: true, run: function () { return setVoicePcMute(false); } };
      }
      if (/\b(silenci|mut)\w*\s+(la\s+)?(pc|compu|computadora|audio|sonido|sistema)\b/.test(s) || /^silencio$/.test(s)) {
        return { matched: true, run: function () { return setVoicePcMute(true); } };
      }

      // Media transport
      if (/\b(siguiente|proxima|otra|pasa)\b/.test(s) && (/\b(cancion|tema|pista|musica|video)\b/.test(s) || /^(siguiente|proxima)$/.test(s))) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('control multimedia no disponible');
            if (typeof mediaCmd === 'function') mediaCmd('next');
            return { ok: true, message: 'Siguiente canción' };
          }
        };
      }
      if (/\b(anterior|previa)\b/.test(s) && (/\b(cancion|tema|pista|musica|video)\b/.test(s) || /^(anterior|previa)$/.test(s))) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('control multimedia no disponible');
            if (typeof mediaCmd === 'function') mediaCmd('prev');
            return { ok: true, message: 'Canción anterior' };
          }
        };
      }
      if (/^(pausa|pausar|stop|frena|frenar|reproduci|reproducir|reanuda|reanudar|play|segui|seguir)(\s+la\s+musica|\s+el\s+tema|\s+cancion)?$/.test(s) || /\b(pausa|reproduci|reanuda)\w*\s+(la\s+)?(musica|cancion|tema)\b/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('control multimedia no disponible');
            if (typeof mediaCmd === 'function') mediaCmd('playpause');
            return { ok: true, message: 'Reproducir / Pausar' };
          }
        };
      }

      // ---------- CATEGORY 4B: BÚSQUEDAS WEB EN CHROME (MONITOR 2) ----------
      function extractRawSearchTail(raw, normalizedPrefix, fallbackNormalized) {
        const cleaned = String(raw || '').trim().replace(/^[,.;:!?¡¿\s]+|[,.;:!?¡¿\s]+$/g, '');
        if (!cleaned) return String(fallbackNormalized || '').trim();
        // Strip leading words matching the normalized prefix while preserving accents and casing.
        const rawWords = cleaned.split(/\s+/);
        const prefWords = String(normalizedPrefix || '').trim().split(/\s+/).filter(Boolean);
        let skip = 0;
        for (let i = 0; i < prefWords.length && skip < rawWords.length; i++) {
          const rwNorm = stripDiacritics(rawWords[skip]).replace(/[^a-z0-9]/g, '');
          if (rwNorm === prefWords[i] || rwNorm.indexOf(prefWords[i]) === 0) {
            skip++;
          } else {
            break;
          }
        }
        const tail = rawWords.slice(skip).join(' ').replace(/^[,.;:!?¡¿\s]+|[,.;:!?¡¿\s]+$/g, '').trim();
        return tail || String(fallbackNormalized || '').trim();
      }

      function runVoiceWebSearch(engine, queryText) {
        const label = (engine === 'gemini') ? 'Gemini' : ((engine === 'youtube') ? 'YouTube' : 'Google');
        if (isPcOfflineNow()) return offlineErrResult('no puedo buscar en ' + label);
        const q = String(queryText || '').trim();
        if (!q) return { ok: false, message: 'Falta qué buscar en ' + label };
        apiFetch('/api/search?engine=' + encodeURIComponent(engine) + '&q=' + encodeURIComponent(q), { method: 'POST' })
          .then(function (r) { return r.json(); })
          .then(function (d) {
            if (d && d.message && !voiceIsListening && !voiceDangerTimer) {
              setVoiceOverlayState(d.ok === false ? 'error' : 'ok', d.ok === false ? 'No disponible' : 'Listo', d.message, '', 2400);
            }
          })
          .catch(function () {
            if (!voiceIsListening && !voiceDangerTimer) {
              setVoiceOverlayState('error', 'Sin conexión', 'No se pudo enviar la búsqueda a la PC', 'Cerrar', 2600);
            }
          });
        const shortQ = q.length > 52 ? (q.slice(0, 49) + '...') : q;
        return { ok: true, message: 'Buscando en ' + label + ': ' + shortQ };
      }

      // Gemini Web search (opens Chrome on secondary monitor + extension auto-submits)
      const gemAlias = '(?:gemini|geminis|gemeni|gemenis|yemini|yeminis|jemini|jeminis|hemini|heminis|xemini|xeminis|g\\s*mini|g\\s*minis)';
      const gemPrefix = '(?:abri\\w*\\s+(?:el\\s+|la\\s+)?' + gemAlias + '\\s+y\\s+busc\\w*|busc\\w*\\s+(?:en\\s+|a\\s+|al\\s+|con\\s+|por\\s+|para\\s+|el\\s+|la\\s+)*' + gemAlias + '|pregunt\\w*\\s+(?:en\\s+|a\\s+|al\\s+|con\\s+|el\\s+|la\\s+)*' + gemAlias + '|consult\\w*\\s+(?:en\\s+|a\\s+|al\\s+|con\\s+|el\\s+|la\\s+)*' + gemAlias + '|' + gemAlias + ')';
      const gemRe = new RegExp('^(' + gemPrefix + ')\\s+(.+)$');
      const gemMatch = s.match(gemRe);
      if (gemMatch) {
        const gemQuery = extractRawSearchTail(rawText, gemMatch[1], gemMatch[2]);
        if (gemQuery) {
          return { matched: true, run: function () { return runVoiceWebSearch('gemini', gemQuery); } };
        }
      }
      if (new RegExp('^' + gemPrefix + '$').test(s)) {
        return { matched: true, run: function () { return { ok: false, message: 'Decí qué querés buscar en Gemini' }; } };
      }

      // YouTube search (Chrome on secondary monitor)
      const ytAlias = '(?:youtube|you\\s+tube|yutu|yutub)';
      const ytPrefix = '(?:(?:busc\\w*|pon\\w*|ver|mira\\w*)\\s+(?:en\\s+|por\\s+)?' + ytAlias + ')';
      const ytMatch = s.match(new RegExp('^(' + ytPrefix + ')\\s+(.+)$'));
      if (ytMatch) {
        const ytQuery = extractRawSearchTail(rawText, ytMatch[1], ytMatch[2]);
        if (ytQuery) {
          return { matched: true, run: function () { return runVoiceWebSearch('youtube', ytQuery); } };
        }
      }
      if (new RegExp('^' + ytPrefix + '$').test(s)) {
        return { matched: true, run: function () { return { ok: false, message: 'Decí qué querés buscar en YouTube' }; } };
      }

      // Google search (Chrome on secondary monitor)
      const gMatch = s.match(/^(busc\w*\s+(?:en\s+|por\s+)?(?:google|gugle|gugel)|googlea\w*|busca|buscar|buscame|busco)\s+(.+)$/);
      if (gMatch) {
        const gNormTail = gMatch[2];
        const strayGem = new RegExp('^(?:en\\s+|a\\s+|al\\s+|con\\s+|el\\s+|la\\s+)*' + gemAlias + '(?:\\s|$)').test(gNormTail);
        const strayYt = new RegExp('^(?:en\\s+|por\\s+)?' + ytAlias + '(?:\\s|$)').test(gNormTail);
        if (!strayGem && !strayYt) {
          const gQuery = extractRawSearchTail(rawText, gMatch[1], gNormTail);
          if (gQuery) {
            return { matched: true, run: function () { return runVoiceWebSearch('google', gQuery); } };
          }
        }
      }

      // ---------- CATEGORY 3: APPS, JUEGOS & BOTONERA ----------
      if (/^(captura de pantalla|captura|screenshot|sacar captura|saca una captura)$/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('no puedo sacar captura');
            runAction('screenshot');
            return { ok: true, message: 'Captura de pantalla' };
          }
        };
      }
      if (/^(recorte|herramienta de recorte|snip)$/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('no puedo abrir Recorte');
            const btn = findCustomButtonByVoiceTarget('recorte');
            if (btn) return executeDeckButtonMatch(btn);
            runAction('snip');
            return { ok: true, message: 'Abriendo Recorte' };
          }
        };
      }
      if (/^(portapapeles|clipboard)$/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('no puedo abrir Portapapeles');
            const btn = findCustomButtonByVoiceTarget('portapapeles');
            if (btn) return executeDeckButtonMatch(btn);
            runAction('clipboard');
            return { ok: true, message: 'Abriendo Portapapeles' };
          }
        };
      }
      if (/^(escritorio|mostrar escritorio)$/.test(s)) {
        return {
          matched: true,
          run: function () {
            if (isPcOfflineNow()) return offlineErrResult('no puedo mostrar el escritorio');
            const btn = findCustomButtonByVoiceTarget('escritorio');
            if (btn) return executeDeckButtonMatch(btn);
            runAction('desktop');
            return { ok: true, message: 'Mostrando escritorio' };
          }
        };
      }

      // Close app (runs after Discord leave-voice so "salí de voz" keeps working)
      m = s.match(/^(?:cerra|cerrar|cierra|cerrame|termina|terminar|mata|matar|matame|corta|cortar|cortame)\s+(.+)$/);
      if (!m) {
        const leaveM = s.match(/^(?:sali|salir)\s+(?:de|del)\s+(.+)$/);
        if (leaveM) {
          const lt = leaveM[1].replace(/^(?:(?:el|la|los|las|un|una)\s+)+/, '').trim();
          if (lt && lt !== 'voz' && lt !== 'llamada' && lt !== 'canal' && lt !== 'discord') {
            m = leaveM;
          }
        }
      }
      if (m) {
        const rawCloseTarget = m[1].trim();
        const closeTarget = rawCloseTarget.replace(/^(?:(?:el|la|los|las|un|una|a|al)\s+)+/, '').trim();
        if (closeTarget) {
          const closeBtnHit = findCustomButtonMatch(closeTarget, rawCloseTarget, 'cerra');
          if (closeBtnHit) {
            return {
              matched: true,
              resolved: true,
              run: function () { return executeDeckButtonMatch(closeBtnHit.btn, 'close'); }
            };
          }
          const closeBuiltinHit = findBuiltinAppByVoiceTarget(closeTarget, rawCloseTarget);
          if (closeBuiltinHit) {
            return {
              matched: true,
              resolved: true,
              run: function () {
                if (isPcOfflineNow()) return offlineErrResult('no puedo cerrar ' + closeTarget);
                return executeDeckButtonMatch({ id: closeBuiltinHit.id, label: closeTarget, kind: 'app' }, 'close');
              }
            };
          }
          return {
            matched: true,
            resolved: false,
            needsGamesLoad: false,
            target: closeTarget,
            run: function () {
              if (isPcOfflineNow()) return offlineErrResult('no puedo cerrar ' + closeTarget);
              return { ok: false, message: 'No encontré "' + closeTarget + '" en la botonera ni apps' };
            }
          };
        }
      }

      // Open / Launch target (dynamic custom buttons -> games library -> built-in aliases)
      m = s.match(/^(abri|abrir|abre|abrime|inicia|iniciar|iniciame|pone|poner|pon|poneme|ejecuta|ejecutar|ejecutame|lanza|lanzar|lanzame|juga|jugar|juega|arranca|arrancar)\s+(.+)$/);
      if (m) {
        const openVerb = m[1];
        const rawTarget = m[2].trim();
        const target = rawTarget.replace(/^(?:(?:el|la|los|las|un|una|a|al)\s+)+/, '').trim();
        if (target) {
          if (target === 'juegos' || target === 'juego' || target === 'biblioteca de juegos') {
            return {
              matched: true,
              resolved: true,
              run: function () {
                if (typeof openGamesModal === 'function') openGamesModal();
                return { ok: true, message: 'Abriendo Juegos' };
              }
            };
          }
          if (target === 'bluetooth') {
            return {
              matched: true,
              resolved: true,
              run: function () {
                if (isPcOfflineNow()) return offlineErrResult('Bluetooth PC no disponible');
                if (typeof openBluetoothModal === 'function') openBluetoothModal();
                return { ok: true, message: 'Abriendo Bluetooth' };
              }
            };
          }
          const btnHit = findCustomButtonMatch(target, rawTarget, openVerb);
          const gameHit = findVoiceGameMatch(target, rawTarget, openVerb);
          if (btnHit && (!gameHit || btnHit.score >= 80 || btnHit.score >= gameHit.score)) {
            return {
              matched: true,
              resolved: true,
              run: function () { return executeDeckButtonMatch(btnHit.btn, 'open'); }
            };
          }
          if (gameHit) {
            return {
              matched: true,
              resolved: true,
              run: function () {
                if (isPcOfflineNow()) return offlineErrResult('no puedo abrir ' + gameHit.game.title);
                if (typeof launchGameById === 'function') {
                  launchGameById(gameHit.game.id);
                  return { ok: true, message: 'Iniciando ' + gameHit.game.title };
                }
                return { ok: false, message: 'Lanzador de juegos no disponible' };
              }
            };
          }
          const builtinHit = findBuiltinAppByVoiceTarget(target, rawTarget);
          if (builtinHit) {
            return {
              matched: true,
              resolved: true,
              run: function () {
                if (isPcOfflineNow()) return offlineErrResult('no puedo abrir ' + target);
                return executeDeckButtonMatch({ id: builtinHit.id, label: target, kind: 'app' }, 'open');
              }
            };
          }
          const gamesLoaded = getVoiceGamesList();
          const hasGames = !!(gamesLoaded && gamesLoaded.length > 0);
          return {
            matched: true,
            resolved: false,
            needsGamesLoad: !hasGames,
            target: target,
            run: function () {
              if (isPcOfflineNow()) return offlineErrResult('no puedo abrir ' + target);
              return { ok: false, message: 'No encontré "' + target + '" en la botonera ni juegos' };
            }
          };
        }
      }

      return null;
    }

    function parseAndExecuteVoiceCommand(rawText) {
      const m = matchVoiceCommand(rawText);
      if (!m) return { matched: false, ok: false, message: 'No entendí: ' + rawText };
      const res = m.run() || { ok: true, message: rawText };
      return { matched: true, ok: res.ok !== false, danger: !!res.danger, message: res.message || rawText };
    }

    // ==================== NATIVE / WEB VOICE STATE PIPELINE ====================
    let voicePendingGamesSeq = 0;

    function executeVoiceCommandResult(cmd, chosenText) {
      const out = cmd.run() || { ok: true, message: chosenText };
      if (out.danger) {
        // Danger countdown manages its own overlay state
        return;
      }
      if (out.ok === false) {
        setVoiceOverlayState('error', 'No disponible', out.message || chosenText, 'Cerrar', 2800);
      } else {
        setVoiceOverlayState('ok', 'Listo', out.message || chosenText, '', 2400);
      }
    }

    window.__onVoiceState = function (state, text, candidates, source) {
      const st = String(state || 'idle');
      const txt = String(text || '').trim();
      if (source) voiceLastSource = String(source);

      if (st === 'listening') {
        voicePendingGamesSeq++;
        clearVoiceDangerCountdown();
        voiceIsListening = true;
        const srcTag = voiceLastSource === 'proximity' ? 'Escuchando · Proximidad'
          : (voiceLastSource === 'doubletap' ? 'Escuchando · Doble toque' : 'Escuchando...');
        setVoiceOverlayState('listening', srcTag, '', 'Cancelar', 0);
        return;
      }

      if (st === 'partial') {
        voiceIsListening = true;
        setVoiceOverlayState('listening', 'Escuchando...', txt, 'Cancelar', 0);
        return;
      }

      if (st === 'result') {
        const mySeq = ++voicePendingGamesSeq;
        voiceIsListening = false;
        const list = [];
        if (txt) list.push(txt);
        if (Array.isArray(candidates)) {
          for (let i = 0; i < candidates.length; i++) {
            const c = String(candidates[i] || '').trim();
            if (c && list.indexOf(c) === -1) list.push(c);
          }
        }
        if (!list.length) {
          setVoiceOverlayState('error', 'Sin resultado', 'No se escuchó voz', 'Cerrar', 2200);
          return;
        }

        let resolvedText = list[0];
        let resolvedCmd = null;
        let fallbackText = list[0];
        let fallbackCmd = null;
        for (let i = 0; i < list.length; i++) {
          const hit = matchVoiceCommand(list[i]);
          if (!hit) continue;
          if (hit.resolved !== false) {
            resolvedText = list[i];
            resolvedCmd = hit;
            break;
          }
          if (!fallbackCmd) {
            fallbackText = list[i];
            fallbackCmd = hit;
          }
        }

        if (resolvedCmd) {
          executeVoiceCommandResult(resolvedCmd, resolvedText);
          return;
        }

        if (fallbackCmd && fallbackCmd.needsGamesLoad && !isPcOfflineNow() && typeof ensureGamesLibraryLoaded === 'function') {
          setVoiceOverlayState('listening', 'Buscando juego...', fallbackText, 'Cancelar', 0);
          ensureGamesLibraryLoaded().then(function () {
            if (mySeq !== voicePendingGamesSeq || voiceIsListening || voiceDangerTimer) return;
            let retryCmd = null;
            let retryText = fallbackText;
            for (let i = 0; i < list.length; i++) {
              const hit = matchVoiceCommand(list[i]);
              if (hit && hit.resolved !== false) {
                retryCmd = hit;
                retryText = list[i];
                break;
              }
            }
            if (retryCmd) {
              executeVoiceCommandResult(retryCmd, retryText);
            } else {
              executeVoiceCommandResult(fallbackCmd, fallbackText);
            }
          }).catch(function () {
            if (mySeq !== voicePendingGamesSeq || voiceIsListening || voiceDangerTimer) return;
            executeVoiceCommandResult(fallbackCmd, fallbackText);
          });
          return;
        }

        if (fallbackCmd) {
          executeVoiceCommandResult(fallbackCmd, fallbackText);
          return;
        }

        setVoiceOverlayState('error', 'No entendí', list[0], 'Cerrar', 2800);
        return;
      }

      if (st === 'error') {
        voicePendingGamesSeq++;
        voiceIsListening = false;
        setVoiceOverlayState('error', 'Voz', txt || 'No se entendió el comando', 'Cerrar', 2600);
        return;
      }

      // 'idle'
      voicePendingGamesSeq++;
      voiceIsListening = false;
      if (!voiceDangerTimer) {
        setVoiceOverlayState('idle', '', '', '', 0);
      }
    };

    function triggerVoiceCommand(source) {
      const src = String(source || 'manual');
      if (voiceDangerTimer) {
        clearVoiceDangerCountdown();
      }
      if (IS_NATIVE_APK && window.PCMonitorNative && typeof window.PCMonitorNative.startVoiceCommand === 'function') {
        try {
          window.PCMonitorNative.startVoiceCommand(src);
        } catch (e) {
          if (typeof showToast === 'function') showToast('Error al iniciar voz', 'error');
        }
        return;
      }
      const Rec = (typeof window !== 'undefined') && (window.SpeechRecognition || window.webkitSpeechRecognition);
      if (!Rec) {
        if (typeof showToast === 'function') showToast('Reconocimiento de voz no disponible en este navegador', 'warn');
        return;
      }
      if (voiceWebRec) {
        try { voiceWebRec.abort(); } catch (e) {}
        voiceWebRec = null;
      }
      try {
        const rec = new Rec();
        voiceWebRec = rec;
        rec.lang = 'es-AR';
        rec.interimResults = true;
        rec.maxAlternatives = 6;
        rec.continuous = false;

        rec.onstart = function () {
          window.__onVoiceState('listening', '', [], src);
        };
        rec.onresult = function (ev) {
          if (!ev || !ev.results || !ev.results.length) return;
          const last = ev.results[ev.results.length - 1];
          const top = (last[0] && last[0].transcript) ? String(last[0].transcript) : '';
          if (last.isFinal) {
            const cands = [];
            for (let i = 0; i < Math.min(6, last.length); i++) {
              if (last[i] && last[i].transcript) cands.push(String(last[i].transcript));
            }
            voiceWebRec = null;
            window.__onVoiceState('result', top, cands, src);
          } else {
            window.__onVoiceState('partial', top, [], src);
          }
        };
        rec.onerror = function (ev) {
          voiceWebRec = null;
          const err = (ev && ev.error) ? String(ev.error) : '';
          let msg = 'Error de reconocimiento de voz';
          if (err === 'no-speech') msg = 'No se escuchó voz';
          else if (err === 'not-allowed' || err === 'service-not-allowed') msg = 'Permiso de micrófono denegado';
          else if (err === 'network') msg = 'Sin conexión para reconocimiento de voz';
          window.__onVoiceState('error', msg, [], src);
        };
        rec.onend = function () {
          if (voiceWebRec === rec) {
            voiceWebRec = null;
            if (voiceIsListening) window.__onVoiceState('idle', '', [], src);
          }
        };
        rec.start();
      } catch (e) {
        voiceWebRec = null;
        window.__onVoiceState('error', 'No se pudo iniciar el micrófono', [], src);
      }
    }

    // ==================== DOUBLE-TAP ON .card-header SECTION BARS ====================
    (function bindVoiceHeaderDoubleTap() {
      let lastTouchTs = 0;
      let tapDownX = 0;
      let tapDownY = 0;
      let tapDownHeader = null;
      let lastTapTs = 0;
      let lastTapX = 0;
      let lastTapY = 0;
      let lastTapHeader = null;

      function isEligibleHeaderTarget(target) {
        if (!target || typeof target.closest !== 'function') return null;
        if (typeof standbyBlackoutActive !== 'undefined' && standbyBlackoutActive) return null;
        if (target.closest('.modal-bg, .stadium-overlay, .postgame-overlay, #voiceOverlay')) return null;
        if (target.closest(VOICE_IGNORE_SELECTOR)) return null;
        return target.closest('.card-header');
      }

      function handleTapDown(target, x, y) {
        const hdr = isEligibleHeaderTarget(target);
        if (!hdr) {
          tapDownHeader = null;
          return;
        }
        tapDownHeader = hdr;
        tapDownX = x;
        tapDownY = y;
      }

      function handleTapUp(target, x, y, ev) {
        const hdr = tapDownHeader;
        tapDownHeader = null;
        if (!hdr || !voiceDoubleTapEnabled) return;
        const upHdr = isEligibleHeaderTarget(target);
        if (!upHdr || upHdr !== hdr) return;
        if (Math.abs(x - tapDownX) > VOICE_DTAP_MOVE_PX || Math.abs(y - tapDownY) > VOICE_DTAP_MOVE_PX) return;

        const now = Date.now();
        if (lastTapHeader === hdr &&
            (now - lastTapTs) <= VOICE_DTAP_MAX_MS &&
            Math.abs(x - lastTapX) <= VOICE_DTAP_MOVE_PX &&
            Math.abs(y - lastTapY) <= VOICE_DTAP_MOVE_PX) {
          lastTapHeader = null;
          lastTapTs = 0;
          if (ev && typeof ev.preventDefault === 'function' && ev.cancelable) {
            ev.preventDefault();
          }
          if (!IS_NATIVE_APK && navigator && typeof navigator.vibrate === 'function') {
            try { navigator.vibrate(18); } catch (err) {}
          }
          triggerVoiceCommand('doubletap');
          return;
        }
        lastTapHeader = hdr;
        lastTapTs = now;
        lastTapX = x;
        lastTapY = y;
      }

      document.addEventListener('touchstart', function (e) {
        lastTouchTs = Date.now();
        if (!e.touches || e.touches.length !== 1) {
          tapDownHeader = null;
          return;
        }
        handleTapDown(e.target, e.touches[0].clientX, e.touches[0].clientY);
      }, { passive: true });

      document.addEventListener('touchend', function (e) {
        lastTouchTs = Date.now();
        if (!e.changedTouches || e.changedTouches.length !== 1) {
          tapDownHeader = null;
          return;
        }
        handleTapUp(e.target, e.changedTouches[0].clientX, e.changedTouches[0].clientY, e);
      }, { passive: false });

      document.addEventListener('touchcancel', function () {
        tapDownHeader = null;
      }, { passive: true });

      document.addEventListener('mousedown', function (e) {
        if (Date.now() - lastTouchTs < VOICE_DTAP_DEDUP_MS || e.button !== 0) return;
        handleTapDown(e.target, e.clientX, e.clientY);
      });

      document.addEventListener('mouseup', function (e) {
        if (Date.now() - lastTouchTs < VOICE_DTAP_DEDUP_MS || e.button !== 0) return;
        handleTapUp(e.target, e.clientX, e.clientY, e);
      });
    })();
