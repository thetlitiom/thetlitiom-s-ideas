package cn.jinribizuo.daily;

import cn.jinribizuo.daily.Plan.Task;

import java.time.*;
import java.util.Locale;

public class PlanTest {
    static final ZoneId zone = ZoneId.of("Asia/Shanghai");

    static long time(String hhmm) {
        return LocalDateTime.parse("2026-12-16T" + hhmm).atZone(zone).toInstant().toEpochMilli();
    }

    static void check(boolean condition, String name) {
        if (!condition) throw new AssertionError(name);
        System.out.println("PASS " + name);
    }

    static Task create(int hour, boolean daily) {
        Task t = new Task();
        t.minute = hour * 60;
        t.day = "2026-12-16";
        t.every = daily ? 1 : 0;
        return t;
    }

    static void checkLocalizedLabels() {
        Locale previous = Locale.getDefault();
        try {
            Locale.setDefault(Locale.JAPAN);
            Task t = create(8, false);
            check(t.frequency(Locale.ENGLISH).equals("Today only"), "one-time task label");
            check(
                    t.frequency(Locale.SIMPLIFIED_CHINESE).equals("仅今天"),
                    "Chinese one-time task label");
            t.every = 1;
            check(t.frequency(Locale.ENGLISH).equals("Daily"), "daily task label");
            check(t.frequency(Locale.SIMPLIFIED_CHINESE).equals("每天"), "Chinese daily task label");
            t.unit = Task.WEEKS;
            t.picks.add(1);
            t.picks.add(7);
            check(
                    t.frequency(Locale.ENGLISH).equals("Weekly · Mon, Sun"),
                    "English weekdays on a non-English device");
            check(t.frequency(Locale.SIMPLIFIED_CHINESE).equals("每周 · 周一、周日"), "Chinese weekdays");
            t.unit = Task.MONTHS;
            t.picks.add(0);
            t.every = 2;
            check(
                    t.frequency(Locale.ENGLISH).equals("Every 2 months · 1, 7, last day"),
                    "month-end label");
            check(
                    t.frequency(Locale.SIMPLIFIED_CHINESE).equals("每 2 个月 · 1日、7日、最后一天"),
                    "Chinese month-end label");
            t.unit = Task.PATTERN;
            t.picks.clear();
            t.picks.add(1);
            check(
                    t.frequency(Locale.ENGLISH).equals("2-day cycle · 1 day selected"),
                    "singular cycle label");
            check(
                    t.frequency(Locale.SIMPLIFIED_CHINESE).equals("2 天循环 · 选 1 天"),
                    "Chinese singular cycle label");
            t.unit = Task.DATES;
            check(t.frequency(Locale.ENGLISH).equals("Selected dates"), "calendar label");
            check(t.frequency(Locale.SIMPLIFIED_CHINESE).equals("指定日期"), "Chinese calendar label");
            t.unit = Task.HOURS;
            check(t.frequency(Locale.ENGLISH).equals("Every 2 hours"), "hourly interval label");
            check(
                    t.frequency(Locale.SIMPLIFIED_CHINESE).equals("每 2 小时"),
                    "Chinese hourly interval label");
            t.every = 1;
            check(t.frequency(Locale.ENGLISH).equals("Hourly"), "single hour label");
            check(
                    t.frequency(Locale.SIMPLIFIED_CHINESE).equals("每小时"),
                    "Chinese single hour label");
        } finally {
            Locale.setDefault(previous);
        }
    }

