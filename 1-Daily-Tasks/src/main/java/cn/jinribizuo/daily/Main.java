package cn.jinribizuo.daily;

import android.app.*;
import android.content.*;
import android.content.res.ColorStateList;
import android.graphics.*;
import android.graphics.drawable.*;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import android.text.*;
import android.view.*;
import android.widget.*;

import cn.jinribizuo.daily.Plan.Task;

import java.time.*;
import java.time.format.DateTimeFormatter;
import java.util.*;

public class Main extends Activity {
    static final int F = -1,
            W = -2,
            INK = 0xff201e40,
            MUTED = 0xff676781,
            PURPLE = 0xff5146d8,
            SOFT = 0xffeeedff,
            WHITE = Color.WHITE,
            BG = 0xfff6f6fc,
            RED = 0xffbd422e;
    LinearLayout body;
    ScrollView scroll;
    Handler handler = new Handler(Looper.getMainLooper());
    Dialog panel;
    boolean settingsOpen;
    LocalDate shown;
    final Runnable tick = () -> refresh();
    final SharedPreferences.OnSharedPreferenceChangeListener listener =
            (s, k) -> {
                handler.removeCallbacks(tick);
                handler.post(tick);
            };

    int dp(int n) {
        return Math.round(n * getResources().getDisplayMetrics().density);
    }

    LinearLayout stack(boolean row) {
        LinearLayout l = new LinearLayout(this);
        l.setOrientation(row ? LinearLayout.HORIZONTAL : LinearLayout.VERTICAL);
        if (row) l.setGravity(Gravity.CENTER_VERTICAL);
        return l;
    }

    TextView text(String s, int size, int color, boolean bold) {
        TextView v = new TextView(this);
        v.setText(s);
        v.setTextSize(size);
        v.setTextColor(color);
        v.setIncludeFontPadding(false);
        v.setGravity(Gravity.CENTER_VERTICAL);
        if (bold) v.setTypeface(Typeface.DEFAULT_BOLD);
        return v;
    }

    void add(LinearLayout l, View v, int w, int h, int top) {
        LinearLayout.LayoutParams a =
                new LinearLayout.LayoutParams(w > 0 ? dp(w) : w, h > 0 ? dp(h) : h);
        if (w == 0) a.weight = 1;
        a.topMargin = dp(top);
        l.addView(v, a);
    }

    void put(LinearLayout l, View v, int top) {
        add(l, v, F, W, top);
    }

    void pad(View v, int x, int y) {
        v.setPadding(dp(x), dp(y), dp(x), dp(y));
    }

    GradientDrawable shape(int color, int r) {
        GradientDrawable g = new GradientDrawable();
        g.setColor(color);
        g.setCornerRadius(dp(r));
        return g;
    }

    void button(View v, int color, int r, Runnable action) {
        v.setBackground(
                new RippleDrawable(
                        ColorStateList.valueOf(color == PURPLE ? 0x30ffffff : 0x225146d8),
                        shape(color, r),
                        null));
        v.setOnClickListener(x -> action.run());
    }

    TextView btn(String s, int bg, int fg, Runnable a) {
        TextView v = text(s, 16, fg, true);
        v.setGravity(Gravity.CENTER);
        button(v, bg, 16, a);
        pad(v, 10, 12);
        v.setMinHeight(dp(49));
        return v;
    }

    void toast(String s) {
        Toast.makeText(this, s, Toast.LENGTH_SHORT).show();
    }

    @Override
    protected void attachBaseContext(Context base) {
        super.attachBaseContext(AppLanguage.localized(base));
    }

    DateTimeFormatter dateFormat(int pattern) {
        return DateTimeFormatter.ofPattern(getString(pattern), AppLanguage.current(this));
    }

    @Override
    protected void onSaveInstanceState(Bundle state) {
        state.putBoolean("settingsOpen", settingsOpen);
        super.onSaveInstanceState(state);
    }

    @Override
    public void onCreate(Bundle b) {
        super.onCreate(b);
        settingsOpen = b != null && b.getBoolean("settingsOpen");
        setTitle(R.string.app_name);
        LinearLayout root = stack(false);
        root.setBackgroundColor(BG);
        if (Build.VERSION.SDK_INT >= 30) {
            getWindow().setDecorFitsSystemWindows(false);
            root.setOnApplyWindowInsetsListener(
                    (v, i) -> {
                        Insets a =
                                i.getInsets(
                                        WindowInsets.Type.systemBars()
                                                | WindowInsets.Type.displayCutout());
                        v.setPadding(a.left, a.top, a.right, a.bottom);
                        return i;
                    });
        }
        scroll = new ScrollView(this);
        scroll.setVerticalScrollBarEnabled(false);
        body = stack(false);
        body.setPadding(dp(20), dp(18), dp(20), dp(8));
        scroll.addView(body, new ScrollView.LayoutParams(F, W));
        root.addView(scroll, new LinearLayout.LayoutParams(F, 0, 1));
        LinearLayout footer = stack(false);
        pad(footer, 20, 14);
        TextView plus = btn(getString(R.string.add_button), PURPLE, WHITE, () -> edit(null, ""));
        plus.setTextSize(18);
        plus.setMinHeight(dp(56));
        put(footer, plus, 0);
        put(root, footer, 0);
        setContentView(root);
    }

