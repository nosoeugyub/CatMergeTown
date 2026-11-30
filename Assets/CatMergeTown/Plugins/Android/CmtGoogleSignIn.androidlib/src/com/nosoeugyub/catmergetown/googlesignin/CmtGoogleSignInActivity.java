package com.nosoeugyub.catmergetown.googlesignin;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;

/** T-057 구글 로그인 창을 띄우고 결과를 받아 CmtGoogleSignIn 에 넘기는 투명 액티비티. */
public final class CmtGoogleSignInActivity extends Activity {
    private static final int REQUEST_SIGN_IN = 9057;
    private boolean started;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        if (savedInstanceState != null) started = savedInstanceState.getBoolean("started", false);
        if (started) return;
        started = true;
        try {
            startActivityForResult(CmtGoogleSignIn.client(this).getSignInIntent(), REQUEST_SIGN_IN);
        } catch (Throwable t) {
            CmtGoogleSignIn.deliverError(String.valueOf(t));
            finish();
        }
    }

    @Override
    protected void onSaveInstanceState(Bundle outState) {
        super.onSaveInstanceState(outState);
        outState.putBoolean("started", started);
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode == REQUEST_SIGN_IN) CmtGoogleSignIn.deliverIntent(data);
        finish();
    }
}