    public static void main(String[] args) {
        checkLocalizedLabels();
        Plan p = new Plan();
        check(p.calculate(time("11:00"), zone).next == Long.MAX_VALUE, "empty");
        Task daily = create(12, true);
        p.tasks.add(daily);
        Plan.Result before = p.calculate(time("11:59"), zone);
        check(before.next == time("12:00") && !before.alert, "first deadline");
        Plan.Result at = p.calculate(time("12:00"), zone);
        check(at.next == time("12:03") && at.alert, "default gap");
        daily.last = time("12:00");
        Plan.Result between = p.calculate(time("12:02"), zone);
        check(!between.alert && between.next == time("12:03"), "no duplicate on reopen");
        p.gap = 1;
        check(p.calculate(time("12:01"), zone).alert, "one minute");
        Task single = create(11, false);
        p.tasks.add(single);
        Plan.Result combined = p.calculate(time("12:05"), zone);
        check(
                combined.overdue.size() == 2 && combined.overdue.get(0) == single,
                "group in due order");
        daily.done = daily.day;
        check(p.calculate(time("12:05"), zone).overdue.size() == 1, "complete one");
        single.done = single.day;
        long tomorrow = time("12:00") + 86400000;
        Plan.Result allDone = p.calculate(time("12:05"), zone);
        check(allDone.next == tomorrow && allDone.overdue.isEmpty(), "complete all");
        Plan.Result next = p.calculate(tomorrow, zone);
        check(
                next.overdue.size() == 1 && next.overdue.get(0) == daily && next.alert,
                "daily reset and single expires");
        single.done = "";
        check(p.calculate(time("23:59"), zone).next == tomorrow, "no carryover");
        p.enabled = false;
        check(p.calculate(tomorrow, zone).next == Long.MAX_VALUE, "pause");
        p.enabled = true;
        p.tasks.clear();
        p.tasks.add(single);
        check(p.calculate(time("23:59"), zone).next == Long.MAX_VALUE, "last one-off expires");
        check(p.calculate(tomorrow, zone).overdue.isEmpty(), "yesterday ignored");
        p.tasks.clear();
        Task cycle = create(12, true);
        cycle.every = 3;
        p.tasks.add(cycle);
        LocalDate anchor = LocalDate.parse(cycle.day);
        long noon = time("12:00"), day = 86400000L;
        check(cycle.active(anchor) && p.calculate(noon, zone).alert, "first day");
        cycle.last = noon;
        check(p.calculate(noon + 60000, zone).alert, "nag pending cycle");
        check(p.calculate(noon + day, zone).next == noon + day * 3, "skipped day schedules next");
        check(
                !p.calculate(noon + day * 2, zone).alert && !cycle.active(anchor.plusDays(2)),
                "no alerts between");
        cycle.done = cycle.day;
        check(p.calculate(noon, zone).next == noon + day * 3, "checked schedules +3");
        check(p.calculate(noon + day * 3, zone).alert, "reactivates three days later");
        check(
                p.calculate(noon + day * 17, zone).next == noon + day * 18,
                "missed cycles across year");
        cycle.day = anchor.plusDays(5).toString();
        check(
                !cycle.active(anchor) && p.calculate(noon, zone).next == noon + day * 5,
                "future start");
        check(
                p.calculate(noon + day * 5, zone).next == noon + day * 5 + 60000,
                "future first reminder");
        p.tasks.add(create(14, true));
        check(p.calculate(noon, zone).next == time("14:00"), "daily task before future cycle");
        check(p.calculate(time("15:00"), zone).overdue.size() == 1, "future excluded from group");
        cycle.day = "2028-02-28";
        cycle.every = 2;
        check(
                cycle.nextOnOrAfter(LocalDate.of(2028, 2, 29)).equals(LocalDate.of(2028, 3, 1)),
                "leap day");
        cycle.every = 9999;
        check(
                cycle.nextOnOrAfter(LocalDate.of(2028, 2, 29))
                        .equals(LocalDate.of(2028, 2, 28).plusDays(9999)),
                "long interval");
        p.tasks.clear();
        p.tasks.add(create(9, true));
        ZoneId ny = ZoneId.of("America/New_York");
        long spring = LocalDate.of(2026, 3, 7).atTime(9, 0).atZone(ny).toInstant().toEpochMilli();
        p.tasks.get(0).day = p.tasks.get(0).done = "2026-03-07";
        check(p.calculate(spring, ny).next == spring + 23 * 3600000L, "DST shift");
        Task dst = p.tasks.get(0);
        dst.day = dst.done;
        dst.every = 2;
        check(p.calculate(spring, ny).next == spring + 47 * 3600000L, "DST custom cycle");
        Task t = create(12, true);
        p.tasks.clear();
        p.tasks.add(t);
        t.unit = Task.WEEKS;
        t.picks.add(1);
        t.picks.add(3);
        t.picks.add(5);
        check(t.active(anchor), "Wednesday this week");
        check(t.nextOnOrAfter(anchor.minusDays(3)).equals(anchor), "no earlier than start");
        check(
                t.nextOnOrAfter(anchor.plusDays(1)).equals(anchor.plusDays(2)),
                "Friday after Thursday");
        check(
                t.nextOnOrAfter(anchor.plusDays(3)).equals(anchor.plusDays(5)),
                "Monday after weekend");
        t.every = 2;
        check(
                t.nextOnOrAfter(anchor.plusDays(3)).equals(anchor.plusDays(12)),
                "skip alternating week");
        check(!t.active(anchor.plusWeeks(1)), "off week");
        check(t.active(anchor.plusWeeks(2)), "on week");
        t.done = t.day;
        check(p.calculate(noon, zone).next == noon + 2 * day, "done Wednesday schedules Friday");
        t.until = anchor.plusDays(2).toString();
        check(t.active(anchor.plusDays(2)), "inclusive end");
        check(t.nextOnOrAfter(anchor.plusDays(3)) == null, "no later occurrences");
        t.done = t.until;
        check(
                p.calculate(noon + 2 * day, zone).next == Long.MAX_VALUE,
                "completed final weekly date");
        t.until = "";
        t.every = 1;
        t.unit = Task.MONTHS;
        t.picks.clear();
        t.picks.add(31);
        check(
                t.nextOnOrAfter(LocalDate.of(2027, 2, 1)).equals(LocalDate.of(2027, 3, 31)),
                "short month skips");
        t.picks.add(0);
        check(
                t.nextOnOrAfter(LocalDate.of(2027, 2, 1)).equals(LocalDate.of(2027, 2, 28)),
                "month end normal");
        check(
                t.nextOnOrAfter(LocalDate.of(2028, 2, 1)).equals(LocalDate.of(2028, 2, 29)),
                "month end leap");
        t.picks.add(12);
        check(
                t.nextOnOrAfter(LocalDate.of(2027, 2, 1)).equals(LocalDate.of(2027, 2, 12)),
                "multi-date earliest");
        check(t.nextOnOrAfter(anchor).equals(LocalDate.of(2026, 12, 31)), "monthly skip prior");
        t.every = 2;
        check(
                t.nextOnOrAfter(LocalDate.of(2027, 1, 1)).equals(LocalDate.of(2027, 2, 12)),
                "alternate month");
        t.day = "2027-02-01";
        t.picks.clear();
        t.picks.add(31);
        t.every = 12;
        check(t.nextOnOrAfter(anchor) == null, "impossible annual date");
        t.picks.clear();
        t.picks.add(29);
        check(t.nextOnOrAfter(anchor).equals(LocalDate.of(2028, 2, 29)), "annual leap");
        t.day = anchor.toString();
        t.unit = Task.PATTERN;
        t.picks.clear();
        t.picks.add(1);
        t.picks.add(2);
        t.every = 3;
        check(
                t.active(anchor) && t.active(anchor.plusDays(1)) && !t.active(anchor.plusDays(2)),
                "two on one off");
        check(t.nextOnOrAfter(anchor.plusDays(302)).equals(anchor.plusDays(303)), "many cycles");
        t.picks.remove(1);
        check(t.nextOnOrAfter(anchor).equals(anchor.plusDays(1)), "skip first day in pattern");
        t.unit = Task.DATES;
        t.dates.add(anchor.plusDays(17));
        t.dates.add(anchor);
        t.dates.add(anchor.plusDays(17));
        check(t.dates.size() == 2 && t.active(anchor), "calendar dedup");
        check(
                t.nextOnOrAfter(anchor.plusDays(1)).equals(anchor.plusDays(17)),
                "calendar year crossing");
        check(t.nextOnOrAfter(anchor.plusDays(18)) == null, "calendar ends");
        t.done = t.day;
        check(p.calculate(noon, zone).next == noon + 17 * day, "calendar next alarm");
        p.gap = 7;
        check(
                p.calculate(noon + 17 * day, zone).next == noon + 17 * day + 420000,
                "custom gap in minutes");
        t.last = noon + 17 * day;
        check(
                !p.calculate(t.last + 419999, zone).alert
                        && p.calculate(t.last + 420000, zone).alert,
                "custom nag threshold");
        t.unit = Task.DAYS;
        t.every = 1;
        t.day = "2027-01-01";
        t.until = "2027-01-04";
        check(
                !t.active(anchor)
                        && t.active(LocalDate.of(2027, 1, 1))
                        && !t.active(LocalDate.of(2027, 1, 5)),
                "limited daily range");

        p.tasks.clear();
        Task h = create(8, true);
        h.unit = Task.HOURS;
        h.every = 2;
        p.tasks.add(h);
        long morning = time("08:00"), hr = 3600000L;
        Plan.Result pre = p.calculate(morning - 100, zone);
        check(
                h.slot == morning && pre.next == morning && pre.hourlyDue.isEmpty(),
                "before first hour");
        Plan.Result first = p.calculate(morning, zone);
        check(
                first.hourlyDue.size() == 1
                        && first.overdue.isEmpty()
                        && !first.alert
                        && first.next == morning + 2 * hr,
                "hour due standalone");
        h.last = h.slot;
        check(
                p.calculate(morning + 7 * 60000, zone).hourlyDue.isEmpty(),
                "no minute nudge for hourly");
        h.done = h.key(anchor);
        check(
                p.calculate(morning + hr, zone).next == morning + 2 * hr && h.finished(anchor),
                "complete just one round");
        String oldKey = h.key(anchor);
        check(
                p.calculate(morning + 2 * hr, zone).hourlyDue.size() == 1
                        && !h.finished(anchor)
                        && !oldKey.equals(h.key(anchor)),
                "stale completion rejected");
        h.last = h.slot;
        check(
                p.calculate(morning + 9 * hr, zone).hourlyDue.size() == 1
                        && h.slot == morning + 8 * hr,
                "skip missed hourly rounds");
        h.stop = 20 * 60;
        check(p.calculate(time("20:00"), zone).hourlyDue.size() == 1, "inclusive final hour");
        check(
                p.calculate(time("21:00"), zone).next == morning + day
                        && p.calculate(time("22:00"), zone).hourlyDue.isEmpty(),
                "no night alerts");
        check(p.calculate(morning + day, zone).hourlyDue.size() == 1, "morning restart");
        h.since = time("09:50");
        check(
                p.calculate(time("09:51"), zone).next == time("10:00") && h.slot == time("10:00"),
                "no old rounds on create");
        h.since = time("22:00");
        check(
                p.calculate(time("22:00"), zone).next == morning + day && h.slot == morning + day,
                "after window starts tomorrow");
        h.since = 0;
        h.until = h.day;
        check(p.calculate(time("20:01"), zone).next == Long.MAX_VALUE, "final day no next");
        h.until = "";
        h.stop = -1;
        h.minute = 22 * 60 + 15;
        h.every = 5;
        long late = time("22:15");
        check(p.calculate(late, zone).next == late + 5 * hr, "continuous across midnight");
        check(
                p.calculate(late + 2 * hr, zone).next == late + 5 * hr && h.slot == late + 5 * hr,
                "no reset at midnight");
        check(p.calculate(late + 5 * hr, zone).hourlyDue.size() == 1, "after midnight due");
        h.every = 37;
        check(p.calculate(late + day, zone).next == late + 37 * hr, "long hourly interval");
        h.every = 1;
        h.minute = 8 * 60;
        h.last = 0;
        h.done = "";
        p.calculate(morning - 1, zone);
        h.done = h.key(anchor);
        check(
                p.calculate(morning - 1, zone).next == morning + hr
                        && p.calculate(morning, zone).hourlyDue.isEmpty(),
                "early completion");
        h.done = "";
        p.tasks.add(create(8, true));
        Plan.Result mixed = p.calculate(morning, zone);
        check(
                mixed.next == morning + 420000
                        && mixed.hourlyDue.size() == 1
                        && mixed.overdue.size() == 1,
                "mixed with ordinary task");
        h.last = morning;
        check(
                p.calculate(morning + 420000, zone).hourlyDue.isEmpty(),
                "independent of ordinary nag");
        p.enabled = false;
        Plan.Result paused = p.calculate(morning + 2 * hr, zone);
        check(
                paused.next == Long.MAX_VALUE
                        && paused.hourlyDue.isEmpty()
                        && h.slot == morning + 2 * hr,
                "pause without losing current round");
        p.enabled = true;
        p.tasks.clear();
        p.tasks.add(h);
        h.day = "2026-03-07";
        h.minute = 22 * 60;
        h.every = 5;
        long dstNight =
                LocalDate.of(2026, 3, 7).atTime(22, 0).atZone(ny).toInstant().toEpochMilli();
        check(p.calculate(dstNight, ny).next == dstNight + 5 * hr, "elapsed hourly DST");
        check(Task.clock(dstNight + 5 * hr, ny).equals("04:00"), "DST clock after spring jump");
    }
}
