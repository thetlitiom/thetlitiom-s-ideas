package cn.jinribizuo.daily;

import static cn.jinribizuo.daily.Main.*;
import static cn.jinribizuo.daily.Plan.Task.*;

import android.app.*;
import android.content.DialogInterface;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.text.*;
import android.view.*;
import android.widget.*;

import cn.jinribizuo.daily.Plan.Task;

import java.time.*;
import java.time.format.TextStyle;
import java.util.*;

// Keep edits local until the user applies the rule and subsequently saves the task.
final class CycleDialog {
    final Main a;
    final Task target;
    final LocalDate today;
    final Runnable onApply;
    final Task[] rules = new Task[6];
    final TextView[] tabs = new TextView[6];
    final int[] names = {
        R.string.days,
        R.string.weeks,
        R.string.months,
        R.string.cycle,
        R.string.dates,
        R.string.hours
    };
    Dialog dialog;
    LinearLayout body, grid;
    TextView preview, apply, start, end, caption;
    EditText amount;
    TextView firstTime, lastTime, explain;
    int mode;
    YearMonth page;

    Task rule() {
        return rules[mode];
    }

    CycleDialog(Main owner, Task initial, LocalDate now, Runnable done) {
        a = owner;
        target = initial;
        today = now;
        onApply = done;
        for (int i = 0; i < 6; i++) {
            Task t = rules[i] = new Task();
            t.unit = i;
            t.day = now.toString();
        }
        rules[HOURS].every = 2;
        rules[HOURS].minute = initial.minute;
        rules[DAYS].every = 3;
        rules[WEEKS].picks.add(now.getDayOfWeek().getValue());
        rules[MONTHS].picks.add(now.getDayOfMonth());
        rules[PATTERN].every = 3;
        rules[PATTERN].picks.add(1);
        rules[PATTERN].picks.add(2);
        mode = initial.unit;
        rule().copyRule(initial);
        if (mode == DATES) rule().dates.removeIf(d -> d.isBefore(now));
        page =
                YearMonth.from(
                        mode == DATES && !rule().dates.isEmpty() ? rule().dates.first() : now);
    }

    void show() {
        dialog = new Dialog(a, android.R.style.Theme_Material_Light_Dialog_NoActionBar);
        LinearLayout root = a.stack(false);
        a.pad(root, 15, 15);
        root.setBackground(a.shape(WHITE, 23));
        LinearLayout heading = a.stack(true);
        a.add(heading, a.text(a.getString(R.string.schedule_title), 21, INK, true), 0, W, 0);
        TextView close = a.text("×", 24, MUTED, false);
        close.setGravity(Gravity.CENTER);
        a.button(close, BG, 20, dialog::dismiss);
        close.setContentDescription(a.getString(R.string.cancel));
        a.add(heading, close, 40, 40, 0);
        a.put(root, heading, 0);
        LinearLayout modes = null;
        for (int i = 0; i < 6; i++) {
            final int index = (i + 5) % 6;
            if (i % 3 == 0) {
                modes = a.stack(true);
                a.put(root, modes, i == 0 ? 13 : 5);
            } else a.add(modes, new View(a), 5, 1, 0);
            TextView tab = tabs[index] = a.text(a.getString(names[index]), 14, INK, true);
            tab.setGravity(Gravity.CENTER);
            tab.setOnClickListener(
                    v -> {
                        if (mode != index) {
                            mode = index;
                            render();
                        }
                    });
            tab.setMinHeight(a.dp(42));
            a.add(modes, tab, 0, W, 0);
        }
        ScrollView scroller = new ScrollView(a);
        body = a.stack(false);
        scroller.addView(body, new ScrollView.LayoutParams(F, W));
        LinearLayout.LayoutParams mid = new LinearLayout.LayoutParams(F, W, 1);
        mid.topMargin = a.dp(6);
        root.addView(scroller, mid);
        preview = a.text("", 14, PURPLE, false);
        preview.setBackground(a.shape(SOFT, 13));
        a.pad(preview, 11, 11);
        a.put(root, preview, 10);
        apply =
                a.btn(
                        a.getString(R.string.use_schedule),
                        PURPLE,
                        WHITE,
                        () -> {
                            if (error() != null || !today.equals(LocalDate.now())) {
                                a.toast(a.getString(R.string.check_dates));
                                return;
                            }
                            Task t = rule();
                            if (mode == PATTERN) t.picks.removeIf(n -> n > t.every);
                            target.copyRule(t);
                            if (mode == HOURS) target.minute = t.minute;
                            onApply.run();
                            dialog.dismiss();
                        });
        a.put(root, apply, 11);
        render();
        dialog.setContentView(root);
        Window win = dialog.getWindow();
        win.setBackgroundDrawable(new ColorDrawable(0));
        win.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        dialog.show();
        win.setLayout(
                Math.min(a.dp(440), a.getResources().getDisplayMetrics().widthPixels - a.dp(22)),
                W);
    }

