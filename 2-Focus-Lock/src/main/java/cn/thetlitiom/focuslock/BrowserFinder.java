package cn.thetlitiom.focuslock;

import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;
import android.net.Uri;
import java.util.HashSet;
import java.util.Set;

final class BrowserFinder {
    static Set<String> find(PackageManager pm) {
        Set<String> result = new HashSet<>();
        Intent main = new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_APP_BROWSER);
        for (ResolveInfo info : pm.queryIntentActivities(main, 0)) {
            result.add(info.activityInfo.packageName);
        }
        for (String scheme : new String[]{"https", "http"}) {
            Intent web = new Intent(Intent.ACTION_VIEW, Uri.parse(scheme + "://focuslock.invalid/"))
                    .addCategory(Intent.CATEGORY_BROWSABLE);
            // Ask for all browsers even when Android has a default for web links.
            int flags = PackageManager.MATCH_ALL | PackageManager.MATCH_DEFAULT_ONLY
                    | PackageManager.GET_RESOLVED_FILTER;
            for (ResolveInfo info : pm.queryIntentActivities(web, flags)) {
                // Domain-specific deep links and the system resolver are not browsers.
                if (info.filter != null && info.filter.countDataAuthorities() == 0
                        && !"android".equals(info.activityInfo.packageName)) {
                    result.add(info.activityInfo.packageName);
                }
            }
        }
        result.removeIf(id -> Rules.identify(id, result) != Rules.BROWSER);
        return result;
    }
}