    @Override
    protected void onResume() {
        super.onResume();
        Reminder.prefs(this).registerOnSharedPreferenceChangeListener(listener);
        refresh();
        if (settingsOpen) settings();
    }

    @Override
    protected void onPause() {
        Reminder.prefs(this).unregisterOnSharedPreferenceChangeListener(listener);
        handler.removeCallbacks(tick);
        super.onPause();
    }

    @Override
    protected void onDestroy() {
        if (panel != null) panel.dismiss();
        super.onDestroy();
    }

    void refresh() {
        handler.removeCallbacks(tick);
        Plan p = Reminder.read(this);
        Reminder.sync(this, p, false);
        shown = LocalDate.now();
        body.removeAllViews();
        LinearLayout head = stack(true);
        LinearLayout labels = stack(false);
        put(labels, text(shown.format(dateFormat(R.string.header_date)), 14, MUTED, false), 0);
        put(labels, text(getString(R.string.app_name), 30, INK, true), 4);
        add(head, labels, 0, W, 0);
        Art gear = new Art(this, Art.TUNE);
        gear.setContentDescription(getString(R.string.settings_title));
        button(gear, WHITE, 16, this::settings);
        add(head, gear, 48, 48, 0);
        put(body, head, 0);
        List<Task> today = new ArrayList<>(), later = new ArrayList<>();
        for (Task t : p.tasks)
            if (t.nextOnOrAfter(shown) != null) (t.active(shown) ? today : later).add(t);
        later.sort(
                Comparator.comparing((Task t) -> t.nextOnOrAfter(shown))
                        .thenComparingInt(t -> t.order()));
        today.sort(
                Comparator.comparing((Task t) -> t.finished(shown))
                        .thenComparingInt(t -> t.order()));
        int count = today.size(), done = 0;
        for (Task t : today) if (t.finished(shown)) done++;
        int left = count - done;
        boolean hourly = false, other = false;
        long laterToday = Long.MAX_VALUE;
        ZoneId local = ZoneId.systemDefault();
        for (Task t : p.tasks) {
            if (!t.hourly()) {
                other = true;
                continue;
            }
            hourly = true;
            long next = t.following(local);
            if (next != Long.MAX_VALUE && Task.localDay(next, local).equals(shown))
                laterToday = Math.min(laterToday, next);
        }
        boolean more = laterToday != Long.MAX_VALUE;
        LinearLayout card = stack(true);
        GradientDrawable grad =
                new GradientDrawable(
                        GradientDrawable.Orientation.TL_BR, new int[] {0xff6256eb, 0xff4639bb});
        grad.setCornerRadius(dp(24));
        card.setBackground(grad);
        card.setPadding(dp(21), dp(10), dp(6), dp(10));
        LinearLayout summary = stack(false);
        put(
                summary,
                text(
                        hourly
                                ? getString(R.string.current_progress)
                                : getString(R.string.today_progress),
                        14,
                        0xffe3e0ff,
                        false),
                0);
        put(
                summary,
                text(
                        count == 0
                                ? (later.isEmpty()
                                        ? getString(R.string.empty_title)
                                        : getString(R.string.nothing_due))
                                : left == 0
                                        ? (more
                                                ? getString(R.string.round_done)
                                                : getString(R.string.all_done))
                                        : getResources()
                                                .getQuantityString(
                                                        R.plurals.tasks_left, left, left),
                        24,
                        WHITE,
                        true),
                6);
        if (count > 0) {
            LinearLayout track = stack(true);
            track.setBackground(shape(0x45ffffff, 4));
            View fill = new View(this);
            fill.setBackground(shape(0xffffd26b, 4));
            track.setWeightSum(count);
            track.addView(fill, new LinearLayout.LayoutParams(0, F, done));
            add(summary, track, F, 7, 13);
            put(
                    summary,
                    text(getString(R.string.completed_count, done, count), 13, 0xffefefff, false),
                    8);
        } else
            put(
                    summary,
                    text(
                            later.isEmpty()
                                    ? getString(R.string.empty_hint)
                                    : getString(R.string.next)
                                            + dateLabel(later.get(0).nextOnOrAfter(shown)),
                            13,
                            0xfff0eeff,
                            false),
                    12);
        pad(summary, 0, 8);
        add(card, summary, 0, W, 0);
        add(
                card,
                new Art(this, Art.CLOCK),
                Math.min(132, Math.max(78, getResources().getConfiguration().screenWidthDp - 258)),
                132,
                0);
        put(body, card, 18);

        boolean notify = Reminder.allowed(this), precise = Reminder.exact(this);
        String msg =
                !p.enabled
                        ? getString(R.string.paused)
                        : !notify
                                ? getString(R.string.enable_notifications)
                                : !precise
                                        ? getString(R.string.enable_exact)
                                        : hourly && !other
                                                ? getString(R.string.hourly_hint)
                                                : getString(R.string.overdue_hint, gapText(p.gap));
        boolean warn = !p.enabled || !notify || !precise;
        LinearLayout hint = stack(true);
        button(hint, warn ? 0xffffeddd : SOFT, 15, this::settings);
        pad(hint, 14, 11);
        add(hint, text(msg, 14, warn ? 0xff964416 : PURPLE, true), 0, W, 0);
        add(hint, new View(this), 10, 1, 0);
        add(
                hint,
                text(getString(R.string.settings), 14, warn ? 0xff964416 : PURPLE, true),
                W,
                W,
                0);
        put(body, hint, 12);

        put(body, text(getString(R.string.pending) + left, 18, INK, true), 24);
        if (count == 0 && later.isEmpty()) {
            LinearLayout empty = stack(false);
            empty.setBackground(shape(WHITE, 22));
            pad(empty, 18, 20);
            put(empty, text(getString(R.string.empty_prompt), 17, INK, true), 0);
            put(empty, text(getString(R.string.empty_help), 14, MUTED, false), 9);
            LinearLayout examples = stack(true);
            for (String title :
                    new String[] {
                        getString(R.string.example_walk), getString(R.string.example_read)
                    }) {
                if (examples.getChildCount() > 0) add(examples, new View(this), 10, 1, 0);
                TextView chip = btn(title, SOFT, PURPLE, () -> edit(null, title));
                chip.setTextSize(14);
                add(examples, chip, 0, W, 0);
            }
            put(empty, examples, 17);
            put(body, empty, 12);
        } else if (count == 0)
            put(body, text(getString(R.string.none_today), 15, MUTED, false), 10);
        else if (left == 0)
            put(
                    body,
                    text(
                            more
                                    ? getString(R.string.next_round, Task.clock(laterToday, local))
                                    : getString(R.string.finished_today),
                            15,
                            MUTED,
                            false),
                    10);
        boolean section = false;
        for (Task t : today) {
            boolean finished = t.finished(shown);
            if (finished && !section) {
                put(body, text(getString(R.string.completed) + done, 18, INK, true), 23);
                section = true;
            }
            row(t, finished);
        }
        if (!later.isEmpty())
            put(body, text(getString(R.string.upcoming) + later.size(), 18, INK, true), 23);
        for (Task t : later) {
            LinearLayout l = stack(true);
            button(l, WHITE, 19, () -> edit(t, ""));
            pad(l, 14, 15);
            LinearLayout label = stack(false);
            put(label, text(t.title, 17, INK, true), 0);
            put(
                    label,
                    text(
                            dateLabel(t.nextOnOrAfter(shown))
                                    + "  "
                                    + t.time()
                                    + "  ·  "
                                    + t.frequency(AppLanguage.current(this)),
                            14,
                            PURPLE,
                            false),
                    6);
            add(l, label, 0, W, 0);
            add(l, new Art(this, Art.EDIT), 36, 40, 0);
            put(body, l, 11);
        }
        handler.removeCallbacks(tick);
        handler.postDelayed(tick, 60100 - System.currentTimeMillis() % 60000);
    }