    void render() {
        for (int i = 0; i < tabs.length; i++) paint(tabs[i], mode == i);
        body.removeAllViews();
        ((ScrollView) body.getParent()).scrollTo(0, 0);
        Task t = rule();
        if (mode == DATES) {
            calendar();
        } else {
            stepper();
            if (mode == HOURS) hourOptions();
            else if (mode != DAYS) {
                caption = a.text("", 13, MUTED, false);
                a.put(body, caption, 10);
                grid = a.stack(false);
                a.put(body, grid, 5);
                drawChoices();
            }
            start = rangeBtn(true);
            end = rangeBtn(false);
            a.put(body, start, 10);
            LinearLayout row = a.stack(true);
            a.add(row, end, 0, W, 0);
            a.add(row, new View(a), 6, 1, 0);
            TextView reset =
                    a.btn(
                            a.getString(R.string.no_limit),
                            SOFT,
                            PURPLE,
                            () -> {
                                t.until = "";
                                update();
                            });
            reset.setTextSize(14);
            a.add(row, reset, 78, W, 0);
            a.put(body, row, 7);
        }
        update();
    }

    void paint(TextView v, boolean selected) {
        v.setSelected(selected);
        v.setBackground(a.shape(selected ? PURPLE : BG, 11));
        v.setTextColor(selected ? WHITE : INK);
    }

    void stepper() {
        Task t = rule();
        LinearLayout step = a.stack(true);
        a.put(body, step, 10);
        amount = new EditText(a);
        amount.setInputType(InputType.TYPE_CLASS_NUMBER);
        amount.setSingleLine();
        amount.setSelectAllOnFocus(true);
        amount.setGravity(Gravity.CENTER);
        amount.setTextSize(19);
        amount.setTextColor(PURPLE);
        amount.setTypeface(Typeface.DEFAULT_BOLD);
        amount.setBackground(a.shape(BG, 12));
        amount.setContentDescription(a.getString(R.string.interval));
        amount.setText(String.valueOf(t.every));
        TextView minus = a.btn("−", SOFT, PURPLE, () -> {}),
                plus = a.btn(a.getString(R.string.plus), SOFT, PURPLE, () -> {});
        a.add(step, minus, 46, 46, 0);
        String prefix = a.getString(mode == PATTERN ? R.string.cycle_length : R.string.every);
        a.add(step, a.text("  " + prefix + "  ", 15, INK, true), W, W, 0);
        a.add(step, amount, 0, 46, 0);
        int noun =
                mode == WEEKS
                        ? R.plurals.unit_weeks
                        : mode == MONTHS
                                ? R.plurals.unit_months
                                : mode == HOURS ? R.plurals.unit_hours : R.plurals.unit_days;
        TextView unit = a.text("", 15, INK, true);
        Runnable updateUnit =
                () -> unit.setText("  " + a.getResources().getQuantityString(noun, t.every) + "  ");
        updateUnit.run();
        a.add(step, unit, W, W, 0);
        a.add(step, plus, 46, 46, 0);
        for (int n : new int[] {-1, 1}) {
            (n < 0 ? minus : plus)
                    .setOnClickListener(
                            v -> {
                                amount.setText(
                                        String.valueOf(
                                                Math.max(1, Math.min(maximum(), t.every + n))));
                                amount.setSelection(amount.length());
                            });
        }
        amount.addTextChangedListener(
                new TextWatcher() {
                    public void beforeTextChanged(CharSequence s, int i, int c, int after) {}

                    public void onTextChanged(CharSequence s, int i, int b, int c) {}

                    public void afterTextChanged(Editable s) {
                        if (rule() != t) return;
                        t.every = a.daysInput(amount);
                        updateUnit.run();
                        if (mode == PATTERN) drawChoices();
                        update();
                    }
                });
    }

