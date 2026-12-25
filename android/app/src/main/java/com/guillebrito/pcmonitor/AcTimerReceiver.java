package com.guillebrito.pcmonitor;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.hardware.ConsumerIrManager;
import android.os.PowerManager;

/**
 * Fires discrete Kelvinator/Gree 128-bit AC IR bursts even when the phone is locked or in Doze.
 */
public class AcTimerReceiver extends BroadcastReceiver {

    @Override
    public void onReceive(final Context context, Intent intent) {
        if (context == null) return;
        final PendingResult pending = goAsync();
        final Context appCtx = context.getApplicationContext();

        new Thread(new Runnable() {
            @Override
            public void run() {
                PowerManager.WakeLock wl = null;
                try {
                    PowerManager pm = (PowerManager) appCtx.getSystemService(Context.POWER_SERVICE);
                    if (pm != null) {
                        wl = pm.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "pcmonitor:ac_timer_ir");
                        wl.setReferenceCounted(false);
                        wl.acquire(8000L);
                    }

                    SharedPreferences prefs = appCtx.getSharedPreferences(
                            PCMonitorBridge.PREFS_NAME, Context.MODE_PRIVATE);
                    long triggerAt = prefs.getLong(PCMonitorBridge.KEY_AC_TIMER_TRIGGER, 0L);
                    if (triggerAt <= 0L) {
                        return;
                    }
                    String action = prefs.getString(PCMonitorBridge.KEY_AC_TIMER_ACTION, "off");
                    boolean powerOn = "on".equalsIgnoreCase(action);
                    int mode = prefs.getInt(PCMonitorBridge.KEY_AC_TIMER_MODE, 1);
                    int temp = prefs.getInt(PCMonitorBridge.KEY_AC_TIMER_TEMP, 24);
                    int fan = prefs.getInt(PCMonitorBridge.KEY_AC_TIMER_FAN, 0);
                    boolean swing = prefs.getBoolean(PCMonitorBridge.KEY_AC_TIMER_SWING, false);
                    boolean turbo = prefs.getBoolean(PCMonitorBridge.KEY_AC_TIMER_TURBO, false);
                    boolean light = prefs.getBoolean(PCMonitorBridge.KEY_AC_TIMER_LIGHT, true);
                    boolean xfan = prefs.getBoolean(PCMonitorBridge.KEY_AC_TIMER_XFAN, false);

                    prefs.edit().putLong(PCMonitorBridge.KEY_AC_TIMER_TRIGGER, 0L).commit();

                    ConsumerIrManager ir = (ConsumerIrManager) appCtx.getSystemService(Context.CONSUMER_IR_SERVICE);
                    if (ir != null && ir.hasIrEmitter()) {
                        int[] pattern = PCMonitorBridge.buildKelvinator128Pattern(
                                powerOn, mode, temp, fan, swing, turbo, false, light, xfan);
                        for (int i = 0; i < 3; i++) {
                            ir.transmit(38000, pattern);
                            if (i < 2) {
                                try {
                                    Thread.sleep(700L);
                                } catch (InterruptedException ie) {
                                    break;
                                }
                            }
                        }
                    }
                } catch (Exception ignored) {
                } finally {
                    if (wl != null && wl.isHeld()) {
                        try { wl.release(); } catch (Exception ignored) {}
                    }
                    try { pending.finish(); } catch (Exception ignored) {}
                }
            }
        }, "ac_timer_ir").start();
    }
}
