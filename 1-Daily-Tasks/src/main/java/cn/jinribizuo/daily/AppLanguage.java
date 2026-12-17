package cn.jinribizuo.daily;

import android.content.Context;
import android.content.res.Configuration;

import java.util.Locale;

/** Use the same saved language in the activity and in background alarm broadcasts. */
final class AppLanguage {
    private static final String KEY = "language";

    private AppLanguage() {}

    static Context localized(Context base) {
        String code = Reminder.prefs(base).getString(KEY, "en");
        Configuration config = new Configuration();
        config.setLocale("zh".equals(code) ? Locale.SIMPLIFIED_CHINESE : Locale.ENGLISH);
        return base.createConfigurationContext(config);
    }

    static Locale current(Context context) {
        return context.getResources().getConfiguration().getLocales().get(0);
    }

    static void select(Context context, Locale locale) {
        Reminder.prefs(context).edit().putString(KEY, locale.getLanguage()).apply();
    }
}