    int maximum() {
        return mode == PATTERN ? 366 : 9999;
    }

    void hourOptions() {
        Task t = rule();
        Switch limit = new Switch(a);
        limit.setText(a.getString(R.string.limit_hours));
        limit.setTextSize(15);
        limit.setTextColor(INK);
        limit.setChecked(t.stop >= 0);
        limit.setMinHeight(a.dp(46));
        a.add(body, limit, F, W, 5);
        LinearLayout times = a.stack(true);
        a.put(body, times, 2);
        firstTime = hourButton(true);
        lastTime = hourButton(false);
        a.add(times, firstTime, 0, W, 0);
        a.add(times, new View(a), 6, 1, 0);
        a.add(times, lastTime, 0, W, 0);
        explain = a.text("", 13, MUTED, false);
        a.put(body, explain, 9);
        limit.setOnCheckedChangeListener(
                (v, on) -> {
                    if (on) {
                        t.stop = t.minute >= 21 * 60 ? 1439 : 21 * 60;
                    } else t.stop = -1;
                    update();
                });
    }

    TextView hourButton(boolean first) {
        Task t = rule();
        TextView b =
                a.btn(
                        "",
                        SOFT,
                        PURPLE,
                        () -> {
                            int current = first ? t.minute : t.stop;
                            TimePickerDialog picker =
                                    new TimePickerDialog(
                                            a,
                                            (v, h, m) -> {
                                                if (first) t.minute = h * 60 + m;
                                                else t.stop = h * 60 + m;
                                                update();
                                            },
                                            current / 60,
                                            current % 60,
                                            true);
                            picker.setButton(
                                    DialogInterface.BUTTON_NEGATIVE,
                                    a.getString(R.string.cancel),
                                    picker);
                            picker.setButton(
                                    DialogInterface.BUTTON_POSITIVE,
                                    a.getString(R.string.ok),
                                    picker);
                            picker.show();
                        });
        b.setTextSize(14);
        a.pad(b, 3, 8);
        return b;
    }

    void drawChoices() {
        Task t = rule();
        grid.removeAllViews();
        boolean weekly = mode == WEEKS, monthly = mode == MONTHS;
        caption.setText(
                weekly
                        ? a.getString(R.string.weekly_help)
                        : monthly
                                ? a.getString(R.string.monthly_help)
                                : a.getString(R.string.cycle_help));
        int count = weekly ? 7 : monthly ? 31 : t.every;
        if (count <= 0 || count > maximum()) return;
        LinearLayout line = null;
        for (int i = 0; i < ((count + 6) / 7) * 7; i++) {
            if (i % 7 == 0) {
                line = a.stack(true);
                a.put(grid, line, 4);
            } else a.add(line, new View(a), 4, 1, 0);
            if (i >= count) {
                a.add(line, new View(a), 0, 1, 0);
                continue;
            }
            int n = i + 1;
            String label = weekly ? shortWeekday(n) : String.valueOf(n);
            TextView v = toggle(label, n);
            a.add(line, v, 0, weekly ? 44 : 37, 0);
            v.setContentDescription(
                    weekly
                            ? Task.weekday(n, TextStyle.FULL, AppLanguage.current(a))
                            : a.getString(R.string.day_number, label));
        }
        if (monthly) a.add(grid, toggle(a.getString(R.string.month_end), 0), F, 38, 6);
        if (weekly) {
            LinearLayout fast = a.stack(true);
            a.put(grid, fast, 7);
            for (int k = 0; k < 3; k++) {
                int pick = k;
                if (k != 0) a.add(fast, new View(a), 5, 1, 0);
                TextView preset =
                        a.text(
                                new String[] {
                                            a.getString(R.string.weekdays),
                                            a.getString(R.string.weekend),
                                            a.getString(R.string.clear)
                                        }
                                        [k],
                                13,
                                PURPLE,
                                true);
                preset.setGravity(Gravity.CENTER);
                a.button(
                        preset,
                        SOFT,
                        11,
                        () -> {
                            t.picks.clear();
                            if (pick < 2)
                                for (int j = pick == 0 ? 1 : 6; j <= (pick == 0 ? 5 : 7); j++)
                                    t.picks.add(j);
                            drawChoices();
                            update();
                        });
                a.add(fast, preset, 0, 37, 0);
            }
        }
    }

