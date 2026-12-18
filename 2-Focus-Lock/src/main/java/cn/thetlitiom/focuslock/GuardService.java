package cn.thetlitiom.focuslock;

import android.accessibilityservice.AccessibilityService;
import android.accessibilityservice.AccessibilityServiceInfo;
import android.app.KeyguardManager;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.SharedPreferences;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.os.PowerManager;
import android.view.accessibility.AccessibilityEvent;
import android.view.accessibility.AccessibilityNodeInfo;

import java.util.HashSet;
import java.util.Locale;
import java.util.Set;

public final class GuardService extends AccessibilityService {
    static final String PREFS = "rules", PAUSED = "paused";
    private final Handler main = new Handler(Looper.getMainLooper());
    private final SharedPreferences.OnSharedPreferenceChangeListener changes = (prefs, key) -> configure();
    private final BroadcastReceiver packages = new BroadcastReceiver() {
        @Override public void onReceive(Context c, Intent event) { configure(); }
    };
    private SharedPreferences prefs;
    private Set<String> browsers;
    private boolean busy, registered;
    private String pending;
    private int spaceWindow = -1;
    private final Runnable check = () -> {
        String id = pending;
        pending = null;
        inspect(id, false, false);
    };

    @Override protected void onServiceConnected() {
        prefs = getSharedPreferences(PREFS, MODE_PRIVATE);
        prefs.registerOnSharedPreferenceChangeListener(changes);
        if (!registered) {
            IntentFilter filter = new IntentFilter(Intent.ACTION_PACKAGE_ADDED);
            filter.addAction(Intent.ACTION_PACKAGE_REMOVED);
            filter.addAction(Intent.ACTION_PACKAGE_CHANGED);
            filter.addDataScheme("package");
            if (Build.VERSION.SDK_INT >= 33) registerReceiver(packages, filter, RECEIVER_NOT_EXPORTED);
            else registerReceiver(packages, filter);
            registered = true;
        }
        configure();
    }

    private boolean enabled(Rules rule) {
        return rule != null && !prefs.getBoolean(PAUSED, false) && prefs.getBoolean(rule.name(), true);
    }

    private void configure() {
        browsers = BrowserFinder.find(getPackageManager());
        Set<String> ids = new HashSet<>();
        for (Rules rule : Rules.values()) {
            if (enabled(rule)) ids.addAll(rule.packages);
        }
        if (enabled(Rules.BROWSER)) ids.addAll(browsers);
        // An empty filter would subscribe to every package.
        if (ids.isEmpty()) ids.add(getPackageName());
        AccessibilityServiceInfo info = getServiceInfo();
        if (info == null) return;
        info.packageNames = ids.toArray(new String[0]);
        setServiceInfo(info);
    }

    @Override public void onAccessibilityEvent(AccessibilityEvent event) {
        if (busy || browsers == null || event.getPackageName() == null) return;
        String id = event.getPackageName().toString();
        Rules rule = Rules.identify(id, browsers);
        if (!enabled(rule)) return;
        int type = event.getEventType();
        if (rule == Rules.QQ && type == AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED) {
            String cls = String.valueOf(event.getClassName()).toLowerCase(Locale.ROOT);
            if (cls.contains("qzone") || cls.contains("qqspace")) spaceWindow = event.getWindowId();
            else if (cls.endsWith("activity")) spaceWindow = -1;
        }
        if (rule == Rules.QQ && type == AccessibilityEvent.TYPE_VIEW_CLICKED
                && QqPage.clickedLabel(event.getSource())) {
            inspect(id, true, true);
        } else if (type == AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED
                || type == AccessibilityEvent.TYPE_VIEW_SELECTED) {
            inspect(id, false, true);
        } else {
            schedule(id);
        }
    }

    private void schedule(String id) {
        // Keep the first deadline even when a feed updates continuously.
        if (pending == null) main.postDelayed(check, 130);
        pending = id;
    }

    private boolean unlocked() {
        return getSystemService(PowerManager.class).isInteractive()
                && !getSystemService(KeyguardManager.class).isKeyguardLocked();
    }

    private void inspect(String id, boolean clicked, boolean retry) {
        Rules rule = Rules.identify(id, browsers);
        if (busy || !enabled(rule) || !unlocked()) return;
        AccessibilityNodeInfo root = getRootInActiveWindow();
        try {
            // Ignore delayed events from background windows and notifications.
            if (root == null || !id.contentEquals(String.valueOf(root.getPackageName()))) {
                if (retry) schedule(id);
                return;
            }
            if (rule == Rules.QQ && !QqPage.matches(root, root.getWindowId() == spaceWindow, clicked)) {
                if (retry) schedule(id);
                return;
            }
        } finally {
            if (root != null) root.recycle();
        }
        busy = true;
        main.removeCallbacks(check);
        pending = null;
        // Leave the QQ feed first so reopening QQ can return to the previous page.
        if (rule == Rules.QQ) performGlobalAction(GLOBAL_ACTION_BACK);
        main.postDelayed(() -> {
            if (!enabled(rule) || !unlocked()) { busy = false; return; }
            performGlobalAction(GLOBAL_ACTION_HOME);
            main.postDelayed(() -> {
                if (enabled(rule) && unlocked()) performGlobalAction(GLOBAL_ACTION_LOCK_SCREEN);
                busy = false;
            }, 260);
        }, rule == Rules.QQ ? 160 : 0);
    }

    @Override public void onInterrupt() { cancel(); }

    private void cancel() {
        main.removeCallbacksAndMessages(null);
        pending = null;
        busy = false;
    }

    @Override public void onDestroy() {
        cancel();
        if (registered) unregisterReceiver(packages);
        if (prefs != null) prefs.unregisterOnSharedPreferenceChangeListener(changes);
        super.onDestroy();
    }
}
