package cn.thetlitiom.focuslock;

import android.view.accessibility.AccessibilityNodeInfo;
import java.util.List;
import cn.thetlitiom.focuslock.ChromeRecovery.Page;

final class PixivPage {
    // Do not search page text, links, suggestions or tab titles for a domain.
    private static final String[] CHROME = {"url_bar", "custom_tabs_url_bar"};
    private static final String[] OTHER = {"url_bar", "mozac_browser_toolbar_url_view",
            "browser_toolbar_url_view", "address_bar", "location_bar_edit_text", "url_field"};

    static Page read(AccessibilityNodeInfo root, String browser) {
        for (String field : Rules.isChrome(browser) ? CHROME : OTHER) {
            String resource = browser + ":id/" + field;
            List<AccessibilityNodeInfo> nodes = root.findAccessibilityNodeInfosByViewId(resource);
            try {
                for (AccessibilityNodeInfo node : nodes) {
                    if (!node.isVisibleToUser() || !resource.equals(node.getViewIdResourceName())
                            || !browser.contentEquals(String.valueOf(node.getPackageName()))) continue;
                    // A focused omnibox may contain an unsubmitted query or typed address.
                    if (node.isFocused() || node.isPassword() || node.isShowingHintText()) return Page.UNKNOWN;
                    CharSequence text = node.getText();
                    if (text == null || text.length() == 0) return Page.UNKNOWN;
                    return Rules.pixivAddress(text) ? Page.PIXIV : Page.OTHER;
                }
            } finally {
                for (AccessibilityNodeInfo node : nodes) node.recycle();
            }
        }
        // An explicit overview is different from an address bar hidden during loading.
        if (Rules.isChrome(browser)) {
            String resource = browser + ":id/tab_list_recycler_view";
            List<AccessibilityNodeInfo> nodes = root.findAccessibilityNodeInfosByViewId(resource);
            try {
                for (AccessibilityNodeInfo node : nodes) {
                    if (node.isVisibleToUser() && resource.equals(node.getViewIdResourceName())
                            && browser.contentEquals(String.valueOf(node.getPackageName()))) return Page.OVERVIEW;
                }
            } finally {
                for (AccessibilityNodeInfo node : nodes) node.recycle();
            }
        }
        return Page.UNKNOWN;
    }

    static boolean openTabs(AccessibilityNodeInfo root, String browser) {
        if (!Rules.isChrome(browser)) return false;
        String resource = browser + ":id/tab_switcher_button";
        List<AccessibilityNodeInfo> nodes = root.findAccessibilityNodeInfosByViewId(resource);
        try {
            for (AccessibilityNodeInfo node : nodes) {
                if (node.isVisibleToUser() && node.isEnabled() && node.isClickable()
                        && resource.equals(node.getViewIdResourceName())
                        && browser.contentEquals(String.valueOf(node.getPackageName()))) {
                    return node.performAction(AccessibilityNodeInfo.ACTION_CLICK);
                }
            }
            return false;
        } finally {
            for (AccessibilityNodeInfo node : nodes) node.recycle();
        }
    }
}