    TextView toggle(String label, int n) {
        Task t = rule();
        TextView v = a.text(label, 14, INK, true);
        v.setGravity(Gravity.CENTER);
        paint(v, t.picks.contains(n));
        v.setOnClickListener(
                x -> {
                    if (!t.picks.add(n)) t.picks.remove(n);
                    paint(v, t.picks.contains(n));
                    update();
                });
        return v;
    }

    TextView rangeBtn(boolean first) {
        Task t = rule();
        TextView v =
                a.btn(
                        "",
                        BG,
                        INK,
                        () -> {
                            LocalDate startDate = LocalDate.parse(t.day);
                            LocalDate lower =
                                    first ? today : (startDate.isAfter(today) ? startDate : today);
                            LocalDate focus =
                                    first
                                            ? startDate
                                            : t.until.isEmpty() ? lower : LocalDate.parse(t.until);
                            if (focus.isBefore(lower)) focus = lower;
                            DatePickerDialog picker =
                                    new DatePickerDialog(
                                            a,
                                            (view, y, m, d) -> {
                                                String date = LocalDate.of(y, m + 1, d).toString();
                                                if (first) t.day = date;
                                                else t.until = date;
                                                update();
                                            },
                                            focus.getYear(),
                                            focus.getMonthValue() - 1,
                                            focus.getDayOfMonth());
                            picker.getDatePicker()
                                    .setMinDate(
                                            lower.atStartOfDay(ZoneId.systemDefault())
                                                    .toInstant()
                                                    .toEpochMilli());
                            picker.setButton(
                                    DialogInterface.BUTTON_POSITIVE,
                                    a.getString(R.string.ok),
                                    picker);
                            picker.setButton(
                                    DialogInterface.BUTTON_NEGATIVE,
                                    a.getString(R.string.cancel),
                                    picker);
                            picker.show();
                        });
        v.setTextSize(14);
        a.pad(v, 10, 8);
        v.setMinHeight(a.dp(43));
        return v;
    }

    private String shortWeekday(int day) {
        String name = Task.weekday(day, TextStyle.SHORT, AppLanguage.current(a));
        return name.substring(0, Math.min(2, name.length()));
    }

