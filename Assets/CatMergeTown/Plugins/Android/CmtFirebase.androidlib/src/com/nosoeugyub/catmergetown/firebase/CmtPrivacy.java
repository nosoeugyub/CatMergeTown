package com.nosoeugyub.catmergetown.firebase;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.net.Uri;
import android.text.InputFilter;
import android.text.InputType;
import android.util.AtomicFile;
import android.widget.CheckBox;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.util.Calendar;
import java.util.TimeZone;

public final class CmtPrivacy {
    private static final int LEGACY_TEEN = 1, ADULT = 2, ADS = 4, ANALYTICS = 8, INELIGIBLE = 16;
    private static final int AGE_13 = 32, YOUTH = 64, YOUTH_ADS = YOUTH | ADS;
    private static volatile int decision;
    private static final int CLOSED_NO_AGE_PROTECTED = 128, CLOSED_NO_AGE_ADS = 132;
    private static volatile boolean closedNoAge;
    private CmtPrivacy() {}

    // Play installation is necessary but does not identify a Play track.
    // This artifact must also stay on the pre-screened closed tester allowlist.
    public static boolean isClosedAdsEnvironment(Activity a) {
        try {
            String app = a.getPackageName();
            // If the merged manifest has AD_ID, do not call either network SDK.
            if (a.getPackageManager().checkPermission("com.google.android.gms.permission.AD_ID", app) == 0)
                return false;
            return "com.android.vending".equals(a.getPackageManager().getInstallerPackageName(app));
        } catch (RuntimeException e) { return false; }
    }

    private static AtomicFile closedRecord(Activity a) {
        return new AtomicFile(new File(a.getNoBackupFilesDir(), "cmt-closed-no-age-qa-v1"));
    }

