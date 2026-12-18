package cn.thetlitiom.focuslock;

import java.util.Arrays;
import java.util.HashSet;
import java.util.Set;

enum Rules {
    BILI("哔哩哔哩", "打开应用时拦截",
            "tv.danmaku.bili", "com.bilibili.app.in", "com.bilibili.app.blue",
            "tv.danmaku.bilibilihd", "com.bstar.intl"),
    BROWSER("浏览器", "允许使用 Chrome",
            "com.android.browser", "com.sec.android.app.sbrowser", "com.sec.android.app.sbrowser.beta",
            "com.huawei.browser", "com.hihonor.browser", "com.heytap.browser", "com.coloros.browser",
            "com.vivo.browser", "com.mi.globalbrowser", "com.meizu.flyme.browser",
            "com.tencent.mtt", "com.UCMobile", "com.uc.browser", "com.quark.browser",
            "com.microsoft.emmx", "org.mozilla.firefox", "org.mozilla.fenix", "org.mozilla.focus",
            "com.brave.browser", "com.opera.browser", "com.opera.mini.native", "com.vivaldi.browser",
            "mark.via", "mark.via.gp", "com.lemurbrowser.exts", "com.kiwibrowser.browser"),
    NOVEL("番茄免费小说", "打开应用时拦截", "com.dragon.read"),
    QQ("QQ · 空友爱看", "仅拦截空间里的该页面", "com.tencent.mobileqq");

    final String title, detail;
    final Set<String> packages;

    Rules(String title, String detail, String... ids) {
        this.title = title;
        this.detail = detail;
        packages = new HashSet<>(Arrays.asList(ids));
    }

    static boolean isChrome(String id) {
        return "com.android.chrome".equals(id) || "com.chrome.beta".equals(id)
                || "com.chrome.dev".equals(id) || "com.chrome.canary".equals(id);
    }

    static Rules identify(String id, Set<String> discovered) {
        if (id == null || isChrome(id)) return null;
        // An app-specific rule takes precedence over any generic link handler.
        if (QQ.packages.contains(id)) return QQ;
        if (BILI.packages.contains(id)) return BILI;
        if (NOVEL.packages.contains(id)) return NOVEL;
        return BROWSER.packages.contains(id) || discovered.contains(id) ? BROWSER : null;
    }

    static boolean targetLabel(CharSequence value) {
        if (value == null || value.length() > 32) return false;
        String s = value.toString().replaceAll("[\\s\\u3000\\u200B]", "");
        return s.equals("空友爱看") || s.equals("空友愛看")
                || s.equals("空友爱看，已选中") || s.equals("已选中，空友爱看");
    }

    static boolean qqMatch(boolean selected, boolean clicked, boolean heading,
                           boolean nearTop, boolean clickable, boolean space, boolean hasSiblingTab) {
        // An inactive tab can be visible while reading the ordinary friends feed.
        if (selected) return true;
        if (clicked) return space || (nearTop && hasSiblingTab);
        return nearTop && !hasSiblingTab && (heading || (space && !clickable));
    }
}
