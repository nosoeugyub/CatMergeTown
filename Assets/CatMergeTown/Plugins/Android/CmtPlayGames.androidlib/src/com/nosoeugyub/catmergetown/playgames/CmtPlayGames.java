package com.nosoeugyub.catmergetown.playgames;

import android.app.Activity;

import com.google.android.gms.games.GamesSignInClient;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;

/**
 * 구글 플레이 게임즈 v2 다리. C# 의 PlayGames 가 부른다.
 * 로그인 버튼은 없다: 플레이 게임즈가 켤 때 스스로 로그인하고, 되어 있으면 서버 인증 코드만 받는다.
 * 안 되어 있으면 창을 띄우지 않고 실패를 돌려준다 (게임은 익명 계정으로 계속).
 */
public final class CmtPlayGames {
    public interface Callback {
        void onResult(String code, String error);
    }

    private static boolean initialized;

    private CmtPlayGames() {
    }

    public static void requestAuthCode(final Activity activity, final String webClientId, final Callback callback) {
        activity.runOnUiThread(() -> {
            try {
                if (!initialized) {
                    PlayGamesSdk.initialize(activity.getApplicationContext());
                    initialized = true;
                }
                final GamesSignInClient client = PlayGames.getGamesSignInClient(activity);
                client.isAuthenticated().addOnCompleteListener(auth -> {
                    if (!auth.isSuccessful() || !auth.getResult().isAuthenticated()) {
                        callback.onResult("", "로그인 안 됨");
                        return;
                    }
                    client.requestServerSideAccess(webClientId, false).addOnCompleteListener(access -> {
                        if (access.isSuccessful()) callback.onResult(access.getResult(), "");
                        else callback.onResult("", String.valueOf(access.getException()));
                    });
                });
            } catch (RuntimeException e) {
                callback.onResult("", String.valueOf(e));
            }
        });
    }
}
