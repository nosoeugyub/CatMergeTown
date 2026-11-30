package com.nosoeugyub.catmergetown.googlesignin;

import android.app.Activity;
import android.content.Intent;

import com.google.android.gms.auth.api.signin.GoogleSignIn;
import com.google.android.gms.auth.api.signin.GoogleSignInAccount;
import com.google.android.gms.auth.api.signin.GoogleSignInClient;
import com.google.android.gms.auth.api.signin.GoogleSignInOptions;
import com.google.android.gms.common.api.ApiException;
import com.google.android.gms.tasks.Task;

/**
 * T-057 구글 로그인 다리 (Unity C# GoogleAuthProvider 가 부른다).
 * 결과는 SDK 값 그대로 (성공 여부·사용자 ID·상태 코드·메시지) Callback 으로 넘기고,
 * 게임 쪽 결과 형식으로 바꾸는 일은 C# GoogleSignInResultMapper 가 한다 (EditMode 테스트 대상).
 */
public final class CmtGoogleSignIn {

    /** C# AndroidJavaProxy 가 구현한다. statusCode 는 GoogleSignInStatusCodes / CommonStatusCodes 값. */
    public interface Callback {
        void onResult(boolean success, String userId, int statusCode, String message);
    }

    /** 다리 쪽 오류 (SDK 가 코드를 주지 않은 예외). C# 매퍼의 BridgeError 와 같은 값. */
    public static final int BRIDGE_ERROR = -1;

    private static Callback pending;

    private CmtGoogleSignIn() { }

    static GoogleSignInClient client(Activity activity) {
        GoogleSignInOptions options = new GoogleSignInOptions.Builder(GoogleSignInOptions.DEFAULT_SIGN_IN)
                .build(); // 사용자 ID(getId)만 쓴다. 이메일·ID 토큰은 요청하지 않는다.
        return GoogleSignIn.getClient(activity, options);
    }

    /** 창을 띄우는 로그인. 투명 액티비티가 창 결과를 받아 deliver 를 부른다. */
    public static void signIn(final Activity activity, final Callback callback) {
        if (activity == null) {
            safeCall(callback, false, null, BRIDGE_ERROR, "no activity");
            return;
        }
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    if (pending != null) safeCall(pending, false, null, BRIDGE_ERROR, "replaced by new sign-in");
                    pending = callback;
                    activity.startActivity(new Intent(activity, CmtGoogleSignInActivity.class));
                } catch (Throwable t) {
                    pending = null;
                    safeCall(callback, false, null, BRIDGE_ERROR, String.valueOf(t));
                }
            }
        });
    }

    /** 창 없는 자동 로그인 (이전에 로그인한 계정만). */
    public static void silentSignIn(final Activity activity, final Callback callback) {
        if (activity == null) {
            safeCall(callback, false, null, BRIDGE_ERROR, "no activity");
            return;
        }
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    Task<GoogleSignInAccount> task = client(activity).silentSignIn();
                    if (task.isComplete()) deliverTask(task, callback);
                    else task.addOnCompleteListener(activity, t -> deliverTask(t, callback));
                } catch (Throwable t) {
                    safeCall(callback, false, null, BRIDGE_ERROR, String.valueOf(t));
                }
            }
        });
    }

    public static void signOut(final Activity activity) {
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    client(activity).signOut();
                } catch (Throwable ignored) { }
            }
        });
    }

    /** 투명 액티비티가 창 결과를 넘긴다. */
    static void deliverIntent(Intent data) {
        Callback cb = pending;
        pending = null;
        if (cb == null) return;
        try {
            deliverTask(GoogleSignIn.getSignedInAccountFromIntent(data), cb);
        } catch (Throwable t) {
            safeCall(cb, false, null, BRIDGE_ERROR, String.valueOf(t));
        }
    }

    /** 투명 액티비티가 창을 띄우지 못했다. */
    static void deliverError(String message) {
        Callback cb = pending;
        pending = null;
        safeCall(cb, false, null, BRIDGE_ERROR, message);
    }

    private static void deliverTask(Task<GoogleSignInAccount> task, Callback cb) {
        try {
            GoogleSignInAccount account = task.getResult(ApiException.class);
            String id = account != null ? account.getId() : null;
            safeCall(cb, id != null, id, 0, id != null ? null : "account without id");
        } catch (ApiException e) {
            safeCall(cb, false, null, e.getStatusCode(), e.getMessage());
        } catch (Throwable t) {
            safeCall(cb, false, null, BRIDGE_ERROR, String.valueOf(t));
        }
    }

    private static void safeCall(Callback cb, boolean success, String userId, int code, String message) {
        if (cb == null) return;
        try {
            cb.onResult(success, userId, code, message);
        } catch (Throwable ignored) { }
    }
}
