package com.guillebrito.pcmonitor;

import android.Manifest;
import android.annotation.SuppressLint;
import android.app.Activity;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.SharedPreferences;
import android.content.pm.ApplicationInfo;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.hardware.Sensor;
import android.hardware.SensorEvent;
import android.hardware.SensorEventListener;
import android.hardware.SensorManager;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.PowerManager;
import android.os.SystemClock;
import android.provider.Settings;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;

import androidx.webkit.WebViewAssetLoader;

import java.io.ByteArrayInputStream;
import java.util.Collections;

/**
 * Fullscreen OLED WebView host for PCMonitor.
 */
public class MainActivity extends Activity implements SensorEventListener {

    private static final String ASSET_ORIGIN = "appassets.androidplatform.net";
    private static final String START_URL = "http://appassets.androidplatform.net/assets/index.html";
    private static final String PREFS_NAME = "pcmonitor_prefs";
    private static final String KEY_SAVED_SCREEN_TIMEOUT = "saved_screen_off_timeout_ms";
    private static final int REQ_RECORD_AUDIO = 4102;
    private static final long PROX_MIN_WAVE_MS = 40L;
    private static final long PROX_MAX_WAVE_MS = 950L;
    private static final long PROX_COOLDOWN_MS = 1800L;

    private WebView webView;
    private PCMonitorBridge bridge;
    private WebViewAssetLoader assetLoader;
    private SensorManager sensorManager;
    private Sensor proximitySensor;
    private boolean proximityRegistered = false;
    private boolean proxIsNear = false;
    private long proxNearStartMs = 0L;
    private long proxLastTriggerMs = 0L;
    private String pendingVoiceSource = "manual";
    private boolean batteryReceiverRegistered = false;
    private boolean powerReceiverRegistered = false;
    private final Handler mainHandler = new Handler(Looper.getMainLooper());
    private PowerManager.WakeLock wakeLock;
    private final Object wakeLockGuard = new Object();
    private boolean inStandbyBlackout = false;
    private boolean sleepScheduled = false;
    private boolean isResumed = false;
    private volatile boolean suppressNextResumeWake = false;

    private final Runnable disconnectSleepRunnable = new Runnable() {
        @Override
        public void run() {
            sleepScheduled = false;
            enterStandbySleep();
        }
    };

    private final Runnable restoreTimeoutRunnable = new Runnable() {
        @Override
        public void run() {
            restoreScreenOffTimeout();
        }
    };

    private final BroadcastReceiver batteryReceiver = new BroadcastReceiver() {
        @Override
        public void onReceive(Context context, Intent intent) {
            if (bridge != null && intent != null) {
                bridge.pushBatteryToWebView(intent);
            }
        }
    };

