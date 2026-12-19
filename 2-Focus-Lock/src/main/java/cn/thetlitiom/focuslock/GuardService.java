package cn.thetlitiom.focuslock;

import android.accessibilityservice.AccessibilityService;
import android.accessibilityservice.AccessibilityServiceInfo;
import android.app.KeyguardManager;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.SharedPreferences;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.os.PowerManager;
import android.os.SystemClock;
import android.view.accessibility.AccessibilityEvent;
import android.view.accessibility.AccessibilityNodeInfo;
import android.widget.Toast;

import java.util.HashMap;
import java.util.HashSet;
import java.util.Locale;
import java.util.Map;
import java.util.Set;

public final class GuardService extends AccessibilityService {
    static final String PREFS = "rules", PAUSED = "paused";
    private final Handler main = new Handler(Looper.getMainLooper());
    private final SharedPreferences.OnSharedPreferenceChangeListener changes = (prefs, key) -> configure();
    private final BroadcastReceiver packages = new BroadcastReceiver() {
        @Override public void onReceive(Context c, Intent event) { configure(); }
    };
    private SharedPreferences prefs;
    private SharedPreferences recoveryFlags;
    private final Map<String, ChromeRecovery> recoveries = new HashMap<>();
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
        recoveryFlags = getSharedPreferences("chrome_recovery", MODE_PRIVATE);
        // v1.1 could already have left Chrome trapped before this update was installed.
        if (!recoveryFlags.contains("initialized")) {
            try {
                PackageInfo app = getPackageManager().getPackageInfo(getPackageName(), 0);
                SharedPreferences.Editor flags = recoveryFlags.edit().putBoolean("initialized", true);
                if (app.lastUpdateTime > app.firstInstallTime) {
                    for (String id : Rules.PIXIV.packages) flags.putBoolean(id, true);
                }
                flags.apply();
            } catch (PackageManager.NameNotFoundException ignored) { }
        }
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

    private Rules activeRule(String id) {
        Rules rule = Rules.route(id, browsers, enabled(Rules.BROWSER), enabled(Rules.PIXIV));
        return enabled(rule) ? rule : null;
    }

    private void configure() {
        browsers = BrowserFinder.find(getPackageManager());
        Set<String> ids = new HashSet<>();
        for (Rules rule : Rules.values()) {
            if (enabled(rule)) ids.addAll(rule.packages);
        }
        if (enabled(Rules.BROWSER) || enabled(Rules.PIXIV)) {
            ids.addAll(Rules.BROWSER.packages);
            ids.addAll(browsers);
        }
        // An empty filter would subscribe to every package.
        if (ids.isEmpty()) ids.add(getPackageName());
        AccessibilityServiceInfo info = getServiceInfo();
        if (info == null) return;
        info.packageNames = ids.toArray(new String[0]);
        int addressEvents = AccessibilityEvent.TYPE_VIEW_FOCUSED | AccessibilityEvent.TYPE_VIEW_TEXT_CHANGED;
        if (enabled(Rules.PIXIV)) info.eventTypes |= addressEvents;
        else info.eventTypes &= ~addressEvents;
        setServiceInfo(info);
    }

    @Override public void onAccessibilityEvent(AccessibilityEvent event) {
        if (busy || browsers == null || event.getPackageName() == null) return;
        String id = event.getPackageName().toString();
        Rules rule = activeRule(id);
        if (rule == null) return;
        int type = event.getEventType();
        if (rule == Rules.PIXIV) {
            schedule(id);
            return;
        }
        if (type == AccessibilityEvent.TYPE_VIEW_FOCUSED || type == AccessibilityEvent.TYPE_VIEW_TEXT_CHANGED) return;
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

    private ChromeRecovery.Action chromeAction(String id, ChromeRecovery.Page page) {
        ChromeRecovery state = recoveries.get(id);
        if (state == null) {
            state = new ChromeRecovery(recoveryFlags.getBoolean(id, false));
            recoveries.put(id, state);
        }
        boolean before = state.pending();
        ChromeRecovery.Action action = state.observe(page, SystemClock.elapsedRealtime());
        if (state.pending() != before) recoveryFlags.edit().putBoolean(id, state.pending()).apply();
        return action;
    }

    private void inspect(String id, boolean clicked, boolean retry) {
        Rules rule = activeRule(id);
        if (busy || rule == null || !unlocked()) return;
        AccessibilityNodeInfo root = getRootInActiveWindow();
        boolean switched = false;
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
            if (rule == Rules.PIXIV) {
                ChromeRecovery.Page page = PixivPage.read(root, id);
                if (Rules.isChrome(id)) {
                    ChromeRecovery.Action action = chromeAction(id, page);
                    if (action == ChromeRecovery.Action.NONE) return;
                    switched = PixivPage.openTabs(root, id);
                    if (action == ChromeRecovery.Action.RECOVER) {
                        Toast.makeText(this, "请切换或关闭 Pixiv 标签，最多保留 15 秒操作时间",
                                Toast.LENGTH_LONG).show();
                        // Recheck even if the restored page emits no further events.
                        main.postDelayed(() -> inspect(id, false, false), ChromeRecovery.GRACE_MS);
                        return;
                    }
                } else if (page != ChromeRecovery.Page.PIXIV) return;
            }
        } finally {
            if (root != null) root.recycle();
        }
        busy = true;
        main.removeCallbacks(check);
        pending = null;
        // Leave a matched page before going home so it is less likely to reopen immediately.
        if (!switched && rule.leavePageFirst()) performGlobalAction(GLOBAL_ACTION_BACK);
        main.postDelayed(() -> {
            if (!enabled(rule) || !unlocked()) { busy = false; return; }
            performGlobalAction(GLOBAL_ACTION_HOME);
            main.postDelayed(() -> {
                if (enabled(rule) && unlocked()) performGlobalAction(GLOBAL_ACTION_LOCK_SCREEN);
                busy = false;
            }, 260);
        }, switched ? 400 : rule.leavePageFirst() ? 160 : 0);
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
