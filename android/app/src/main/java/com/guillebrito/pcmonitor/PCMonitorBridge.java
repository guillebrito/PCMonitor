package com.guillebrito.pcmonitor;

import android.Manifest;
import android.app.Activity;
import android.app.AlarmManager;
import android.app.PendingIntent;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.hardware.ConsumerIrManager;
import android.hardware.camera2.CameraCharacteristics;
import android.hardware.camera2.CameraManager;
import android.net.ConnectivityManager;
import android.net.LinkProperties;
import android.net.Network;
import android.net.RouteInfo;
import android.os.BatteryManager;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.PowerManager;
import android.os.SystemClock;
import android.os.VibrationAttributes;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.os.VibratorManager;
import android.provider.Settings;
import android.speech.RecognitionListener;
import android.speech.RecognizerIntent;
import android.speech.SpeechRecognizer;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.NetworkInterface;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Enumeration;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Set;
import java.util.concurrent.Callable;
import java.util.concurrent.CompletionService;
import java.util.concurrent.ExecutorCompletionService;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.ThreadPoolExecutor;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.zip.GZIPInputStream;

/**
 * JavascriptInterface exposed to WebView as window.PCMonitorNative.
 */
public class PCMonitorBridge {

    static final String PREFS_NAME = "pcmonitor_prefs";
    private static final String KEY_SERVER_URL = "server_url";
    private static final String KEY_BRIGHTNESS = "screen_brightness";
    private static final String KEY_DISCONNECT_SLEEP = "disconnect_sleep_sec";
    private static final String KEY_TV_AUTO_OFF_PENDING_WAKE = "tv_auto_off_pending_wake";
    private static final String KEY_TV_SUPPRESS_OFF = "tv_suppress_off_until_reconnect";
    private static final String KEY_VOICE_PROXIMITY = "voice_proximity_enabled";
    private static final String KEY_VOICE_DOUBLE_TAP = "voice_doubletap_enabled";
    static final String KEY_AC_TIMER_TRIGGER = "ac_timer_trigger_ms";
    static final String KEY_AC_TIMER_ACTION = "ac_timer_action";
    static final String KEY_AC_TIMER_MODE = "ac_timer_mode";
    static final String KEY_AC_TIMER_TEMP = "ac_timer_temp";
    static final String KEY_AC_TIMER_FAN = "ac_timer_fan";
    static final String KEY_AC_TIMER_SWING = "ac_timer_swing";
    static final String KEY_AC_TIMER_TURBO = "ac_timer_turbo";
    static final String KEY_AC_TIMER_LIGHT = "ac_timer_light";
    static final String KEY_AC_TIMER_XFAN = "ac_timer_xfan";
    private static final int AC_TIMER_REQ_CODE = 4071;
    private static final String DEFAULT_SERVER_URL = "http://127.0.0.1:8080";
    private static final String USER_AGENT = "PCMonitor-Android/1.0";
    private static final int MAX_RESPONSE_BYTES = 10 * 1024 * 1024;

    private static final long[] PATTERN_LOW20 = new long[]{0, 260, 120, 260, 120, 360};
    private static final long[] PATTERN_CRITICAL10 = new long[]{0, 400, 100, 400, 100, 500, 120, 500};
    private static final long[] PATTERN_GOAL = new long[]{0, 90, 40, 120, 40, 160};
    private static final long[] PATTERN_CHAMPION = new long[]{0, 120, 60, 120, 60, 260, 80, 320};
    private static final long[] PATTERN_DEFAULT = new long[]{0, 100};

    private static final long[] PATTERN_SPECIAL_GOAL = new long[]{0, 440};
    private static final int[]  AMPS_SPECIAL_GOAL    = new int[]{0, 255};
    private static final long[] PATTERN_SPECIAL_YELLOW = new long[]{0, 85};
    private static final int[]  AMPS_SPECIAL_YELLOW    = new int[]{0, 90};
    private static final long[] PATTERN_SPECIAL_RED = new long[]{0, 90, 90, 90};
    private static final int[]  AMPS_SPECIAL_RED    = new int[]{0, 90, 0, 90};
    private static final long[] PATTERN_SPECIAL_FINAL = new long[]{0, 420, 140, 460};
    private static final int[]  AMPS_SPECIAL_FINAL    = new int[]{0, 255, 0, 255};
    private static final long[] PATTERN_SPECIAL_KICKOFF = new long[]{0, 75};
    private static final int[]  AMPS_SPECIAL_KICKOFF    = new int[]{0, 85};
    private static final long[] PATTERN_VOICE_SOFT      = new long[]{0, 45};
    private static final int[]  AMPS_VOICE_SOFT         = new int[]{0, 110};

    private final Activity activity;
    private final Object torchLock = new Object();
    private final Object irTransmitLock = new Object();
    private final Context appContext;
    private final WebView webView;
    private final SharedPreferences prefs;
    private final ThreadPoolExecutor httpPool;
    private final ExecutorService discoverPool = Executors.newSingleThreadExecutor();
    private final ExecutorService irPool = Executors.newSingleThreadExecutor();
    private final AtomicInteger irBurstGen = new AtomicInteger(0);
    private final Object irAutoLock = new Object();
    private String lastAutoIrAction = "";
    private long lastAutoIrElapsedMs = 0L;
    private final Handler mainHandler = new Handler(Looper.getMainLooper());
    private SpeechRecognizer speechRecognizer;
    private volatile boolean voiceListening = false;
    private volatile String activeVoiceSource = "";
    private volatile boolean destroyed = false;
    private volatile boolean flashlightOn = false;
    private boolean tvIrToggle = false;
    private CameraManager cameraManager;
    private volatile String torchCameraId;
    private boolean torchCallbackRegistered = false;
    private final CameraManager.TorchCallback torchCallback = new CameraManager.TorchCallback() {
        @Override
        public void onTorchModeChanged(String cameraId, boolean enabled) {
            if (torchCameraId != null && torchCameraId.equals(cameraId)) {
                flashlightOn = enabled;
            }
        }

        @Override
        public void onTorchModeUnavailable(String cameraId) {
            if (torchCameraId != null && torchCameraId.equals(cameraId)) {
                flashlightOn = false;
            }
        }
    };

