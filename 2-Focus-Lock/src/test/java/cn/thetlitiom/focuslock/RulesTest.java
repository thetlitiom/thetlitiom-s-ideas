package cn.thetlitiom.focuslock;

import java.util.Arrays;
import java.util.HashSet;
import java.util.Set;
import cn.thetlitiom.focuslock.ChromeRecovery.Action;
import cn.thetlitiom.focuslock.ChromeRecovery.Page;

public final class RulesTest {
    private static int checked;

    private static void check(boolean ok, String description) {
        if (!ok) throw new AssertionError(description);
        checked++;
    }

    public static void main(String[] args) {
        ChromeRecovery session = new ChromeRecovery(false);
        check(session.observe(Page.PIXIV, 0) == Action.BLOCK, "Normal first visit locks");
        check(session.pending(), "Remember next restore without saving URL");
        // Simulate service restart after a lock or upgrading from v1.1.
        session = new ChromeRecovery(session.pending());
        check(session.observe(Page.UNKNOWN, 500) == Action.NONE && session.pending(), "Loading is not navigation");
        check(session.observe(Page.PIXIV, 1000) == Action.RECOVER, "Restore gets one escape");
        check(!session.pending(), "No repeated grace on restart");
        check(session.observe(Page.PIXIV, 2000) == Action.NONE, "Events do not relock");
        check(session.observe(Page.PIXIV, 15999) == Action.NONE, "No early expiry");
        check(session.observe(Page.PIXIV, 16000) == Action.BLOCK, "Static page rechecked after deadline");
        check(session.observe(Page.PIXIV, 20000) == Action.RECOVER, "Another lock permits recovery");
        check(session.observe(Page.OTHER, 21000) == Action.NONE, "Other site allowed");
        check(session.observe(Page.PIXIV, 21500) == Action.BLOCK, "New visit after safe page locks");
        check(session.observe(Page.OVERVIEW, 22000) == Action.NONE && !session.pending(), "Tab list clears marker");
        check(session.observe(Page.PIXIV, 22500) == Action.BLOCK, "Explicit tab selection locks");
        ChromeRecovery upgrade = new ChromeRecovery(true);
        check(upgrade.observe(Page.OTHER, 0) == Action.NONE && !upgrade.pending(), "Normal Chrome after update");
        check(upgrade.observe(Page.PIXIV, 100) == Action.BLOCK, "Fresh Pixiv visit after update");
        Set<String> browsers = new HashSet<>(Arrays.asList("a.new.browser",
                "com.tencent.mobileqq", "tv.danmaku.bili", "com.dragon.read"));
        for (String id : new String[]{"com.android.chrome", "com.chrome.beta",
                "com.chrome.dev", "com.chrome.canary"}) {
            browsers.add(id);
            check(Rules.identify(id, browsers) == null, "Allow " + id);
            check(Rules.route(id, browsers, true, true) == Rules.PIXIV, "Chrome page only");
            check(Rules.route(id, browsers, true, false) == null, "Chrome with Pixiv disabled");
            check(Rules.route(id, browsers, false, true) == Rules.PIXIV, "Pixiv alone on Chrome");
        }
        for (String id : new String[]{"a.new.browser", "org.mozilla.firefox"}) {
            check(Rules.route(id, browsers, true, true) == Rules.BROWSER, "Whole app takes priority");
            check(Rules.route(id, browsers, false, true) == Rules.PIXIV, "Independent website rule");
            check(Rules.route(id, browsers, false, false) == null, "Both disabled");
        }
        check(Rules.route("com.tencent.mobileqq", browsers, false, true) == Rules.QQ, "QQ independent");
        check(Rules.route("jp.pxv.android", browsers, false, true) == null, "Do not target the app");
        check(Rules.QQ.leavePageFirst() && Rules.PIXIV.leavePageFirst(), "Back before Home and Lock");
        check(!Rules.BROWSER.leavePageFirst(), "Whole app uses Home and Lock");
        for (String url : new String[]{"pixiv.net", "www.pixiv.net/", "https://pixiv.net",
                "https://www.pixiv.net/en/artworks/123", "m.pixiv.net/novel/show.php?id=42",
                "https://accounts.pixiv.net/login", "https://www.pixiv.net:443/#home",
                "PIXIV.NET?lang=zh", "\u200ehttp://pixiv.net./", "www.pixiv.net#test",
                "pixiv.net/中文 路径", "pixiv.net/" + new String(new char[2000])}) {
            check(Rules.pixivAddress(url), "Expected Pixiv page: " + url);
        }
        for (String url : new String[]{null, "", "pixiv", "Pixiv 网页", "pixiv.net 教程",
                "https://www.google.com/search?q=pixiv.net", "example.org/pixiv.net",
                "https://example.org/#https://pixiv.net", "https://pixiv.net.example.org",
                "https://pixiv.net@example.com/", "https://pixiv.net:443@evil.test",
                "https://notpixiv.net", "https://evilpixiv.net/", "www.pixiv.net.cn",
                "https://www.pixivision.net/", "https://i.pximg.net/", "file:///pixiv.net",
                "chrome://pixiv.net", "https://pixiv.net%2eevil.org", "https://pixiv.net:abc",
                "https://pixiv.net\\@evil.org", "去看 www.pixiv.net"}) {
            check(!Rules.pixivAddress(url), "Unexpected Pixiv match: " + url);
        }
        check(Rules.identify("a.new.browser", browsers) == Rules.BROWSER, "New browser");
        check(Rules.identify("com.tencent.mtt", browsers) == Rules.BROWSER, "QQ Browser");
        check(Rules.identify("com.huawei.browser", browsers) == Rules.BROWSER, "OEM browser");
        check(Rules.identify("tv.danmaku.bili", browsers) == Rules.BILI, "Bilibili");
        check(Rules.identify("com.dragon.read", browsers) == Rules.NOVEL, "Tomato");
        check(Rules.identify("com.tencent.mobileqq", browsers) == Rules.QQ, "QQ precedence");
        check(Rules.identify("com.tencent.mm", browsers) == null, "Ordinary app");
        check(Rules.identify(null, browsers) == null, "Missing package");
        check(Rules.targetLabel("空友爱看"), "Exact label");
        check(Rules.targetLabel(" 空友 爱看 "), "Whitespace");
        check(Rules.targetLabel("空友爱看，已选中"), "Selected description");
        check(!Rules.targetLabel("如何关闭空友爱看"), "Chat sentence");
        check(!Rules.targetLabel("「空友爱看」支持个性化推荐"), "Settings");
        check(!Rules.targetLabel(null), "Missing label");
        check(!Rules.qqMatch(false,false,false,true,false,false,false), "Exact text in chat");
        check(!Rules.qqMatch(false,false,false,true,true,true,true), "Inactive tab");
        check(!Rules.qqMatch(false,false,false,false,false,true,false), "Recommendation in feed");
        check(Rules.qqMatch(false,true,false,true,true,true,true), "Clicked tab");
        check(Rules.qqMatch(true,false,false,true,true,true,true), "Selected tab");
        check(Rules.qqMatch(false,false,true,true,false,false,false), "Heading");
        check(Rules.qqMatch(false,false,false,true,false,true,false), "Qzone title");
        System.out.println(checked + " rule checks passed.");
    }
}
