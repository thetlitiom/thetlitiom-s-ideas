package cn.jinribizuo.daily;

import android.app.*;
import android.content.*;
import android.os.Build;

import cn.jinribizuo.daily.Plan.Task;

import org.json.*;

import java.time.*;

public final class Reminder extends BroadcastReceiver {
    static final String CHANNEL = "daily_v1";
    static final int FLAGS = PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT;

    static SharedPreferences prefs(Context c) {
        return c.getSharedPreferences("daily", 0);
    }

    static Plan read(Context c) {
        SharedPreferences s = prefs(c);
        Plan p = new Plan();
        p.enabled = s.getBoolean("enabled", true);
        p.gap = s.getInt("gap", 3);
        LocalDate today = LocalDate.now();
        try {
            JSONArray a = new JSONArray(s.getString("tasks", "[]"));
            for (int i = 0; i < a.length(); i++) {
                JSONObject o = a.getJSONObject(i);
                Task t = new Task();
                t.id = o.getString("id");
                t.title = o.getString("title");
                t.minute = o.getInt("minute");
                t.every = o.optInt("every", o.optBoolean("daily", true) ? 1 : 0);
                t.day = o.getString("day");
                t.done = o.optString("done");
                t.last = o.optLong("last");
                t.since = o.optLong("since", 0);
                t.stop = o.optInt("stop", -1);
                t.unit = o.optInt("unit", Task.DAYS);
                t.until = o.optString("until", "");
                JSONArray picks = o.optJSONArray("picks"), dates = o.optJSONArray("dates");
                if (picks != null)
                    for (int n = 0; n < picks.length(); n++) t.picks.add(picks.getInt(n));
                if (dates != null)
                    for (int n = 0; n < dates.length(); n++)
                        t.dates.add(LocalDate.parse(dates.getString(n)));
                if (t.nextOnOrAfter(today) != null) p.tasks.add(t);
            }
        } catch (JSONException e) {
            throw new IllegalStateException(e);
        }
        return p;
    }

    static void save(Context c, Plan p) {
        JSONArray a = new JSONArray();
        try {
            for (Task t : p.tasks) {
                JSONArray dates = new JSONArray();
                for (LocalDate date : t.dates) dates.put(date.toString());
                a.put(
                        new JSONObject()
                                .put("id", t.id)
                                .put("title", t.title)
                                .put("minute", t.minute)
                                .put("every", t.every)
                                .put("day", t.day)
                                .put("since", t.since)
                                .put("stop", t.stop)
                                .put("unit", t.unit)
                                .put("until", t.until)
                                .put("picks", new JSONArray(t.picks))
                                .put("dates", dates)
                                .put("done", t.done)
                                .put("last", t.last));
            }
        } catch (JSONException e) {
            throw new IllegalStateException(e);
        }
        prefs(c).edit()
                .putString("tasks", a.toString())
                .putInt("gap", p.gap)
                .putBoolean("enabled", p.enabled)
                .apply();
    }

    static boolean exact(Context c) {
        return Build.VERSION.SDK_INT < 31
                || c.getSystemService(AlarmManager.class).canScheduleExactAlarms();
    }

    static NotificationManager manager(Context c) {
        NotificationManager nm = c.getSystemService(NotificationManager.class);
        NotificationChannel existing = nm.getNotificationChannel(CHANNEL);
        if (existing == null
                || !c.getString(R.string.channel_name).contentEquals(existing.getName())) {
            NotificationChannel ch =
                    new NotificationChannel(
                            CHANNEL,
                            c.getString(R.string.channel_name),
                            NotificationManager.IMPORTANCE_HIGH);
            ch.setDescription(c.getString(R.string.channel_help));
            ch.enableVibration(true);
            ch.setVibrationPattern(new long[] {0, 350, 120, 350, 120, 500});
            nm.createNotificationChannel(ch);
        }
        return nm;
    }