    private final BroadcastReceiver powerReceiver = new BroadcastReceiver() {
        @Override
        public void onReceive(Context context, Intent intent) {
            if (intent == null) return;
            String action = intent.getAction();
            if (Intent.ACTION_POWER_CONNECTED.equals(action)) {
                wakeScreenForConnection();
            } else if (Intent.ACTION_POWER_DISCONNECTED.equals(action)) {
                int sec = (bridge != null) ? bridge.getDisconnectSleepSeconds() : 20;
                scheduleDisconnectSleep(sec);
            } else if (Intent.ACTION_SCREEN_OFF.equals(action)) {
                mainHandler.removeCallbacks(restoreTimeoutRunnable);
                mainHandler.postDelayed(restoreTimeoutRunnable, 500L);
            }
        }
    };

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);

        restoreScreenOffTimeout();
        configureWindow();

        FrameLayout root = new FrameLayout(this);
        root.setBackgroundColor(Color.BLACK);
        root.setLayoutParams(new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT));

        webView = new WebView(this);
        webView.setBackgroundColor(Color.BLACK);
        webView.setOverScrollMode(View.OVER_SCROLL_NEVER);
        webView.setHorizontalScrollBarEnabled(false);
        webView.setVerticalScrollBarEnabled(false);
        root.addView(webView, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT));
        setContentView(root);

        if ((getApplicationInfo().flags & ApplicationInfo.FLAG_DEBUGGABLE) != 0) {
            WebView.setWebContentsDebuggingEnabled(true);
        }

        configureWebViewSettings(webView.getSettings());

        assetLoader = new WebViewAssetLoader.Builder()
                .setHttpAllowed(true)
                .addPathHandler("/assets/", new WebViewAssetLoader.AssetsPathHandler(this))
                .build();

        bridge = new PCMonitorBridge(this, webView);
        bridge.applySavedBrightness();
        try {
            sensorManager = (SensorManager) getSystemService(Context.SENSOR_SERVICE);
            if (sensorManager != null) {
                proximitySensor = sensorManager.getDefaultSensor(Sensor.TYPE_PROXIMITY);
            }
        } catch (Exception ignored) {
        }
        String initAutoIr = handleTvAutoIrIntent(getIntent());
        if ("off".equalsIgnoreCase(initAutoIr) || "suppress".equalsIgnoreCase(initAutoIr)) {
            suppressNextResumeWake = true;
        }
        webView.addJavascriptInterface(bridge, "PCMonitorNative");

        webView.setWebViewClient(new WebViewClient() {
            @Override
            public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
                Uri uri = request.getUrl();
                if (uri != null && ASSET_ORIGIN.equalsIgnoreCase(uri.getHost())) {
                    String path = uri.getPath();
                    if (path != null && path.startsWith("/ui/") && !path.contains("..")) {
                        Uri mapped = uri.buildUpon().path("/assets" + path).build();
                        WebResourceResponse resp = assetLoader.shouldInterceptRequest(mapped);
                        return resp != null ? resp : emptyNotFoundResponse();
                    }
                    WebResourceResponse resp = assetLoader.shouldInterceptRequest(uri);
                    return resp != null ? resp : emptyNotFoundResponse();
                }
                return super.shouldInterceptRequest(view, request);
            }

            @Override
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                Uri uri = (request != null) ? request.getUrl() : null;
                if (uri != null && ASSET_ORIGIN.equalsIgnoreCase(uri.getHost())) {
                    return false;
                }
                if (uri != null) {
                    String scheme = uri.getScheme();
                    if ("http".equalsIgnoreCase(scheme) || "https".equalsIgnoreCase(scheme)) {
                        try {
                            startActivity(new Intent(Intent.ACTION_VIEW, uri));
                        } catch (Exception ignored) {
                        }
                    }
                }
                return true;
            }

            @Override
            public void onPageFinished(WebView view, String url) {
                super.onPageFinished(view, url);
                pushStickyBatteryState();
            }
        });

        if (!powerReceiverRegistered) {
            IntentFilter pf = new IntentFilter();
            pf.addAction(Intent.ACTION_POWER_CONNECTED);
            pf.addAction(Intent.ACTION_POWER_DISCONNECTED);
            pf.addAction(Intent.ACTION_SCREEN_OFF);
            registerLocalReceiver(powerReceiver, pf);
            powerReceiverRegistered = true;
        }

        webView.loadUrl(START_URL);
    }

    private Intent registerLocalReceiver(BroadcastReceiver receiver, IntentFilter filter) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            return registerReceiver(receiver, filter, Context.RECEIVER_NOT_EXPORTED);
        }
        return registerReceiver(receiver, filter);
    }

    @SuppressWarnings("deprecation")
    @Override
    public void onBackPressed() {
        if (webView != null && webView.canGoBack()) {
            webView.goBack();
        } else {
            finish();
        }
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        String autoIr = handleTvAutoIrIntent(intent);
        if (!"off".equalsIgnoreCase(autoIr) && !"suppress".equalsIgnoreCase(autoIr)) {
            suppressNextResumeWake = false;
            wakeScreenForConnection();
        } else {
            suppressNextResumeWake = true;
        }
    }

    private String handleTvAutoIrIntent(Intent intent) {
        if (intent == null || bridge == null) return null;
        String suppress = intent.getStringExtra("tv_suppress_off");
        if (suppress != null && !suppress.trim().isEmpty()) {
            intent.removeExtra("tv_suppress_off");
            bridge.suppressTvAutoOff();
            return "suppress";
        }
        String autoIr = intent.getStringExtra("tv_auto_ir");
        if (autoIr != null) {
            String norm = autoIr.trim().toLowerCase();
            if ("off".equals(norm) || "on".equals(norm)) {
                intent.removeExtra("tv_auto_ir");
                bridge.sendTvAutoPower(norm, true);
                return norm;
            }
        }
        return null;
    }

    @SuppressWarnings("deprecation")
    private void configureWindow() {
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O_MR1) {
            setShowWhenLocked(true);
            setTurnScreenOn(true);
        } else {
            getWindow().addFlags(
                    WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
                            | WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON
                            | WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD);
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
            WindowManager.LayoutParams lp = getWindow().getAttributes();
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(lp);
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            getWindow().setDecorFitsSystemWindows(false);
        }
        applyImmersiveFullscreen();
    }

    @SuppressWarnings("deprecation")
    public void wakeScreenForConnection() {
        cancelDisconnectSleepInternal(false);
        inStandbyBlackout = false;
        restoreScreenOffTimeout();
        if (bridge != null) {
            bridge.consumePendingTvWake();
        }

        runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (isFinishing() || isDestroyed()) return;
                getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O_MR1) {
                    setShowWhenLocked(true);
                    setTurnScreenOn(true);
                }
                if (bridge != null) {
                    bridge.applySavedBrightness();
                    bridge.notifyStandbyBlackout(false);
                    bridge.notifyUsbConnection(true, 0);
                }
                applyImmersiveFullscreen();
                syncProximitySensor();
            }
        });

        try {
            PowerManager pm = (PowerManager) getSystemService(Context.POWER_SERVICE);
            if (pm != null) {
                synchronized (wakeLockGuard) {
                    if (wakeLock != null && wakeLock.isHeld()) {
                        wakeLock.release();
                    }
                    wakeLock = pm.newWakeLock(
                            PowerManager.SCREEN_BRIGHT_WAKE_LOCK
                                    | PowerManager.ACQUIRE_CAUSES_WAKEUP
                                    | PowerManager.ON_AFTER_RELEASE,
                            "pcmonitor:usb_wake");
                    wakeLock.setReferenceCounted(false);
                    wakeLock.acquire(8000L);
                }
            }
        } catch (Exception ignored) {
        }
    }

    private boolean isScreenInteractive() {
        try {
            PowerManager pm = (PowerManager) getSystemService(Context.POWER_SERVICE);
            if (pm == null) return true;
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.KITKAT_WATCH) {
                return pm.isInteractive();
            }
            return isScreenOnLegacy(pm);
        } catch (Exception ignored) {
            return true;
        }
    }

    @SuppressWarnings("deprecation")
    private boolean isScreenOnLegacy(PowerManager pm) {
        return pm.isScreenOn();
    }

    public void scheduleDisconnectSleep(int seconds) {
        if (!isResumed && !isScreenInteractive()) return;
        int sec = Math.max(5, Math.min(300, seconds));
        cancelDisconnectSleepInternal(false);
        sleepScheduled = true;
        if (bridge != null) {
            bridge.notifyUsbConnection(false, sec);
        }
        mainHandler.postDelayed(disconnectSleepRunnable, sec * 1000L);
    }

    public void cancelDisconnectSleep() {
        boolean hadPending = sleepScheduled || inStandbyBlackout;
        cancelDisconnectSleepInternal(hadPending);
        if (hadPending) {
            inStandbyBlackout = false;
            restoreScreenOffTimeout();
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
            if (bridge != null) {
                bridge.applySavedBrightness();
                bridge.notifyStandbyBlackout(false);
            }
            syncProximitySensor();
        }
    }

    private void cancelDisconnectSleepInternal(boolean notifyJsCancelled) {
        mainHandler.removeCallbacks(disconnectSleepRunnable);
        sleepScheduled = false;
        if (notifyJsCancelled && bridge != null) {
            bridge.notifyUsbConnection(true, 0);
        }
    }

    void enterStandbySleep() {
        if (isFinishing() || isDestroyed()) return;
        if (!isResumed && !isScreenInteractive()) return;
        inStandbyBlackout = true;
        unregisterProximitySensor();
        getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        try {
            WindowManager.LayoutParams lp = getWindow().getAttributes();
            lp.screenBrightness = 0.005f;
            getWindow().setAttributes(lp);
        } catch (Exception ignored) {
        }
        if (bridge != null) {
            bridge.notifyStandbyBlackout(true);
        }
        try {
            if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M || Settings.System.canWrite(this)) {
                SharedPreferences prefs = getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE);
                if (!prefs.contains(KEY_SAVED_SCREEN_TIMEOUT)) {
                    int currentTimeout = Settings.System.getInt(
                            getContentResolver(), Settings.System.SCREEN_OFF_TIMEOUT, -1);
                    if (currentTimeout > 1000) {
                        prefs.edit().putInt(KEY_SAVED_SCREEN_TIMEOUT, currentTimeout).commit();
                    }
                }
                Settings.System.putInt(getContentResolver(), Settings.System.SCREEN_OFF_TIMEOUT, 1000);
            }
        } catch (Exception ignored) {
        }
    }

    private void restoreScreenOffTimeout() {
        try {
            SharedPreferences prefs = getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE);
            if (!prefs.contains(KEY_SAVED_SCREEN_TIMEOUT)) return;
            int saved = prefs.getInt(KEY_SAVED_SCREEN_TIMEOUT, -1);
            if (saved <= 1000) {
                prefs.edit().remove(KEY_SAVED_SCREEN_TIMEOUT).apply();
                return;
            }
            if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M || Settings.System.canWrite(this)) {
                Settings.System.putInt(
                        getContentResolver(), Settings.System.SCREEN_OFF_TIMEOUT, saved);
                prefs.edit().remove(KEY_SAVED_SCREEN_TIMEOUT).commit();
            }
        } catch (Exception ignored) {
        }
    }

    @Override
    public boolean dispatchTouchEvent(MotionEvent ev) {
        if (ev != null && ev.getAction() == MotionEvent.ACTION_DOWN) {
            boolean wasBlackout = inStandbyBlackout;
            if (wasBlackout || sleepScheduled) {
                cancelDisconnectSleep();
                if (wasBlackout) {
                    return true;
                }
            }
        }
        return super.dispatchTouchEvent(ev);
    }

    @SuppressWarnings("deprecation")
    private void applyImmersiveFullscreen() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            getWindow().getDecorView();
            WindowInsetsController controller = getWindow().getInsetsController();
            if (controller != null) {
                controller.setSystemBarsBehavior(
                        WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
                controller.hide(WindowInsets.Type.systemBars());
            }
        } else {
            getWindow().getDecorView().setSystemUiVisibility(
                    View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                            | View.SYSTEM_UI_FLAG_FULLSCREEN
                            | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                            | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                            | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                            | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
        }
    }

    @SuppressLint("SetJavaScriptEnabled")
    private void configureWebViewSettings(WebSettings s) {
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_ALWAYS_ALLOW);
        s.setCacheMode(WebSettings.LOAD_DEFAULT);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
    }

    private static WebResourceResponse emptyNotFoundResponse() {
        return new WebResourceResponse(
                "text/plain",
                "UTF-8",
                404,
                "Not Found",
                Collections.<String, String>emptyMap(),
                new ByteArrayInputStream(new byte[0]));
    }

    private void pushStickyBatteryState() {
        if (bridge == null) return;
        try {
            Intent sticky = registerReceiver(null, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
            if (sticky != null) {
                bridge.pushBatteryToWebView(sticky);
            }
        } catch (Exception ignored) {
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        isResumed = true;
        boolean skipWake = suppressNextResumeWake;
        suppressNextResumeWake = false;
        if (!skipWake) {
            if (inStandbyBlackout || sleepScheduled) {
                cancelDisconnectSleep();
            }
            restoreScreenOffTimeout();
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
            if (bridge != null) {
                bridge.applySavedBrightness();
            }
        }
        applyImmersiveFullscreen();
        if (webView != null) {
            webView.resumeTimers();
            webView.onResume();
        }
        if (bridge != null) {
            bridge.notifyVisibility(true);
        }
        if (!batteryReceiverRegistered) {
            Intent sticky = registerLocalReceiver(batteryReceiver, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
            batteryReceiverRegistered = true;
            if (sticky != null && bridge != null) {
                bridge.pushBatteryToWebView(sticky);
            }
        }
        syncProximitySensor();
    }

    @Override
    protected void onPause() {
        isResumed = false;
        unregisterProximitySensor();
        if (bridge != null) {
            bridge.stopVoiceCommand();
        }
        if (!isScreenInteractive()) {
            mainHandler.removeCallbacks(disconnectSleepRunnable);
            sleepScheduled = false;
        }
        if (bridge != null) {
            bridge.notifyVisibilityImmediate(false);
        }
        if (batteryReceiverRegistered) {
            try {
                unregisterReceiver(batteryReceiver);
            } catch (Exception ignored) {
            }
            batteryReceiverRegistered = false;
        }
        if (webView != null) {
            webView.onPause();
            webView.pauseTimers();
        }
        super.onPause();
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) {
            applyImmersiveFullscreen();
        }
    }

    public void syncProximitySensor() {
        boolean shouldRegister = isResumed
                && !isFinishing()
                && !isDestroyed()
                && isScreenInteractive()
                && !inStandbyBlackout
                && bridge != null
                && bridge.isVoiceProximityEnabled()
                && sensorManager != null
                && proximitySensor != null;
        if (shouldRegister) {
            if (!proximityRegistered) {
                proxIsNear = false;
                proxNearStartMs = 0L;
                try {
                    proximityRegistered = sensorManager.registerListener(
                            this, proximitySensor, SensorManager.SENSOR_DELAY_UI);
                } catch (Exception ignored) {
                    proximityRegistered = false;
                }
            }
        } else {
            unregisterProximitySensor();
        }
    }

    private void unregisterProximitySensor() {
        if (proximityRegistered && sensorManager != null) {
            try {
                sensorManager.unregisterListener(this);
            } catch (Exception ignored) {
            }
        }
        proximityRegistered = false;
        proxIsNear = false;
        proxNearStartMs = 0L;
    }

    @Override
    public void onSensorChanged(SensorEvent event) {
        if (event == null || event.sensor == null || event.sensor.getType() != Sensor.TYPE_PROXIMITY) {
            return;
        }
        if (event.values == null || event.values.length == 0) {
            return;
        }
        float dist = event.values[0];
        float maxRange = event.sensor.getMaximumRange();
        boolean near;
        if (maxRange > 0f) {
            near = dist < Math.min(maxRange, 3.0f);
        } else {
            near = (dist == 0f);
        }

        long now = SystemClock.elapsedRealtime();
        if (near) {
            if (!proxIsNear) {
                proxIsNear = true;
                proxNearStartMs = now;
            }
            return;
        }

        if (proxIsNear) {
            long elapsed = now - proxNearStartMs;
            proxIsNear = false;
            proxNearStartMs = 0L;
            if (elapsed >= PROX_MIN_WAVE_MS
                    && elapsed <= PROX_MAX_WAVE_MS
                    && (now - proxLastTriggerMs) >= PROX_COOLDOWN_MS
                    && !inStandbyBlackout
                    && bridge != null
                    && !bridge.isVoiceListening()) {
                proxLastTriggerMs = now;
                bridge.startVoiceCommand("proximity");
            }
        }
    }

    @Override
    public void onAccuracyChanged(Sensor sensor, int accuracy) {
        // No-op
    }

    public void requestRecordAudioPermission(final String pendingSource) {
        final String src = (pendingSource != null && !pendingSource.trim().isEmpty())
                ? pendingSource.trim()
                : "manual";
        pendingVoiceSource = src;
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) {
            if (bridge != null) {
                bridge.startVoiceCommand(src);
            }
            return;
        }
        runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (isFinishing() || isDestroyed()) return;
                if (checkSelfPermission(Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED) {
                    if (bridge != null) {
                        bridge.startVoiceCommand(src);
                    }
                } else {
                    try {
                        requestPermissions(new String[]{Manifest.permission.RECORD_AUDIO}, REQ_RECORD_AUDIO);
                    } catch (Exception ignored) {
                        if (bridge != null) {
                            bridge.notifyVoiceError("Permiso de micrófono denegado", src);
                        }
                    }
                }
            }
        });
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, String[] permissions, int[] grantResults) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == REQ_RECORD_AUDIO) {
            boolean granted = grantResults != null
                    && grantResults.length > 0
                    && grantResults[0] == PackageManager.PERMISSION_GRANTED;
            if (granted) {
                if (bridge != null) {
                    bridge.startVoiceCommand(pendingVoiceSource);
                }
            } else {
                if (bridge != null) {
                    bridge.notifyVoiceError("Permiso de micrófono denegado", pendingVoiceSource);
                }
            }
        }
    }

    @Override
    protected void onDestroy() {
        unregisterProximitySensor();
        mainHandler.removeCallbacks(disconnectSleepRunnable);
        mainHandler.removeCallbacks(restoreTimeoutRunnable);
        restoreScreenOffTimeout();
        synchronized (wakeLockGuard) {
            if (wakeLock != null) {
                if (wakeLock.isHeld()) {
                    try { wakeLock.release(); } catch (Exception ignored) {}
                }
                wakeLock = null;
            }
        }
        if (powerReceiverRegistered) {
            try {
                unregisterReceiver(powerReceiver);
            } catch (Exception ignored) {
            }
            powerReceiverRegistered = false;
        }
        if (bridge != null) {
            bridge.stopVoiceCommand();
            bridge.shutdown();
        }
        if (webView != null) {
            webView.stopLoading();
            webView.removeJavascriptInterface("PCMonitorNative");
            webView.setWebViewClient(null);
            webView.loadUrl("about:blank");
            ViewGroup parent = (ViewGroup) webView.getParent();
            if (parent != null) {
                parent.removeView(webView);
            }
            webView.destroy();
            webView = null;
        }
        super.onDestroy();
    }
}