    String dateLabel(LocalDate date) {
        return date.format(
                dateFormat(
                        date.getYear() == shown.getYear()
                                ? R.string.short_date
                                : R.string.long_date));
    }

    void row(Task t, boolean done) {
        boolean due =
                !done
                        && (t.hourly() ? t.slot : t.at(shown, ZoneId.systemDefault()))
                                <= System.currentTimeMillis();
        LinearLayout l = stack(true);
        l.setBackground(shape(WHITE, 19));
        pad(l, 3, 7);
        Art box = new Art(this, done ? Art.CHECK : Art.BOX);
        box.setContentDescription(
                (done ? getString(R.string.undo) : getString(R.string.complete)) + t.title);
        LocalDate day = shown;
        button(
                box,
                WHITE,
                14,
                () -> {
                    if (!day.equals(LocalDate.now())) {
                        refresh();
                        return;
                    }
                    Plan p = Reminder.read(this);
                    for (Task v : p.tasks)
                        if (v.id.equals(t.id)) {
                            if (v.hourly()) {
                                v.slot =
                                        v.roundAt(
                                                System.currentTimeMillis(), ZoneId.systemDefault());
                                if (v.slot != t.slot) {
                                    refresh();
                                    return;
                                }
                            }
                            v.done = done ? "" : v.key(day);
                            if (!v.hourly()) v.last = 0;
                            box.performHapticFeedback(HapticFeedbackConstants.VIRTUAL_KEY);
                            Reminder.sync(this, p, true);
                            break;
                        }
                });
        add(l, box, 50, 56, 0);
        LinearLayout label = stack(false);
        pad(label, 2, 7);
        button(label, WHITE, 12, () -> edit(t, ""));
        TextView title = text(t.title, 17, done ? MUTED : INK, true);
        if (done) title.setPaintFlags(title.getPaintFlags() | Paint.STRIKE_THRU_TEXT_FLAG);
        put(label, title, 0);
        LinearLayout info = stack(true);
        add(info, new Art(this, Art.TIMER), 15, 15, 0);
        add(
                info,
                text(
                        "  "
                                + t.time()
                                + "  ·  "
                                + t.frequency(AppLanguage.current(this))
                                + (due ? getString(R.string.overdue) : ""),
                        13,
                        due ? RED : MUTED,
                        due),
                0,
                W,
                0);
        put(label, info, 7);
        LocalDate next = t.nextOnOrAfter(shown.plusDays(1));
        if (t.hourly()) {
            long following = t.following(ZoneId.systemDefault());
            put(
                    label,
                    text(
                            following == Long.MAX_VALUE
                                    ? getString(R.string.last_round)
                                    : getString(R.string.next) + hourLabel(following),
                            13,
                            PURPLE,
                            false),
                    5);
        } else if (t.unit != Task.DAYS || t.every > 1 || !t.until.isEmpty())
            put(
                    label,
                    text(
                            next == null
                                    ? getString(R.string.last_date)
                                    : getString(R.string.next) + dateLabel(next),
                            13,
                            MUTED,
                            false),
                    5);
        add(l, label, 0, W, 0);
        Art edit = new Art(this, Art.EDIT);
        edit.setContentDescription(getString(R.string.edit) + t.title);
        button(edit, WHITE, 14, () -> edit(t, ""));
        add(l, edit, 45, 48, 0);
        put(body, l, 11);
    }

