package cn.jinribizuo.daily;

import java.time.*;
import java.time.format.TextStyle;
import java.util.*;

final class Plan {
    static final class Task {
        String id = UUID.randomUUID().toString(), title = "", done = "", day = "";
        int minute;
        long last;
        static final int DAYS = 0, WEEKS = 1, MONTHS = 2, PATTERN = 3, DATES = 4, HOURS = 5;
        int stop = -1; // inclusive end of daily window, or -1 for continuous
        long since = 0; // do not replay occurrences before an hourly rule was saved
        long slot = Long.MAX_VALUE; // transient occurrence, never persisted

        boolean hourly() {
            return unit == HOURS;
        }

        int every = 1, unit = DAYS;
        String until = "";
        final TreeSet<Integer> picks = new TreeSet<>();
        final TreeSet<LocalDate> dates = new TreeSet<>();

        void copyRule(Task src) {
            if (src == this) return;
            stop = src.stop;
            every = src.every;
            unit = src.unit;
            day = src.day;
            until = src.until;
            picks.clear();
            picks.addAll(src.picks);
            dates.clear();
            dates.addAll(src.dates);
        }

        static String weekday(int number, TextStyle style, Locale locale) {
            return DayOfWeek.of(number).getDisplayName(style, locale);
        }

        String frequency(Locale locale) {
            if ("zh".equals(locale.getLanguage())) return chineseFrequency();
            if (hourly()) return every == 1 ? "Hourly" : "Every " + every + " hours";
            if (unit == DATES) return "Selected dates";
            if (unit == PATTERN)
                return every
                        + "-day cycle · "
                        + picks.size()
                        + (picks.size() == 1 ? " day" : " days")
                        + " selected";
            if (unit == DAYS)
                return every == 0
                        ? "Today only"
                        : every == 1 ? "Daily" : "Every " + every + " days";
            boolean weekly = unit == WEEKS;
            String base =
                    every == 1
                            ? (weekly ? "Weekly" : "Monthly")
                            : "Every " + every + (weekly ? " weeks" : " months");
            if (!weekly && picks.size() > 4) return base + " · " + picks.size() + " dates";
            StringJoiner names = new StringJoiner(", ");
            for (int n : picks) {
                if (n == 0) continue;
                names.add(weekly ? weekday(n, TextStyle.SHORT, locale) : Integer.toString(n));
            }
            if (!weekly && picks.contains(0)) names.add("last day");
            return base + " · " + names;
        }

        private String chineseFrequency() {
            if (hourly()) return every == 1 ? "每小时" : "每 " + every + " 小时";
            if (unit == DATES) return "指定日期";
            if (unit == PATTERN) return every + " 天循环 · 选 " + picks.size() + " 天";
            if (unit == DAYS) {
                if (every == 0) return "仅今天";
                return every == 1 ? "每天" : "每 " + every + " 天";
            }
            boolean weekly = unit == WEEKS;
            String base =
                    every == 1 ? (weekly ? "每周" : "每月") : "每 " + every + (weekly ? " 周" : " 个月");
            if (!weekly && picks.size() > 4) return base + " · " + picks.size() + " 个日期";
            StringJoiner names = new StringJoiner("、");
            for (int n : picks) {
                if (n == 0) continue;
                names.add(
                        weekly ? weekday(n, TextStyle.SHORT, Locale.SIMPLIFIED_CHINESE) : n + "日");
            }
            if (!weekly && picks.contains(0)) names.add("最后一天");
            return base + " · " + names;
        }

        static LocalDate localDay(long millis, ZoneId zone) {
            return Instant.ofEpochMilli(millis).atZone(zone).toLocalDate();
        }

        static String clock(long millis, ZoneId zone) {
            LocalTime time = Instant.ofEpochMilli(millis).atZone(zone).toLocalTime();
            return format(time.getHour() * 60 + time.getMinute());
        }

        static String format(int minutes) {
            return String.format(Locale.ROOT, "%02d:%02d", minutes / 60, minutes % 60);
        }

        // Continuous rules use elapsed hours. Daytime rules restart at local time each day.
        long hourAtOrAfter(long from, ZoneId zone) {
            if (every <= 0 || every > 9999 || (stop >= 0 && stop < minute)) return Long.MAX_VALUE;
            from = Math.max(from, since);
            LocalDate start = LocalDate.parse(day);
            LocalDate date = localDay(from, zone);
            if (date.isBefore(start)) date = start;
            long origin = at(stop < 0 ? start : date, zone);
            long step = every * 3600000L;
            long next = origin + Math.max(0, (from - origin + step - 1) / step) * step;
            if (stop >= 0 && next > windowEnd(date, zone)) next = at(date.plusDays(1), zone);
            return !until.isEmpty() && localDay(next, zone).isAfter(LocalDate.parse(until))
                    ? Long.MAX_VALUE
                    : next;
        }

        long windowEnd(LocalDate date, ZoneId zone) {
            if (stop < 0) return date.plusDays(1).atStartOfDay(zone).toInstant().toEpochMilli() - 1;
            return date.atTime(stop / 60, stop % 60).atZone(zone).toInstant().toEpochMilli()
                    + 59999;
        }

        long roundAt(long now, ZoneId zone) {
            LocalDate date = localDay(now, zone);
            long first = hourAtOrAfter(date.atStartOfDay(zone).toInstant().toEpochMilli(), zone);
            if (first > now) return first;
            long step = every * 3600000L;
            return first + (Math.min(now, windowEnd(date, zone)) - first) / step * step;
        }

        long following(ZoneId zone) {
            return slot == Long.MAX_VALUE ? Long.MAX_VALUE : hourAtOrAfter(slot + 1, zone);
        }

