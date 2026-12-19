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
    private static final int TEEN = 1, ADULT = 2, ADS = 4, ANALYTICS = 8, INELIGIBLE = 16;
    private static volatile int decision;
    private CmtPrivacy() {}

    public static int getDecision() { return decision; }

    public static void start(Activity activity, String policyUrl) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed()) { decision = -2; return; }
            // Do not restore eligibility or consent onto another device.
            AtomicFile record = new AtomicFile(new File(activity.getNoBackupFilesDir(), "cmt-closed-privacy-v1"));
            int saved = 0;
            try {
                byte[] bytes = record.readFully();
                if (bytes.length == 1) saved = bytes[0];
            } catch (IOException ignored) { }
            if (saved == INELIGIBLE) showIneligible(activity);
            else if (saved == TEEN || saved == ADULT || saved == (ADULT | ADS) ||
                     saved == (ADULT | ANALYTICS) || saved == (ADULT | ADS | ANALYTICS)) decision = saved;
            else showAge(activity, record, policyUrl);
        });
    }

    public static void openWithdrawal(Activity activity) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed() || (decision & (ADS | ANALYTICS)) == 0) return;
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

    private static void showAge(Activity activity, AtomicFile record, String url) {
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
            else if (age < 19) save(record, TEEN);
            else if (url == null || url.isEmpty()) decision = ADULT;
            else showChoices(activity, record, url);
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