    LinearLayout sheet(String title, boolean options) {
        if (panel != null) panel.dismiss();
        Dialog d = new Dialog(this, android.R.style.Theme_Material_Light_Dialog_NoActionBar);
        panel = d;
        settingsOpen = options;
        d.setOnDismissListener(
                x -> {
                    if (panel == x) {
                        settingsOpen = false;
                        panel = null;
                    }
                });
        return dialogBody(d, title);
    }

    LinearLayout dialogBody(Dialog d, String title) {
        ScrollView wrap = new ScrollView(this);
        wrap.setBackground(shape(WHITE, 24));
        LinearLayout l = stack(false);
        pad(l, 21, 22);
        LinearLayout head = stack(true);
        add(head, text(title, 22, INK, true), 0, W, 0);
        TextView close = text("×", 25, MUTED, false);
        close.setContentDescription(getString(R.string.close));
        close.setGravity(Gravity.CENTER);
        button(close, BG, 20, d::dismiss);
        add(head, close, 40, 40, 0);
        put(l, head, 0);
        wrap.addView(l);
        d.setContentView(wrap);
        Window win = d.getWindow();
        win.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
        win.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        d.show();
        win.setLayout(
                Math.min(dp(440), getResources().getDisplayMetrics().widthPixels - dp(28)), W);
        return l;
    }

    int daysInput(EditText number) {
        try {
            return Integer.parseInt(number.getText().toString());
        } catch (NumberFormatException e) {
            return 0;
        }
    }

    String gapText(int gap) {
        return gap % 60 == 0
                ? getString(R.string.gap_hours, gap / 60)
                : getString(R.string.gap_minutes, gap);
    }

    String hourLabel(long ms) {
        ZoneId zone = ZoneId.systemDefault();
        LocalDate date = Task.localDay(ms, zone);
        return (date.equals(shown)
                        ? ""
                        : date.equals(shown.plusDays(1))
                                ? getString(R.string.tomorrow)
                                : dateLabel(date) + " ")
                + Task.clock(ms, zone);
    }