        String key(LocalDate date) {
            return hourly() ? "h" + slot : date.toString();
        }

        int order() {
            return hourly() && slot != Long.MAX_VALUE
                    ? Instant.ofEpochMilli(slot)
                                    .atZone(ZoneId.systemDefault())
                                    .toLocalTime()
                                    .toSecondOfDay()
                            / 60
                    : minute;
        }

        LocalDate nextOnOrAfter(LocalDate date) {
            if (hourly()) {
                ZoneId zone = ZoneId.systemDefault();
                long next = hourAtOrAfter(date.atStartOfDay(zone).toInstant().toEpochMilli(), zone);
                return next == Long.MAX_VALUE ? null : localDay(next, zone);
            }
            if (unit == DATES) return dates.ceiling(date);
            LocalDate first = LocalDate.parse(day);
            LocalDate from = date.isBefore(first) ? first : date;
            LocalDate end = until.isEmpty() ? null : LocalDate.parse(until);
            if (end != null && end.isBefore(from)) return null;
            LocalDate n = find(first, from);
            return n != null && end != null && n.isAfter(end) ? null : n;
        }

        private LocalDate find(LocalDate first, LocalDate from) {
            long passed = from.toEpochDay() - first.toEpochDay();
            if (every <= 0) return passed == 0 ? first : null;
            if (unit == DAYS) return from.plusDays((every - passed % every) % every);
            if (picks.isEmpty()) return null;
            if (unit == PATTERN) {
                int index = (int) (passed % every) + 1;
                Integer n = picks.ceiling(index);
                return from.plusDays((n == null || n > every ? every + picks.first() : n) - index);
            }
            if (unit == WEEKS) {
                LocalDate monday = first.minusDays(first.getDayOfWeek().getValue() - 1);
                long w = (from.toEpochDay() - monday.toEpochDay()) / 7;
                long base = w - w % every;
                if (w == base) {
                    Integer n = picks.ceiling(from.getDayOfWeek().getValue());
                    if (n != null) return monday.plusWeeks(base).plusDays(n - 1);
                }
                return monday.plusWeeks(base + every).plusDays(picks.first() - 1);
            }
            YearMonth origin = YearMonth.from(first);
            long elapsed =
                    java.time.temporal.ChronoUnit.MONTHS.between(origin, YearMonth.from(from));
            long offset = elapsed + (every - elapsed % every) % every;
            // Gregorian dates repeat after 4800 months. Reject impossible combinations.
            for (int i = 0; i <= 4800; i++, offset += every) {
                YearMonth m = origin.plusMonths(offset);
                int min = offset == elapsed ? from.getDayOfMonth() : 1;
                Integer selected = picks.ceiling(min);
                if (selected != null && selected <= m.lengthOfMonth()) return m.atDay(selected);
                if (picks.contains(0)) return m.atEndOfMonth();
                if (i > 0 && ((long) i * every) % 4800 == 0) break;
            }
            return null;
        }

        boolean finished(LocalDate date) {
            return done.equals(key(date));
        }

        boolean active(LocalDate date) {
            return date.equals(nextOnOrAfter(date));
        }

        String time() {
            return format(order());
        }

        long at(LocalDate date, ZoneId zone) {
            return date.atTime(minute / 60, minute % 60).atZone(zone).toInstant().toEpochMilli();
        }
    }

    final ArrayList<Task> tasks = new ArrayList<>();
    int gap = 3;
    boolean enabled = true;

    static final class Result {
        final List<Task> hourlyDue = new ArrayList<>();
        final List<Task> overdue = new ArrayList<>();
        long next = Long.MAX_VALUE;
        boolean alert;
        long midnight;
    }

    Result calculate(long now, ZoneId zone) {
        LocalDate date = Instant.ofEpochMilli(now).atZone(zone).toLocalDate();
        Result r = new Result();
        r.midnight = date.plusDays(1).atStartOfDay(zone).toInstant().toEpochMilli();

        long repeat = gap * 60000L;
        for (Task t : tasks) {
            if (t.hourly()) {
                t.slot = t.roundAt(now, zone);
                if (!enabled || t.slot == Long.MAX_VALUE) continue;
                if (t.slot > now && !t.finished(date)) {
                    r.next = Math.min(r.next, t.slot);
                } else {
                    r.next = Math.min(r.next, t.following(zone));
                    if (t.slot <= now
                            && !t.finished(date)
                            && t.last != t.slot
                            && now <= t.windowEnd(date, zone)) r.hourlyDue.add(t);
                }
                continue;
            }
            if (!enabled) continue;
            LocalDate planned = t.nextOnOrAfter(date);
            if (planned == null) continue;
            if (planned.isAfter(date)) {
                r.next = Math.min(r.next, t.at(planned, zone));
                continue;
            }
            LocalDate following = t.nextOnOrAfter(date.plusDays(1));
            if (following != null) r.next = Math.min(r.next, t.at(following, zone));
            if (t.finished(date)) continue;
            long due = t.at(date, zone);
            if (due > now) {
                r.next = Math.min(r.next, due);
                continue;
            }
            r.overdue.add(t);
            if (t.last < due || t.last > now || now - t.last >= repeat) r.alert = true;
        }
        if (!r.overdue.isEmpty()) {
            r.overdue.sort(Comparator.comparingInt(t -> t.minute));
            // Each combined alert covers every outstanding task. Never replay missed intervals.
            long next = now + repeat;
            if (!r.alert) for (Task t : r.overdue) next = Math.min(next, t.last + repeat);
            if (next < r.midnight) r.next = Math.min(r.next, next);
        }
        return r;
    }
}