    public PCMonitorBridge(Activity activity, WebView webView) {
        this.activity = activity;
        this.appContext = activity.getApplicationContext();
        this.webView = webView;
        this.prefs = appContext.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE);
        this.httpPool = new ThreadPoolExecutor(
                4, 4, 25L, TimeUnit.SECONDS, new LinkedBlockingQueue<Runnable>());
        this.httpPool.allowCoreThreadTimeOut(true);
        try {
            this.cameraManager = (CameraManager) appContext.getSystemService(Context.CAMERA_SERVICE);
            if (this.cameraManager != null) {
                this.torchCameraId = resolveTorchCameraId(this.cameraManager);
                this.cameraManager.registerTorchCallback(torchCallback, new Handler(Looper.getMainLooper()));
                this.torchCallbackRegistered = true;
            }
        } catch (Exception ignored) {
        }
    }

    public void shutdown() {
        destroyed = true;
        voiceListening = false;
        if (Looper.myLooper() == Looper.getMainLooper()) {
            destroySpeechRecognizerInternal();
        } else {
            mainHandler.post(new Runnable() {
                @Override
                public void run() {
                    destroySpeechRecognizerInternal();
                }
            });
        }
        if (torchCallbackRegistered && cameraManager != null) {
            try {
                cameraManager.unregisterTorchCallback(torchCallback);
            } catch (Exception ignored) {
            }
            torchCallbackRegistered = false;
        }
        httpPool.shutdownNow();
        discoverPool.shutdownNow();
        irBurstGen.incrementAndGet();
        irPool.shutdownNow();
    }

    @JavascriptInterface
    public String getBatteryJson() {
        try {
            IntentFilter filter = new IntentFilter(Intent.ACTION_BATTERY_CHANGED);
            Intent statusIntent = appContext.registerReceiver(null, filter);
            return buildBatteryJson(statusIntent);
        } catch (Exception e) {
            return "{\"pct\":-1,\"charging\":false}";
        }
    }

    public static String buildBatteryJson(Intent batteryIntent) {
        if (batteryIntent == null) {
            return "{\"pct\":-1,\"charging\":false}";
        }
        int pct = extractBatteryPct(batteryIntent);
        boolean charging = isBatteryCharging(batteryIntent);
        return "{\"pct\":" + pct + ",\"charging\":" + charging + "}";
    }

    public static int extractBatteryPct(Intent batteryIntent) {
        if (batteryIntent == null) return -1;
        int level = batteryIntent.getIntExtra(BatteryManager.EXTRA_LEVEL, -1);
        int scale = batteryIntent.getIntExtra(BatteryManager.EXTRA_SCALE, -1);
        if (level < 0 || scale <= 0) return -1;
        int pct = (int) Math.round((level * 100.0) / scale);
        return Math.max(0, Math.min(100, pct));
    }

    public static boolean isBatteryCharging(Intent batteryIntent) {
        if (batteryIntent == null) return false;
        int status = batteryIntent.getIntExtra(BatteryManager.EXTRA_STATUS, -1);
        int plugged = batteryIntent.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0);
        return status == BatteryManager.BATTERY_STATUS_CHARGING
                || status == BatteryManager.BATTERY_STATUS_FULL
                || plugged > 0;
    }

    @JavascriptInterface
    public void vibrate(String level) {
        try {
            Vibrator vibrator = getVibrator();
            if (vibrator == null || !vibrator.hasVibrator()) return;

            long[] pattern = selectVibrationPattern(level);
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                VibrationEffect effect;
                int[] amps = selectVibrationAmplitudes(level);
                if (amps != null && amps.length == pattern.length && vibrator.hasAmplitudeControl()) {
                    effect = VibrationEffect.createWaveform(pattern, amps, -1);
                } else {
                    effect = VibrationEffect.createWaveform(pattern, -1);
                }
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    VibrationAttributes attrs = new VibrationAttributes.Builder()
                            .setUsage(VibrationAttributes.USAGE_NOTIFICATION)
                            .build();
                    vibrator.vibrate(effect, attrs);
                } else {
                    vibrator.vibrate(effect);
                }
            } else {
                vibrateLegacy(vibrator, pattern);
            }
        } catch (Exception ignored) {
        }
    }

    @SuppressWarnings("deprecation")
    private Vibrator getVibrator() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            VibratorManager vm = (VibratorManager) appContext.getSystemService(Context.VIBRATOR_MANAGER_SERVICE);
            return vm != null ? vm.getDefaultVibrator() : null;
        }
        return (Vibrator) appContext.getSystemService(Context.VIBRATOR_SERVICE);
    }

    @SuppressWarnings("deprecation")
    private void vibrateLegacy(Vibrator vibrator, long[] pattern) {
        vibrator.vibrate(pattern, -1);
    }

    private long[] selectVibrationPattern(String level) {
        if ("low20".equals(level)) return PATTERN_LOW20;
        if ("critical10".equals(level)) return PATTERN_CRITICAL10;
        if ("goal".equals(level)) return PATTERN_GOAL;
        if ("champion".equals(level)) return PATTERN_CHAMPION;
        if ("special_goal".equals(level)) return PATTERN_SPECIAL_GOAL;
        if ("special_yellow".equals(level)) return PATTERN_SPECIAL_YELLOW;
        if ("special_red".equals(level)) return PATTERN_SPECIAL_RED;
        if ("special_final".equals(level)) return PATTERN_SPECIAL_FINAL;
        if ("special_kickoff".equals(level)) return PATTERN_SPECIAL_KICKOFF;
        if ("voice_soft".equals(level)) return PATTERN_VOICE_SOFT;
        return PATTERN_DEFAULT;
    }

    private int[] selectVibrationAmplitudes(String level) {
        if ("special_goal".equals(level)) return AMPS_SPECIAL_GOAL;
        if ("special_yellow".equals(level)) return AMPS_SPECIAL_YELLOW;
        if ("special_red".equals(level)) return AMPS_SPECIAL_RED;
        if ("special_final".equals(level)) return AMPS_SPECIAL_FINAL;
        if ("special_kickoff".equals(level)) return AMPS_SPECIAL_KICKOFF;
        if ("voice_soft".equals(level)) return AMPS_VOICE_SOFT;
        return null;
    }

    @JavascriptInterface
    public String getServerUrl() {
        String saved = prefs.getString(KEY_SERVER_URL, null);
        if (saved == null || saved.trim().isEmpty()) {
            return DEFAULT_SERVER_URL;
        }
        return normalizeServerUrl(saved);
    }

    @JavascriptInterface
    public boolean hasSavedServerUrl() {
        String saved = prefs.getString(KEY_SERVER_URL, null);
        return saved != null && !saved.trim().isEmpty();
    }

    @JavascriptInterface
    public void setServerUrl(String url) {
        String normalized = normalizeServerUrl(url);
        prefs.edit().putString(KEY_SERVER_URL, normalized).apply();
    }

    public static String normalizeServerUrl(String raw) {
        if (raw == null) return "";
        String s = raw.trim();
        if (s.isEmpty()) return "";
        if (!s.startsWith("http://") && !s.startsWith("https://")) {
            s = "http://" + s;
        }
        while (s.endsWith("/")) {
            s = s.substring(0, s.length() - 1);
        }
        int schemeIdx = s.indexOf("://");
        String afterScheme = schemeIdx >= 0 ? s.substring(schemeIdx + 3) : s;
        if (!afterScheme.contains(":") && !afterScheme.contains("/")) {
            s = s + ":8080";
        }
        return s;
    }

    @JavascriptInterface
    public float getScreenBrightness() {
        return prefs.getFloat(KEY_BRIGHTNESS, -1.0f);
    }

    @JavascriptInterface
    public void setScreenBrightness(final float level) {
        float normalized = (level < 0f) ? -1.0f : Math.max(0.03f, Math.min(1.0f, level));
        prefs.edit().putFloat(KEY_BRIGHTNESS, normalized).apply();
        applyScreenBrightness(normalized);
    }

    public void applySavedBrightness() {
        applyScreenBrightness(getScreenBrightness());
    }

    private void applyScreenBrightness(final float level) {
        if (destroyed || activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (destroyed || activity.isFinishing()) return;
                try {
                    WindowManager.LayoutParams lp = activity.getWindow().getAttributes();
                    lp.screenBrightness = (level < 0f)
                            ? WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE
                            : level;
                    activity.getWindow().setAttributes(lp);
                } catch (Exception ignored) {
                }
            }
        });
    }

    @JavascriptInterface
    public void discoverPcUrlAsync(final String reqId) {
        runDiscoverAsync(reqId, true);
    }

    @JavascriptInterface
    public void discoverPcUrlFastAsync(final String reqId) {
        runDiscoverAsync(reqId, false);
    }

    private void runDiscoverAsync(final String reqId, final boolean deepScan) {
        if (destroyed) return;
        try {
            discoverPool.execute(new Runnable() {
                @Override
                public void run() {
                    final String found = discoverPcUrlInternal(deepScan);
                    postJs("if(window.__onNativeDiscover){window.__onNativeDiscover("
                            + quoteJs(reqId) + "," + quoteJs(found) + ");}");
                }
            });
        } catch (RejectedExecutionException ignored) {
        }
    }

    @JavascriptInterface
    public int getDisconnectSleepSeconds() {
        return prefs.getInt(KEY_DISCONNECT_SLEEP, 20);
    }

    @JavascriptInterface
    public void setDisconnectSleepSeconds(int sec) {
        int clamped = Math.max(5, Math.min(300, sec));
        prefs.edit().putInt(KEY_DISCONNECT_SLEEP, clamped).apply();
    }

    @JavascriptInterface
    public void cancelDisconnectSleep() {
        if (destroyed || activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (activity instanceof MainActivity) {
                    ((MainActivity) activity).cancelDisconnectSleep();
                }
            }
        });
    }

    @JavascriptInterface
    public void enterStandbySleep() {
        if (destroyed || activity == null || activity.isFinishing()) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (destroyed || activity.isFinishing()) return;
                if (activity instanceof MainActivity) {
                    ((MainActivity) activity).enterStandbySleep();
                }
            }
        });
    }

    private String discoverPcUrlInternal(boolean deepScan) {
        // Priority 0: fixed USB ADB reverse tunnel (never changes with DHCP)
        if (probePcStats(DEFAULT_SERVER_URL, 450)) {
            return DEFAULT_SERVER_URL;
        }

        Set<String> phase1 = new LinkedHashSet<>();
        phase1.add(DEFAULT_SERVER_URL);
        String saved = getServerUrl();
        if (!saved.isEmpty()) phase1.add(saved);

        List<String> gateways = getActiveGateways();
        for (String gw : gateways) {
            phase1.add("http://" + gw + ":8080");
        }

        List<String> localIpv4s = getLocalIpv4Addresses();
        List<String> subnets = new ArrayList<>();
        for (String ip : localIpv4s) {
            int lastDot = ip.lastIndexOf('.');
            if (lastDot > 0) {
                String prefix = ip.substring(0, lastDot);
                phase1.add("http://" + prefix + ".1:8080");
                if (!subnets.contains(prefix)) {
                    subnets.add(prefix);
                }
            }
        }

        String found = probeUrlsParallel(new ArrayList<>(phase1), 700, 6);
        if (found != null) {
            if (!DEFAULT_SERVER_URL.equals(found)) {
                setServerUrl(found);
            }
            return found;
        }

        // Phase 2: explicit deep scan of active private /24 subnets (up to 2)
        if (deepScan && !subnets.isEmpty()) {
            List<String> subnetCandidates = new ArrayList<>();
            int maxSubnets = Math.min(2, subnets.size());
            for (int sIdx = 0; sIdx < maxSubnets; sIdx++) {
                String prefix = subnets.get(sIdx);
                for (int host = 2; host <= 254; host++) {
                    String candidate = "http://" + prefix + "." + host + ":8080";
                    if (!phase1.contains(candidate)) {
                        subnetCandidates.add(candidate);
                    }
                }
            }
            found = probeUrlsParallel(subnetCandidates, 320, 32);
            if (found != null) {
                setServerUrl(found);
                return found;
            }
        }

        return "";
    }

    private String probeUrlsParallel(List<String> candidates, final int timeoutMs, int threads) {
        if (destroyed || candidates.isEmpty()) return null;
        ExecutorService pool = Executors.newFixedThreadPool(Math.min(threads, candidates.size()));
        CompletionService<String> ecs = new ExecutorCompletionService<>(pool);
        List<Future<String>> futures = new ArrayList<>(candidates.size());
        try {
            for (final String candidate : candidates) {
                if (destroyed) break;
                futures.add(ecs.submit(new Callable<String>() {
                    @Override
                    public String call() {
                        return probePcStats(candidate, timeoutMs) ? candidate : null;
                    }
                }));
            }
            int submitted = futures.size();
            for (int i = 0; i < submitted; i++) {
                if (destroyed) break;
                try {
                    String res = ecs.take().get();
                    if (res != null) {
                        return res;
                    }
                } catch (InterruptedException ie) {
                    Thread.currentThread().interrupt();
                    break;
                } catch (Exception ignored) {
                }
            }
        } catch (RejectedExecutionException ignored) {
        } finally {
            for (Future<String> f : futures) {
                f.cancel(true);
            }
            pool.shutdownNow();
        }
        return null;
    }

    private boolean probePcStats(String baseUrl, int timeoutMs) {
        HttpURLConnection conn = null;
        try {
            URL url = new URL(baseUrl + "/api/stats");
            conn = (HttpURLConnection) url.openConnection();
            conn.setRequestMethod("GET");
            conn.setConnectTimeout(timeoutMs);
            conn.setReadTimeout(timeoutMs);
            conn.setRequestProperty("User-Agent", USER_AGENT);
            conn.setRequestProperty("Accept-Encoding", "gzip");
            int code = conn.getResponseCode();
            if (code != 200) return false;
            String body = readResponseStream(conn);
            return body != null && (body.contains("\"cpu\"") || body.contains("\"ram\""));
        } catch (Exception e) {
            return false;
        } finally {
            if (conn != null) conn.disconnect();
        }
    }

    private List<String> getActiveGateways() {
        List<String> gateways = new ArrayList<>();
        try {
            ConnectivityManager cm = (ConnectivityManager) appContext.getSystemService(Context.CONNECTIVITY_SERVICE);
            if (cm == null) return gateways;
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                Network active = cm.getActiveNetwork();
                if (active != null) {
                    LinkProperties lp = cm.getLinkProperties(active);
                    if (lp != null) {
                        for (RouteInfo route : lp.getRoutes()) {
                            InetAddress gw = route.getGateway();
                            if (gw instanceof Inet4Address && !gw.isLoopbackAddress() && !gw.isAnyLocalAddress()) {
                                String addr = gw.getHostAddress();
                                if (addr != null && !gateways.contains(addr)) {
                                    gateways.add(addr);
                                }
                            }
                        }
                    }
                }
            }
        } catch (Exception ignored) {
        }
        return gateways;
    }

    private List<String> getLocalIpv4Addresses() {
        List<String> lan192 = new ArrayList<>();
        List<String> otherPrivate = new ArrayList<>();
        try {
            Enumeration<NetworkInterface> ifaces = NetworkInterface.getNetworkInterfaces();
            if (ifaces == null) return lan192;
            for (NetworkInterface iface : Collections.list(ifaces)) {
                if (!iface.isUp() || iface.isLoopback()) continue;
                String name = iface.getName() != null ? iface.getName().toLowerCase() : "";
                if (name.startsWith("rmnet") || name.startsWith("ccmni")
                        || name.startsWith("tun") || name.startsWith("ppp")) {
                    continue;
                }
                for (InetAddress addr : Collections.list(iface.getInetAddresses())) {
                    if (addr instanceof Inet4Address && !addr.isLoopbackAddress() && addr.isSiteLocalAddress()) {
                        String host = addr.getHostAddress();
                        if (host == null || host.startsWith("169.254.")) continue;
                        if (host.startsWith("192.168.")) {
                            lan192.add(host);
                        } else {
                            otherPrivate.add(host);
                        }
                    }
                }
            }
        } catch (Exception ignored) {
        }
        lan192.addAll(otherPrivate);
        return lan192;
    }

    @JavascriptInterface
    public void httpGetAsync(final String reqId, final String url) {
        if (destroyed) return;
        try {
            httpPool.execute(new Runnable() {
                @Override
                public void run() {
                    HttpResult res = executeHttpGet(url, 7000);
                    postJs("if(window.__onNativeHttp){window.__onNativeHttp("
                            + quoteJs(reqId) + "," + (res.ok ? "true" : "false") + "," + quoteJs(res.body) + ");}");
                }
            });
        } catch (RejectedExecutionException ignored) {
        }
    }

    private static final class HttpResult {
        final boolean ok;
        final String body;

        HttpResult(boolean ok, String body) {
            this.ok = ok;
            this.body = body != null ? body : "";
        }
    }

    private HttpResult executeHttpGet(String rawUrl, int timeoutMs) {
        if (rawUrl == null || rawUrl.trim().isEmpty()) {
            return new HttpResult(false, "");
        }
        String resolvedUrl = rawUrl.trim();
        if (resolvedUrl.startsWith("/")) {
            String base = getServerUrl();
            if (base.isEmpty()) return new HttpResult(false, "");
            resolvedUrl = base + resolvedUrl;
        }

        HttpURLConnection conn = null;
        try {
            URL url = new URL(resolvedUrl);
            conn = (HttpURLConnection) url.openConnection();
            conn.setRequestMethod("GET");
            conn.setInstanceFollowRedirects(true);
            conn.setConnectTimeout(timeoutMs);
            conn.setReadTimeout(timeoutMs);
            conn.setRequestProperty("Accept-Encoding", "gzip");
            conn.setRequestProperty("User-Agent", USER_AGENT);

            int code = conn.getResponseCode();
            String body = readResponseStream(conn);
            return new HttpResult(code >= 200 && code < 300, body);
        } catch (Exception e) {
            return new HttpResult(false, "");
        } finally {
            if (conn != null) conn.disconnect();
        }
    }

    private String readResponseStream(HttpURLConnection conn) throws IOException {
        InputStream stream = null;
        try {
            int code = conn.getResponseCode();
            InputStream rawStream = (code >= 200 && code < 400) ? conn.getInputStream() : conn.getErrorStream();
            if (rawStream == null) return "";

            stream = rawStream;
            String encoding = conn.getContentEncoding();
            if (encoding != null && encoding.toLowerCase().contains("gzip")) {
                stream = new GZIPInputStream(rawStream);
            }

            ByteArrayOutputStream out = new ByteArrayOutputStream();
            byte[] buf = new byte[8192];
            int total = 0;
            int n;
            while ((n = stream.read(buf)) != -1) {
                total += n;
                if (total > MAX_RESPONSE_BYTES) {
                    throw new IOException("Response exceeds max allowed size (" + MAX_RESPONSE_BYTES + " bytes)");
                }
                out.write(buf, 0, n);
            }
            return out.toString(StandardCharsets.UTF_8.name());
        } finally {
            if (stream != null) {
                try {
                    stream.close();
                } catch (IOException ignored) {
                }
            }
        }
    }

    public void notifyVisibility(boolean visible) {
        if (destroyed) return;
        postJs("if(window.__onAppVisibility){window.__onAppVisibility(" + (visible ? "true" : "false") + ");}");
    }

    public void notifyVisibilityImmediate(boolean visible) {
        if (destroyed || webView == null) return;
        final String script = "if(window.__onAppVisibility){window.__onAppVisibility(" + (visible ? "true" : "false") + ");}";
        if (Looper.myLooper() == Looper.getMainLooper()) {
            try {
                webView.evaluateJavascript(script, null);
            } catch (Exception ignored) {
            }
        } else {
            postJs(script);
        }
    }

    public void notifyUsbConnection(boolean connected, int countdownSec) {
        if (destroyed) return;
        postJs("if(window.__onUsbConnection){window.__onUsbConnection("
                + (connected ? "true" : "false") + "," + countdownSec + ");}");
    }

    public void notifyStandbyBlackout(boolean active) {
        if (destroyed) return;
        postJs("if(window.__onStandbyBlackout){window.__onStandbyBlackout("
                + (active ? "true" : "false") + ");}");
    }

    public void pushBatteryToWebView(Intent batteryIntent) {
        if (destroyed || batteryIntent == null) return;
        int pct = extractBatteryPct(batteryIntent);
        if (pct < 0) return;
        boolean charging = isBatteryCharging(batteryIntent);
        postJs("if(window.__onNativeBattery){window.__onNativeBattery(" + pct + "," + charging + ");}");
    }

    private void postJs(final String script) {
        if (destroyed || webView == null) return;
        webView.post(new Runnable() {
            @Override
            public void run() {
                if (!destroyed) {
                    try {
                        webView.evaluateJavascript(script, null);
                    } catch (Exception ignored) {
                    }
                }
            }
        });
    }

    @JavascriptInterface
    public boolean isFlashlightOn() {
        return flashlightOn;
    }

    private String resolveTorchCameraId(CameraManager cm) {
        try {
            String targetId = null;
            for (String cid : cm.getCameraIdList()) {
                CameraCharacteristics cc = cm.getCameraCharacteristics(cid);
                Boolean hasFlash = cc.get(CameraCharacteristics.FLASH_INFO_AVAILABLE);
                Integer facing = cc.get(CameraCharacteristics.LENS_FACING);
                if (Boolean.TRUE.equals(hasFlash)) {
                    if (facing != null && facing == CameraCharacteristics.LENS_FACING_BACK) {
                        return cid;
                    }
                    if (targetId == null) targetId = cid;
                }
            }
            return targetId;
        } catch (Exception ignored) {
            return null;
        }
    }

    @JavascriptInterface
    public boolean toggleFlashlight() {
        synchronized (torchLock) {
            try {
                CameraManager cm = (cameraManager != null)
                        ? cameraManager
                        : (CameraManager) appContext.getSystemService(Context.CAMERA_SERVICE);
                if (cm == null) return flashlightOn;
                cameraManager = cm;
                String targetId = (torchCameraId != null) ? torchCameraId : resolveTorchCameraId(cm);
                if (targetId != null) {
                    torchCameraId = targetId;
                    boolean next = !flashlightOn;
                    cm.setTorchMode(targetId, next);
                    flashlightOn = next;
                    return next;
                }
            } catch (Exception ignored) {
            }
            return flashlightOn;
        }
    }

    @JavascriptInterface
    public boolean hasIrEmitter() {
        try {
            ConsumerIrManager ir = (ConsumerIrManager) appContext.getSystemService(Context.CONSUMER_IR_SERVICE);
            return ir != null && ir.hasIrEmitter();
        } catch (Exception ignored) {
            return false;
        }
    }

    @JavascriptInterface
    public void suppressTvAutoOff() {
        try {
            prefs.edit()
                    .putBoolean(KEY_TV_SUPPRESS_OFF, true)
                    .putBoolean(KEY_TV_AUTO_OFF_PENDING_WAKE, false)
                    .apply();
        } catch (Exception ignored) {
        }
        irBurstGen.incrementAndGet();
        synchronized (irAutoLock) {
            lastAutoIrAction = "";
            lastAutoIrElapsedMs = 0L;
        }
    }

    @JavascriptInterface
    public void clearTvAutoOffSuppression() {
        try {
            if (prefs.getBoolean(KEY_TV_SUPPRESS_OFF, false)) {
                prefs.edit().putBoolean(KEY_TV_SUPPRESS_OFF, false).apply();
            }
        } catch (Exception ignored) {
        }
    }

    @JavascriptInterface
    public boolean sendTvAutoPower(String action) {
        return sendTvAutoPower(action, true);
    }

    public boolean sendTvAutoPower(String action, boolean forceExplicit) {
        if (destroyed || action == null) return false;
        final String act = action.trim().toLowerCase();
        if (!"off".equals(act) && !"on".equals(act)) return false;
        if (!hasIrEmitter()) return false;

        if ("off".equals(act)) {
            if (!forceExplicit) {
                try {
                    if (prefs.getBoolean(KEY_TV_SUPPRESS_OFF, false)) return false;
                } catch (Exception ignored) {
                }
            } else {
                clearTvAutoOffSuppression();
            }
        } else {
            clearTvAutoOffSuppression();
        }

        long now = SystemClock.elapsedRealtime();
        synchronized (irAutoLock) {
            if (act.equals(lastAutoIrAction) && (now - lastAutoIrElapsedMs) < 12000L) {
                return true;
            }
            lastAutoIrAction = act;
            lastAutoIrElapsedMs = now;
        }

        try {
            prefs.edit().putBoolean(KEY_TV_AUTO_OFF_PENDING_WAKE, "off".equals(act)).apply();
        } catch (Exception ignored) {
        }

        final String irMode = "off".equals(act) ? "rc6_off" : "on";
        final int count = "off".equals(act) ? 3 : 4;
        final long intervalMs = "off".equals(act) ? 650L : 700L;
        final int gen = irBurstGen.incrementAndGet();

        try {
            irPool.execute(new Runnable() {
                @Override
                public void run() {
                    PowerManager.WakeLock wl = null;
                    try {
                        PowerManager pm = (PowerManager) appContext.getSystemService(Context.POWER_SERVICE);
                        if (pm != null) {
                            wl = pm.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "pcmonitor:tv_ir_burst");
                            wl.setReferenceCounted(false);
                            wl.acquire(6500L);
                        }
                        for (int i = 0; i < count; i++) {
                            if (destroyed || irBurstGen.get() != gen) break;
                            sendTvIr(irMode);
                            if (i < count - 1) {
                                try {
                                    Thread.sleep(intervalMs);
                                } catch (InterruptedException ie) {
                                    break;
                                }
                            }
                        }
                    } catch (Exception ignored) {
                    } finally {
                        if (wl != null && wl.isHeld()) {
                            try { wl.release(); } catch (Exception ignored) {}
                        }
                    }
                }
            });
            return true;
        } catch (RejectedExecutionException ignored) {
            return false;
        }
    }

    @JavascriptInterface
    public boolean consumePendingTvWake() {
        try {
            if (prefs.getBoolean(KEY_TV_AUTO_OFF_PENDING_WAKE, false)) {
                return sendTvAutoPower("on", true);
            }
        } catch (Exception ignored) {
        }
        return false;
    }

    @JavascriptInterface
    public boolean sendTvIr(String mode) {
        synchronized (irTransmitLock) {
            try {
                ConsumerIrManager ir = (ConsumerIrManager) appContext.getSystemService(Context.CONSUMER_IR_SERVICE);
                if (ir == null || !ir.hasIrEmitter()) return false;

            String m = (mode != null) ? mode.trim().toLowerCase() : "toggle";
            int[] pattern;
            if (m.startsWith("rc6:")) {
                String[] parts = m.split(":");
                if (parts.length != 3) return false;
                int addr = parseIrByte(parts[1]);
                int cmd = parseIrByte(parts[2]);
                pattern = buildRc6Mode0Pattern(addr, cmd, tvIrToggle);
            } else if (m.startsWith("rc5:")) {
                String[] parts = m.split(":");
                if (parts.length != 3) return false;
                int addr = parseIrByte(parts[1]);
                int cmd = parseIrByte(parts[2]);
                pattern = buildRc5Pattern(addr, cmd, tvIrToggle);
            } else if ("vol_up".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x10, tvIrToggle, 1);
            } else if ("vol_down".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x11, tvIrToggle, 1);
            } else if ("tv_mute".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x0D, tvIrToggle, 1);
            } else if ("ch_up".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x20, tvIrToggle, 1);
            } else if ("ch_down".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x21, tvIrToggle, 1);
            } else if ("tv_source".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x38, tvIrToggle, 1);
            } else if ("tv_home".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x54, tvIrToggle, 1);
            } else if ("tv_back".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x0A, tvIrToggle, 1);
            } else if ("tv_options".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x40, tvIrToggle, 1);
            } else if ("tv_up".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x58, tvIrToggle, 1);
            } else if ("tv_down".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x59, tvIrToggle, 1);
            } else if ("tv_left".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x5A, tvIrToggle, 1);
            } else if ("tv_right".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x5B, tvIrToggle, 1);
            } else if ("tv_ok".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x5C, tvIrToggle, 1);
            } else if ("tv_info".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x0F, tvIrToggle, 1);
            } else if ("off".equals(m)) {
                pattern = buildRc5Pattern(0x00, 0x3D, tvIrToggle);
            } else if ("on".equals(m)) {
                pattern = buildRc5Pattern(0x00, 0x3F, tvIrToggle);
            } else if ("rc6_off".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x3D, tvIrToggle);
            } else if ("rc6_on".equals(m)) {
                pattern = buildRc6Mode0Pattern(0x00, 0x3F, tvIrToggle);
            } else if ("rc5_toggle".equals(m)) {
                pattern = buildRc5Pattern(0x00, 0x0C, tvIrToggle);
            } else {
                pattern = buildRc6Mode0Pattern(0x00, 0x0C, tvIrToggle);
            }

            ir.transmit(36000, pattern);
            tvIrToggle = !tvIrToggle;
            return true;
            } catch (Exception ignored) {
                return false;
            }
        }
    }

    private static int parseIrByte(String s) {
        if (s == null) throw new IllegalArgumentException("empty");
        String t = s.trim().toLowerCase();
        if (t.startsWith("0x")) {
            return Integer.parseInt(t.substring(2), 16) & 0xFF;
        }
        boolean hasHex = false;
        for (int i = 0; i < t.length(); i++) {
            char c = t.charAt(i);
            if (c >= 'a' && c <= 'f') { hasHex = true; break; }
        }
        return Integer.parseInt(t, hasHex ? 16 : 10) & 0xFF;
    }

    private static void appendIrSegment(List<Integer> list, boolean mark, int us) {
        if (us <= 0) return;
        if (list.isEmpty()) {
            if (!mark) return;
            list.add(us);
            return;
        }
        boolean lastIsMark = (list.size() % 2 == 1);
        if (lastIsMark == mark) {
            int lastIdx = list.size() - 1;
            list.set(lastIdx, list.get(lastIdx) + us);
        } else {
            list.add(us);
        }
    }

    private static int[] toIntArray(List<Integer> list) {
        int[] out = new int[list.size()];
        for (int i = 0; i < list.size(); i++) {
            out[i] = list.get(i);
        }
        return out;
    }

    static int[] buildKelvinator128Pattern(
            boolean powerOn,
            int mode,
            int tempC,
            int fan,
            boolean swing,
            boolean turbo,
            boolean sleep,
            boolean light,
            boolean xfan) {
        int m = Math.max(0, Math.min(4, mode));
        int t = Math.max(16, Math.min(30, tempC));
        int f = Math.max(0, Math.min(3, fan));
        boolean turboOk = turbo && (m == 1 || m == 4);
        boolean xfanOk = xfan && (m == 1 || m == 2);

        int[] b1 = new int[8];
        b1[0] = (m & 0x07) | (powerOn ? 0x08 : 0x00) | ((f & 0x03) << 4) | (swing ? 0x40 : 0x00) | (sleep ? 0x80 : 0x00);
        b1[1] = (t - 16) & 0x0F;
        b1[2] = (turboOk ? 0x10 : 0x00) | (light ? 0x20 : 0x00) | (xfanOk ? 0x80 : 0x00);
        b1[3] = 0x50;
        b1[4] = swing ? 0x01 : 0x00;
        b1[5] = 0x00;
        b1[6] = 0x00;
        b1[7] = calcGreeChecksum(b1);

        int[] b2 = new int[8];
        b2[0] = b1[0];
        b2[1] = b1[1];
        b2[2] = b1[2];
        b2[3] = 0x70;
        b2[4] = 0x00;
        b2[5] = 0x00;
        b2[6] = (f & 0x07) << 4;
        b2[7] = calcGreeChecksum(b2);

        List<Integer> segs = new ArrayList<Integer>(300);
        appendGreeBlock(segs, b1, 9010, 4505, 680, 1530, 510, 19975, 39950);
        appendGreeBlock(segs, b2, 9010, 4505, 680, 1530, 510, 19975, 39950);
        return toIntArray(segs);
    }

    @JavascriptInterface
    public boolean sendAcGreeFull(
            boolean powerOn,
            int mode,
            int tempC,
            int fan,
            boolean swing,
            boolean turbo,
            boolean sleep,
            boolean light,
            boolean xfan) {
        synchronized (irTransmitLock) {
            try {
                ConsumerIrManager ir = (ConsumerIrManager) appContext.getSystemService(Context.CONSUMER_IR_SERVICE);
                if (ir == null || !ir.hasIrEmitter()) return false;
                int[] pattern = buildKelvinator128Pattern(powerOn, mode, tempC, fan, swing, turbo, sleep, light, xfan);
                ir.transmit(38000, pattern);
                return true;
            } catch (Exception ignored) {
                return false;
            }
        }
    }

    private PendingIntent buildAcTimerPendingIntent() {
        Intent intent = new Intent(appContext, AcTimerReceiver.class);
        int flags = PendingIntent.FLAG_UPDATE_CURRENT;
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            flags |= PendingIntent.FLAG_IMMUTABLE;
        }
        return PendingIntent.getBroadcast(appContext, AC_TIMER_REQ_CODE, intent, flags);
    }

    @JavascriptInterface
    public String setAcTimer(
            String action,
            int minutes,
            int mode,
            int tempC,
            int fan,
            boolean swing,
            boolean turbo,
            boolean light,
            boolean xfan) {
        try {
            String act = (action != null && "on".equalsIgnoreCase(action.trim())) ? "on" : "off";
            int mins = Math.max(1, Math.min(720, minutes));
            if (!hasIrEmitter()) {
                return "{\"ok\":false,\"message\":\"Sin emisor IR disponible\"}";
            }
            AlarmManager am = (AlarmManager) appContext.getSystemService(Context.ALARM_SERVICE);
            if (am == null) {
                return "{\"ok\":false,\"message\":\"AlarmManager no disponible\"}";
            }

            long triggerAt = System.currentTimeMillis() + (mins * 60000L);
            prefs.edit()
                    .putLong(KEY_AC_TIMER_TRIGGER, triggerAt)
                    .putString(KEY_AC_TIMER_ACTION, act)
                    .putInt(KEY_AC_TIMER_MODE, Math.max(0, Math.min(4, mode)))
                    .putInt(KEY_AC_TIMER_TEMP, Math.max(16, Math.min(30, tempC)))
                    .putInt(KEY_AC_TIMER_FAN, Math.max(0, Math.min(3, fan)))
                    .putBoolean(KEY_AC_TIMER_SWING, swing)
                    .putBoolean(KEY_AC_TIMER_TURBO, turbo)
                    .putBoolean(KEY_AC_TIMER_LIGHT, light)
                    .putBoolean(KEY_AC_TIMER_XFAN, xfan)
                    .commit();

            PendingIntent pi = buildAcTimerPendingIntent();
            try {
                Intent showIntent = new Intent(appContext, MainActivity.class);
                int showFlags = PendingIntent.FLAG_UPDATE_CURRENT;
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                    showFlags |= PendingIntent.FLAG_IMMUTABLE;
                }
                PendingIntent showPi = PendingIntent.getActivity(appContext, AC_TIMER_REQ_CODE + 1, showIntent, showFlags);
                am.setAlarmClock(new AlarmManager.AlarmClockInfo(triggerAt, showPi), pi);
            } catch (SecurityException se) {
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                    am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, triggerAt, pi);
                } else {
                    am.setExact(AlarmManager.RTC_WAKEUP, triggerAt, pi);
                }
            }

            long remSec = Math.max(0L, (triggerAt - System.currentTimeMillis()) / 1000L);
            return "{\"ok\":true,\"active\":true,\"action\":\"" + act
                    + "\",\"triggerAt\":" + triggerAt
                    + ",\"remainingSec\":" + remSec + "}";
        } catch (Exception e) {
            try {
                prefs.edit().putLong(KEY_AC_TIMER_TRIGGER, 0L).commit();
            } catch (Exception ignored) {
            }
            return "{\"ok\":false,\"message\":\"No se pudo programar el temporizador\"}";
        }
    }

    @JavascriptInterface
    public String cancelAcTimer() {
        try {
            AlarmManager am = (AlarmManager) appContext.getSystemService(Context.ALARM_SERVICE);
            if (am != null) {
                am.cancel(buildAcTimerPendingIntent());
            }
            prefs.edit().putLong(KEY_AC_TIMER_TRIGGER, 0L).commit();
            return "{\"ok\":true,\"active\":false}";
        } catch (Exception ignored) {
            return "{\"ok\":false,\"active\":false}";
        }
    }

    @JavascriptInterface
    public String getAcTimerState() {
        try {
            long triggerAt = prefs.getLong(KEY_AC_TIMER_TRIGGER, 0L);
            long now = System.currentTimeMillis();
            if (triggerAt > now) {
                String act = prefs.getString(KEY_AC_TIMER_ACTION, "off");
                long remSec = Math.max(0L, (triggerAt - now) / 1000L);
                return "{\"active\":true,\"action\":\"" + ("on".equalsIgnoreCase(act) ? "on" : "off")
                        + "\",\"triggerAt\":" + triggerAt
                        + ",\"remainingSec\":" + remSec + "}";
            } else if (triggerAt != 0L) {
                prefs.edit().putLong(KEY_AC_TIMER_TRIGGER, 0L).apply();
            }
        } catch (Exception ignored) {
        }
        return "{\"active\":false}";
    }

    private static int calcGreeChecksum(int[] b) {
        int sum = 10;
        for (int i = 0; i < 4; i++) sum += (b[i] & 0x0F);
        for (int i = 4; i < 7; i++) sum += ((b[i] >> 4) & 0x0F);
        return (sum & 0x0F) << 4;
    }

    private static void appendGreeBlock(
            List<Integer> segs,
            int[] block8,
            int hdrM,
            int hdrS,
            int bitM,
            int oneS,
            int zeroS,
            int midGap,
            int endGap) {
        segs.add(hdrM);
        segs.add(hdrS);
        for (int i = 0; i < 4; i++) {
            int val = block8[i] & 0xFF;
            for (int b = 0; b < 8; b++) {
                segs.add(bitM);
                segs.add(((val >> b) & 1) != 0 ? oneS : zeroS);
            }
        }
        int midFooter = 0b010;
        for (int b = 0; b < 3; b++) {
            segs.add(bitM);
            segs.add(((midFooter >> b) & 1) != 0 ? oneS : zeroS);
        }
        segs.add(bitM);
        segs.add(midGap);
        for (int i = 4; i < 8; i++) {
            int val = block8[i] & 0xFF;
            for (int b = 0; b < 8; b++) {
                segs.add(bitM);
                segs.add(((val >> b) & 1) != 0 ? oneS : zeroS);
            }
        }
        segs.add(bitM);
        segs.add(endGap);
    }

    private static int[] buildRc6Mode0Pattern(int address, int command, boolean toggle) {
        return buildRc6Mode0Pattern(address, command, toggle, 2);
    }

    private static int[] buildRc6Mode0Pattern(int address, int command, boolean toggle, int frames) {
        final int T = 444;
        int nFrames = Math.max(1, frames);
        List<Integer> segs = new ArrayList<Integer>(48 * nFrames);
        for (int frame = 0; frame < nFrames; frame++) {
            // Leader: 6T mark, 2T space
            appendIrSegment(segs, true, 6 * T);
            appendIrSegment(segs, false, 2 * T);
            // Start bit (1): mark, space
            appendIrSegment(segs, true, T);
            appendIrSegment(segs, false, T);
            // Mode bits (0, 0, 0): 3x space, mark
            for (int i = 0; i < 3; i++) {
                appendIrSegment(segs, false, T);
                appendIrSegment(segs, true, T);
            }
            // Trailer / Toggle bit (double width 2T)
            if (toggle) {
                appendIrSegment(segs, true, 2 * T);
                appendIrSegment(segs, false, 2 * T);
            } else {
                appendIrSegment(segs, false, 2 * T);
                appendIrSegment(segs, true, 2 * T);
            }
            // Address (8 bits MSB -> LSB)
            for (int b = 7; b >= 0; b--) {
                boolean one = ((address >> b) & 1) != 0;
                appendIrSegment(segs, one, T);
                appendIrSegment(segs, !one, T);
            }
            // Command (8 bits MSB -> LSB)
            for (int b = 7; b >= 0; b--) {
                boolean one = ((command >> b) & 1) != 0;
                appendIrSegment(segs, one, T);
                appendIrSegment(segs, !one, T);
            }
            // Frame gap / trailing silence
            appendIrSegment(segs, false, (frame < nFrames - 1) ? 75000 : (6 * T));
        }
        return toIntArray(segs);
    }

    private static int[] buildRc5Pattern(int address, int command, boolean toggle) {
        final int T = 889;
        List<Integer> segs = new ArrayList<Integer>(64);
        int s2 = (command < 64) ? 1 : 0;
        int t = toggle ? 1 : 0;
        int data = (1 << 13) | (s2 << 12) | (t << 11) | ((address & 0x1F) << 6) | (command & 0x3F);
        for (int frame = 0; frame < 2; frame++) {
            for (int b = 13; b >= 0; b--) {
                boolean one = ((data >> b) & 1) != 0;
                if (one) {
                    appendIrSegment(segs, false, T);
                    appendIrSegment(segs, true, T);
                } else {
                    appendIrSegment(segs, true, T);
                    appendIrSegment(segs, false, T);
                }
            }
            appendIrSegment(segs, false, (frame == 0) ? 89000 : (6 * T));
        }
        return toIntArray(segs);
    }

    private static String quoteJs(String s) {
        String quoted = JSONObject.quote(s != null ? s : "");
        return quoted.replace("\u2028", "\\u2028").replace("\u2029", "\\u2029");
    }

    private static String jsonEscape(String s) {
        return quoteJs(s);
    }

    boolean isVoiceProximityEnabled() {
        return prefs.getBoolean(KEY_VOICE_PROXIMITY, true);
    }

    boolean isVoiceListening() {
        return voiceListening;
    }

    void notifyVoiceError(String message, String source) {
        emitVoiceState("error", message, "[]", source);
    }

    private void emitVoiceState(String state, String text, String candidatesJsonArray, String source) {
        if (destroyed) return;
        String cands = (candidatesJsonArray != null && !candidatesJsonArray.isEmpty()) ? candidatesJsonArray : "[]";
        postJs("if(window.__onVoiceState)window.__onVoiceState("
                + jsonEscape(state) + ","
                + jsonEscape(text) + ","
                + cands + ","
                + jsonEscape(source) + ");");
    }

    private void destroySpeechRecognizerInternal() {
        SpeechRecognizer sr = speechRecognizer;
        speechRecognizer = null;
        if (sr != null) {
            try {
                sr.cancel();
            } catch (Exception ignored) {
            }
            try {
                sr.destroy();
            } catch (Exception ignored) {
            }
        }
    }

    private static String mapVoiceError(int error) {
        switch (error) {
            case SpeechRecognizer.ERROR_NO_MATCH:
                return "No se entendió el comando";
            case SpeechRecognizer.ERROR_SPEECH_TIMEOUT:
                return "No se escuchó voz";
            case SpeechRecognizer.ERROR_NETWORK:
            case SpeechRecognizer.ERROR_NETWORK_TIMEOUT:
                return "Sin conexión para reconocimiento de voz";
            case SpeechRecognizer.ERROR_INSUFFICIENT_PERMISSIONS:
                return "Falta permiso de micrófono";
            case SpeechRecognizer.ERROR_AUDIO:
                return "Error de micrófono";
            case SpeechRecognizer.ERROR_RECOGNIZER_BUSY:
                return "Reconocedor de voz ocupado";
            case SpeechRecognizer.ERROR_SERVER:
                return "Error del servicio de voz";
            case SpeechRecognizer.ERROR_CLIENT:
                return "Reconocimiento cancelado";
            default:
                return "Error de reconocimiento de voz";
        }
    }

    @JavascriptInterface
    public boolean isVoiceAvailable() {
        try {
            return SpeechRecognizer.isRecognitionAvailable(appContext);
        } catch (Exception ignored) {
            return false;
        }
    }

    @JavascriptInterface
    public void setVoiceTriggers(boolean proximityEnabled, boolean doubleTapEnabled) {
        prefs.edit()
                .putBoolean(KEY_VOICE_PROXIMITY, proximityEnabled)
                .putBoolean(KEY_VOICE_DOUBLE_TAP, doubleTapEnabled)
                .apply();
        if (destroyed || activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (destroyed || activity.isFinishing()) return;
                if (activity instanceof MainActivity) {
                    ((MainActivity) activity).syncProximitySensor();
                }
            }
        });
    }

    @JavascriptInterface
    public String getVoiceTriggersJson() {
        boolean prox = isVoiceProximityEnabled();
        boolean dbl = prefs.getBoolean(KEY_VOICE_DOUBLE_TAP, true);
        return "{\"proximity\":" + prox + ",\"doubleTap\":" + dbl + "}";
    }

    @JavascriptInterface
    public boolean startVoiceCommand(String source) {
        final String src = (source != null && !source.trim().isEmpty()) ? source.trim() : "manual";
        if (destroyed) return false;
        if (!isVoiceAvailable()) {
            emitVoiceState("error", "Reconocimiento de voz no disponible", "[]", src);
            return false;
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M
                && appContext.checkSelfPermission(Manifest.permission.RECORD_AUDIO) != PackageManager.PERMISSION_GRANTED) {
            if (activity instanceof MainActivity) {
                ((MainActivity) activity).requestRecordAudioPermission(src);
            } else {
                emitVoiceState("error", "Falta permiso de micrófono", "[]", src);
            }
            return false;
        }

        Runnable startTask = new Runnable() {
            @Override
            public void run() {
                if (destroyed) return;
                destroySpeechRecognizerInternal();
                activeVoiceSource = src;
                voiceListening = true;
                final SpeechRecognizer sr;
                try {
                    sr = SpeechRecognizer.createSpeechRecognizer(appContext);
                } catch (Exception e) {
                    voiceListening = false;
                    emitVoiceState("error", "No se pudo iniciar el micrófono", "[]", src);
                    return;
                }
                speechRecognizer = sr;
                sr.setRecognitionListener(new RecognitionListener() {
                    @Override
                    public void onReadyForSpeech(Bundle params) {
                        if (destroyed || sr != speechRecognizer) return;
                        emitVoiceState("listening", "", "[]", activeVoiceSource);
                    }

                    @Override
                    public void onBeginningOfSpeech() {
                    }

                    @Override
                    public void onRmsChanged(float rmsdB) {
                    }

                    @Override
                    public void onBufferReceived(byte[] buffer) {
                    }

                    @Override
                    public void onEndOfSpeech() {
                    }

                    @Override
                    public void onError(int error) {
                        if (destroyed || sr != speechRecognizer) return;
                        String s = activeVoiceSource;
                        voiceListening = false;
                        destroySpeechRecognizerInternal();
                        emitVoiceState("error", mapVoiceError(error), "[]", s);
                    }

                    @Override
                    public void onResults(Bundle results) {
                        if (destroyed || sr != speechRecognizer) return;
                        String s = activeVoiceSource;
                        ArrayList<String> matches = (results != null)
                                ? results.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION)
                                : null;
                        JSONArray arr = new JSONArray();
                        String top = "";
                        if (matches != null) {
                            for (int i = 0; i < matches.size() && arr.length() < 6; i++) {
                                String item = matches.get(i);
                                if (item == null) continue;
                                String trimmed = item.trim();
                                if (trimmed.isEmpty()) continue;
                                if (top.isEmpty()) top = trimmed;
                                arr.put(trimmed);
                            }
                        }
                        voiceListening = false;
                        destroySpeechRecognizerInternal();
                        if (top.isEmpty()) {
                            emitVoiceState("error", "No se entendió el comando", "[]", s);
                        } else {
                            String arrJson = arr.toString()
                                    .replace("\u2028", "\\u2028")
                                    .replace("\u2029", "\\u2029");
                            emitVoiceState("result", top, arrJson, s);
                        }
                    }

                    @Override
                    public void onPartialResults(Bundle partialResults) {
                        if (destroyed || sr != speechRecognizer) return;
                        ArrayList<String> matches = (partialResults != null)
                                ? partialResults.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION)
                                : null;
                        if (matches != null && !matches.isEmpty()) {
                            String first = matches.get(0);
                            if (first != null && !first.trim().isEmpty()) {
                                emitVoiceState("partial", first.trim(), "[]", activeVoiceSource);
                            }
                        }
                    }

                    @Override
                    public void onEvent(int eventType, Bundle params) {
                    }
                });

                vibrate("voice_soft");

                Intent intent = new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
                intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
                intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE, "es-AR");
                intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_PREFERENCE, "es-AR");
                intent.putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS, true);
                intent.putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 6);
                intent.putExtra(RecognizerIntent.EXTRA_SPEECH_INPUT_COMPLETE_SILENCE_LENGTH_MILLIS, 1300L);
                intent.putExtra(RecognizerIntent.EXTRA_SPEECH_INPUT_POSSIBLY_COMPLETE_SILENCE_LENGTH_MILLIS, 1100L);

                try {
                    sr.startListening(intent);
                } catch (Exception e) {
                    voiceListening = false;
                    destroySpeechRecognizerInternal();
                    emitVoiceState("error", "Error al iniciar reconocimiento de voz", "[]", src);
                }
            }
        };

        if (Looper.myLooper() == Looper.getMainLooper()) {
            startTask.run();
        } else {
            mainHandler.post(startTask);
        }
        return true;
    }

    @JavascriptInterface
    public void stopVoiceCommand() {
        Runnable stopTask = new Runnable() {
            @Override
            public void run() {
                String s = activeVoiceSource;
                voiceListening = false;
                destroySpeechRecognizerInternal();
                if (!destroyed) {
                    emitVoiceState("idle", "", "[]", s);
                }
            }
        };
        if (Looper.myLooper() == Looper.getMainLooper()) {
            stopTask.run();
        } else {
            mainHandler.post(stopTask);
        }
    }
}