    String preview(Task rule, LocalDate from) {
        if (rule.hourly()) {
            ZoneId zone = ZoneId.systemDefault();
            long when = rule.hourAtOrAfter(System.currentTimeMillis() / 60000 * 60000, zone);
            StringBuilder hours = new StringBuilder();
            for (int i = 0; i < 3 && when != Long.MAX_VALUE; i++) {
                if (i > 0) hours.append(getString(R.string.date_separator));
                hours.append(hourLabel(when));
                when = rule.hourAtOrAfter(when + 1, zone);
            }
            return hours.length() > 0
                    ? getString(R.string.preview) + hours
                    : getString(R.string.window_ended);
        }
        StringBuilder s = new StringBuilder();
        for (int i = 0; i < 3; i++) {
            LocalDate n = rule.nextOnOrAfter(from);
            if (n == null) break;
            if (i > 0) s.append(getString(R.string.date_separator));
            if (n.equals(shown)) s.append(getString(R.string.today));
            else s.append(dateLabel(n));
            from = n.plusDays(1);
        }
        return s.length() == 0
                ? getString(R.string.empty_schedule)
                : getString(R.string.preview) + s;
    }

    void edit(Task old, String suggestion) {
        boolean fresh = old == null;
        LocalDate opened = LocalDate.now();
        LinearLayout l =
                sheet(fresh ? getString(R.string.add_task) : getString(R.string.edit_task), false);
        Dialog d = panel;
        EditText title = new EditText(this);
        title.setText(fresh ? suggestion : old.title);
        title.setHint(getString(R.string.title_hint));
        title.setHintTextColor(0xff89899e);
        title.setTextColor(INK);
        title.setTextSize(17);
        title.setSingleLine();
        title.setFilters(new InputFilter[] {new InputFilter.LengthFilter(80)});
        title.setSelection(title.length());
        title.setBackground(shape(BG, 14));
        pad(title, 14, 16);
        put(l, title, 18);
        TextView timeLabel = text(getString(R.string.due_time), 15, INK, true);
        put(l, timeLabel, 22);
        LocalTime now = LocalTime.now();
        int[] minute = {
            fresh ? Math.min(1439, now.getHour() * 60 + now.getMinute() + 30) : old.minute
        };
        TextView at = text("", 24, PURPLE, true);
        at.setGravity(Gravity.CENTER);
        pad(at, 8, 12);
        TextView hint = text("", 13, MUTED, false);
        Task rule = new Task();
        rule.day = opened.toString();
        if (!fresh) rule.copyRule(old);
        int[] mode = {
            rule.unit != Task.DAYS
                            || rule.every > 1
                            || !rule.until.isEmpty()
                            || !rule.active(opened)
                    ? 2
                    : rule.every
        };
        Task custom = new Task();
        custom.minute = minute[0];
        if (mode[0] == 2) custom.copyRule(rule);
        else {
            custom.day = opened.toString();
            custom.every = 3;
        }
        TextView period = text("", 13, MUTED, false);
        Runnable update =
                () -> {
                    if (rule.hourly()) {
                        timeLabel.setText(
                                rule.stop < 0
                                        ? getString(R.string.first_time)
                                        : getString(R.string.daily_window));
                        at.setText(
                                rule.time()
                                        + (rule.stop < 0 ? "" : " – " + Task.format(rule.stop))
                                        + "  ›");
                        period.setText(preview(rule, opened));
                        hint.setText(
                                rule.stop < 0
                                        ? getString(R.string.continuous_help)
                                        : getString(R.string.window_help));
                        return;
                    }
                    timeLabel.setText(getString(R.string.due_time));
                    at.setText(
                            String.format(
                                    Locale.ROOT, "%02d:%02d  ›", minute[0] / 60, minute[0] % 60));
                    hint.setText(
                            !rule.active(opened)
                                    ? getString(R.string.future_help)
                                    : minute[0] <= LocalTime.now().toSecondOfDay() / 60
                                            ? getString(R.string.past_help)
                                            : getString(R.string.due_help));
                };
        Runnable[] showCustom = new Runnable[1];
        update.run();
        button(
                at,
                SOFT,
                14,
                () -> {
                    if (rule.hourly()) {
                        showCustom[0].run();
                        return;
                    }
                    TimePickerDialog picker =
                            new TimePickerDialog(
                                    this,
                                    (v, h, m) -> {
                                        minute[0] = 60 * h + m;
                                        update.run();
                                    },
                                    minute[0] / 60,
                                    minute[0] % 60,
                                    true);
                    picker.setButton(
                            DialogInterface.BUTTON_NEGATIVE, getString(R.string.cancel), picker);
                    picker.setButton(
                            DialogInterface.BUTTON_POSITIVE, getString(R.string.ok), picker);
                    picker.show();
                });
        put(l, at, 9);
        put(l, hint, 8);
        put(l, text(getString(R.string.repeat), 15, INK, true), 18);
        LinearLayout choices = stack(true);
        put(l, choices, 9);
        TextView[] chips = new TextView[3];
        String[] names = {
            getString(R.string.once), getString(R.string.daily), getString(R.string.custom)
        };
        TextView summary = btn("", SOFT, PURPLE, () -> {});
        summary.setTextSize(15);
        put(l, summary, 10);
        put(l, period, 9);
        TextView submit = btn("", PURPLE, WHITE, () -> {});
        Runnable describe =
                () -> {
                    for (int i = 0; i < 3; i++) {
                        boolean on = mode[0] == i;
                        chips[i].setBackground(shape(on ? PURPLE : BG, 14));
                        chips[i].setTextColor(on ? WHITE : MUTED);
                        chips[i].setSelected(on);
                    }
                    boolean multi = mode[0] == 2;
                    if (multi) {
                        rule.copyRule(custom);
                        rule.minute = custom.minute;
                        if (rule.hourly()) minute[0] = rule.minute;
                    } else {
                        Task simple = new Task();
                        simple.day = opened.toString();
                        simple.every = mode[0];
                        rule.copyRule(simple);
                    }
                    summary.setVisibility(multi ? View.VISIBLE : View.GONE);
                    summary.setText(rule.frequency(AppLanguage.current(this)) + "    ›");
                    submit.setText(
                            fresh
                                    ? (!rule.hourly() && rule.active(opened)
                                            ? getString(R.string.add_today)
                                            : getString(R.string.add_task))
                                    : getString(R.string.save));
                    period.setText(
                            mode[0] == 0
                                    ? getString(R.string.once_help)
                                    : mode[0] == 1
                                            ? getString(R.string.daily_help)
                                            : preview(rule, opened));
                    update.run();
                };
        Runnable customize =
                () -> {
                    custom.minute = minute[0];
                    new CycleDialog(
                                    this,
                                    custom,
                                    opened,
                                    () -> {
                                        mode[0] = 2;
                                        describe.run();
                                    })
                            .show();
                };
        showCustom[0] = customize;
        summary.setOnClickListener(v -> customize.run());
        for (int i = 0; i < 3; i++) {
            final int index = i;
            if (i > 0) add(choices, new View(this), 7, 1, 0);
            chips[i] =
                    btn(
                            names[i],
                            BG,
                            INK,
                            () -> {
                                if (index == 2) customize.run();
                                else {
                                    mode[0] = index;
                                    describe.run();
                                }
                            });
            chips[i].setTextSize(15);
            pad(chips[i], 3, 9);
            add(choices, chips[i], 0, W, 0);
        }
        describe.run();
        submit.setOnClickListener(
                view -> {
                    String name = title.getText().toString().trim();
                    if (name.isEmpty()) {
                        title.setError(getString(R.string.missing_title));
                        title.requestFocus();
                        return;
                    }
                    if (!opened.equals(LocalDate.now())) {
                        toast(getString(R.string.day_changed));
                        d.dismiss();
                        refresh();
                        return;
                    }
                    Plan p = Reminder.read(this);
                    Task task = null;
                    if (fresh) {
                        task = new Task();
                        p.tasks.add(task);
                    } else for (Task t : p.tasks) if (t.id.equals(old.id)) task = t;
                    if (task == null) {
                        d.dismiss();
                        refresh();
                        return;
                    }
                    if (rule.hourly()
                            && (fresh
                                    || !task.hourly()
                                    || task.minute != minute[0]
                                    || task.every != rule.every
                                    || task.stop != rule.stop
                                    || !task.day.equals(rule.day))) {
                        task.since = System.currentTimeMillis() / 60000 * 60000;
                        rule.since = task.since;
                        if (rule.hourAtOrAfter(task.since, ZoneId.systemDefault())
                                == Long.MAX_VALUE) {
                            toast(getString(R.string.past_schedule));
                            return;
                        }
                        task.last = 0;
                        task.done = "";
                    } else if (!rule.hourly() && task.hourly()) {
                        task.since = 0;
                        task.done = "";
                        task.last = 0;
                    }
                    task.copyRule(rule);
                    task.title = name;
                    if (fresh || task.minute != minute[0]) task.last = 0;
                    task.minute = minute[0];
                    Reminder.sync(this, p, true);
                    d.dismiss();
                    if (fresh) scroll.scrollTo(0, 0);
                    if (p.enabled && !Reminder.allowed(this)) askNotifications();
                    else if (p.enabled && !Reminder.exact(this) && fresh && p.tasks.size() == 1)
                        settings();
                });
        put(l, submit, 18);
        if (!fresh)
            put(
                    l,
                    btn(
                            getString(R.string.delete_task),
                            WHITE,
                            RED,
                            () ->
                                    new AlertDialog.Builder(this)
                                            .setTitle(getString(R.string.confirm_delete))
                                            .setMessage(
                                                    old.title
                                                            + (old.every > 0
                                                                    ? getString(
                                                                            R.string.delete_repeat)
                                                                    : ""))
                                            .setNegativeButton(getString(R.string.cancel), null)
                                            .setPositiveButton(
                                                    getString(R.string.delete),
                                                    (a, i) -> {
                                                        Plan p = Reminder.read(this);
                                                        p.tasks.removeIf(t -> t.id.equals(old.id));
                                                        Reminder.sync(this, p, true);
                                                        d.dismiss();
                                                    })
                                            .show()),
                    5);
    }

