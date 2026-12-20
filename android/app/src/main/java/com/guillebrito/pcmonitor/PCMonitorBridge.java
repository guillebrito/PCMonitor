package com.guillebrito.pcmonitor;

import android.app.Activity;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.SharedPreferences;
import android.hardware.camera2.CameraCharacteristics;
import android.hardware.camera2.CameraManager;
import android.net.ConnectivityManager;
import android.net.LinkProperties;
import android.net.Network;
import android.net.RouteInfo;
import android.os.BatteryManager;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.os.VibratorManager;
import android.provider.Settings;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;

import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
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
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.zip.GZIPInputStream;

/**
 * JavascriptInterface exposed to WebView as window.PCMonitorNative.
 */
public class PCMonitorBridge {

    private static final String PREFS_NAME = "pcmonitor_prefs";
    private static final String KEY_SERVER_URL = "server_url";
    private static final String KEY_BRIGHTNESS = "screen_brightness";
    private static final String KEY_DISCONNECT_SLEEP = "disconnect_sleep_sec";
    private static final String DEFAULT_SERVER_URL = "http://127.0.0.1:8080";
    private static final String USER_AGENT = "PCMonitor-Android/1.0";
    private static final String CACHED_INDEX_FILENAME = "cached_index.html";
    private static final int MAX_RESPONSE_BYTES = 4 * 1024 * 1024;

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

    private final Activity activity;
    private final Context appContext;
    private final WebView webView;
    private final SharedPreferences prefs;
    private final ThreadPoolExecutor httpPool;
    private final ExecutorService discoverPool = Executors.newSingleThreadExecutor();
    private final AtomicBoolean indexUpdateInFlight = new AtomicBoolean(false);
    private volatile boolean destroyed = false;
    private volatile boolean flashlightOn = false;
    private CameraManager cameraManager;
    private String torchCameraId;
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
        if (torchCallbackRegistered && cameraManager != null) {
            try {
                cameraManager.unregisterTorchCallback(torchCallback);
            } catch (Exception ignored) {
            }
            torchCallbackRegistered = false;
        }
        httpPool.shutdownNow();
        discoverPool.shutdownNow();
    }

    public File getCachedIndexFile() {
        return new File(appContext.getFilesDir(), CACHED_INDEX_FILENAME);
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
                int[] amps = selectVibrationAmplitudes(level);
                if (amps != null && amps.length == pattern.length && vibrator.hasAmplitudeControl()) {
                    vibrator.vibrate(VibrationEffect.createWaveform(pattern, amps, -1));
                } else {
                    vibrator.vibrate(VibrationEffect.createWaveform(pattern, -1));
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
        return PATTERN_DEFAULT;
    }

    private int[] selectVibrationAmplitudes(String level) {
        if ("special_goal".equals(level)) return AMPS_SPECIAL_GOAL;
        if ("special_yellow".equals(level)) return AMPS_SPECIAL_YELLOW;
        if ("special_red".equals(level)) return AMPS_SPECIAL_RED;
        if ("special_final".equals(level)) return AMPS_SPECIAL_FINAL;
        if ("special_kickoff".equals(level)) return AMPS_SPECIAL_KICKOFF;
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
    public void setServerUrl(String url) {
        String normalized = normalizeServerUrl(url);
        prefs.edit().putString(KEY_SERVER_URL, normalized).apply();
        if (!normalized.isEmpty()) {
            maybeUpdateCachedIndexAsync(normalized);
        }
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
    public String discoverPcUrl() {
        return discoverPcUrlInternal(true);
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

    private String discoverPcUrlInternal(boolean deepScan) {
        // Priority 0: fixed USB ADB reverse tunnel (never changes with DHCP)
        if (probePcStats(DEFAULT_SERVER_URL, 450)) {
            setServerUrl(DEFAULT_SERVER_URL);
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
            setServerUrl(found);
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

    @JavascriptInterface
    public String httpGet(String url) {
        HttpResult res = executeHttpGet(url, 7000);
        return res.ok ? res.body : "";
    }

    public void maybeUpdateCachedIndexAsync(final String baseUrl) {
        if (destroyed || baseUrl == null || baseUrl.isEmpty()) return;
        if (!indexUpdateInFlight.compareAndSet(false, true)) return;
        try {
            httpPool.execute(new Runnable() {
                @Override
                public void run() {
                    try {
                        HttpResult res = executeHttpGet(baseUrl + "/", 5000);
                        if (res.ok && isValidCachedIndex(res.body)) {
                            writeCachedIndexAtomically(res.body);
                        }
                    } catch (Exception ignored) {
                    } finally {
                        indexUpdateInFlight.set(false);
                    }
                }
            });
        } catch (RejectedExecutionException ignored) {
            indexUpdateInFlight.set(false);
        }
    }

    private boolean isValidCachedIndex(String html) {
        if (html == null || html.length() < 50000) return false;
        return html.contains("PCMonitor")
                && html.contains("PCMonitorNative")
                && html.contains("</html>");
    }

    private void writeCachedIndexAtomically(String html) throws IOException {
        File target = getCachedIndexFile();
        File tmp = new File(appContext.getFilesDir(), CACHED_INDEX_FILENAME + ".tmp");
        try (FileOutputStream fos = new FileOutputStream(tmp)) {
            fos.write(html.getBytes(StandardCharsets.UTF_8));
            fos.flush();
        }
        if (target.exists() && !target.delete()) {
            // Best effort before rename on Android filesystems
        }
        if (!tmp.renameTo(target)) {
            // Fallback direct copy if rename fails
            try (FileOutputStream fos = new FileOutputStream(target)) {
                fos.write(html.getBytes(StandardCharsets.UTF_8));
                fos.flush();
            }
            tmp.delete();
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
                    webView.evaluateJavascript(script, null);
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
    public synchronized boolean toggleFlashlight() {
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

    @JavascriptInterface
    public boolean openTetheringSettings() {
        if (destroyed || activity == null || activity.isFinishing()) return false;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (destroyed || activity.isFinishing()) return;
                try {
                    Intent intent = new Intent();
                    intent.setComponent(new ComponentName("com.android.settings", "com.android.settings.TetherSettings"));
                    intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
                    activity.startActivity(intent);
                } catch (Exception e) {
                    try {
                        Intent fallback = new Intent(Settings.ACTION_WIRELESS_SETTINGS);
                        fallback.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
                        activity.startActivity(fallback);
                    } catch (Exception ignored) {
                    }
                }
            }
        });
        return true;
    }

    private static String quoteJs(String s) {
        String quoted = JSONObject.quote(s != null ? s : "");
        return quoted.replace("\u2028", "\\u2028").replace("\u2029", "\\u2029");
    }
}
