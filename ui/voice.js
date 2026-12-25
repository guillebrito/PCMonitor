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
      stremio: ['stremio', 'estremio', 'stremiu', 'peliculas', 'series'],
      discord: ['discord', 'discor', 'discorc'],
      ytmusic: ['yt music', 'ytmusic', 'youtube music', 'musica youtube', 'music'],
      whatsapp: ['whatsapp', 'wasap', 'wsp', 'wp', 'mensajes'],
      taskmgr: ['tareas', 'administrador de tareas', 'task manager', 'taskmgr', 'procesos'],
      explorer: ['explorador', 'explorador de archivos', 'archivos', 'carpetas', 'mi pc'],
      calc: ['calculadora', 'calc'],
      notepad: ['bloc de notas', 'notepad', 'notas', 'editor'],
      settings: ['ajustes', 'configuracion', 'settings', 'opciones windows'],
      bluetooth: ['bluetooth', 'bt', 'bluetooh'],
      screenshot: ['captura', 'captura de pantalla', 'screenshot', 'print'],
      snip: ['recorte', 'recortes', 'herramienta de recorte', 'snip'],
      clipboard: ['portapapeles', 'clipboard'],
      desktop: ['escritorio', 'mostrar escritorio', 'desktop'],
      games: ['juegos', 'juego', 'biblioteca', 'biblioteca de juegos', 'games'],
      audiohub: ['audio hub', 'hub de audio', 'mezclador', 'salidas de audio', 'mixer'],
      power: ['energia', 'menu de energia', 'apagado'],
      chrome: ['chrome', 'google chrome', 'navegador', 'internet'],
      spotify: ['spotify'],
      youtube: ['youtube', 'yt'],
      twitch: ['twitch'],
      downloads: ['descargas', 'downloads'],
      swgoh: ['swgoh', 'star wars'],
      steam: ['steam'],
      xbox: ['xbox'],
      epic: ['epic', 'epic games'],
      ea: ['ea', 'ea app', 'origin'],
      ubisoft: ['ubisoft', 'uplay'],
      pip: ['vista cine', 'modo cine', 'pip', 'imagen en imagen'],
      switchaudio: ['salida de audio', 'cambiar audio', 'switch audio']
    };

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

    function findCustomButtonByVoiceTarget(targetNorm) {
      if (!targetNorm || typeof lastCustomButtonsList === 'undefined' || !Array.isArray(lastCustomButtonsList)) {
        return null;
      }
      const list = lastCustomButtonsList.filter(function (b) {
        if (!b || !b.id || b.enabled === false) return false;
        const k = String(b.id).toLowerCase();
        const kind = String(b.kind || '').toLowerCase();
        if (kind === 'free' || k.indexOf('free_') === 0) return false;
        return true;
      });
      // Pass 1: exact normalized label, id, or alias
      for (let i = 0; i < list.length; i++) {
        const b = list[i];
        const bid = String(b.id).toLowerCase();
        const blbl = normalizeVoiceText(b.label || '');
        if (blbl === targetNorm || bid === targetNorm) return b;
        const aliases = VOICE_APP_ALIASES[bid];
        if (aliases && aliases.indexOf(targetNorm) !== -1) return b;
      }
      // Pass 2: target contained in label/alias or label contained in target (>= 3 chars)
      for (let i = 0; i < list.length; i++) {
        const b = list[i];
        const bid = String(b.id).toLowerCase();
        const blbl = normalizeVoiceText(b.label || '');
        if (blbl && blbl.length >= 3 && (blbl.indexOf(targetNorm) !== -1 || targetNorm.indexOf(blbl) !== -1)) {
          return b;
        }
        const aliases = VOICE_APP_ALIASES[bid];
        if (aliases) {
          for (let j = 0; j < aliases.length; j++) {
            const al = aliases[j];
            if (al.length >= 3 && (targetNorm.indexOf(al) !== -1 || al.indexOf(targetNorm) !== -1)) {
              return b;
            }
          }
        }
      }
      return null;
    }

    function findVoiceGameByTarget(targetNorm) {
      if (!targetNorm || targetNorm.length < 2) return null;
      let games = null;
      if (typeof gamesLibraryData !== 'undefined' && gamesLibraryData && Array.isArray(gamesLibraryData.games)) {
        games = gamesLibraryData.games;
      } else if (typeof window !== 'undefined' && Array.isArray(window.lastGamesList)) {
        games = window.lastGamesList;
      }
      if (!games || !games.length) return null;

      let best = null;
      let bestScore = 0;
      for (let i = 0; i < games.length; i++) {
        const g = games[i];
        if (!g || !g.id || !g.title) continue;
        const t = normalizeVoiceText(g.title);
        if (!t) continue;
        let score = 0;
        if (t === targetNorm) score = 100;
        else if (t.indexOf(targetNorm) === 0) score = 80;
        else if (t.indexOf(targetNorm) !== -1) score = 60;
        else if (targetNorm.indexOf(t) !== -1 && t.length >= 4) score = 50;
        if (score > bestScore) {
          bestScore = score;
          best = g;
        }
      }
      return best;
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
      m = s.match(/^(?:cerra|cerrar|cierra|termina|terminar|mata|matar|corta|cortar)\s+(.+)$/);
      if (!m) {
        const leaveM = s.match(/^(?:sali|salir)\s+(?:de|del)\s+(.+)$/);
        if (leaveM) {
          const lt = leaveM[1].replace(/^(?:el|la|los|las|un|una)\s+/g, '').trim();
          if (lt && lt !== 'voz' && lt !== 'llamada' && lt !== 'canal' && lt !== 'discord') {
            m = leaveM;
          }
        }
      }
      if (m) {
        const closeTarget = m[1].replace(/^(?:el|la|los|las|un|una|a|al)\s+/g, '').trim();
        if (closeTarget) {
          return {
            matched: true,
            run: function () {
              const btn = findCustomButtonByVoiceTarget(closeTarget);
              if (btn) return executeDeckButtonMatch(btn, 'close');

              if (isPcOfflineNow()) return offlineErrResult('no puedo cerrar ' + closeTarget);

              const builtinKeys = Object.keys(VOICE_APP_ALIASES);
              for (let i = 0; i < builtinKeys.length; i++) {
                const bk = builtinKeys[i];
                const aliases = VOICE_APP_ALIASES[bk];
                if (bk === closeTarget || (aliases && aliases.indexOf(closeTarget) !== -1)) {
                  return executeDeckButtonMatch({ id: bk, label: closeTarget, kind: 'app' }, 'close');
                }
              }

              return { ok: false, message: 'No encontré "' + closeTarget + '" en la botonera ni apps' };
            }
          };
        }
      }

      // Open / Launch target (dynamic custom buttons -> games library -> built-in aliases)
      m = s.match(/^(?:abri|abrir|abre|inicia|iniciar|pone|poner|ejecuta|ejecutar|lanza|lanzar|juga|jugar)\s+(.+)$/);
      if (m) {
        const target = m[1].replace(/^(?:el|la|los|las|un|una|a|al)\s+/g, '').trim();
        if (target) {
          return {
            matched: true,
            run: function () {
              if (target === 'juegos' || target === 'juego' || target === 'biblioteca de juegos') {
                if (typeof openGamesModal === 'function') openGamesModal();
                return { ok: true, message: 'Abriendo Juegos' };
              }
              if (target === 'bluetooth') {
                if (isPcOfflineNow()) return offlineErrResult('Bluetooth PC no disponible');
                if (typeof openBluetoothModal === 'function') openBluetoothModal();
                return { ok: true, message: 'Abriendo Bluetooth' };
              }
              const btn = findCustomButtonByVoiceTarget(target);
              if (btn) return executeDeckButtonMatch(btn, 'open');

              if (isPcOfflineNow()) return offlineErrResult('no puedo abrir ' + target);

              const game = findVoiceGameByTarget(target);
              if (game && typeof launchGameById === 'function') {
                launchGameById(game.id);
                return { ok: true, message: 'Iniciando ' + game.title };
              }

              // Fallback built-in app IDs even before deck config loads
              const builtinKeys = Object.keys(VOICE_APP_ALIASES);
              for (let i = 0; i < builtinKeys.length; i++) {
                const bk = builtinKeys[i];
                const aliases = VOICE_APP_ALIASES[bk];
                if (bk === target || (aliases && aliases.indexOf(target) !== -1)) {
                  return executeDeckButtonMatch({ id: bk, label: target, kind: 'app' }, 'open');
                }
              }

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
    window.__onVoiceState = function (state, text, candidates, source) {
      const st = String(state || 'idle');
      const txt = String(text || '').trim();
      if (source) voiceLastSource = String(source);

      if (st === 'listening') {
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

        let chosenText = list[0];
        let matchedCmd = null;
        for (let i = 0; i < list.length; i++) {
          const hit = matchVoiceCommand(list[i]);
          if (hit) {
            chosenText = list[i];
            matchedCmd = hit;
            break;
          }
        }

        if (!matchedCmd) {
          setVoiceOverlayState('error', 'No entendí', chosenText, 'Cerrar', 2800);
          return;
        }

        const out = matchedCmd.run() || { ok: true, message: chosenText };
        if (out.danger) {
          // Danger countdown manages its own overlay state
          return;
        }
        if (out.ok === false) {
          setVoiceOverlayState('error', 'No disponible', out.message || chosenText, 'Cerrar', 2800);
        } else {
          setVoiceOverlayState('ok', 'Listo', out.message || chosenText, '', 2400);
        }
        return;
      }

      if (st === 'error') {
        voiceIsListening = false;
        setVoiceOverlayState('error', 'Voz', txt || 'No se entendió el comando', 'Cerrar', 2600);
        return;
      }

      // 'idle'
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
        rec.maxAlternatives = 4;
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
            for (let i = 0; i < Math.min(4, last.length); i++) {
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