    private TextView languageButton(int label, Locale locale) {
        boolean active = AppLanguage.current(this).getLanguage().equals(locale.getLanguage());
        TextView choice =
                btn(
                        getString(label),
                        active ? PURPLE : BG,
                        active ? WHITE : INK,
                        () -> {
                            if (active) return;
                            AppLanguage.select(this, locale);
                            handler.removeCallbacks(tick);
                            Reminder.refreshLanguage(AppLanguage.localized(this));
                            recreate();
                        });
        choice.setSelected(active);
        choice.setTextLocale(locale);
        return choice;
    }

    void settings() {
        Plan p = Reminder.read(this);
        LinearLayout l = sheet(getString(R.string.settings_title), true);
        Dialog d = panel;
        put(l, text(getString(R.string.language), 15, INK, true), 14);
        LinearLayout languages = stack(true);
        add(languages, languageButton(R.string.english, Locale.ENGLISH), 0, W, 0);
        add(languages, new View(this), 7, 1, 0);
        add(languages, languageButton(R.string.chinese, Locale.SIMPLIFIED_CHINESE), 0, W, 0);
        put(l, languages, 9);
        Switch sw = new Switch(this);
        sw.setText(getString(R.string.reminders));
        sw.setTextSize(17);
        sw.setTextColor(INK);
        sw.setMinHeight(dp(48));
        sw.setChecked(p.enabled);
        sw.setOnCheckedChangeListener(
                (v, b) -> {
                    Plan n = Reminder.read(this);
                    n.enabled = b;
                    Reminder.sync(this, n, true);
                });
        put(l, sw, 12);
        put(l, text(getString(R.string.repeat_interval), 15, INK, true), 12);
        put(l, text(getString(R.string.hourly_exempt), 13, MUTED, false), 5);
        LinearLayout grid = null;
        for (int gap : new int[] {1, 3, 5, 10, 15, 30, 60, 120, 180}) {
            if (grid == null || grid.getChildCount() == 5) {
                grid = stack(true);
                put(l, grid, 9);
            }
            if (grid.getChildCount() > 0) add(grid, new View(this), 7, 1, 0);
            boolean active = p.gap == gap;
            TextView chip =
                    btn(
                            gapText(gap),
                            active ? PURPLE : BG,
                            active ? WHITE : INK,
                            () -> {
                                Plan n = Reminder.read(this);
                                n.gap = gap;
                                Reminder.sync(this, n, true);
                                settings();
                            });
            chip.setTextSize(14);
            pad(chip, 3, 10);
            add(grid, chip, 0, W, 0);
        }
        LinearLayout customGap = stack(true);
        put(l, text(getString(R.string.custom_interval), 14, INK, true), 14);

        EditText interval = new EditText(this);
        interval.setInputType(InputType.TYPE_CLASS_NUMBER);
        interval.setSingleLine();
        boolean[] useHours = {p.gap % 60 == 0};
        interval.setText(String.valueOf(useHours[0] ? p.gap / 60 : p.gap));
        interval.setSelectAllOnFocus(true);
        interval.setContentDescription(getString(R.string.custom_interval));
        interval.setGravity(Gravity.CENTER);
        interval.setTextColor(PURPLE);
        interval.setBackground(shape(BG, 12));
        add(customGap, interval, 0, 46, 0);
        TextView unit =
                btn(
                        useHours[0]
                                ? getString(R.string.hours_menu)
                                : getString(R.string.minutes_menu),
                        BG,
                        INK,
                        () -> {});
        unit.setTextSize(14);
        pad(unit, 3, 8);
        unit.setOnClickListener(
                v -> {
                    PopupMenu menu = new PopupMenu(this, v);
                    menu.getMenu().add(0, 1, 1, getString(R.string.hours));
                    menu.getMenu().add(0, 2, 2, getString(R.string.minutes));
                    menu.setOnMenuItemClickListener(
                            item -> {
                                useHours[0] = item.getItemId() == 1;
                                unit.setText(
                                        useHours[0]
                                                ? getString(R.string.hours_menu)
                                                : getString(R.string.minutes_menu));
                                interval.setError(null);
                                interval.selectAll();
                                return true;
                            });
                    menu.show();
                });
        add(customGap, new View(this), 5, 1, 0);
        add(customGap, unit, 76, 46, 0);
        add(customGap, new View(this), 5, 1, 0);
        TextView apply =
                btn(
                        getString(R.string.apply),
                        SOFT,
                        PURPLE,
                        () -> {
                            int gap = daysInput(interval);
                            if (gap < 1 || gap > (useHours[0] ? 23 : 1439)) {
                                interval.setError(
                                        useHours[0]
                                                ? getString(R.string.hours_error)
                                                : getString(R.string.minutes_error));
                                interval.requestFocus();
                                return;
                            }
                            if (useHours[0]) gap *= 60;
                            Plan n = Reminder.read(this);
                            n.gap = gap;
                            Reminder.sync(this, n, true);
                            settings();
                            toast(getString(R.string.interval_saved, gapText(gap)));
                        });
        pad(apply, 4, 8);
        apply.setTextSize(14);
        add(customGap, apply, 64, 46, 0);
        put(l, customGap, 10);
        put(l, text(getString(R.string.permissions), 15, INK, true), 20);
        boolean ok = Reminder.allowed(this);
        TextView notify =
                btn(
                        ok ? getString(R.string.sound) : getString(R.string.allow),
                        SOFT,
                        PURPLE,
                        () -> {
                            if (ok) channelSettings();
                            else askNotifications();
                        });
        put(l, notify, 9);
        if (Build.VERSION.SDK_INT >= 31) {
            boolean exact = Reminder.exact(this);
            put(
                    l,
                    btn(
                            exact ? getString(R.string.exact_on) : getString(R.string.exact_off),
                            exact ? BG : SOFT,
                            PURPLE,
                            () ->
                                    launch(
                                            new Intent(
                                                    Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM,
                                                    Uri.parse("package:" + getPackageName())))),
                    8);
        }
        put(l, text(getString(R.string.permissions_help), 13, MUTED, false), 13);
        put(
                l,
                btn(
                        getString(R.string.send_test),
                        PURPLE,
                        WHITE,
                        () -> {
                            if (!Reminder.allowed(this)) {
                                askNotifications();
                                return;
                            }
                            Reminder.test(this);
                            d.dismiss();
                        }),
                18);
    }

