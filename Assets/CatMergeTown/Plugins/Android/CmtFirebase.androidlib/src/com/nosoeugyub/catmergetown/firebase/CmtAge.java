package com.nosoeugyub.catmergetown.firebase;

import java.util.Calendar;
import java.util.GregorianCalendar;

final class CmtAge {
    private CmtAge() {}

    // Network ads never apply to age 13 in the Korean Alpha.
    static boolean canOfferYouthAds(int age, boolean youthDemoEnabled) {
        return youthDemoEnabled && age >= 14 && age < 19;
    }

    // Legacy TEEN was saved for all ages 13–18 and is ambiguous.
    static boolean mustReconfirmYouthAge(int savedDecision, boolean youthDemoEnabled) {
        return youthDemoEnabled && savedDecision == 1;
    }

    static boolean canOfferClosedQaAds(int previous, boolean playAndNoAdId, boolean reviewedNotice) {
        // Legacy 1 never asked for consent; unlike 2/10/64 it is not a decline.
        // Roster screening is external; known under-14 statuses are never eligible.
        return playAndNoAdId && reviewedNotice &&
            (previous == 0 || previous == 1 || previous == 6 || previous == 14 || previous == 68);
    }

    static int at(int year, int month, int day, Calendar today) {
        GregorianCalendar birth = new GregorianCalendar(today.getTimeZone());
        birth.clear();
        birth.setLenient(false);
        birth.set(year, month - 1, day);
        try {
            if (year < 1900 || birth.getTimeInMillis() > today.getTimeInMillis()) return -1;
        } catch (IllegalArgumentException e) {
            return -1;
        }
        int age = today.get(Calendar.YEAR) - year;
        int thisMonth = today.get(Calendar.MONTH) + 1;
        if (thisMonth < month || (thisMonth == month && today.get(Calendar.DAY_OF_MONTH) < day)) age--;
        return age;
    }
}
