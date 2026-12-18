package cn.thetlitiom.focuslock;

import java.util.Arrays;
import java.util.HashSet;
import java.util.Set;

public final class RulesTest {
    private static int checked;

    private static void check(boolean ok, String description) {
        if (!ok) throw new AssertionError(description);
        checked++;
    }

    public static void main(String[] args) {
        Set<String> browsers = new HashSet<>(Arrays.asList("a.new.browser",
                "com.tencent.mobileqq", "tv.danmaku.bili", "com.dragon.read"));
        for (String id : new String[]{"com.android.chrome", "com.chrome.beta",
                "com.chrome.dev", "com.chrome.canary"}) {
            browsers.add(id);
            check(Rules.identify(id, browsers) == null, "Allow " + id);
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