    void askNotifications() {
        if (Build.VERSION.SDK_INT >= 33
                && checkSelfPermission("android.permission.POST_NOTIFICATIONS") != 0
                && (!Reminder.prefs(this).getBoolean("asked", false)
                        || shouldShowRequestPermissionRationale(
                                "android.permission.POST_NOTIFICATIONS"))) {
            Reminder.prefs(this).edit().putBoolean("asked", true).apply();
            requestPermissions(new String[] {"android.permission.POST_NOTIFICATIONS"}, 42);
        } else channelSettings();
    }

    @Override
    public void onRequestPermissionsResult(int code, String[] names, int[] results) {
        super.onRequestPermissionsResult(code, names, results);
        if (code == 42 && Reminder.allowed(this) && !Reminder.exact(this)) settings();
    }

    void channelSettings() {
        Intent i =
                new Intent(
                        Reminder.manager(this).areNotificationsEnabled()
                                ? Settings.ACTION_CHANNEL_NOTIFICATION_SETTINGS
                                : Settings.ACTION_APP_NOTIFICATION_SETTINGS);
        launch(
                i.putExtra(Settings.EXTRA_APP_PACKAGE, getPackageName())
                        .putExtra(Settings.EXTRA_CHANNEL_ID, Reminder.CHANNEL));
    }

    void launch(Intent i) {
        try {
            startActivity(i);
        } catch (ActivityNotFoundException | SecurityException e) {
            try {
                startActivity(
                        new Intent(
                                Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                                Uri.parse("package:" + getPackageName())));
            } catch (Exception ignored) {
                toast(getString(R.string.open_settings));
            }
        }
    }
}
