package cn.thetlitiom.focuslock;

import android.accessibilityservice.AccessibilityServiceInfo;
import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.os.Bundle;
import android.provider.Settings;
import android.view.Gravity;
import android.view.View;
import android.view.accessibility.AccessibilityManager;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.Switch;
import android.widget.TextView;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

public final class MainActivity extends Activity {
    private static final int FULL = -1, AUTO = -2;
    private static final int INK = 0xff142f2d, MUTED = 0xff607570, TEAL = 0xff087b68;
    private SharedPreferences prefs;
    private TextView status, action, count, summary;
    private LinearLayout page;
    private final AccessibilityManager.AccessibilityStateChangeListener stateListener = on -> update();

    @Override protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        prefs = getSharedPreferences(GuardService.PREFS, MODE_PRIVATE);
        ScrollView scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        page = column();
        page.setPadding(dp(20), dp(12), dp(20), dp(20));
        scroll.addView(page, FULL, AUTO);
        scroll.setOnApplyWindowInsetsListener((v, insets) -> {
            v.setPadding(insets.getSystemWindowInsetLeft(), insets.getSystemWindowInsetTop(),
                    insets.getSystemWindowInsetRight(), insets.getSystemWindowInsetBottom());
            return insets;
        });
        setContentView(scroll);
        LinearLayout header = row();
        header.addView(label("专注锁", 27, INK, true), stretch());
        ImageView help = image(R.drawable.help, 12);
        help.setContentDescription("使用说明与无障碍设置");
        help.setBackground(ripple(Color.TRANSPARENT, 24));
        help.setOnClickListener(v -> help());
        header.addView(help, dp(48), dp(48));
        add(header, 0);
        add(hero(), 14);

        LinearLayout section = row();
        section.addView(label("拦截规则", 19, INK, true), stretch());
        count = label("", 13, MUTED, false);
        section.addView(count);
        add(section, 26);
        LinearLayout card = column();
        card.setBackground(round(Color.WHITE, 22));
        card.setClipToOutline(true);
        int[] icons = {R.drawable.video, R.drawable.globe, R.drawable.book, R.drawable.chat, R.drawable.art};
        int[] colors = {0xffffedf4, 0xffeaf2ff, 0xfffff0e6, 0xfff1edff, 0xffe3f6fb};
        for (Rules rule : Rules.values()) {
            int i = rule.ordinal();
            if (i > 0) {
                View line = new View(this);
                line.setBackgroundColor(0xffeef2f1);
                LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(FULL, dp(1));
                lp.setMargins(dp(72), 0, dp(16), 0);
                card.addView(line, lp);
            }
            card.addView(ruleRow(rule, icons[i], colors[i]), FULL, AUTO);
        }
        add(card, 12);

        TextView browsers = label("查看已识别的浏览器   ›", 14, TEAL, true);
        browsers.setGravity(Gravity.CENTER);
        browsers.setMinHeight(dp(48));
        browsers.setBackground(ripple(Color.TRANSPARENT, 16));
        browsers.setOnClickListener(v -> browsers());
        add(browsers, 6);

