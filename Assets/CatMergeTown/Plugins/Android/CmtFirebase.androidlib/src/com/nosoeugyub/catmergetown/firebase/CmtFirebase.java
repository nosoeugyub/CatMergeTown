package com.nosoeugyub.catmergetown.firebase;

import android.content.Context;
import android.os.Bundle;
import android.util.Log;

import com.google.firebase.FirebaseApp;
import com.google.firebase.analytics.FirebaseAnalytics;
import com.google.firebase.crashlytics.FirebaseCrashlytics;

import java.util.ArrayList;
import java.util.List;

/** C# (FirebaseSink.cs) 이 부르는 다리. 설정 값(google_app_id)이 없으면 init 이 false 를 돌려주고 아무것도 보내지 않는다. */
public final class CmtFirebase {
    private static final String TAG = "CmtFirebase";
    private static FirebaseAnalytics analytics;
    private static FirebaseCrashlytics crashlytics;

    private CmtFirebase() { }

    public static boolean init(Context context) {
        try {
            Context app = context.getApplicationContext();
            if (FirebaseApp.getApps(app).isEmpty() && FirebaseApp.initializeApp(app) == null) {
                Log.i(TAG, "google-services 값이 없어 분석·오류 수집이 꺼져 있다");
                return false;
            }
            analytics = FirebaseAnalytics.getInstance(app);
            analytics.setAnalyticsCollectionEnabled(true);
            try {
                crashlytics = FirebaseCrashlytics.getInstance();
                crashlytics.setCrashlyticsCollectionEnabled(true);
            } catch (Throwable t) {
                Log.w(TAG, "크래시리틱스 없이 계속: " + t);
            }
            return true;
        } catch (Throwable t) {
            Log.w(TAG, "파이어베이스를 켜지 못했다: " + t);
            return false;
        }
    }

    /** kinds: 0 글자, 1 정수, 2 실수 (값은 글자로 온다). */
    public static void stop() {
        FirebaseAnalytics oldAnalytics = analytics;
        FirebaseCrashlytics oldCrashlytics = crashlytics;
        analytics = null;
        crashlytics = null;
        try {
            if (oldAnalytics != null) {
                oldAnalytics.setAnalyticsCollectionEnabled(false);
                oldAnalytics.resetAnalyticsData();
            }
        } finally {
            if (oldCrashlytics != null) {
                oldCrashlytics.setCrashlyticsCollectionEnabled(false);
                oldCrashlytics.deleteUnsentReports();
            }
        }
    }

    public static void logEvent(String name, String[] keys, String[] values, int[] kinds) {
        if (analytics == null) return;
        Bundle b = new Bundle();
        StringBuilder line = new StringBuilder(name);
        for (int i = 0; keys != null && i < keys.length; i++) {
            try {
                if (kinds[i] == 1) b.putLong(keys[i], Long.parseLong(values[i]));
                else if (kinds[i] == 2) b.putDouble(keys[i], Double.parseDouble(values[i]));
                else b.putString(keys[i], values[i]);
                line.append(' ').append(keys[i]).append('=').append(values[i]);
            } catch (NumberFormatException ignored) { }
        }
        analytics.logEvent(name, b);
        if (crashlytics != null) crashlytics.log(line.toString()); // 튕겼을 때 직전에 한 일
    }

    public static void setUserProperty(String name, String value) {
        if (analytics != null) analytics.setUserProperty(name, value);
    }

    public static void setKey(String key, String value) {
        if (crashlytics != null) crashlytics.setCustomKey(key, value);
    }

    /** 유니티 C# 예외·오류를 "앱이 꺼지지 않은 오류"로 보낸다. 스택은 유니티 로그 형식 그대로 온다. */
    public static void recordError(String message, String stack) {
        if (crashlytics == null) return;
        UnityError e = new UnityError(message);
        e.setStackTrace(parse(stack));
        crashlytics.recordException(e);
    }

    static StackTraceElement[] parse(String stack) {
        List<StackTraceElement> list = new ArrayList<>();
        if (stack != null) {
            for (String raw : stack.split("\n")) {
                String s = raw.trim();
                if (s.isEmpty()) continue;
                String file = "unknown";
                int lineNo = 0;
                int at = s.lastIndexOf("(at ");
                if (at >= 0) {
                    String loc = s.substring(at + 4).replace(")", "");
                    int colon = loc.lastIndexOf(':');
                    if (colon > 0) {
                        file = loc.substring(0, colon);
                        try { lineNo = Integer.parseInt(loc.substring(colon + 1).trim()); } catch (NumberFormatException ignored) { }
                    } else file = loc;
                }
                int paren = s.indexOf(" (");
                String head = paren > 0 ? s.substring(0, paren) : s;
                int colonCall = head.lastIndexOf(':');
                int dot = head.lastIndexOf('.');
                int cut = Math.max(colonCall, dot);
                String cls = cut > 0 ? head.substring(0, cut) : "Unity";
                String method = cut > 0 ? head.substring(cut + 1) : head;
                list.add(new StackTraceElement(cls, method, file, lineNo));
                if (list.size() >= 60) break;
            }
        }
        if (list.isEmpty()) list.add(new StackTraceElement("Unity", "unknown", "unknown", 0));
        return list.toArray(new StackTraceElement[0]);
    }

    /** 오류 목록에서 C# 오류를 구분하는 이름. */
    static final class UnityError extends RuntimeException {
        UnityError(String message) { super(message); }
    }
}