    public static void startClosedNoAge(Activity a, String url) {
        a.runOnUiThread(() -> {
            if (a.isFinishing() || a.isDestroyed()) { decision = -2; return; }
            closedNoAge = true;
            int legacy = readByte(new AtomicFile(new File(a.getNoBackupFilesDir(), "cmt-closed-privacy-v1")));
            if (legacy == INELIGIBLE) { showIneligible(a); return; }
            AtomicFile record = closedRecord(a);
            int saved = readByte(record);
            boolean link = url != null && !url.isEmpty();
            boolean offer = CmtAge.canOfferClosedQaAds(legacy, isClosedAdsEnvironment(a), link);
            if (saved == CLOSED_NO_AGE_PROTECTED || (saved == CLOSED_NO_AGE_ADS && offer)) {
                decision = saved;
                return;
            }
            AlertDialog.Builder builder = new AlertDialog.Builder(a).setTitle("비공개 테스트 개인정보 안내")
                .setMessage(offer
                    ? "기본 플레이는 광고에 동의하지 않아도 가능합니다. 원하실 때 Google의 비맞춤 보상형 테스트 광고를 이용할 수 있습니다. Google이 IP 주소 및 광고 이용·진단 정보를 처리할 수 있습니다. 게임 이용 분석과 오류 보고는 사용하지 않습니다."
                    : "기본 게임만 이용합니다. 이 환경에서는 광고, 게임 이용 분석 및 오류 보고를 실행하지 않습니다.")
                .setCancelable(false)
                .setNegativeButton(offer ? "광고 없이 계속" : "확인", (d,w) -> {
                    if (!offer || !save(record, CLOSED_NO_AGE_PROTECTED)) decision = CLOSED_NO_AGE_PROTECTED;
                });
            if (link) builder.setNeutralButton("개인정보처리방침", null);
            if (offer) builder.setPositiveButton("테스트 광고 동의", (d,w) -> {
                if (!save(record, CLOSED_NO_AGE_ADS)) decision = CLOSED_NO_AGE_PROTECTED;
            });
            AlertDialog dialog = builder.create();
            if (link) dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_NEUTRAL).setOnClickListener(v -> {
                try { a.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url))); }
                catch (RuntimeException e) { Toast.makeText(a, "개인정보처리방침을 열 수 없습니다.", Toast.LENGTH_SHORT).show(); }
            }));
            dialog.show();
        });
    }

    private static int readByte(AtomicFile record) {
        try {
            byte[] bytes = record.readFully();
            return bytes.length == 1 ? bytes[0] & 255 : 0;
        } catch (IOException ignored) { return 0; }
    }

    public static int getDecision() { return decision; }

    public static void start(Activity activity, String policyUrl, String youthPolicyUrl) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed()) { decision = -2; return; }
            // Do not restore eligibility or consent onto another device.
            AtomicFile record = new AtomicFile(new File(activity.getNoBackupFilesDir(), "cmt-closed-privacy-v1"));
            int saved = 0;
            try {
                byte[] bytes = record.readFully();
                if (bytes.length == 1) saved = bytes[0];
            } catch (IOException ignored) { }
            final boolean youthEnabled = youthPolicyUrl != null && !youthPolicyUrl.isEmpty();
            if (saved == INELIGIBLE) showIneligible(activity);
            else if (CmtAge.mustReconfirmYouthAge(saved, youthEnabled)) showAge(activity, record, policyUrl, youthPolicyUrl);
            else if (saved == LEGACY_TEEN || saved == AGE_13 || saved == YOUTH ||
                     saved == ADULT || saved == (ADULT | ADS) || saved == (ADULT | ANALYTICS) ||
                     saved == (ADULT | ADS | ANALYTICS)) decision = saved;
            else if (saved == YOUTH_ADS) decision = youthEnabled ? YOUTH_ADS : YOUTH;
            else showAge(activity, record, policyUrl, youthPolicyUrl);
        });
    }

    public static void openWithdrawal(Activity activity) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed() || (decision & (ADS | ANALYTICS)) == 0) return;
            if (closedNoAge) {
                if (decision != CLOSED_NO_AGE_ADS) return;
                new AlertDialog.Builder(activity).setTitle("광고 동의 철회")
                    .setMessage("테스트 광고를 끕니다. 게임 진행은 그대로 유지됩니다.")
                    .setNegativeButton("취소", null).setPositiveButton("동의 철회", (d,w) -> {
                        if (!save(closedRecord(activity), CLOSED_NO_AGE_PROTECTED))
                            Toast.makeText(activity, "설정을 저장하지 못했습니다.", Toast.LENGTH_SHORT).show();
                    }).show();
                return;
            }
            final boolean youth = decision == YOUTH_ADS;
            if (youth) {
                new AlertDialog.Builder(activity).setTitle("광고 동의 철회")
                    .setMessage("보상형 광고 요청을 중단합니다. 게임 기록과 기본 플레이는 그대로 이용할 수 있습니다.")
                    .setNegativeButton("취소", null)
                    .setPositiveButton("동의 철회", (d,w) -> {
                        AtomicFile record = new AtomicFile(new File(activity.getNoBackupFilesDir(), "cmt-closed-privacy-v1"));
                        if (!save(record, YOUTH)) Toast.makeText(activity, "설정을 저장하지 못했습니다. 다시 시도해 주세요.", Toast.LENGTH_SHORT).show();
                    }).show();
                return;
            }
            new AlertDialog.Builder(activity).setTitle("광고·분석 동의 철회")
                .setMessage("보상 광고, 이용 분석 및 오류 보고를 끕니다. 게임 진행은 그대로 유지됩니다.")
                .setNegativeButton("취소", null)
                .setPositiveButton("동의 철회", (d,w) -> {
                    AtomicFile record = new AtomicFile(new File(activity.getNoBackupFilesDir(), "cmt-closed-privacy-v1"));
                    if (save(record, ADULT))
                        Toast.makeText(activity, "선택 항목을 껐습니다.", Toast.LENGTH_SHORT).show();
                    else
                        Toast.makeText(activity, "선택을 저장하지 못했습니다. 다시 시도해 주세요.", Toast.LENGTH_SHORT).show();
                }).show();
        });
    }

    private static boolean save(AtomicFile record, int value) {
        FileOutputStream out = null;
        try {
            out = record.startWrite();
            out.write(value);
            record.finishWrite(out);
        } catch (IOException e) {
            if (out != null) record.failWrite(out);
            return false;
        }
        decision = value;
        return true;
    }

    private static void showAge(Activity activity, AtomicFile record, String url, String youthUrl) {
        LinearLayout box = box(activity);
        TextView info = new TextView(activity);
        info.setText("생년월일을 입력해 주세요. 입력한 날짜는 저장하거나 전송하지 않습니다.");
        box.addView(info);
        EditText year = number(activity, box, "출생 연도 (4자리)", 4);
        EditText month = number(activity, box, "월", 2);
        EditText day = number(activity, box, "일", 2);
        AlertDialog dialog = new AlertDialog.Builder(activity).setTitle("연령 확인")
            .setView(scroll(activity, box)).setCancelable(false)
            .setPositiveButton("계속", null).setNegativeButton("닫기", (d,w) -> activity.finish()).create();
        dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v -> {
            int age = CmtAge.at(value(year), value(month), value(day),
                Calendar.getInstance(TimeZone.getTimeZone("Asia/Seoul")));
            if (age < 0) { day.setError("생년월일을 다시 확인해 주세요."); return; }
            year.setText(""); month.setText(""); day.setText("");
            dialog.dismiss();
            if (age < 13) { save(record, INELIGIBLE); showIneligible(activity); }
            else if (age < 19 && (youthUrl == null || youthUrl.isEmpty())) save(record, LEGACY_TEEN);
            else if (age == 13) save(record, AGE_13);
            else if (CmtAge.canOfferYouthAds(age, true)) showYouthChoices(activity, record, youthUrl);
            else if (url == null || url.isEmpty()) decision = ADULT;
            else showChoices(activity, record, url);
        }));
        dialog.show();
    }

    private static void showYouthChoices(Activity activity, AtomicFile record, String url) {
        AlertDialog dialog = new AlertDialog.Builder(activity).setTitle("선택: 보상형 테스트 광고")
            .setMessage("동의하면 Google의 연령에 맞춘 비맞춤 테스트 광고를 요청합니다. 이때 IP 주소, 기기 식별자, 광고 이용 정보와 진단 정보가 Google에 전송될 수 있습니다. 게임 이용 분석과 오류 보고는 사용하지 않습니다. 동의하지 않아도 기본 플레이가 가능하고 설정에서 언제든 철회할 수 있습니다.")
            .setCancelable(false)
            .setNeutralButton("개인정보처리방침", null)
            .setNegativeButton("광고 없이 계속", (d,w) -> {
                if (!save(record, YOUTH)) decision = YOUTH; // Current session fails closed.
            })
            .setPositiveButton("동의하고 계속", (d,w) -> {
                if (!save(record, YOUTH_ADS)) decision = YOUTH;
            }).create();
        dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_NEUTRAL).setOnClickListener(v -> {
            try { activity.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url))); }
            catch (RuntimeException e) { Toast.makeText(activity, "개인정보처리방침을 열 수 없습니다.", Toast.LENGTH_SHORT).show(); }
        }));
        dialog.show();
    }

    private static void showIneligible(Activity activity) {
        decision = INELIGIBLE;
        new AlertDialog.Builder(activity).setTitle("테스트에 참여할 수 없습니다")
            .setMessage("입력한 생년월일로는 이번 비공개 테스트에 참여할 수 없습니다.")
            .setCancelable(false).setPositiveButton("닫기", (d,w) -> activity.finish()).show();
    }

    private static void showChoices(Activity activity, AtomicFile record, String url) {
        LinearLayout box = box(activity);
        TextView info = new TextView(activity);
        info.setText("아래 두 항목은 선택 사항입니다. 선택하는 기능의 정보만 Google 또는 Unity에 전송되며, 국외에서 처리될 수 있습니다. 수집 정보, 이전·보관, 거부와 철회 방법은 개인정보 처리방침에서 확인할 수 있습니다. 모두 거부해도 기본 게임은 그대로 이용할 수 있습니다.");
        box.addView(info);
        CheckBox ads = new CheckBox(activity);
        ads.setText("보상 광고 정보 처리·국외 전송에 동의 (AdMob, Unity Ads)");
        box.addView(ads);
        CheckBox analytics = new CheckBox(activity);
        analytics.setText("이용 분석·오류 정보 처리 및 국외 전송에 동의 (Firebase)");
        box.addView(analytics);
        AlertDialog dialog = new AlertDialog.Builder(activity).setTitle("개인정보 선택")
            .setView(scroll(activity, box)).setCancelable(false)
            .setNeutralButton("처리방침", null)
            .setNegativeButton("모두 끄기", (d,w) -> save(record, ADULT))
            .setPositiveButton("선택 저장", (d,w) -> save(record, ADULT |
                (ads.isChecked() ? ADS : 0) | (analytics.isChecked() ? ANALYTICS : 0))).create();
        dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_NEUTRAL).setOnClickListener(v -> {
            try { activity.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url))); }
            catch (RuntimeException e) { Toast.makeText(activity, "처리방침을 열 수 없습니다.", Toast.LENGTH_SHORT).show(); }
        }));
        dialog.show();
    }

    private static int value(EditText field) {
        try { return Integer.parseInt(field.getText().toString()); }
        catch (NumberFormatException e) { return 0; }
    }

    private static LinearLayout box(Activity activity) {
        LinearLayout box = new LinearLayout(activity);
        int pad = (int)(24 * activity.getResources().getDisplayMetrics().density);
        box.setPadding(pad, pad / 2, pad, 0);
        box.setOrientation(LinearLayout.VERTICAL);
        return box;
    }

    private static ScrollView scroll(Activity activity, LinearLayout box) {
        ScrollView scroll = new ScrollView(activity);
        scroll.addView(box);
        return scroll;
    }

    private static EditText number(Activity activity, LinearLayout box, String hint, int max) {
        EditText field = new EditText(activity);
        field.setHint(hint);
        field.setSaveEnabled(false);
        if (android.os.Build.VERSION.SDK_INT >= 26)
            field.setImportantForAutofill(EditText.IMPORTANT_FOR_AUTOFILL_NO);
        field.setInputType(InputType.TYPE_CLASS_NUMBER);
        field.setFilters(new InputFilter[] { new InputFilter.LengthFilter(max) });
        box.addView(field);
        return field;
    }
}
