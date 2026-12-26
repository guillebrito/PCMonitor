    // ==================== NATIVE ANDROID APK BRIDGE & HYBRID MODE ====================
    const IS_NATIVE_APK = !!(typeof window !== 'undefined' && window.PCMonitorNative);
    const API_TOKEN_KEY = 'pcmonitor_api_token';
    let _lastApiTokenToastTs = 0;

    function escMd(s) {
      return String(s || '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
    }

    function safeHttpUrl(u) {
      const s = String(u || '').trim();
      if (!s) return '';
      if (/^(https?:\/\/|\/api\/|\.\/)/i.test(s)) return s;
      return '';
    }

    function safeCssColor(c) {
      const s = String(c || '').trim();
      if (!s) return '';
      if (/^#(?:[0-9a-f]{3}|[0-9a-f]{4}|[0-9a-f]{6}|[0-9a-f]{8})$/i.test(s)) return s;
      if (/^rgba?\(\s*\d{1,3}\s*,\s*\d{1,3}\s*,\s*\d{1,3}(?:\s*,\s*(?:0|1|0?\.\d+))?\s*\)$/i.test(s)) return s;
      return '';
    }

    function getApiToken() {
      try {
        return String(localStorage.getItem(API_TOKEN_KEY) || '').trim();
      } catch (e) {
        return '';
      }
    }

    function setApiToken(tok) {
      const clean = String(tok || '').trim();
      try {
        if (clean) localStorage.setItem(API_TOKEN_KEY, clean);
        else localStorage.removeItem(API_TOKEN_KEY);
      } catch (e) {}
    }

    try {
      if (typeof window !== 'undefined' && window.location && window.location.search) {
        const sp = new URLSearchParams(window.location.search);
        const urlTok = sp.get('token');
        if (urlTok && String(urlTok).trim()) {
          setApiToken(urlTok);
        }
      }
    } catch (e) {}

    let pcOfflineMode = false;
    let pcConsecutiveFailures = 0;
    let pcOfflineInitialJumpDone = false;
    let pcSuccessOnce = false;
    let lastDiscoverAttemptTs = 0;
    let pcWasConnectedOnceForTv = false;

    function getNativeServerUrl() {
      if (!IS_NATIVE_APK || typeof window.PCMonitorNative.getServerUrl !== 'function') return '';
      try {
        return String(window.PCMonitorNative.getServerUrl() || '').trim().replace(/\/+$/, '');
      } catch (e) { return ''; }
    }

    function apiUrl(path) {
      if (!path) return path;
      if (!IS_NATIVE_APK || !String(path).startsWith('/api/')) return path;
      const base = getNativeServerUrl();
      return base ? (base + path) : '';
    }

    function apiFetch(path, opts) {
      const target = apiUrl(path);
      if (!target) return Promise.reject(new Error('PC server URL not configured'));
      const fetchOpts = Object.assign({}, opts);
      const tok = getApiToken();
      if (tok) {
        if (typeof Headers !== 'undefined') {
          const headers = new Headers(fetchOpts.headers || undefined);
          headers.set('X-PCMonitor-Token', tok);
          fetchOpts.headers = headers;
        } else {
          fetchOpts.headers = Object.assign({}, fetchOpts.headers || {}, { 'X-PCMonitor-Token': tok });
        }
      }
      return fetch(target, fetchOpts).then(res => {
        if (res && res.status === 401 && typeof showToast === 'function') {
          const now = Date.now();
          if (now - _lastApiTokenToastTs > 8000) {
            _lastApiTokenToastTs = now;
            showToast('Token de API requerido (configuralo en IP PC)', 'error');
          }
        }
        return res;
      });
    }

    function nativeVibrate(level, fallbackPattern) {
      if (IS_NATIVE_APK && typeof window.PCMonitorNative.vibrate === 'function') {
        try {
          window.PCMonitorNative.vibrate(level);
          return;
        } catch (e) {}
      }
      if (typeof navigator !== 'undefined' && navigator.vibrate && fallbackPattern) {
        try { navigator.vibrate(fallbackPattern); } catch (_) {}
      }
    }

    const _nativeHttpPending = {};
    let _nativeHttpSeq = 1;
    window.__onNativeHttp = function (reqId, ok, body) {
      const entry = _nativeHttpPending[String(reqId)];
      if (!entry) return;
      delete _nativeHttpPending[String(reqId)];
      clearTimeout(entry.timer);
      if (ok && body) entry.resolve(String(body));
      else entry.reject(new Error('Native HTTP error'));
    };

    function nativeHttpGet(url) {
      if (!IS_NATIVE_APK) return Promise.reject(new Error('Not native APK'));
      if (typeof window.PCMonitorNative.httpGetAsync === 'function') {
        return new Promise((resolve, reject) => {
          const reqId = 'h_' + (_nativeHttpSeq++) + '_' + Date.now();
          const timer = setTimeout(() => {
            if (_nativeHttpPending[reqId]) {
              delete _nativeHttpPending[reqId];
              reject(new Error('Native HTTP timeout'));
            }
          }, 10000);
          _nativeHttpPending[reqId] = { resolve, reject, timer };
          try {
            window.PCMonitorNative.httpGetAsync(reqId, url);
          } catch (e) {
            clearTimeout(timer);
            delete _nativeHttpPending[reqId];
            reject(e);
          }
        });
      }
      return Promise.reject(new Error('No native httpGet available'));
    }

    async function nativeHttpJson(url) {
      const txt = await nativeHttpGet(url);
      return JSON.parse(txt);
    }

    const _nativeDiscoverPending = {};
    let _nativeDiscoverSeq = 1;
    window.__onNativeDiscover = function (reqId, foundUrl) {
      const entry = _nativeDiscoverPending[String(reqId)];
      if (!entry) return;
      delete _nativeDiscoverPending[String(reqId)];
      clearTimeout(entry.timer);
      entry.resolve(String(foundUrl || '').trim().replace(/\/+$/, ''));
    };

    function nativeDiscoverPcUrl(fastOnly) {
      if (!IS_NATIVE_APK) return Promise.resolve('');
      const hasAsync = fastOnly
        ? (typeof window.PCMonitorNative.discoverPcUrlFastAsync === 'function')
        : (typeof window.PCMonitorNative.discoverPcUrlAsync === 'function');
      if (hasAsync) {
        return new Promise((resolve) => {
          const reqId = 'd_' + (_nativeDiscoverSeq++) + '_' + Date.now();
          const timer = setTimeout(() => {
            if (_nativeDiscoverPending[reqId]) {
              delete _nativeDiscoverPending[reqId];
              resolve('');
            }
          }, fastOnly ? 4500 : 12000);
          _nativeDiscoverPending[reqId] = { resolve, timer };
          try {
            if (fastOnly) window.PCMonitorNative.discoverPcUrlFastAsync(reqId);
            else window.PCMonitorNative.discoverPcUrlAsync(reqId);
          } catch (e) {
            clearTimeout(timer);
            delete _nativeDiscoverPending[reqId];
            resolve('');
          }
        });
      }
      return Promise.resolve('');
    }

    function nativeDiscoverPcUrlFast() {
      return nativeDiscoverPcUrl(true);
    }

    const ICON_CACHE_KEY = 'pcmon_icon_cache_v1';
    const ICON_DATA_URL_RE = /^data:image\/(?:png|jpeg|webp|gif|x-icon|vnd\.microsoft\.icon);base64,[A-Za-z0-9+/=]+$/i;
    const ICON_MAX_BLOB_BYTES = 524288;
    const ICON_MAX_DATA_URL_LEN = 720000;
    let _iconCacheMap = null;
    const _iconFetchInFlight = {};
    let _firstPollIconRetryDone = false;

    function loadIconCacheMap() {
      if (_iconCacheMap !== null) return _iconCacheMap;
      _iconCacheMap = {};
      try {
        const raw = localStorage.getItem(ICON_CACHE_KEY);
        if (raw) {
          const parsed = JSON.parse(raw);
          if (parsed && typeof parsed === 'object') {
            Object.keys(parsed).forEach(function (k) {
              const v = parsed[k];
              if (typeof v === 'string' && ICON_DATA_URL_RE.test(v)) {
                _iconCacheMap[k] = v;
              }
            });
          }
        }
      } catch (e) {
        _iconCacheMap = {};
      }
      return _iconCacheMap;
    }

    function getCachedIconDataUrl(iconId) {
      const k = String(iconId || '').trim();
      if (!k) return '';
      const map = loadIconCacheMap();
      return map[k] || '';
    }

    function removeCachedIconDataUrl(iconId) {
      const k = String(iconId || '').trim();
      if (!k) return;
      const map = loadIconCacheMap();
      if (!Object.prototype.hasOwnProperty.call(map, k)) return;
      delete map[k];
      try {
        if (Object.keys(map).length === 0) localStorage.removeItem(ICON_CACHE_KEY);
        else localStorage.setItem(ICON_CACHE_KEY, JSON.stringify(map));
      } catch (e) {}
    }

    function saveCachedIconDataUrl(iconId, dataUrl) {
      const k = String(iconId || '').trim();
      if (!k || typeof dataUrl !== 'string' || !ICON_DATA_URL_RE.test(dataUrl) || dataUrl.length > ICON_MAX_DATA_URL_LEN) return false;
      const map = loadIconCacheMap();
      if (map[k] === dataUrl) return true;
      const hadPrev = Object.prototype.hasOwnProperty.call(map, k);
      const prevVal = map[k];
      map[k] = dataUrl;
      try {
        localStorage.setItem(ICON_CACHE_KEY, JSON.stringify(map));
        return true;
      } catch (e) {
        const keys = Object.keys(map).filter(function (x) { return x !== k; });
        while (keys.length > 0) {
          const drop = keys.shift();
          delete map[drop];
          try {
            localStorage.setItem(ICON_CACHE_KEY, JSON.stringify(map));
            return true;
          } catch (_) {}
        }
        if (hadPrev) map[k] = prevVal;
        else delete map[k];
        try {
          if (Object.keys(map).length === 0) localStorage.removeItem(ICON_CACHE_KEY);
          else localStorage.setItem(ICON_CACHE_KEY, JSON.stringify(map));
        } catch (_) {}
        return false;
      }
    }

    function normalizeIconDataUrl(dataUrl, contentType) {
      if (typeof dataUrl !== 'string' || !dataUrl) return '';
      const commaIdx = dataUrl.indexOf(',');
      if (commaIdx <= 0) return '';
      const header = dataUrl.slice(0, commaIdx);
      const b64 = dataUrl.slice(commaIdx + 1).replace(/\s+/g, '');
      if (!b64 || !/^[A-Za-z0-9+/=]+$/.test(b64)) return '';
      const direct = header + ',' + b64;
      if (ICON_DATA_URL_RE.test(direct)) return direct;
      if (/^data:(?:|application\/octet-stream|[^;]*);base64$/i.test(header)) {
        let mime = '';
        const ctMatch = /^image\/(png|jpeg|webp|gif|x-icon|vnd\.microsoft\.icon)\b/i.exec(String(contentType || '').trim());
        if (ctMatch) {
          mime = 'image/' + ctMatch[1].toLowerCase();
        } else if (b64.indexOf('iVBORw0KGgo') === 0) {
          mime = 'image/png';
        } else if (b64.indexOf('/9j/') === 0) {
          mime = 'image/jpeg';
        } else if (b64.indexOf('R0lGOD') === 0) {
          mime = 'image/gif';
        } else if (b64.indexOf('UklGR') === 0) {
          mime = 'image/webp';
        } else if (b64.indexOf('AAABAA') === 0) {
          mime = 'image/x-icon';
        }
        if (mime) {
          const fixed = 'data:' + mime + ';base64,' + b64;
          if (ICON_DATA_URL_RE.test(fixed)) return fixed;
        }
      }
      return '';
    }

    function setButtonIconFallbackVisibility(img, showImg) {
      if (!img) return;
      img.style.display = showImg ? '' : 'none';
      const next = img.nextElementSibling;
      if (next && next.tagName && next.tagName.toLowerCase() === 'svg') {
        next.style.display = showImg ? 'none' : '';
        return;
      }
      const parent = img.parentNode;
      if (parent) {
        const fallbackSvg = parent.querySelector('svg');
        if (fallbackSvg) fallbackSvg.style.display = showImg ? 'none' : '';
      }
    }

    function applyButtonIconImgState(img, dataUrl) {
      if (!img || !dataUrl || !ICON_DATA_URL_RE.test(dataUrl)) return;
      img.dataset.iconMode = 'cache';
      delete img.dataset.directTried;
      if (img.getAttribute('src') !== dataUrl) {
        img.src = dataUrl;
      }
      setButtonIconFallbackVisibility(img, true);
    }

    function applyDirectButtonIconFallbackEl(img, iconId, forceRefresh) {
      if (!img) return;
      const k = String(iconId || img.getAttribute('data-icon-id') || '').trim();
      if (!k) {
        setButtonIconFallbackVisibility(img, false);
        return;
      }
      const rawUrl = apiUrl('/api/icon/custom?id=' + encodeURIComponent(k) + (forceRefresh ? ('&t=' + Date.now()) : ''));
      const directSrc = safeHttpUrl(rawUrl);
      if (!directSrc) {
        setButtonIconFallbackVisibility(img, false);
        return;
      }
      if (!forceRefresh && img.dataset.directTried === directSrc) {
        if (img.complete && img.naturalWidth > 0) setButtonIconFallbackVisibility(img, true);
        else setButtonIconFallbackVisibility(img, false);
        return;
      }
      img.dataset.iconMode = 'direct';
      img.dataset.directTried = directSrc;
      if (img.getAttribute('src') !== directSrc) {
        setButtonIconFallbackVisibility(img, false);
        img.src = directSrc;
      } else if (img.complete && img.naturalWidth > 0) {
        setButtonIconFallbackVisibility(img, true);
      } else {
        setButtonIconFallbackVisibility(img, false);
      }
    }

    function applyDirectButtonIconFallback(iconId, forceRefresh) {
      const k = String(iconId || '').trim();
      if (!k) return;
      document.querySelectorAll('img.sd-app-icon[data-icon-id]').forEach(function (el) {
        if (el.getAttribute('data-icon-id') === k) {
          applyDirectButtonIconFallbackEl(el, k, forceRefresh);
        }
      });
    }

    function handleButtonIconError(img) {
      if (!img) return;
      const iconId = String(img.getAttribute('data-icon-id') || '').trim();
      const mode = img.dataset.iconMode || '';
      if (mode === 'cache') {
        if (iconId) removeCachedIconDataUrl(iconId);
        img.dataset.iconMode = '';
        if (iconId && !pcOfflineMode) {
          applyDirectButtonIconFallbackEl(img, iconId, false);
          return;
        }
      }
      setButtonIconFallbackVisibility(img, false);
    }

    function fetchAndCacheButtonIcon(iconId, forceRefresh) {
      const k = String(iconId || '').trim();
      if (!k) return;
      if (pcOfflineMode && !forceRefresh) return;
      if (_iconFetchInFlight[k]) return;
      const path = '/api/icon/custom?id=' + encodeURIComponent(k) + (forceRefresh ? ('&t=' + Date.now()) : '');
      if (!apiUrl(path)) return;
      _iconFetchInFlight[k] = true;
      let notFound = false;
      let resContentType = '';
      apiFetch(path, { cache: forceRefresh ? 'no-store' : 'reload' })
        .then(function (res) {
          if (!res) return null;
          if (res.status === 404) {
            notFound = true;
            removeCachedIconDataUrl(k);
            return null;
          }
          if (!res.ok) return null;
          resContentType = (res.headers && typeof res.headers.get === 'function' ? res.headers.get('content-type') : '') || '';
          return res.blob();
        })
        .then(function (blob) {
          if (!blob || !blob.size || blob.size > ICON_MAX_BLOB_BYTES) return '';
          return new Promise(function (resolve) {
            try {
              const reader = new FileReader();
              reader.onloadend = function () {
                resolve(typeof reader.result === 'string' ? reader.result : '');
              };
              reader.onerror = function () { resolve(''); };
              reader.readAsDataURL(blob);
            } catch (e) {
              resolve('');
            }
          });
        })
        .then(function (rawDataUrl) {
          if (notFound) {
            document.querySelectorAll('img.sd-app-icon[data-icon-id]').forEach(function (el) {
              if (el.getAttribute('data-icon-id') === k) {
                setButtonIconFallbackVisibility(el, false);
              }
            });
            return;
          }
          const dataUrl = normalizeIconDataUrl(rawDataUrl, resContentType);
          if (dataUrl) {
            saveCachedIconDataUrl(k, dataUrl);
            document.querySelectorAll('img.sd-app-icon[data-icon-id]').forEach(function (el) {
              if (el.getAttribute('data-icon-id') === k) {
                applyButtonIconImgState(el, dataUrl);
              }
            });
            return;
          }
          applyDirectButtonIconFallback(k, !!forceRefresh);
        })
        .catch(function () {
          if (!notFound) applyDirectButtonIconFallback(k, !!forceRefresh);
        })
        .finally(function () {
          delete _iconFetchInFlight[k];
        });
    }

    function syncSwgohIconSrc(forceReload) {
      document.querySelectorAll('img.sd-app-icon[data-icon-id]').forEach(function (appImg) {
        const iconId = appImg.getAttribute('data-icon-id');
        if (!iconId) return;
        const cached = getCachedIconDataUrl(iconId);
        if (cached && !forceReload) {
          applyButtonIconImgState(appImg, cached);
          return;
        }
        if (cached && forceReload) {
          applyButtonIconImgState(appImg, cached);
        }
        if (!pcOfflineMode && (forceReload || !cached)) {
          if (!forceReload && appImg.dataset.iconMode === 'direct' && appImg.complete && appImg.naturalWidth > 0) {
            return;
          }
          fetchAndCacheButtonIcon(iconId, !!forceReload);
        }
      });
    }

    function normalizePcServerInput(raw) {
      let s = String(raw || '').trim();
      if (!s) return '';
      if (!/^https?:\/\//i.test(s)) s = 'http://' + s;
      s = s.replace(/\/+$/, '');
      if (/^https?:\/\/[^/:]+$/i.test(s)) s += ':8080';
      return s;
    }

    function onConnBadgeClick() {
      if (!IS_NATIVE_APK) return;
      openPcIpModal();
    }

    function openPcIpModal() {
      const modal = document.getElementById('pcIpModal');
      const inp = document.getElementById('pcIpInput');
      const tokInp = document.getElementById('pcTokenInput');
      const st = document.getElementById('pcIpStatusTxt');
      if (!modal) return;
      if (inp) inp.value = getNativeServerUrl();
      if (tokInp) tokInp.value = getApiToken();
      if (st) {
        st.textContent = pcOfflineMode ? 'PC APAGADA (Modo autónomo)' : 'LIVE · Conectado a la PC';
        st.style.color = pcOfflineMode ? '#94a3b8' : '#4DB388';
      }
      modal.classList.add('open');
    }

    function closePcIpModal() {
      const modal = document.getElementById('pcIpModal');
      if (modal) modal.classList.remove('open');
    }

    function savePcIpFromModal() {
      const inp = document.getElementById('pcIpInput');
      const tokInp = document.getElementById('pcTokenInput');
      if (tokInp) setApiToken(tokInp.value);
      const norm = normalizePcServerInput(inp ? inp.value : '');
      if (!norm) {
        showToast('Ingresá una IP o URL válida');
        return;
      }
      if (IS_NATIVE_APK && typeof window.PCMonitorNative.setServerUrl === 'function') {
        try { window.PCMonitorNative.setServerUrl(norm); } catch (e) {}
      }
      pcConsecutiveFailures = 0;
      lastCoverVersion = -1;
      syncSwgohIconSrc(true);
      closePcIpModal();
      showToast('Conectando a ' + norm);
      if (typeof schedulePoll === 'function') schedulePoll(true);
    }

    async function discoverPcFromModal() {
      const btn = document.getElementById('pcDiscoverBtn');
      const inp = document.getElementById('pcIpInput');
      const st = document.getElementById('pcIpStatusTxt');
      if (btn) {
        btn.disabled = true;
        btn.textContent = 'Buscando PC...';
      }
      if (st) {
        st.textContent = 'Escaneando red local / USB...';
        st.style.color = 'var(--cyan)';
      }
      try {
        const found = await nativeDiscoverPcUrl();
        if (found) {
          if (inp) inp.value = found;
          if (IS_NATIVE_APK && typeof window.PCMonitorNative.setServerUrl === 'function') {
            try { window.PCMonitorNative.setServerUrl(found); } catch (e) {}
          }
          pcConsecutiveFailures = 0;
          lastCoverVersion = -1;
          syncSwgohIconSrc(true);
          closePcIpModal();
          showToast('PC encontrada: ' + found);
          if (typeof schedulePoll === 'function') schedulePoll(true);
        } else {
          if (st) {
            st.textContent = 'No se encontró la PC encendida';
            st.style.color = '#D49B4B';
          }
          showToast('No se encontró la PC en la red');
        }
      } finally {
        if (btn) {
          btn.disabled = false;
          btn.textContent = 'Buscar PC automáticamente';
        }
      }
    }

    if (IS_NATIVE_APK) {
      ['connBadge1', 'connBadge2'].forEach(id => {
        const el = document.getElementById(id);
        if (el) el.classList.add('conn-badge-clickable');
      });
    }

    const MAX_PTS = 70;
    const fpsHistory = [];
    const gpuHistory = [];
    const cpuHistory = [];

    let sessionApp = '';
    let sessionFpsSamples = [];
    let noGameTicks = 0;

    let lastCoverVersion = -1;
    let initialUiVersion = null;
    const PLAYER_COLLAPSED_KEY = 'pcmon_player_collapsed_v1';
    let playerCollapsed = (function () {
      try { return localStorage.getItem(PLAYER_COLLAPSED_KEY) === '1'; } catch (e) { return false; }
    })();

    function syncPlayerCollapsedFromStorage() {
      try { playerCollapsed = (localStorage.getItem(PLAYER_COLLAPSED_KEY) === '1'); } catch (e) { playerCollapsed = false; }
      applyPlayerCollapsedUI();
    }

    function applyPlayerCollapsedUI() {
      const grid = document.getElementById('deckGrid');
      if (grid) grid.classList.toggle('player-collapsed', !!playerCollapsed);
      if (typeof renderDeckButtonsForCurrentMode === 'function') renderDeckButtonsForCurrentMode();
    }

    function togglePlayerCollapsed(forceState) {
      playerCollapsed = (typeof forceState === 'boolean') ? forceState : !playerCollapsed;
      try { localStorage.setItem(PLAYER_COLLAPSED_KEY, playerCollapsed ? '1' : '0'); } catch (e) {}
      applyPlayerCollapsedUI();
      if (typeof schedulePrefsBackupUpload === 'function') schedulePrefsBackupUpload();
    }
    applyPlayerCollapsedUI();
    let appliedTheme = '';
    let currentPageIdx = 0;
    let lastStatsData = null;
    let lastFpsActive = false;
    let appHidden = false;
    let standbyBlackoutActive = false;
    let lastWeatherAnimActive = null;
    document.body.dataset.page = '0';

    function syncWeatherAnimState(force) {
      const pageEl = document.getElementById('pageWeather');
      const active = (currentPageIdx === 2) && !document.hidden && !appHidden && !standbyBlackoutActive;
      if (!force && active === lastWeatherAnimActive) return;
      lastWeatherAnimActive = active;
      if (pageEl) {
        pageEl.classList.toggle('weather-anim-active', active);
      }
      document.body.classList.toggle('weather-anim-active', active);
      const svgScope = document.getElementById('weatherCard') || pageEl;
      if (svgScope && typeof svgScope.querySelectorAll === 'function') {
        const svgs = svgScope.querySelectorAll('svg');
        for (let i = 0; i < svgs.length; i++) {
          const svg = svgs[i];
          try {
            if (active) {
              if (typeof svg.unpauseAnimations === 'function') svg.unpauseAnimations();
            } else {
              if (typeof svg.pauseAnimations === 'function') svg.pauseAnimations();
            }
          } catch (e) {}
        }
      }
    }

    const _longPressGroups = {};
    function cancelLongPressGroup(groupName) {
      if (!groupName) return;
      const fn = _longPressGroups[groupName];
      if (typeof fn === 'function') {
        _longPressGroups[groupName] = null;
        fn();
      }
    }

    function bindLongPress(el, opts) {
      if (!el) return null;
      const o = opts || {};
      const key = o.key || 'default';
      if (!el._lpBindings) el._lpBindings = {};
      if (el._lpBindings[key]) return el._lpBindings[key];

      const duration = (typeof o.duration === 'number') ? o.duration : 550;
      const moveThreshold = (typeof o.moveThreshold === 'number') ? o.moveThreshold : 12;
      const pressClass = o.pressClass || '';
      const pressDelay = (typeof o.pressDelay === 'number') ? o.pressDelay : 0;
      const delegate = o.delegate || '';
      const ignoreSelector = o.ignoreSelector || '';
      const group = o.group || '';
      const suppressClick = o.suppressClick !== false;
      const useCaptureClick = !!o.useCaptureClick;
      const stopImmediate = !!o.stopImmediate;
      const onLongPress = (typeof o.onLongPress === 'function') ? o.onLongPress : null;
      const onTap = (typeof o.onTap === 'function') ? o.onTap : null;

      let lpTimer = null;
      let visualTimer = null;
      let lpFired = false;
      let startX = 0;
      let startY = 0;
      let lastTouchTs = 0;
      let activeTarget = null;

      const resolveTarget = (rawTarget) => {
        if (ignoreSelector && rawTarget && rawTarget.closest && rawTarget.closest(ignoreSelector)) {
          return null;
        }
        if (delegate) {
          const matched = (rawTarget && rawTarget.closest) ? rawTarget.closest(delegate) : null;
          return (matched && el.contains(matched)) ? matched : null;
        }
        return el;
      };

      const clear = () => {
        if (lpTimer) {
          clearTimeout(lpTimer);
          lpTimer = null;
        }
        if (visualTimer) {
          clearTimeout(visualTimer);
          visualTimer = null;
        }
        if (pressClass && activeTarget) {
          activeTarget.classList.remove(pressClass);
        }
        activeTarget = null;
        if (group && _longPressGroups[group] === clear) {
          _longPressGroups[group] = null;
        }
      };

      const start = (rawTarget, x, y) => {
        const target = resolveTarget(rawTarget);
        if (!target) return;
        clear();
        if (group) {
          cancelLongPressGroup(group);
          _longPressGroups[group] = clear;
        }
        lpFired = false;
        activeTarget = target;
        startX = x;
        startY = y;
        if (pressClass) {
          if (pressDelay > 0) {
            visualTimer = setTimeout(() => {
              visualTimer = null;
              if (activeTarget) activeTarget.classList.add(pressClass);
            }, pressDelay);
          } else {
            activeTarget.classList.add(pressClass);
          }
        }
        lpTimer = setTimeout(() => {
          lpTimer = null;
          if (visualTimer) {
            clearTimeout(visualTimer);
            visualTimer = null;
          }
          const firedEl = activeTarget;
          if (pressClass && firedEl) firedEl.classList.remove(pressClass);
          if (group && _longPressGroups[group] === clear) {
            _longPressGroups[group] = null;
          }
          lpFired = true;
          if (onLongPress) onLongPress(firedEl);
        }, duration);
      };

      const move = (x, y) => {
        if (!lpTimer) return;
        if (Math.abs(x - startX) > moveThreshold || Math.abs(y - startY) > moveThreshold) {
          clear();
        }
      };

      el.addEventListener('touchstart', (e) => {
        lastTouchTs = Date.now();
        if (!e.touches || e.touches.length !== 1) return;
        start(e.target, e.touches[0].clientX, e.touches[0].clientY);
      }, { passive: true });

      el.addEventListener('touchmove', (e) => {
        if (!lpTimer || !e.touches || e.touches.length !== 1) return;
        move(e.touches[0].clientX, e.touches[0].clientY);
      }, { passive: true });

      el.addEventListener('touchend', () => {
        lastTouchTs = Date.now();
        clear();
      }, { passive: true });

      el.addEventListener('touchcancel', clear, { passive: true });

      el.addEventListener('mousedown', (e) => {
        if (Date.now() - lastTouchTs < 800 || e.button !== 0) return;
        start(e.target, e.clientX, e.clientY);
      });

      el.addEventListener('mousemove', (e) => {
        if (!lpTimer || Date.now() - lastTouchTs < 800) return;
        move(e.clientX, e.clientY);
      });

      el.addEventListener('mouseup', () => {
        if (Date.now() - lastTouchTs < 800) return;
        clear();
      });

      el.addEventListener('mouseleave', clear);

      el.addEventListener('contextmenu', (e) => {
        if (delegate) {
          if (resolveTarget(e.target)) e.preventDefault();
        } else if (!ignoreSelector || resolveTarget(e.target)) {
          e.preventDefault();
        }
      });

      if (suppressClick || onTap) {
        el.addEventListener('click', (e) => {
          if (lpFired) {
            lpFired = false;
            if (suppressClick) {
              e.preventDefault();
              if (stopImmediate && typeof e.stopImmediatePropagation === 'function') {
                e.stopImmediatePropagation();
              } else if (typeof e.stopPropagation === 'function') {
                e.stopPropagation();
              }
            }
            return;
          }
          if (onTap) {
            const target = resolveTarget(e.target);
            if (target) onTap(target, e);
          }
        }, useCaptureClick);
      }

      const handle = { cancel: clear };
      el._lpBindings[key] = handle;
      return handle;
    }

    const THEME_STORAGE_KEY = 'pcmon_theme_v1';
    const THEME_SVG_PALETTES = {
      slate:   { stroke: '#5A9BF6', grid: '#2A2F3A', bgMode: 'dots',    fillTop: '0.14', fillBot: '0.01', metaBg: '#111317' },
      moss:    { stroke: '#4FBF8E', grid: '#32413B', bgMode: 'grid',    fillTop: '0.16', fillBot: '0.01', metaBg: '#0F1412' },
      stealth: { stroke: '#D96B78', grid: '#1D222C', bgMode: 'minimal', fillTop: '0',    fillBot: '0',    metaBg: '#090A0D' }
    };

    function normalizeThemeId(themeId) {
      const t = String(themeId || '').trim().toLowerCase();
      if (t === 'moss' || t === 'stealth') return t;
      return 'slate';
    }

    function applyTheme(themeId) {
      const t = normalizeThemeId(themeId);
      if (t === appliedTheme) return;
      appliedTheme = t;
      document.body.setAttribute('data-theme', t);
      try { localStorage.setItem(THEME_STORAGE_KEY, t); } catch (e) {}
      const pal = THEME_SVG_PALETTES[t];
      const metaTheme = document.querySelector('meta[name="theme-color"]');
      if (metaTheme) metaTheme.setAttribute('content', pal.metaBg);
      const setSvgColor = (lineId, gradId, gridId, gw, gh) => {
        const line = document.getElementById(lineId);
        if (line) {
          line.setAttribute('stroke', pal.stroke);
          line.setAttribute('stroke-width', '1.75');
        }
        const grad = document.getElementById(gradId);
        if (grad) {
          const stops = grad.querySelectorAll('stop');
          stops.forEach((s, idx) => {
            s.setAttribute('stop-color', pal.stroke);
            s.setAttribute('stop-opacity', idx === 0 ? pal.fillTop : pal.fillBot);
          });
        }
        const grid = document.getElementById(gridId);
        if (grid) {
          if (pal.bgMode === 'dots') {
            grid.setAttribute('width', '18');
            grid.setAttribute('height', '18');
            grid.innerHTML = `<rect x="8" y="8" width="1.6" height="1.6" fill="${pal.grid}" opacity="0.85" />`;
          } else if (pal.bgMode === 'minimal') {
            grid.setAttribute('width', String(gw));
            grid.setAttribute('height', '33.3');
            grid.innerHTML = `<path d="M 0 33 L ${gw} 33" fill="none" stroke="${pal.grid}" stroke-opacity="0.9" stroke-width="0.8" />`;
          } else {
            grid.setAttribute('width', String(gw));
            grid.setAttribute('height', String(gh));
            grid.innerHTML = `<path d="M ${gw} 0 L 0 0 0 ${gh}" fill="none" stroke="${pal.grid}" stroke-opacity="0.65" stroke-width="0.7" />`;
          }
        }
      };
      setSvgColor('fpsLine', 'fpsGrad', 'gridFps', 25, 17.5);
      setSvgColor('gpuLine', 'gpuGrad', 'gridGpu', 24, 25);
      setSvgColor('cpuLine', 'cpuGrad', 'gridCpu', 24, 25);
    }

    (function bootSavedTheme() {
      let saved = 'slate';
      try { saved = localStorage.getItem(THEME_STORAGE_KEY) || 'slate'; } catch (e) {}
      applyTheme(saved);
    })();
    let isPlayingState = false;
    let volDragging = false;
    let volDebounce = null;
    let volDragClearTimer = null;
    let toastTimer = null;

    let wakeLock = null;
    let inFlight = false;
    let goalReturnTimer = null;
    let goalReturnPage = null;
    let isGoalTempJump = false;
    let isGoalAutoScroll = false;
    let goalAutoScrollTimer = null;

    function cancelGoalReturn() {
      if (goalReturnTimer) {
        clearTimeout(goalReturnTimer);
        goalReturnTimer = null;
      }
      goalReturnPage = null;
    }

    function triggerGoalScreenJump() {
      if (currentPageIdx !== 2) {
        // Preserve original screen if a second goal happens during the 10s peek
        if (goalReturnPage === null) {
          goalReturnPage = currentPageIdx;
        }
        isGoalTempJump = true;
        isGoalAutoScroll = true;
        clearTimeout(goalAutoScrollTimer);
        goalAutoScrollTimer = setTimeout(() => { isGoalAutoScroll = false; }, 700);
        goPage(2);
      }
      if (goalReturnPage !== null) {
        clearTimeout(goalReturnTimer);
        goalReturnTimer = setTimeout(() => {
          const target = goalReturnPage;
          goalReturnTimer = null;
          goalReturnPage = null;
          if (target !== null && target !== 2 && currentPageIdx === 2) {
            if (target === 3 && (typeof pipAvailable === 'undefined' || !pipAvailable)) return;
            isGoalAutoScroll = true;
            clearTimeout(goalAutoScrollTimer);
            goalAutoScrollTimer = setTimeout(() => { isGoalAutoScroll = false; }, 700);
            goPage(target);
          }
        }, 10000);
      }
    }

    const pager = document.getElementById('pager');
    let lastPageIdxEntered = 0;
    let targetPageIdx = null;
    let scrollSettleTimer = null;
    let lastRemoteNavSeq = null;
    let lastRemoteNavSteps = 0;

    function updatePageDots(idx) {
      for (let i = 0; i < 4; i++) {
        const dot = document.getElementById('dot' + i);
        if (dot) dot.className = (i === idx) ? 'dot active' : (i === 3 && (typeof pipAvailable === 'undefined' || !pipAvailable) ? 'dot pip-unavailable' : 'dot');
      }
    }

    function settlePageScroll(forcedIdx) {
      clearTimeout(scrollSettleTimer);
      scrollSettleTimer = null;
      const idx = (typeof forcedIdx === 'number')
        ? forcedIdx
        : Math.round(pager.scrollLeft / Math.max(1, window.innerWidth));
      targetPageIdx = null;
      currentPageIdx = idx;
      document.body.dataset.page = String(idx);
      updatePageDots(idx);
      handlePageChange(idx);
      isGoalTempJump = false;
    }

    function handlePageChange(idx) {
      document.body.dataset.page = String(idx);
      syncWeatherAnimState();
      if (idx === lastPageIdxEntered) return;
      if (typeof closeVolPopover === 'function') closeVolPopover();
      const prev = lastPageIdxEntered;
      lastPageIdxEntered = idx;
      if (lastStatsData) {
        if (idx === 0 && typeof renderPage0Stats === 'function') renderPage0Stats(lastStatsData);
        else if (idx === 1 && typeof renderPage1Stats === 'function') renderPage1Stats(lastStatsData);
        else if (idx === 3 && typeof updatePipMediaUI === 'function') updatePipMediaUI(lastStatsData.media, lastStatsData.audio);
      }
      if (idx === 2) {
        if (typeof startClockTimer === 'function') startClockTimer();
        if (typeof syncAutoRotateUI === 'function') syncAutoRotateUI();
        if (typeof flushFutbolRenderIfDirty === 'function') flushFutbolRenderIfDirty();
        if (IS_NATIVE_APK && pcOfflineMode && typeof standaloneState !== 'undefined' && standaloneState.historyTs === 0 && typeof pollWidgets === 'function') {
          pollWidgets();
        }
        if (typeof updateClock === 'function') {
          updateClock();
          if (typeof syncMatchListScrollAnchor === 'function') {
            requestAnimationFrame(() => syncMatchListScrollAnchor());
          }
        }
      } else if (prev === 2) {
        if (typeof stopClockTimer === 'function') stopClockTimer();
        if (typeof stopAutoRotateTimer === 'function') stopAutoRotateTimer();
      }
      if (idx === 0 && typeof schedulePoll === 'function') {
        schedulePoll(true);
      } else if (typeof schedulePoll === 'function') {
        schedulePoll(false);
      }
      if (idx === 3 && typeof startPipMode === 'function') {
        startPipMode();
      } else if (prev === 3 && idx !== 3 && typeof stopPipMode === 'function') {
        stopPipMode(true);
      }
    }

    function goPage(idx) {
      if (idx === 3 && (typeof pipAvailable === 'undefined' || !pipAvailable)) return;
      if (idx !== currentPageIdx) closeVolPopover();
      if (!isGoalAutoScroll && goalReturnPage !== null) {
        cancelGoalReturn();
      }
      targetPageIdx = idx;
      currentPageIdx = idx;
      document.body.dataset.page = String(idx);
      syncWeatherAnimState();
      updatePageDots(idx);
      const desiredLeft = idx * window.innerWidth;
      clearTimeout(scrollSettleTimer);
      if (Math.abs(pager.scrollLeft - desiredLeft) < 2) {
        settlePageScroll(idx);
        return;
      }
      pager.scrollTo({ left: desiredLeft, behavior: 'smooth' });
      scrollSettleTimer = setTimeout(() => {
        settlePageScroll();
      }, 350);
    }
    pager.addEventListener('scroll', () => {
      const idx = Math.round(pager.scrollLeft / Math.max(1, window.innerWidth));
      if (targetPageIdx !== null) {
        clearTimeout(scrollSettleTimer);
        if (idx === targetPageIdx && Math.abs(pager.scrollLeft - targetPageIdx * window.innerWidth) < 2) {
          settlePageScroll(idx);
          return;
        }
        scrollSettleTimer = setTimeout(() => settlePageScroll(), 180);
        return;
      }
      currentPageIdx = idx;
      document.body.dataset.page = String(idx);
      if (!isGoalAutoScroll && goalReturnPage !== null && idx !== 2) {
        cancelGoalReturn();
      }
      updatePageDots(idx);
      clearTimeout(scrollSettleTimer);
      scrollSettleTimer = setTimeout(() => settlePageScroll(idx), 180);
    }, { passive: true });
    pager.addEventListener('scrollend', () => {
      settlePageScroll();
    }, { passive: true });

    // Restore screen after auto-reload (Screen 4 activates automatically if PiP is open)
    try {
      const savedPage = parseInt(sessionStorage.getItem('pcmon_page') || '0', 10);
      if (savedPage === 1 || savedPage === 2) {
        sessionStorage.removeItem('pcmon_page');
        currentPageIdx = savedPage;
        document.body.dataset.page = String(savedPage);
        lastPageIdxEntered = savedPage;
        pager.style.scrollBehavior = 'auto';
        pager.scrollLeft = savedPage * window.innerWidth;
        requestAnimationFrame(() => { pager.style.scrollBehavior = 'smooth'; });
        for (let i = 0; i < 4; i++) {
          const dot = document.getElementById('dot' + i);
          if (dot) dot.className = (i === savedPage) ? 'dot active' : (i === 3 ? 'dot pip-unavailable' : 'dot');
        }
      } else {
        sessionStorage.removeItem('pcmon_page');
      }
    } catch (e) {}
    syncWeatherAnimState(true);

    function showToast(msg, type) {
      const el = document.getElementById('toast');
      if (!el) return;
      el.textContent = msg;
      el.classList.remove('toast-success', 'toast-warn', 'toast-error');
      const t = String(type || 'info').toLowerCase();
      if (t === 'success' || t === 'warn' || t === 'error') {
        el.classList.add('toast-' + t);
      }
      el.classList.add('show');
      clearTimeout(toastTimer);
      toastTimer = setTimeout(() => el.classList.remove('show'), t === 'error' ? 4500 : 2400);
    }

    function flashBtn(el) {
      if (!el) return;
      el.classList.remove('flash');
      void el.offsetWidth;
      el.classList.add('flash');
      clearTimeout(el._flashTimer);
      el._flashTimer = setTimeout(() => el.classList.remove('flash'), 420);
    }

    function openPowerModal() { document.getElementById('powerModal').classList.add('open'); }
    function closePowerModal() { document.getElementById('powerModal').classList.remove('open'); }
    function toggleVolPopover(ev) {
      if (ev && ev.stopPropagation) ev.stopPropagation();
      const bg = document.getElementById('volPopoverBg');
      if (!bg) return;
      bg.classList.toggle('open');
    }
    function closeVolPopover() {
      const bg = document.getElementById('volPopoverBg');
      if (bg) bg.classList.remove('open');
    }
    async function execPower(actionId) {
      closePowerModal();
      const res = await runAction(actionId);
      if (IS_NATIVE_APK && res && res.ok !== false &&
          (actionId === 'sleep' || actionId === 'restart' || actionId === 'shutdown')) {
        if (typeof window.PCMonitorNative.sendTvAutoPower === 'function') {
          try { window.PCMonitorNative.sendTvAutoPower('off'); } catch (e) {}
        }
      }
    }

    function updateVolSliderFill(val) {
      const pct = Math.max(0, Math.min(100, Math.round(Number(val) || 0)));
      const fill = document.getElementById('volFill');
      if (fill) fill.style.width = pct + '%';
      const railVol = document.getElementById('railVolVal');
      if (railVol) railVol.textContent = pct + '%';
    }

    async function stepVolume(delta) {
      volDragging = true;
      const slider = document.getElementById('volSlider');
      let next = Math.max(0, Math.min(100, parseInt(slider.value || '50', 10) + delta));
      slider.value = next;
      document.getElementById('volVal').textContent = next + '%';
      updateVolSliderFill(next);
      try {
        const res = await apiFetch('/api/volume/step?delta=' + delta, { method: 'POST' });
        const d = await res.json();
        if (typeof d.volume === 'number') {
          slider.value = d.volume;
          document.getElementById('volVal').textContent = d.volume + '%';
          updateVolSliderFill(d.volume);
        }
      } catch (e) {}
      clearTimeout(volDragClearTimer);
      volDragClearTimer = setTimeout(() => { volDragging = false; }, 350);
    }

    // ==================== BATTERY INDICATOR & 4-TIER ALERTS ====================
    const battAlertState = {
      prevPct: null,
      prevCharging: null,
      fired90Up: false,
      fired90Down: false,
      fired50: false,
      fired20: false,
      fired10: false,
      currentTier: '',
      timer: null
    };

    function renderBatteryPills(pct, charging) {
      const p = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
      const chg = !!charging;
      let stateCls = '';
      if (chg) stateCls = ' charging';
      else if (p <= 10) stateCls = ' crit';
      else if (p <= 20) stateCls = ' low';
      else if (p <= 50) stateCls = ' warn';
      const cls = 'batt-pill' + stateCls;
      const bolt = chg ? '<svg width="10" height="10" viewBox="0 0 24 24" fill="currentColor"><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/></svg>' : '';
      const icon = '<svg width="14" height="10" viewBox="0 0 26 14" fill="none"><rect x="1" y="1" width="21" height="12" rx="2.5" stroke="currentColor" stroke-width="1.8"/><rect x="23" y="4.5" width="2" height="5" rx="0.8" fill="currentColor"/><rect x="3.2" y="3.2" width="' + Math.max(1, (16.6 * p / 100)).toFixed(1) + '" height="7.6" rx="1" fill="currentColor"/></svg>';
      const html = bolt + icon + '<span>' + p + '%</span>';
      ['batt1', 'batt2', 'batt3', 'batt4'].forEach(id => {
        const el = document.getElementById(id);
        if (el) {
          el.className = cls;
          el.innerHTML = html;
          el.style.display = 'inline-flex';
        }
      });
    }

    function showBatteryAlert(tier, msg, autoDismissMs) {
      const banner = document.getElementById('battAlertBanner');
      const msgEl = document.getElementById('battAlertMsg');
      if (!banner || !msgEl) return;
      clearTimeout(battAlertState.timer);
      battAlertState.currentTier = tier;
      msgEl.textContent = msg;
      banner.className = 'batt-alert-banner show ' + tier;
      if (autoDismissMs > 0) {
        battAlertState.timer = setTimeout(() => {
          dismissBatteryAlert();
        }, autoDismissMs);
      }
    }

    function dismissBatteryAlert() {
      clearTimeout(battAlertState.timer);
      battAlertState.timer = null;
      battAlertState.currentTier = '';
      const banner = document.getElementById('battAlertBanner');
      if (banner) banner.classList.remove('show', 'mild', 'low20', 'crit10');
    }

    function evaluateBatteryAlerts(pct, charging) {
      const p = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
      const chg = !!charging;
      const prevP = battAlertState.prevPct;

      // Hysteresis resets
      if (!chg || p <= 87) battAlertState.fired90Up = false;
      if (chg || p >= 93) battAlertState.fired90Down = false;
      if (p >= 54) battAlertState.fired50 = false;
      if (p >= 24) battAlertState.fired20 = false;
      if (p >= 14) battAlertState.fired10 = false;

      if (chg) {
        // Auto-dismiss any 20% / 10% alert banner when charger connects
        if (battAlertState.currentTier === 'low20' || battAlertState.currentTier === 'crit10') {
          dismissBatteryAlert();
        }
        if (prevP !== null && prevP < 90 && p >= 90 && !battAlertState.fired90Up) {
          battAlertState.fired90Up = true;
          showBatteryAlert('mild', '🔋 Batería al 90% · Podés desconectar', 6000);
        } else if (prevP === null && p >= 90) {
          battAlertState.fired90Up = true;
        }
      } else {
        if (prevP === null) {
          // Startup check: trigger once if already <= 20% or <= 10% and discharging; mark higher mild thresholds as passed
          if (p <= 10) {
            battAlertState.fired10 = true;
            battAlertState.fired20 = true;
            battAlertState.fired50 = true;
            battAlertState.fired90Down = true;
            showBatteryAlert('crit10', '🚨 ¡Batería crítica (10%)! Conectá el cargador ya', 0);
            nativeVibrate('critical10', [400, 100, 400, 100, 500, 120, 500]);
          } else if (p <= 20) {
            battAlertState.fired20 = true;
            battAlertState.fired50 = true;
            battAlertState.fired90Down = true;
            showBatteryAlert('low20', '⚠️ ¡Batería baja (20%)! Conectá el cargador', 12000);
            nativeVibrate('low20', [260, 120, 260, 120, 360]);
          } else {
            if (p <= 50) battAlertState.fired50 = true;
            if (p <= 90) battAlertState.fired90Down = true;
          }
        } else {
          if (p <= 10 && !battAlertState.fired10) {
            battAlertState.fired10 = true;
            battAlertState.fired20 = true;
            showBatteryAlert('crit10', '🚨 ¡Batería crítica (10%)! Conectá el cargador ya', 0);
            nativeVibrate('critical10', [400, 100, 400, 100, 500, 120, 500]);
          } else if (p <= 20 && !battAlertState.fired20) {
            battAlertState.fired20 = true;
            showBatteryAlert('low20', '⚠️ ¡Batería baja (20%)! Conectá el cargador', 12000);
            nativeVibrate('low20', [260, 120, 260, 120, 360]);
          } else if (prevP > 50 && p <= 50 && !battAlertState.fired50) {
            battAlertState.fired50 = true;
            showBatteryAlert('mild', '🔋 Batería al 50%', 6000);
          } else if (prevP > 90 && p <= 90 && !battAlertState.fired90Down) {
            battAlertState.fired90Down = true;
            showBatteryAlert('mild', '🔋 Batería al 90%', 6000);
          }
        }
      }

      battAlertState.prevPct = p;
      battAlertState.prevCharging = chg;
    }

    window.__onNativeBattery = function (pct, charging) {
      const p = Math.max(0, Math.min(100, Math.round(Number(pct) || 0)));
      const chg = !!charging;
      renderBatteryPills(p, chg);
      evaluateBatteryAlerts(p, chg);
    };

    function initBatteryIndicator() {
      if (IS_NATIVE_APK && typeof window.PCMonitorNative.getBatteryJson === 'function') {
        try {
          const raw = window.PCMonitorNative.getBatteryJson();
          if (raw) {
            const b = JSON.parse(raw);
            if (b && typeof b.pct === 'number' && b.pct >= 0) {
              window.__onNativeBattery(b.pct, !!b.charging);
            }
          }
        } catch (e) {}
        return;
      }
      if (!navigator.getBattery) return;
      navigator.getBattery().then(batt => {
        function updateFromBrowser() {
          window.__onNativeBattery(Math.round(batt.level * 100), !!batt.charging);
        }
        updateFromBrowser();
        batt.addEventListener('levelchange', updateFromBrowser);
        batt.addEventListener('chargingchange', updateFromBrowser);
      }).catch(() => {});
    }
    initBatteryIndicator();

    function getAudioDeviceIcon(name) {
      const n = (name || '').toLowerCase();
      if (/auricular|headphone|headset|earphone|bohne|buds|airpod/.test(n)) {
        return '<svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 18v-6a9 9 0 0 1 18 0v6"/><path d="M21 19a2 2 0 0 1-2 2h-1a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2h3zM3 19a2 2 0 0 0 2 2h1a2 2 0 0 0 2-2v-3a2 2 0 0 0-2-2H3z"/></svg>';
      }
      if (/tv|ftv|philips|samsung|lg|sony|hdmi|monitor|display|nvidia high definition/.test(n)) {
        return '<svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="4" width="20" height="14" rx="2"/><line x1="8" y1="21" x2="16" y2="21"/><line x1="12" y1="18" x2="12" y2="21"/></svg>';
      }
      return '<svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="4" y="2" width="16" height="20" rx="2"/><circle cx="12" cy="14" r="4"/><line x1="12" y1="6" x2="12.01" y2="6"/></svg>';
    }

    let audioHubTimer = null;
    let lastAudioDevsSig = '';
    let lastMixerSessSig = '';
    let mixerDraggingProc = null;
    let mixerDragClearTimer = null;
    const appVolTimers = {};

    function openAudioHubModal() {
      const modal = document.getElementById('audioHubModal');
      if (!modal) return;
      modal.classList.add('open');
      lastAudioDevsSig = '';
      lastMixerSessSig = '';
      loadAudioHubDevices(false);
      loadAudioHubSessions(false);
      clearInterval(audioHubTimer);
      audioHubTimer = setInterval(() => {
        if (appHidden || document.hidden || pcOfflineMode) return;
        if (modal.classList.contains('open')) {
          loadAudioHubDevices(true);
          loadAudioHubSessions(true);
        }
      }, 2200);
    }

    function refreshAudioHubNow() {
      lastAudioDevsSig = '';
      lastMixerSessSig = '';
      loadAudioHubDevices(false);
      loadAudioHubSessions(false);
    }

    function closeAudioHubModal() {
      const modal = document.getElementById('audioHubModal');
      if (modal) modal.classList.remove('open');
      clearInterval(audioHubTimer);
      audioHubTimer = null;
      mixerDraggingProc = null;
    }

    async function loadAudioHubDevices(silent) {
      const list = document.getElementById('audioList');
      if (!list) return;
      if (!silent) {
        list.innerHTML = '<div class="sk-stack"><div class="sk-line lg"></div><div class="sk-line"></div><div class="sk-line sm"></div></div>';
      }
      try {
        const res = await apiFetch('/api/audio/devices', { cache: 'no-store' });
        const devs = await res.json();
        if (!devs || !devs.length) {
          if (lastAudioDevsSig !== 'empty') {
            lastAudioDevsSig = 'empty';
            list.innerHTML = '<div style="font-size:13px; color:var(--muted); text-align:center; padding:14px;">No se encontraron salidas de audio</div>';
          }
          return;
        }
        devs.sort((a, b) => (a.name || '').localeCompare(b.name || '', 'es', { sensitivity: 'base' }));
        const sig = devs.map(d => (d.id || '') + ':' + (d.name || '') + ':' + (d.isDefault ? '1' : '0')).join('|');
        if (silent && sig === lastAudioDevsSig) return;
        lastAudioDevsSig = sig;
        list.innerHTML = '';
        devs.forEach(dev => {
          const btn = document.createElement('button');
          btn.className = 'audio-item' + (dev.isDefault ? ' active' : '');

          const left = document.createElement('div');
          left.className = 'audio-item-left';

          const iconSpan = document.createElement('span');
          iconSpan.className = 'audio-item-icon';
          iconSpan.innerHTML = getAudioDeviceIcon(dev.name);
          left.appendChild(iconSpan);

          const nameSpan = document.createElement('span');
          nameSpan.className = 'audio-item-name';
          nameSpan.textContent = dev.name;
          left.appendChild(nameSpan);

          btn.appendChild(left);
          if (dev.isDefault) {
            const b = document.createElement('span');
            b.className = 'badge';
            b.textContent = 'ACTIVO';
            btn.appendChild(b);
          }
          btn.onclick = () => selectAudioDevice(dev.id);
          list.appendChild(btn);
        });
      } catch (e) {
        if (!silent) {
          list.innerHTML = '<div style="font-size:13px; color:var(--red); text-align:center; padding:14px;">Error al leer dispositivos</div>';
        }
      }
    }

    async function selectAudioDevice(id) {
      try {
        const res = await apiFetch('/api/audio/select?id=' + encodeURIComponent(id), { method: 'POST' });
        const d = await res.json();
        if (d.message) showToast(d.message);
        lastAudioDevsSig = '';
        loadAudioHubDevices(true);
      } catch (e) {
        showToast('Error al cambiar audio');
      }
    }

    async function loadAudioHubSessions(silent) {
      const list = document.getElementById('mixerList');
      if (!list) return;
      if (silent && mixerDraggingProc) return;
      if (!silent) {
        list.innerHTML = '<div class="sk-stack"><div class="sk-line lg"></div><div class="sk-line"></div><div class="sk-line sm"></div></div>';
      }
      try {
        const res = await apiFetch('/api/audio/sessions', { cache: 'no-store' });
        const items = await res.json();
        if (!Array.isArray(items) || !items.length) {
          if (lastMixerSessSig !== 'empty') {
            lastMixerSessSig = 'empty';
            list.innerHTML = '<div style="font-size:13px; color:var(--muted); text-align:center; padding:14px;">No hay apps con audio activas</div>';
          }
          return;
        }
        const sig = items.map(x => (x.proc || '') + ':' + (x.volume || 0) + ':' + (x.muted ? 1 : 0) + ':' + (x.active ? 1 : 0) + ':' + (x.isGame ? 1 : 0)).join('|');
        if (silent && sig === lastMixerSessSig) return;
        lastMixerSessSig = sig;
        list.innerHTML = '';
        items.forEach(item => {
          const row = document.createElement('div');
          row.className = 'mixer-row' + (item.isGame ? ' is-game' : '');

          const topRow = document.createElement('div');
          topRow.className = 'mixer-top-row';
          topRow.innerHTML = `<span class="mixer-name">${escMd(item.name)}</span>`;

          const ctrlRow = document.createElement('div');
          ctrlRow.className = 'mixer-ctrl-row';

          const muteBtn = document.createElement('button');
          muteBtn.className = 'mixer-mute-btn' + (item.muted ? ' muted' : '');
          muteBtn.innerHTML = !item.muted
            ? '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><path d="M15.54 8.46a5 5 0 0 1 0 7.07"/></svg>'
            : '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><line x1="23" y1="9" x2="17" y2="15"/><line x1="17" y1="9" x2="23" y2="15"/></svg>';

          const wrap = document.createElement('div');
          wrap.className = 'vol-slider-wrap';
          wrap.setAttribute('ontouchstart', 'event.stopPropagation()');
          wrap.setAttribute('ontouchmove', 'event.stopPropagation()');
          wrap.innerHTML = `<div class="vol-track"><div class="vol-fill" style="width:${item.volume}%"></div></div><input type="range" class="vol-slider" min="0" max="100" value="${item.volume}" />`;
          const fillEl = wrap.querySelector('.vol-fill');
          const sliderEl = wrap.querySelector('input');

          const pctSpan = document.createElement('span');
          pctSpan.className = 'mixer-pct';
          pctSpan.textContent = item.volume + '%';

          const startDrag = () => {
            mixerDraggingProc = item.proc;
            clearTimeout(mixerDragClearTimer);
          };
          const endDrag = () => {
            clearTimeout(mixerDragClearTimer);
            mixerDragClearTimer = setTimeout(() => { mixerDraggingProc = null; }, 1200);
          };
          sliderEl.addEventListener('touchstart', startDrag, { passive: true });
          sliderEl.addEventListener('mousedown', startDrag);
          sliderEl.addEventListener('touchend', endDrag, { passive: true });
          sliderEl.addEventListener('mouseup', endDrag);
          sliderEl.addEventListener('change', endDrag);

          sliderEl.addEventListener('input', () => {
            startDrag();
            const v = parseInt(sliderEl.value, 10) || 0;
            fillEl.style.width = v + '%';
            pctSpan.textContent = v + '%';
            muteBtn.classList.remove('muted');
            clearTimeout(appVolTimers[item.proc]);
            appVolTimers[item.proc] = setTimeout(() => {
              apiFetch('/api/audio/appvol?proc=' + encodeURIComponent(item.proc) + '&level=' + v, { method: 'POST' }).catch(() => {});
            }, 45);
          });

          muteBtn.onclick = async () => {
            try {
              const r = await apiFetch('/api/audio/appmute?proc=' + encodeURIComponent(item.proc), { method: 'POST' });
              const d = await r.json();
              const isM = !!d.muted;
              muteBtn.classList.toggle('muted', isM);
              muteBtn.innerHTML = isM
                ? '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><line x1="23" y1="9" x2="17" y2="15"/><line x1="17" y1="9" x2="23" y2="15"/></svg>'
                : '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><path d="M15.54 8.46a5 5 0 0 1 0 7.07"/></svg>';
            } catch (e) {}
          };

          ctrlRow.appendChild(muteBtn);
          ctrlRow.appendChild(wrap);
          ctrlRow.appendChild(pctSpan);
          row.appendChild(topRow);
          row.appendChild(ctrlRow);
          list.appendChild(row);
        });
      } catch (e) {
        if (!silent) {
          list.innerHTML = '<div style="font-size:13px; color:var(--red); text-align:center; padding:14px;">Error al leer mezclador</div>';
        }
      }
    }

    // ==================== USB DISCONNECT SLEEP & STANDBY CURTAIN ====================
    let usbSleepCountdownTimer = null;
    let usbSleepRemaining = 0;

    function updateUsbSleepToast() {
      const el = document.getElementById('usbSleepToast');
      if (!el) return;
      if (usbSleepRemaining > 0) {
        el.textContent = 'USB desconectado · Apagando pantalla en ' + usbSleepRemaining + 's (tocá para cancelar)';
        el.classList.add('show');
      } else {
        el.classList.remove('show');
      }
    }

    let usbConnectedState = false;
    window.__onUsbConnection = function(connected, countdownSec) {
      usbConnectedState = !!connected;
      clearInterval(usbSleepCountdownTimer);
      usbSleepCountdownTimer = null;
      if (connected || !countdownSec || countdownSec <= 0) {
        usbSleepRemaining = 0;
        updateUsbSleepToast();
        return;
      }
      usbSleepRemaining = Math.max(1, Math.round(countdownSec));
      updateUsbSleepToast();
      usbSleepCountdownTimer = setInterval(() => {
        usbSleepRemaining--;
        if (usbSleepRemaining <= 0) {
          clearInterval(usbSleepCountdownTimer);
          usbSleepCountdownTimer = null;
          usbSleepRemaining = 0;
        }
        updateUsbSleepToast();
      }, 1000);
    };

    window.__onStandbyBlackout = function(active) {
      standbyBlackoutActive = !!active;
      document.body.classList.toggle('standby-blackout', standbyBlackoutActive);
      syncWeatherAnimState();
      const curtain = document.getElementById('standbyCurtain');
      if (!curtain) return;
      if (active) {
        curtain.classList.add('active');
        clearInterval(usbSleepCountdownTimer);
        usbSleepCountdownTimer = null;
        usbSleepRemaining = 0;
        updateUsbSleepToast();
      } else {
        curtain.classList.remove('active');
      }
    };

    function cancelUsbSleepFromUi() {
      window.__onUsbConnection(true, 0);
      if (window.PCMonitorNative && typeof window.PCMonitorNative.cancelDisconnectSleep === 'function') {
        try { window.PCMonitorNative.cancelDisconnectSleep(); } catch (e) {}
      }
    }

    function wakeFromStandbyCurtain() {
      window.__onStandbyBlackout(false);
      cancelUsbSleepFromUi();
    }

    async function runAction(id, mode) {
      try {
        let url = '/api/action?id=' + encodeURIComponent(id);
        if (mode) url += '&mode=' + encodeURIComponent(String(mode));
        const res = await apiFetch(url, { method: 'POST' });
        const d = await res.json();
        if (d.message) showToast(d.message);
        if (id === 'mutemic' && typeof d.micMuted === 'boolean') {
          updateMicUI(d.micMuted);
        }
        setTimeout(() => { if (typeof schedulePoll === 'function') schedulePoll(true); }, 350);
        return (res.ok && d && d.ok !== false) ? d : null;
      } catch (e) {
        showToast('Sin conexión con la PC');
        return null;
      }
    }

    async function mediaCmd(cmd) {
      // Optimistic toggle for zero perceived latency
      if (cmd === 'playpause') {
        isPlayingState = !isPlayingState;
        updatePlayIcon(isPlayingState);
      }
      try {
        await apiFetch('/api/media/' + cmd, { method: 'POST' });
      } catch (e) {}
    }

    function updatePlayIcon(playing) {
      const p = !!playing;
      const playIcon = document.getElementById('playIcon');
      const pauseIcon = document.getElementById('pauseIcon');
      if (playIcon) playIcon.style.display = p ? 'none' : 'block';
      if (pauseIcon) pauseIcon.style.display = p ? 'block' : 'none';
      const railPlayIcon = document.getElementById('railPlayIcon');
      const railPauseIcon = document.getElementById('railPauseIcon');
      if (railPlayIcon) railPlayIcon.style.display = p ? 'none' : 'block';
      if (railPauseIcon) railPauseIcon.style.display = p ? 'block' : 'none';
      const playerCard = document.getElementById('playerCard');
      if (playerCard) playerCard.classList.toggle('is-playing', p);
    }

    function updateMicUI(muted) {
      const btn = document.getElementById('micBtn');
      const lbl = document.getElementById('micLabel');
      if (muted) {
        btn.classList.add('active-mute');
        lbl.textContent = 'Mic Silenc.';
      } else {
        btn.classList.remove('active-mute');
        lbl.textContent = 'Mute Mic';
      }
    }

    function onVolInput(val) {
      volDragging = true;
      document.getElementById('volVal').textContent = val + '%';
      updateVolSliderFill(val);
      clearTimeout(volDebounce);
      volDebounce = setTimeout(() => {
        apiFetch('/api/volume?level=' + encodeURIComponent(val), { method: 'POST' }).catch(() => {});
      }, 60);
    }

    function onVolCommit(val) {
      clearTimeout(volDebounce);
      apiFetch('/api/volume?level=' + encodeURIComponent(val), { method: 'POST' }).catch(() => {});
      clearTimeout(volDragClearTimer);
      volDragClearTimer = setTimeout(() => { volDragging = false; }, 350);
    }

    async function toggleVolMute() {
      try {
        const res = await apiFetch('/api/volume/mute', { method: 'POST' });
        const d = await res.json();
        updateVolMuteUI(d.muted);
      } catch (e) {}
    }

    function updateVolMuteUI(muted) {
      const m = !!muted;
      const btn = document.getElementById('volMuteBtn');
      if (btn) btn.className = m ? 'vol-btn muted' : 'vol-btn';
      const w1 = document.getElementById('volWave1');
      const w2 = document.getElementById('volWave2');
      if (w1) w1.style.opacity = m ? '0.15' : '1';
      if (w2) w2.style.opacity = m ? '0.15' : '1';
      const popBtn = document.getElementById('volPopoverBtn');
      if (popBtn) popBtn.classList.toggle('muted', m);
      const bw1 = document.getElementById('volBtnWave1');
      const bw2 = document.getElementById('volBtnWave2');
      if (bw1) bw1.style.opacity = m ? '0.15' : '1';
      if (bw2) bw2.style.opacity = m ? '0.15' : '1';
      const railMute = document.getElementById('railMuteBtn');
      if (railMute) railMute.classList.toggle('muted', m);
      const vmBtn = document.getElementById('btn-volmute');
      if (vmBtn) vmBtn.classList.toggle('active-mute', m);
    }

    function fmtTime(sec) {
      sec = Math.max(0, Math.floor(sec || 0));
      const m = Math.floor(sec / 60);
      const s = sec % 60;
      return m + ':' + (s < 10 ? '0' : '') + s;
    }

    function isStandalone() {
      return IS_NATIVE_APK ||
             window.matchMedia('(display-mode: fullscreen)').matches ||
             window.matchMedia('(display-mode: standalone)').matches ||
             window.navigator.standalone === true;
    }

    function updateFsHint() {
      const hint = document.getElementById('fsHint');
      if (document.fullscreenElement || document.webkitFullscreenElement || isStandalone()) {
        hint.classList.add('hidden');
      } else {
        hint.classList.remove('hidden');
      }
    }

    async function enterFullscreenAndWakeLock() {
      if (IS_NATIVE_APK) {
        updateFsHint();
        return;
      }
      try {
        const el = document.documentElement;
        if (!document.fullscreenElement && !document.webkitFullscreenElement) {
          if (el.requestFullscreen) await el.requestFullscreen({ navigationUI: 'hide' });
          else if (el.webkitRequestFullscreen) el.webkitRequestFullscreen();
        }
      } catch (e) {}

      try {
        if (screen.orientation && screen.orientation.lock) {
          await screen.orientation.lock('landscape');
        }
      } catch (e) {}

      try {
        if ('wakeLock' in navigator && !wakeLock) {
          wakeLock = await navigator.wakeLock.request('screen');
          wakeLock.addEventListener('release', () => { wakeLock = null; });
        }
      } catch (e) {}

      updateFsHint();
    }

    document.addEventListener('click', (e) => {
      if (!document.fullscreenElement && !document.webkitFullscreenElement && !isStandalone()) {
        enterFullscreenAndWakeLock();
      }
    });
    document.addEventListener('fullscreenchange', updateFsHint);
    document.addEventListener('visibilitychange', () => {
      syncWeatherAnimState();
      if (document.visibilityState === 'visible') enterFullscreenAndWakeLock();
    });
    updateFsHint();

    function setTemp(el, val, warmAt, hotAt) {
      const nextVal = (val !== null && val !== undefined) ? String(val) : '--';
      const cls = (val !== null && val !== undefined)
        ? (val >= hotAt ? 'hot' : (val >= warmAt ? 'warm' : 'cold'))
        : 'cold';
      const nextClass = 'tm-temp-overlay ' + cls;
      if (el.dataset.lastVal !== nextVal) {
        el.dataset.lastVal = nextVal;
        el.innerHTML = `${nextVal}<span class="deg-c">°C</span>`;
      }
      if (el.className !== nextClass) {
        el.className = nextClass;
      }
    }

    function drawAreaChart(lineId, areaId, history, w, h, fixedMax) {
      const line = document.getElementById(lineId);
      const area = document.getElementById(areaId);
      if (history.length < 2) {
        line.setAttribute('points', '');
        area.setAttribute('d', '');
        return;
      }
      const maxV = fixedMax ? fixedMax : Math.max(60, ...history) * 1.12;
      const startSlot = MAX_PTS - history.length;
      const pts = history.map((v, i) => {
        const x = ((startSlot + i) / (MAX_PTS - 1)) * w;
        const clamped = Math.max(0, Math.min(maxV, v));
        const y = h - (clamped / maxV) * (h - 6) - 2;
        return `${x.toFixed(1)},${y.toFixed(1)}`;
      });
      line.setAttribute('points', pts.join(' '));
      const firstX = pts[0].split(',')[0];
      const lastX = pts[pts.length - 1].split(',')[0];
      area.setAttribute('d', `M ${firstX},${h} L ${pts.join(' L ')} L ${lastX},${h} Z`);
    }

    function computeRollingFpsStats(samples) {
      if (!samples.length) return { avg: null, min: null, max: null, p1: null, p01: null };
      let sum = 0, min = Infinity, max = -Infinity;
      for (let i = 0; i < samples.length; i++) {
        const v = samples[i];
        sum += v;
        if (v < min) min = v;
        if (v > max) max = v;
      }
      const sorted = samples.slice().sort((a, b) => a - b);
      const idx1 = Math.max(0, Math.floor(sorted.length * 0.01));
      const idx01 = Math.max(0, Math.floor(sorted.length * 0.001));
      return {
        avg: Math.round(sum / samples.length),
        min: Math.round(min),
        max: Math.round(max),
        p1: Math.round(sorted[idx1]),
        p01: Math.round(sorted[idx01])
      };
    }

    const _fmtNet = (mbps) => {
      if (mbps >= 10) return `${mbps.toFixed(1)} Mb/s`;
      if (mbps >= 1) return `${mbps.toFixed(2)} Mb/s`;
      if (mbps >= 0.01) return `${Math.round(mbps * 1000)} Kb/s`;
      return '0 Kb/s';
    };

    function renderNetRow(elId, arrow, mbps, maxMbps, isUp) {
      const el = document.getElementById(elId);
      if (!el) return;
      const pct = mbps > 0.01 ? Math.min(100, Math.max(6, Math.round((Math.log10(1 + mbps * 4) / Math.log10(1 + maxMbps * 4)) * 100))) : 0;
      const txt = _fmtNet(mbps);
      const key = txt + '|' + pct;
      if (el.dataset.lastKey === key) return;
      el.dataset.lastKey = key;
      const idleCls = mbps < 0.01 ? ' idle' : '';
      const upCls = isUp ? ' up' : '';
      const barBg = '#5A9BF6';
      el.innerHTML = `<div class="disk-top"><span class="disk-label"><strong>${arrow}</strong> RED</span><span class="net-val${upCls}${idleCls}">${txt}</span></div><div class="disk-bar-track"><div class="disk-bar-fill" style="width:${pct}%; background:${barBg};"></div></div>`;
    }

    function renderDiskRow(elId, dk, label) {
      const el = document.getElementById(elId);
      if (!el) return;
      if (!dk) {
        if (el.dataset.lastKey === 'empty') return;
        el.dataset.lastKey = 'empty';
        el.innerHTML = `<div class="disk-top"><span class="disk-label"><strong>${label}</strong> --</span><span class="disk-used">--%</span></div><div class="disk-bar-track"><div class="disk-bar-fill" style="width:0%;"></div></div>`;
        return;
      }
      const free = Math.round(dk.freeGB || 0);
      const usedPct = Math.max(0, Math.min(100, Math.round(dk.usedPct || 0)));
      const key = free + '|' + usedPct;
      if (el.dataset.lastKey === key) return;
      el.dataset.lastKey = key;
      const isCrit = usedPct >= 90 || free < 15;
      const isWarn = !isCrit && (usedPct >= 75 || free < 30);
      const lvlCls = isCrit ? ' crit' : (isWarn ? ' warn' : '');
      const freeStyle = isCrit ? ' style="color:var(--red);"' : (isWarn ? ' style="color:var(--amber);"' : '');
      const barBg = isCrit ? '#E57B84' : (isWarn ? '#D49B4B' : '#5A9BF6');
      el.innerHTML = `<div class="disk-top"><span class="disk-label"><strong>${label}</strong> <span${freeStyle}>${free} GB lib.</span></span><span class="disk-used${lvlCls}">${usedPct}%</span></div><div class="disk-bar-track"><div class="disk-bar-fill" style="width:${usedPct}%; background:${barBg};"></div></div>`;
    }

    function renderPage0Stats(d) {
      if (!d) return;
      const fpsEl = document.getElementById('fpsVal');
      const ftEl = document.getElementById('ftVal');
      const badge = document.getElementById('fpsBadge');

      if (d.fps !== null && d.fps > 0) {
        drawAreaChart('fpsLine', 'fpsArea', fpsHistory, 200, 70, null);
        fpsEl.textContent = Math.round(d.fps);
        const ftTxt = d.frametime !== null ? String(d.frametime) : '--';
        if (ftEl.dataset.lastVal !== ftTxt) {
          ftEl.dataset.lastVal = ftTxt;
          ftEl.innerHTML = ftTxt + '<span>ms</span>';
        }
        badge.textContent = d.activeApp ? d.activeApp.toUpperCase() : 'ACTIVO';
        badge.className = 'pill live';

        const needCalc = !(d.fpsAvg !== null && d.fpsAvg > 0 &&
          d.fpsMin !== null && d.fpsMin > 0 &&
          d.fpsMax !== null && d.fpsMax > 0 &&
          d.fps1Low !== null && d.fps1Low > 0 &&
          d.fps01Low !== null && d.fps01Low > 0);
        const calc = needCalc ? computeRollingFpsStats(sessionFpsSamples) : null;
        const avgV = (d.fpsAvg !== null && d.fpsAvg > 0) ? Math.round(d.fpsAvg) : (calc ? calc.avg : null);
        const minV = (d.fpsMin !== null && d.fpsMin > 0) ? Math.round(d.fpsMin) : (calc ? calc.min : null);
        const maxV = (d.fpsMax !== null && d.fpsMax > 0) ? Math.round(d.fpsMax) : (calc ? calc.max : null);
        const p1V  = (d.fps1Low !== null && d.fps1Low > 0) ? Math.round(d.fps1Low) : (calc ? calc.p1 : null);
        const p01V = (d.fps01Low !== null && d.fps01Low > 0) ? Math.round(d.fps01Low) : (calc ? calc.p01 : null);

        document.getElementById('fpsAvg').textContent = avgV !== null ? avgV : '--';
        document.getElementById('fpsMin').textContent = minV !== null ? minV : '--';
        document.getElementById('fpsMax').textContent = maxV !== null ? maxV : '--';
        document.getElementById('fps1Low').textContent = p1V !== null ? p1V : '--';
        document.getElementById('fps01Low').textContent = p01V !== null ? p01V : '--';
      } else {
        if (noGameTicks > 12) {
          drawAreaChart('fpsLine', 'fpsArea', fpsHistory, 200, 70, null);
        }
        fpsEl.textContent = '--';
        if (ftEl.dataset.lastVal !== '--') {
          ftEl.dataset.lastVal = '--';
          ftEl.innerHTML = '--<span>ms</span>';
        }
        document.getElementById('fpsAvg').textContent = '--';
        document.getElementById('fpsMin').textContent = '--';
        document.getElementById('fpsMax').textContent = '--';
        document.getElementById('fps1Low').textContent = '--';
        document.getElementById('fps01Low').textContent = '--';
        badge.textContent = d.afterburner ? 'ESPERANDO JUEGO' : 'ABRÍ AFTERBURNER';
        badge.className = 'pill off';
      }

      // GPU
      document.getElementById('gpuName').textContent = (d.gpu.name || 'NVIDIA GPU').replace('NVIDIA GeForce ', '');
      document.getElementById('gpuUsage').textContent = d.gpu.usage !== null ? `${d.gpu.usage}%` : '--%';
      if (d.gpu.usage !== null) {
        drawAreaChart('gpuLine', 'gpuArea', gpuHistory, 240, 100, 100);
      }
      setTemp(document.getElementById('gpuTemp'), d.gpu.temp, 70, 80);

      if (d.gpu.vramUsedGB !== null && d.gpu.vramTotalGB !== null && d.gpu.vramTotalGB > 0) {
        const vPct = Math.min(100, Math.round((d.gpu.vramUsedGB / d.gpu.vramTotalGB) * 100));
        document.getElementById('vramText').textContent = `${d.gpu.vramUsedGB} / ${d.gpu.vramTotalGB} GB`;
        document.getElementById('vramPct').textContent = `${vPct}%`;
        document.getElementById('vramBar').style.width = `${vPct}%`;
      }
      document.getElementById('gpuClock').textContent = d.gpu.clock !== null ? `${d.gpu.clock} MHz` : '--';
      document.getElementById('gpuPower').textContent = d.gpu.power !== null ? `${d.gpu.power} W` : '--';
      const gpuFanEl = document.getElementById('gpuFan');
      if (gpuFanEl) {
        if (d.gpu.fan !== null) {
          gpuFanEl.textContent = d.gpu.fan === 0 ? 'FAN 0% (0dB)' : `FAN ${d.gpu.fan}%`;
          gpuFanEl.classList.toggle('spinning', d.gpu.fan > 0);
        } else {
          gpuFanEl.textContent = 'FAN --';
          gpuFanEl.classList.remove('spinning');
        }
      }
      const totPwrEl = document.getElementById('totalPower');
      if (totPwrEl) {
        if (d.gpu.power !== null || d.cpu.power !== null) {
          const totW = Math.round((d.gpu.power || 0) + (d.cpu.power || 0));
          totPwrEl.textContent = `${totW} W`;
        } else {
          totPwrEl.textContent = '-- W';
        }
      }

      // NETWORK SPEED (Download & Upload live)
      const netObj = d.net || { downMbps: 0, upMbps: 0 };
      renderNetRow('netDown', '↓', Number(netObj.downMbps) || 0, 100, false);
      renderNetRow('netUp', '↑', Number(netObj.upMbps) || 0, 50, true);

      // CPU
      document.getElementById('cpuName').textContent = (d.cpu.name || 'CPU').replace(/\s+with Radeon.*/i, '').replace(/Processor/i, '').trim();
      document.getElementById('cpuUsage').textContent = d.cpu.usage !== null ? `${d.cpu.usage}%` : '--%';
      if (d.cpu.usage !== null) {
        drawAreaChart('cpuLine', 'cpuArea', cpuHistory, 240, 100, 100);
      }
      setTemp(document.getElementById('cpuTemp'), d.cpu.temp, 75, 85);
      document.getElementById('cpuClock').textContent = d.cpu.clock !== null ? `${d.cpu.clock} MHz` : '--';
      document.getElementById('cpuPower').textContent = d.cpu.power !== null ? `${d.cpu.power} W` : '--';

      // RAM
      if (d.ram.usedGB !== null && d.ram.totalGB !== null) {
        document.getElementById('ramText').textContent = `${d.ram.usedGB} / ${d.ram.totalGB} GB`;
        document.getElementById('ramPct').textContent = `${d.ram.percent}%`;
        document.getElementById('ramBar').style.width = `${d.ram.percent}%`;
      }
      const ramSpdEl = document.getElementById('ramSpeed');
      if (d.ram.speedMHz !== null && d.ram.speedMHz > 0) {
        ramSpdEl.textContent = `${d.ram.speedMHz} MHz`;
        ramSpdEl.style.display = 'inline-block';
      }

      // DISKS (C: & E:)
      if (Array.isArray(d.disks)) {
        const mapDisk = {};
        d.disks.forEach(dk => { mapDisk[dk.drive] = dk; });
        renderDiskRow('diskC', mapDisk['C:'], 'C:');
        renderDiskRow('diskE', mapDisk['E:'], 'E:');
      }
    }

    function renderPage1Stats(d) {
      if (!d) return;
      if (d.apps) {
        const gamesBtn = document.getElementById('btn-games');
        if (gamesBtn) {
          const rGames = Array.isArray(d.runningGames) ? d.runningGames : [];
          const hasRunningGame = rGames.length > 0;
          gamesBtn.classList.toggle('is-open', !!(hasRunningGame || d.apps.steam || d.apps.xbox || d.apps.epic || d.apps.ea || d.apps.ubisoft || d.apps.swgoh || d.activeApp));
          if (hasRunningGame && rGames[0] && rGames[0].platform) {
            gamesBtn.setAttribute('data-running-plat', String(rGames[0].platform).toLowerCase());
          } else {
            gamesBtn.removeAttribute('data-running-plat');
          }
        }
        Object.keys(d.apps).forEach(k => {
          if (k === 'discord' || k === 'custom') return;
          const el = document.getElementById('btn-' + k);
          if (el) el.classList.toggle('is-open', !!d.apps[k]);
        });
        if (d.apps.custom && typeof d.apps.custom === 'object') {
          document.querySelectorAll('.sd-btn.sd-custom').forEach(el => {
            const idKey = el.id.replace(/^btn-/, '');
            if (Object.prototype.hasOwnProperty.call(d.apps, idKey)) return;
            if (idKey === 'phone_dim' || idKey === 'phone_eco' || idKey === 'phone_flashlight') return;
            el.classList.toggle('is-open', !!d.apps.custom[idKey]);
          });
        }
      }
      const dcBtn = document.getElementById('btn-discord');
      if (dcBtn) {
        const dcOpen = !!(d.apps && d.apps.discord);
        const dcInVoice = !!(d.discord && d.discord.channelName);
        const dcDeaf = !!(dcInVoice && d.discord && d.discord.deafened);
        dcBtn.classList.toggle('is-voice-deaf', dcDeaf);
        dcBtn.classList.toggle('is-voice', dcInVoice && !dcDeaf);
        dcBtn.classList.toggle('is-open', !dcInVoice && dcOpen);
      }
      if (d.discord) {
        const dm = document.getElementById('btn-discordmute');
        const dd = document.getElementById('btn-discorddeafen');
        if (dm) dm.classList.toggle('is-open', !!(d.discord.connected && (d.discord.muted || d.discord.deafened)));
        if (dd) dd.classList.toggle('is-open', !!(d.discord.connected && d.discord.deafened));
      }
      if (typeof updateDiscordVoiceUI === 'function') updateDiscordVoiceUI(d.discord);
      if (d.audio) {
        if (!volDragging) {
          document.getElementById('volSlider').value = d.audio.volume;
          document.getElementById('volVal').textContent = d.audio.volume + '%';
          updateVolSliderFill(d.audio.volume);
          const railVol = document.getElementById('railVolVal');
          if (railVol) railVol.textContent = Math.max(0, Math.min(100, Math.round(Number(d.audio.volume) || 0))) + '%';
        }
        updateVolMuteUI(d.audio.muted);
        updateMicUI(d.audio.micMuted);
      }
      if (d.media) {
        const m = d.media;
        isPlayingState = !!m.playing;
        updatePlayIcon(isPlayingState);

        const img = document.getElementById('coverImg');
        const fb = document.getElementById('coverFallback');
        const railImg = document.getElementById('railCoverImg');
        const railFb = document.getElementById('railCoverFallback');
        const backdrop = document.getElementById('coverBackdrop');

        const setCoversVisible = (show) => {
          if (img) img.style.display = show ? 'block' : 'none';
          if (fb) fb.style.display = show ? 'none' : 'block';
          if (railImg) railImg.style.display = show ? 'block' : 'none';
          if (railFb) railFb.style.display = show ? 'none' : 'block';
          if (backdrop) backdrop.classList.toggle('is-visible', !!show);
        };

        if (m.active && m.title) {
          document.getElementById('trackTitle').textContent = m.title;
          document.getElementById('trackArtist').textContent = m.artist || 'YouTube Music';
          document.getElementById('mediaSource').textContent = m.source || 'YOUTUBE MUSIC';
          document.getElementById('mediaPos').textContent = fmtTime(m.position);
          document.getElementById('mediaDur').textContent = fmtTime(m.duration);
          const pct = m.duration > 0 ? Math.min(100, (m.position / m.duration) * 100) : 0;
          document.getElementById('mediaBar').style.width = pct.toFixed(1) + '%';

          if (!m.hasCover) {
            lastCoverVersion = -1;
            setCoversVisible(false);
          } else if (m.coverVersion !== lastCoverVersion) {
            const ver = m.coverVersion;
            lastCoverVersion = ver;
            const coverUrl = safeHttpUrl(apiUrl('/api/media/cover?v=' + ver));
            if (coverUrl) {
              if (img) {
                img.onload = () => {
                  if (lastCoverVersion !== ver) return;
                  setCoversVisible(true);
                };
                img.onerror = () => {
                  if (lastCoverVersion !== ver) return;
                  setCoversVisible(false);
                };
                img.src = coverUrl;
              }
              if (railImg) {
                railImg.onload = () => {
                  if (lastCoverVersion !== ver) return;
                  railImg.style.display = 'block';
                  if (railFb) railFb.style.display = 'none';
                };
                railImg.onerror = () => {
                  if (lastCoverVersion !== ver) return;
                  railImg.style.display = 'none';
                  if (railFb) railFb.style.display = 'block';
                };
                railImg.src = coverUrl;
              }
              if (backdrop) {
                backdrop.onload = () => {
                  if (lastCoverVersion !== ver) return;
                  backdrop.classList.add('is-visible');
                };
                backdrop.onerror = () => {
                  if (lastCoverVersion !== ver) return;
                  backdrop.classList.remove('is-visible');
                };
                backdrop.src = coverUrl;
              }
            } else {
              setCoversVisible(false);
            }
          } else if (img && img.complete && img.naturalWidth > 0 && img.style.display !== 'block') {
            setCoversVisible(true);
          }
        } else {
          lastCoverVersion = -1;
          document.getElementById('trackTitle').textContent = 'Sin reproducción';
          document.getElementById('trackArtist').textContent = 'Abrí YouTube Music en tu PC';
          document.getElementById('mediaSource').textContent = 'YOUTUBE MUSIC';
          document.getElementById('mediaPos').textContent = '0:00';
          document.getElementById('mediaDur').textContent = '0:00';
          document.getElementById('mediaBar').style.width = '0%';
          setCoversVisible(false);
        }
      }
    }

    async function poll() {
      if (inFlight) return;
      inFlight = true;
      let statsTimer = null;
      try {
        const statsPath = '/api/stats?page=' + encodeURIComponent(currentPageIdx);
        if (!apiUrl(statsPath)) throw new Error('PC URL empty');
        let fetchOpts = { cache: 'no-store' };
        if (typeof AbortController !== 'undefined') {
          const ac = new AbortController();
          const abortMs = (IS_NATIVE_APK && (pcOfflineMode || pcConsecutiveFailures >= 1)) ? 1800 : 6000;
          statsTimer = setTimeout(() => { try { ac.abort(); } catch (_) {} }, abortMs);
          fetchOpts.signal = ac.signal;
        }
        const res = await apiFetch(statsPath, fetchOpts);
        if (statsTimer) { clearTimeout(statsTimer); statsTimer = null; }
        if (!res.ok) throw new Error('HTTP ' + res.status);
        const d = await res.json();

        const wasOffline = pcOfflineMode;
        pcConsecutiveFailures = 0;
        pcSuccessOnce = true;
        pcOfflineMode = false;
        lastStatsData = d;
        lastFpsActive = (d.fps !== null && d.fps > 0);

        // Live theme & customization prefs sync from PCMonitor desktop window
        if (d.theme) applyTheme(d.theme);
        if (d.prefs && typeof applyServerPrefs === 'function') applyServerPrefs(d.prefs);
        if (d.prefs && d.prefs.voice && typeof applyServerVoiceConfig === 'function') {
          applyServerVoiceConfig(d.prefs.voice);
        } else if (d.config && d.config.voice && typeof applyServerVoiceConfig === 'function') {
          applyServerVoiceConfig(d.config.voice);
        }
        if (typeof updateDemoBadge === 'function') updateDemoBadge(!!d.demoMode);
        if (typeof trackPostGameSession === 'function') trackPostGameSession(d);
        if (typeof checkHardwareAlerts === 'function') checkHardwareAlerts(d);
        if (typeof updateLauncherIndicators === 'function' && d.apps) updateLauncherIndicators(d.apps);
        if (typeof updateRunningGameIndicators === 'function') updateRunningGameIndicators(d.runningGames);
        if (typeof updateDiscordVoiceUI === 'function' && currentPageIdx !== 1) updateDiscordVoiceUI(d.discord);
        if (typeof syncPrefsBackupOnConnect === 'function') syncPrefsBackupOnConnect();
        if (typeof preloadGamesLibraryOnConnect === 'function') preloadGamesLibraryOnConnect();

        // Auto-reload when index.html changes on PC (only in browser mode; APK loads bundled assets)
        if (!IS_NATIVE_APK && d.uiVersion) {
          if (initialUiVersion === null) {
            initialUiVersion = d.uiVersion;
          } else if (d.uiVersion !== initialUiVersion) {
            try { sessionStorage.setItem('pcmon_page', String(currentPageIdx)); } catch (e) {}
            location.reload();
            return;
          }
        }

        document.getElementById('connDot').className = 'status-dot';
        document.getElementById('connDot2').className = 'status-dot';
        document.getElementById('connText').textContent = d.afterburner ? 'AB + LIVE' : 'LIVE';
        const connText2 = document.getElementById('connText2');
        if (connText2) connText2.textContent = 'USB LIVE';

        if (wasOffline) {
          syncSwgohIconSrc(true);
        } else if (!_firstPollIconRetryDone) {
          _firstPollIconRetryDone = true;
          const hasMissingIcon = Array.prototype.some.call(
            document.querySelectorAll('img.sd-app-icon[data-icon-id]'),
            function (el) { return !el.complete || el.naturalWidth === 0; }
          );
          if (hasMissingIcon) syncSwgohIconSrc(false);
        }

        if (IS_NATIVE_APK) {
          if (typeof window.PCMonitorNative.clearTvAutoOffSuppression === 'function') {
            try { window.PCMonitorNative.clearTvAutoOffSuppression(); } catch (e) {}
          }
          if (wasOffline || !pcWasConnectedOnceForTv) {
            pcWasConnectedOnceForTv = true;
            if (typeof window.PCMonitorNative.consumePendingTvWake === 'function') {
              try { window.PCMonitorNative.consumePendingTvWake(); } catch (e) {}
            }
          }
          if (wasOffline) {
            if (typeof pollWidgets === 'function') pollWidgets();
          }
        }

        // Track rolling telemetry histories even while on another screen
        if (lastFpsActive) {
          noGameTicks = 0;
          const appKey = d.activeApp || 'GAME';
          if (appKey !== sessionApp) {
            sessionApp = appKey;
            sessionFpsSamples = [];
            fpsHistory.length = 0;
          }
          sessionFpsSamples.push(d.fps);
          if (sessionFpsSamples.length > 480) sessionFpsSamples.shift();
          fpsHistory.push(d.fps);
          if (fpsHistory.length > MAX_PTS) fpsHistory.shift();
        } else {
          noGameTicks++;
          if (noGameTicks > 12) {
            sessionApp = '';
            sessionFpsSamples = [];
            fpsHistory.length = 0;
          }
        }
        if (d.gpu && d.gpu.usage !== null) {
          gpuHistory.push(d.gpu.usage);
          if (gpuHistory.length > MAX_PTS) gpuHistory.shift();
        }
        if (d.cpu && d.cpu.usage !== null) {
          cpuHistory.push(d.cpu.usage);
          if (cpuHistory.length > MAX_PTS) cpuHistory.shift();
        }

        // Only mutate DOM of the visible page
        if (currentPageIdx === 0) {
          renderPage0Stats(d);
        } else if (currentPageIdx === 1) {
          renderPage1Stats(d);
        } else if (currentPageIdx === 3 && typeof updatePipMediaUI === 'function') {
          updatePipMediaUI(d.media, d.audio);
        }

        if (typeof syncPipAvailability === 'function') {
          syncPipAvailability(!!d.pipActive);
        }
        if (d.remoteNav && typeof d.remoteNav.seq === 'number') {
          if (lastRemoteNavSeq === null) {
            // Initialize baseline on first poll without jumping screens
            lastRemoteNavSeq = d.remoteNav.seq;
            lastRemoteNavSteps = d.remoteNav.steps || 0;
          } else if (d.remoteNav.seq !== lastRemoteNavSeq) {
            const delta = (d.remoteNav.steps || 0) - lastRemoteNavSteps;
            lastRemoteNavSeq = d.remoteNav.seq;
            lastRemoteNavSteps = d.remoteNav.steps || 0;
            if (delta !== 0) {
              const pageCount = (typeof pipAvailable !== 'undefined' && pipAvailable) ? 4 : 3;
              const nextIdx = ((currentPageIdx + delta) % pageCount + pageCount) % pageCount;
              if (nextIdx !== currentPageIdx) {
                goPage(nextIdx);
              }
            }
          }
        }
      } catch (err) {
        if (statsTimer) { clearTimeout(statsTimer); statsTimer = null; }
        if (IS_NATIVE_APK) {
          pcConsecutiveFailures++;
          const noUrl = !getNativeServerUrl();
          const hasSavedUrl = (typeof window.PCMonitorNative.hasSavedServerUrl === 'function')
            ? !!window.PCMonitorNative.hasSavedServerUrl()
            : !noUrl;
          const allowDeepScan = noUrl || (!hasSavedUrl && !usbConnectedState);
          if (pcConsecutiveFailures >= 2 || noUrl) {
            const enteringOffline = !pcOfflineMode;
            pcOfflineMode = true;
            if (typeof syncPipAvailability === 'function') syncPipAvailability(false);
            document.getElementById('connDot').className = 'status-dot offline';
            document.getElementById('connDot2').className = 'status-dot offline';
            document.getElementById('connText').textContent = 'PC APAGADA';
            const connText2 = document.getElementById('connText2');
            if (connText2) connText2.textContent = 'PC APAGADA';
            if (!pcSuccessOnce && !pcOfflineInitialJumpDone && (currentPageIdx === 0 || currentPageIdx === 1 || currentPageIdx === 3)) {
              pcOfflineInitialJumpDone = true;
              goPage(2);
            }
            if (enteringOffline && !lastWidgetsData && typeof pollWidgets === 'function') {
              pollWidgets();
            }
            if (allowDeepScan && (Date.now() - lastDiscoverAttemptTs > 30000)) {
              lastDiscoverAttemptTs = Date.now();
              nativeDiscoverPcUrl(false).then(found => {
                if (found) {
                  pcConsecutiveFailures = 0;
                  syncSwgohIconSrc(true);
                  if (typeof schedulePoll === 'function') schedulePoll(true);
                }
              }).catch(() => {});
            } else if (!allowDeepScan && !appHidden && (Date.now() - lastDiscoverAttemptTs > 180000)) {
              lastDiscoverAttemptTs = Date.now();
              nativeDiscoverPcUrlFast().then(found => {
                if (found) {
                  pcConsecutiveFailures = 0;
                  syncSwgohIconSrc(true);
                  if (typeof schedulePoll === 'function') schedulePoll(true);
                }
              }).catch(() => {});
            }
          } else {
            document.getElementById('connDot').className = 'status-dot err';
            document.getElementById('connDot2').className = 'status-dot err';
            document.getElementById('connText').textContent = 'RECONECTANDO';
          }
        } else {
          document.getElementById('connDot').className = 'status-dot err';
          document.getElementById('connDot2').className = 'status-dot err';
          document.getElementById('connText').textContent = 'RECONECTANDO';
        }
      } finally {
        if (statsTimer) { clearTimeout(statsTimer); statsTimer = null; }
        inFlight = false;
      }
    }

