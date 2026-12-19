package com.nosoeugyub.catmergetown.firebase;

import java.util.Calendar;
import java.util.GregorianCalendar;

final class CmtAge {
    private CmtAge() {}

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