        LinearLayout privacy = row();
        privacy.setGravity(Gravity.CENTER);
        privacy.addView(image(R.drawable.shield, 0), dp(16), dp(16));
        privacy.addView(label("  本机识别，不保存页面内容", 12, MUTED, false));
        add(privacy, 8);
    }

    private View hero() {
        FrameLayout panel = new FrameLayout(this);
        panel.setBackground(round(0xff103839, 24));
        panel.setClipToOutline(true);
        ImageView night = image(R.drawable.night, 0);
        night.setScaleType(ImageView.ScaleType.FIT_XY);
        int width = Math.min(190, (int)(getResources().getConfiguration().screenWidthDp * 0.46));
        panel.addView(night, new FrameLayout.LayoutParams(dp(width), dp(180), Gravity.END | Gravity.BOTTOM));
        LinearLayout text = column();
        text.setPadding(dp(22), dp(23), dp(16), dp(22));
        status = label("", 24, Color.WHITE, true);
        text.addView(status);
        summary = label("", 14, 0xffc5ded9, false);
        summary.setPadding(0, dp(5), 0, dp(25));
        text.addView(summary);
        action = label("", 15, 0xff113e36, true);
        action.setGravity(Gravity.CENTER);
        action.setPadding(dp(20), dp(10), dp(20), dp(10));
        action.setMinHeight(dp(48));
        action.setBackground(ripple(0xffa3f1cd, 24));
        action.setOnClickListener(v -> {
            if (!connected()) { help(); return; }
            if (activeCount() == 0) {
                new AlertDialog.Builder(this).setTitle("选择拦截规则")
                        .setMessage("打开下方任意一条规则即可启用拦截。")
                        .setPositiveButton("知道了", null).show();
                return;
            }
            prefs.edit().putBoolean(GuardService.PAUSED, !paused()).apply();
            update();
        });
        text.addView(action, AUTO, AUTO);
        panel.addView(text, FULL, AUTO);
        return panel;
    }

    private View ruleRow(Rules rule, int icon, int color) {
        LinearLayout line = row();
        line.setMinimumHeight(dp(80));
        line.setPadding(dp(16), dp(13), dp(12), dp(13));
        line.setBackground(ripple(Color.TRANSPARENT, 0));
        ImageView badge = image(icon, 10);
        badge.setBackground(round(color, 14));
        line.addView(badge, dp(44), dp(44));
        LinearLayout copy = column();
        copy.setPadding(dp(12), 0, dp(4), 0);
        copy.addView(label(rule.title, 16, INK, true));
        TextView detail = label(rule.detail, 13, MUTED, false);
        detail.setPadding(0, dp(3), 0, 0);
        copy.addView(detail);
        line.addView(copy, stretch());
        Switch toggle = new Switch(this);
        toggle.setContentDescription(rule.title);
        toggle.setChecked(prefs.getBoolean(rule.name(), true));
        toggle.setOnCheckedChangeListener((button, checked) -> {
            prefs.edit().putBoolean(rule.name(), checked).apply();
            update();
        });
        line.addView(toggle);
        line.setOnClickListener(v -> toggle.toggle());
        return line;
    }

    private boolean connected() {
        AccessibilityManager am = getSystemService(AccessibilityManager.class);
        for (AccessibilityServiceInfo info : am.getEnabledAccessibilityServiceList(
                AccessibilityServiceInfo.FEEDBACK_ALL_MASK)) {
            if (getPackageName().equals(info.getResolveInfo().serviceInfo.packageName)) return true;
        }
        return false;
    }

    private boolean paused() { return prefs.getBoolean(GuardService.PAUSED, false); }

    private int activeCount() {
        int n = 0;
        for (Rules rule : Rules.values()) if (prefs.getBoolean(rule.name(), true)) n++;
        return n;
    }

    private void update() {
        int n = activeCount();
        boolean on = connected();
        count.setText("已选 " + n + " / " + Rules.values().length);
        status.setText(!on ? "尚未开启" : n == 0 ? "未选择规则" : paused() ? "已暂停" : "专注守护中");
        summary.setText(n == 0 ? "请先选择拦截规则" : "触发后返回桌面并锁屏");
        action.setText(!on ? "开启无障碍服务" : n == 0 ? "如何开启" : paused() ? "恢复拦截" : "暂停拦截");
    }

    @Override protected void onResume() {
        super.onResume();
        getSystemService(AccessibilityManager.class).addAccessibilityStateChangeListener(stateListener);
        update();
    }

    @Override protected void onPause() {
        getSystemService(AccessibilityManager.class).removeAccessibilityStateChangeListener(stateListener);
        super.onPause();
    }

    private void help() {
        new AlertDialog.Builder(this).setTitle("使用专注锁")
                .setMessage("在系统无障碍设置中找到“专注锁”，开启服务并确认授权。部分手机会将它列在“已下载的应用”中。\n\n"
                        + "服务根据开关核对前台应用、QQ 的“空友爱看”和浏览器地址栏。Pixiv 网页规则也适用于 Chrome，仅匹配 pixiv.net 和子域名。\n\n"
                        + "Chrome 命中后先尝试打开标签页列表，其他网页和 QQ 页面先尝试返回，再回到桌面并锁屏。若 Chrome 恢复了被拦截的网页，会留出最多 15 秒让你切换或关闭标签。\n\n"
                        + "识别在本机完成，不联网，不保存网址或页面内容。可在首页暂停，或在系统设置中关闭服务。")
                .setNegativeButton("关闭", null)
                .setPositiveButton("前往设置", (dialog, which) -> {
                    try { startActivity(new Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)); }
                    catch (ActivityNotFoundException ex) { startActivity(new Intent(Settings.ACTION_SETTINGS)); }
                }).show();
    }

    private void browsers() {
        PackageManager pm = getPackageManager();
        List<String> names = new ArrayList<>();
        for (String id : BrowserFinder.find(pm)) {
            try { names.add(pm.getApplicationLabel(pm.getApplicationInfo(id, 0)) + "  ·  " + id); }
            catch (PackageManager.NameNotFoundException e) { names.add(id); }
        }
        Collections.sort(names);
        String list = names.isEmpty() ? "暂未发现其他浏览器" : String.join("\n\n", names);
        new AlertDialog.Builder(this).setTitle("系统识别的非 Chrome 浏览器")
                .setMessage(list + "\n\n另按常见浏览器包名补充拦截。Chrome 正式版、Beta、Dev 和 Canary 只受 Pixiv 网页规则限制。")
                .setPositiveButton("知道了", null).show();
    }

    private int dp(int n) { return Math.round(n * getResources().getDisplayMetrics().density); }

    private LinearLayout column() {
        LinearLayout group = new LinearLayout(this);
        group.setOrientation(LinearLayout.VERTICAL);
        return group;
    }

    private LinearLayout row() {
        LinearLayout group = new LinearLayout(this);
        group.setGravity(Gravity.CENTER_VERTICAL);
        return group;
    }

    private void add(View v, int margin) {
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(FULL, AUTO);
        params.topMargin = dp(margin);
        page.addView(v, params);
    }

    private LinearLayout.LayoutParams stretch() { return new LinearLayout.LayoutParams(0, AUTO, 1); }

    private TextView label(String s, int size, int color, boolean bold) {
        TextView v = new TextView(this);
        v.setText(s);
        v.setTextSize(size);
        v.setTextColor(color);
        if (bold) v.setTypeface(Typeface.DEFAULT_BOLD);
        return v;
    }

    private ImageView image(int res, int inset) {
        ImageView v = new ImageView(this);
        v.setImageResource(res);
        int padding = dp(inset);
        v.setPadding(padding, padding, padding, padding);
        return v;
    }

    private GradientDrawable round(int color, int radius) {
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(color);
        bg.setCornerRadius(dp(radius));
        return bg;
    }

    private RippleDrawable ripple(int color, int radius) {
        return new RippleDrawable(ColorStateList.valueOf(0x24007564), round(color, radius),
                round(Color.WHITE, radius));
    }
}
