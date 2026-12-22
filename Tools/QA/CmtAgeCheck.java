package com.nosoeugyub.catmergetown.firebase;
import java.util.Calendar;
import java.util.GregorianCalendar;
import java.util.TimeZone;
public class CmtAgeCheck {
    private static Calendar date(int y, int m, int d) {
        GregorianCalendar t = new GregorianCalendar(TimeZone.getTimeZone("Asia/Seoul"));
        t.clear();
        t.set(y,m-1,d,12,0,0);
        return t;
    }
    private static void check(int y,int m,int d,Calendar today,int expected) {
        if (CmtAge.at(y,m,d,today) != expected) throw new AssertionError("failed case " + y + "/" + m + "/" + d);
    }
    private static void require(boolean condition, String name) {
        if (!condition) throw new AssertionError(name);
    }
    public static void main(String[] args) {
        require(!CmtAge.canOfferYouthAds(12,true), "12 ineligible");
        require(!CmtAge.canOfferYouthAds(13,true), "13 must remain no-network");
        require(CmtAge.canOfferYouthAds(14,true), "14 can choose");
        require(CmtAge.canOfferYouthAds(18,true), "18 can choose");
        require(!CmtAge.canOfferYouthAds(19,true), "19 uses adult workflow");
        require(!CmtAge.canOfferYouthAds(17,false), "disabled flavor");
        require(CmtAge.mustReconfirmYouthAge(1,true), "legacy teen needs neutral recheck");
        require(!CmtAge.mustReconfirmYouthAge(1,false), "legacy teen unchanged in production");
        require(!CmtAge.mustReconfirmYouthAge(32,true), "known 13 must not re-prompt");
        require(!CmtAge.mustReconfirmYouthAge(68,true), "known youth demo choice persists");
        System.out.println("PASS: 10 youth eligibility and upgrade cases");
        require(CmtAge.canOfferClosedQaAds(0,true,true), "fresh eligible tester");
        require(CmtAge.canOfferClosedQaAds(1,true,true), "legacy not previously asked");
        require(CmtAge.canOfferClosedQaAds(68,true,true), "youth re-consent offer");
        require(!CmtAge.canOfferClosedQaAds(16,true,true), "known ineligible");
        require(!CmtAge.canOfferClosedQaAds(32,true,true), "known 13");
        require(!CmtAge.canOfferClosedQaAds(2,true,true), "adult decline");
        require(!CmtAge.canOfferClosedQaAds(10,true,true), "adult declined ads");
        require(!CmtAge.canOfferClosedQaAds(64,true,true), "youth decline/withdrawal");
        require(!CmtAge.canOfferClosedQaAds(0,false,true), "non-Play or AD ID present");
        require(!CmtAge.canOfferClosedQaAds(0,true,false), "no reviewed notice");
        System.out.println("PASS: 10 closed cohort opt-in restrictions");
        Calendar t = date(2026,12,19);
        check(2007,12,19,t,19);
        check(2007,12,20,t,18);
        check(2013,12,19,t,13);
        check(2013,12,20,t,12);
        check(2014,2,29,t,-1);
        check(2026,12,20,t,-1);
        check(0,0,0,t,-1);
        check(2010,1,0,t,-1);
        check(2010,13,1,t,-1);
        check(2008,2,29,date(2027,2,28),18);
        check(2008,2,29,date(2027,3,1),19);
        System.out.println("PASS: 11 age boundary and invalid-date cases");
    }
}