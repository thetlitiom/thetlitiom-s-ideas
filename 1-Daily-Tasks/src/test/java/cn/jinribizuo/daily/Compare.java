package cn.jinribizuo.daily;

import java.time.*;
import java.time.temporal.ChronoUnit;
import java.util.*;

class Compare {
    static LocalDate compare(Plan.Task t, LocalDate query) {
        LocalDate start = LocalDate.parse(t.day), end = LocalDate.parse(t.until);
        for (LocalDate d = query.isBefore(start) ? start : query;
                !d.isAfter(end);
                d = d.plusDays(1)) {
            long days = d.toEpochDay() - start.toEpochDay();
            boolean match = false;
            switch (t.unit) {
                case 0:
                    match = days % t.every == 0;
                    break;
                case 1:
                    match =
                            ((days + start.getDayOfWeek().getValue() - 1) / 7) % t.every == 0
                                    && t.picks.contains(d.getDayOfWeek().getValue());
                    break;
                case 2:
                    match =
                            ChronoUnit.MONTHS.between(start.withDayOfMonth(1), d.withDayOfMonth(1))
                                                    % t.every
                                            == 0
                                    && (t.picks.contains(d.getDayOfMonth())
                                            || d.getDayOfMonth() == d.lengthOfMonth()
                                                    && t.picks.contains(0));
                    break;
                case 3:
                    match = t.picks.contains((int) (days % t.every) + 1);
                    break;
            }
            if (match) return d;
        }
        return null;
    }

    public static void main(String[] args) {
        Random rng = new Random(8899);
        for (int i = 0; i < 10000; i++) {
            Plan.Task t = new Plan.Task();
            t.unit = i % 4;
            t.every = 1 + rng.nextInt(24);
            LocalDate from = LocalDate.of(2024, 1, 1).plusDays(rng.nextInt(2000));
            t.day = from.toString();
            t.until = from.plusDays(1200).toString();
            LocalDate query = from.plusDays(rng.nextInt(1300) - 40);
            for (int j = 0; j <= i % 5; j++)
                t.picks.add(
                        t.unit == 1
                                ? 1 + rng.nextInt(7)
                                : t.unit == 2 ? rng.nextInt(32) : 1 + rng.nextInt(t.every));
            if (!Objects.equals(t.nextOnOrAfter(query), compare(t, query)))
                throw new AssertionError(i);
        }
        System.out.println("10000 date comparisons passed");
    }
}