    void calendar() {
        Task t = rule();
        LinearLayout head = a.stack(true);
        TextView prev =
                a.btn(
                        "‹",
                        SOFT,
                        PURPLE,
                        () -> {
                            page = page.minusMonths(1);
                            render();
                        });
        TextView next =
                a.btn(
                        "›",
                        SOFT,
                        PURPLE,
                        () -> {
                            page = page.plusMonths(1);
                            render();
                        });
        prev.setContentDescription(a.getString(R.string.prev_month));
        next.setContentDescription(a.getString(R.string.next_month));
        prev.setEnabled(page.isAfter(YearMonth.from(today)));
        prev.setAlpha(prev.isEnabled() ? 1 : 0.35f);
        a.add(head, prev, 44, 44, 0);
        TextView title = a.text(page.format(a.dateFormat(R.string.month_date)), 16, INK, true);
        title.setGravity(Gravity.CENTER);
        a.add(head, title, 0, W, 0);
        a.add(head, next, 44, 44, 0);
        a.put(body, head, 8);
        LinearLayout row = a.stack(true);
        a.put(body, row, 8);
        for (int day = 1; day <= 7; day++) {
            TextView v = a.text(shortWeekday(day), 12, MUTED, false);
            v.setGravity(Gravity.CENTER);
            a.add(row, v, 0, 22, 0);
        }
        int offset = page.atDay(1).getDayOfWeek().getValue() - 1;
        int cells = (offset + page.lengthOfMonth() + 6) / 7 * 7;
        for (int i = 0; i < cells; i++) {
            if (i % 7 == 0) {
                row = a.stack(true);
                a.put(body, row, 4);
            } else a.add(row, new View(a), 4, 1, 0);
            int d = i - offset + 1;
            if (d < 1 || d > page.lengthOfMonth()) {
                a.add(row, new View(a), 0, 1, 0);
                continue;
            }
            LocalDate date = page.atDay(d);
            TextView cell = a.text("" + d, 14, INK, true);
            cell.setGravity(Gravity.CENTER);
            cell.setContentDescription(a.dateLabel(date));
            if (date.isBefore(today)) cell.setAlpha(0.28f);
            else {
                paint(cell, t.dates.contains(date));
                cell.setOnClickListener(
                        v -> {
                            if (!t.dates.add(date)) t.dates.remove(date);
                            paint(cell, t.dates.contains(date));
                            update();
                        });
            }
            a.add(row, cell, 0, 38, 0);
        }
        LinearLayout controls = a.stack(true);
        caption = a.text("", 13, MUTED, false);
        a.add(controls, caption, 0, W, 0);
        TextView clear =
                a.btn(
                        a.getString(R.string.clear),
                        SOFT,
                        PURPLE,
                        () -> {
                            t.dates.clear();
                            render();
                        });
        clear.setTextSize(14);
        a.add(controls, clear, 65, 41, 0);
        a.put(body, controls, 10);
    }

    String error() {
        Task t = rule();
        if (mode == DATES) return t.dates.isEmpty() ? a.getString(R.string.pick_dates) : null;
        if (t.every < 1 || t.every > maximum())
            return a.getString(R.string.interval_error, maximum());
        if (mode == HOURS && t.stop >= 0 && t.stop <= t.minute)
            return a.getString(R.string.window_error);
        if (mode != HOURS
                && mode != DAYS
                && (t.picks.isEmpty() || mode == PATTERN && t.picks.first() > t.every))
            return mode == WEEKS
                    ? a.getString(R.string.pick_weekday)
                    : a.getString(R.string.pick_day);
        if (!t.until.isEmpty() && LocalDate.parse(t.until).isBefore(LocalDate.parse(t.day)))
            return a.getString(R.string.end_error);
        if (mode == HOURS
                && t.hourAtOrAfter(
                                System.currentTimeMillis() / 60000 * 60000, ZoneId.systemDefault())
                        == Long.MAX_VALUE) return a.getString(R.string.time_error);
        if (t.nextOnOrAfter(today) == null) return a.getString(R.string.date_error);
        return null;
    }

    void update() {
        Task t = rule();
        if (mode != DATES) {
            start.setText(
                    a.getString(R.string.start) + a.dateLabel(LocalDate.parse(t.day)) + "    ›");
            end.setText(
                    a.getString(R.string.end)
                            + (t.until.isEmpty()
                                    ? a.getString(R.string.no_end)
                                    : a.dateLabel(LocalDate.parse(t.until)))
                            + "    ›");
        } else
            caption.setText(
                    a.getResources()
                            .getQuantityString(
                                    R.plurals.dates_selected, t.dates.size(), t.dates.size()));
        if (mode == HOURS) {
            firstTime.setText(
                    (t.stop < 0 ? a.getString(R.string.first) : a.getString(R.string.from))
                            + Task.format(t.minute)
                            + "  ›");
            lastTime.setVisibility(t.stop < 0 ? View.GONE : View.VISIBLE);
            if (t.stop >= 0)
                lastTime.setText(a.getString(R.string.until) + Task.format(t.stop) + "  ›");
            explain.setText(
                    t.stop < 0
                            ? a.getString(R.string.overnight)
                            : t.stop - t.minute < t.every * 60L
                                    ? a.getString(R.string.short_window)
                                    : a.getString(R.string.within_window));
        }
        String invalid = error();
        preview.setTextColor(invalid == null ? PURPLE : RED);
        preview.setText(invalid == null ? a.preview(t, today) : invalid);
        apply.setEnabled(invalid == null);
        apply.setAlpha(invalid == null ? 1 : .45f);
    }
}