    static boolean allowed(Context c) {
        NotificationManager n = manager(c);
        return n.areNotificationsEnabled() && n.getNotificationChannel(CHANNEL).getImportance() > 0;
    }

    static Notification.Builder builder(Context c) {
        Intent open =
                new Intent(c, Main.class)
                        .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP | Intent.FLAG_ACTIVITY_SINGLE_TOP);
        return new Notification.Builder(c, CHANNEL)
                .setSmallIcon(R.drawable.notice)
                .setColor(0xff5146d8)
                .setVisibility(Notification.VISIBILITY_PRIVATE)
                .setCategory(Notification.CATEGORY_REMINDER)
                .setContentIntent(PendingIntent.getActivity(c, 0, open, FLAGS))
                .setAutoCancel(true);
    }

    static void test(Context c) {
        manager(c)
                .notify(
                        2,
                        builder(c)
                                .setContentTitle(c.getString(R.string.test_title))
                                .setContentText(c.getString(R.string.test_text))
                                .setTimeoutAfter(15000)
                                .build());
    }

    private static void notifyDue(Context c, Plan.Result r, long now, boolean silent) {
        int count = r.overdue.size();
        Task first = r.overdue.get(0);
        String title =
                count == 1
                        ? c.getString(R.string.due_at, first.time())
                        : c.getString(R.string.overdue_count, count);
        StringBuilder body = new StringBuilder();
        for (int i = 0; i < Math.min(6, count); i++) {
            Task t = r.overdue.get(i);
            if (i > 0) body.append('\n');
            if (count > 1) body.append(t.time()).append("  ");
            body.append(t.title);
        }
        if (count > 6) body.append("\n…");
        Notification.Builder b =
                builder(c)
                        .setContentTitle(title)
                        .setContentText(first.title)
                        .setStyle(new Notification.BigTextStyle().bigText(body.toString()))
                        .setTimeoutAfter(Math.max(1, r.midnight - now))
                        .setOnlyAlertOnce(silent);
        if (count == 1) {
            Intent complete =
                    new Intent(c, Reminder.class)
                            .setAction("done." + first.id + "." + LocalDate.now());
            PendingIntent pi = PendingIntent.getBroadcast(c, 1, complete, FLAGS);
            b.addAction(
                    new Notification.Action.Builder(
                                    (android.graphics.drawable.Icon) null,
                                    c.getString(R.string.mark_done),
                                    pi)
                            .build());
        }
        manager(c).notify(1, b.build());
    }

    private static void notifyHourly(Context c, Task t, Plan.Result r, long now, boolean silent) {
        ZoneId zone = ZoneId.systemDefault();
        NotificationManager nm = manager(c);
        Intent complete = new Intent(c, Reminder.class).setAction("round." + t.id + "." + t.slot);
        PendingIntent pi = PendingIntent.getBroadcast(c, 3, complete, FLAGS);
        long expires = Math.min(t.following(zone), r.midnight);
        Notification.Builder b =
                builder(c)
                        .setContentTitle(t.title)
                        .setContentText(t.time() + "  ·  " + t.frequency(AppLanguage.current(c)))
                        .setWhen(t.slot)
                        .setOnlyAlertOnce(silent)
                        .setTimeoutAfter(Math.max(1, expires - now))
                        .addAction(
                                new Notification.Action.Builder(
                                                (android.graphics.drawable.Icon) null,
                                                c.getString(R.string.round_complete),
                                                pi)
                                        .build());
        nm.notify(t.id, 3, b.build());
    }

    // Replace visible alerts in place. Never replay a dismissed alert or reset its schedule.
    static void refreshLanguage(Context c) {
        if (!allowed(c)) return;
        Plan p = read(c);
        if (!p.enabled) return;
        long now = System.currentTimeMillis();
        Plan.Result r = p.calculate(now, ZoneId.systemDefault());
        for (android.service.notification.StatusBarNotification n :
                manager(c).getActiveNotifications()) {
            if (n.getId() == 1 && !r.overdue.isEmpty()) {
                notifyDue(c, r, now, true);
            } else if (n.getId() == 3) {
                for (Task t : p.tasks) {
                    if (t.hourly()
                            && t.id.equals(n.getTag())
                            && t.slot == n.getNotification().when) {
                        notifyHourly(c, t, r, now, true);
                        break;
                    }
                }
            }
        }
    }

    private static boolean handleHours(
            Context c, Plan p, Plan.Result r, long now, boolean allowed) {
        NotificationManager nm = manager(c);
        ZoneId zone = ZoneId.systemDefault();
        boolean changed = false;
        for (android.service.notification.StatusBarNotification n : nm.getActiveNotifications()) {
            if (n.getId() != 3 || n.getTag() == null) continue;
            boolean keep = false;
            if (allowed && p.enabled)
                for (Task t : p.tasks) {
                    if (!t.hourly() || !n.getTag().equals(t.id)) continue;
                    keep =
                            t.slot != Long.MAX_VALUE
                                    && t.slot == n.getNotification().when
                                    && t.slot <= now
                                    && !t.finished(LocalDate.now())
                                    && now <= t.windowEnd(LocalDate.now(), zone);
                    break;
                }
            if (!keep) nm.cancel(n.getTag(), 3);
        }
        if (allowed)
            for (Task t : r.hourlyDue) {
                notifyHourly(c, t, r, now, false);
                t.last = t.slot;
                changed = true;
            }
        return changed;
    }

    // All updates run on the application main thread, including broadcast actions.
    static void sync(Context c, Plan p, boolean changed) {
        long now = System.currentTimeMillis();
        Plan.Result r = p.calculate(now, ZoneId.systemDefault());
        NotificationManager nm = manager(c);
        boolean canNotify = allowed(c);
        boolean hoursChanged = handleHours(c, p, r, now, canNotify);
        if (r.overdue.isEmpty() || !canNotify) nm.cancel(1);
        else if (r.alert) {
            notifyDue(c, r, now, false);
            for (Task t : r.overdue) t.last = now;
            changed = true;
        } else if (changed) {
            for (android.service.notification.StatusBarNotification n : nm.getActiveNotifications())
                if (n.getId() == 1) {
                    notifyDue(c, r, now, true);
                    break;
                }
        }
        if (changed || hoursChanged) save(c, p);
        AlarmManager am = c.getSystemService(AlarmManager.class);
        PendingIntent pi =
                PendingIntent.getBroadcast(
                        c, 0, new Intent(c, Reminder.class).setAction("tick"), FLAGS);
        if (r.next == Long.MAX_VALUE) {
            am.cancel(pi);
            return;
        }
        if (exact(c)) {
            try {
                am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, r.next, pi);
                return;
            } catch (SecurityException ignored) {
                /* Access may have changed. */
            }
        }
        am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, r.next, pi);
    }

    @Override
    public void onReceive(Context base, Intent i) {
        Context c = AppLanguage.localized(base);
        Plan p = read(c);
        String action = i.getAction();
        boolean changed = false;
        LocalDate today = LocalDate.now();
        for (Task t : p.tasks) {
            if (t.hourly()) {
                long now = System.currentTimeMillis();
                t.slot = t.roundAt(now, ZoneId.systemDefault());
                if (t.slot <= now && ("round." + t.id + "." + t.slot).equals(action)) {
                    t.done = t.key(today);
                    changed = true;
                }
                continue;
            }
            if (t.active(today) && ("done." + t.id + "." + today).equals(action)) {
                t.done = today.toString();
                changed = true;
            }
            if (Intent.ACTION_TIMEZONE_CHANGED.equals(action)
                    || Intent.ACTION_TIME_CHANGED.equals(action)) {
                t.last = 0;
                changed = true;
            }
        }
        sync(c, p, changed);
    }
}
