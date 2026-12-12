package com.rushingtech.ironclad;

import android.app.Activity;
import android.os.CancellationSignal;

import androidx.credentials.ClearCredentialStateRequest;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.ClearCredentialException;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;
import com.unity3d.player.UnityPlayer;

import java.util.concurrent.Executor;

/**
 * Ironclad's "Sign in with Google" (Game/Platform/GoogleKey.cs). Static calls from Unity; the answer goes back
 * as a message to the named GameObject's "GoogleAnswer" method: "ok:<id token>", "no:cancelled" or "no:failed".
 */
public final class GoogleSheet {
    private GoogleSheet() { }

    public static void open(final String webClientId, final String listener) {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null) { tell(listener, "no:failed"); return; }
        final Executor direct = new Executor() { @Override public void execute(Runnable r) { r.run(); } };
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    GetSignInWithGoogleOption google = new GetSignInWithGoogleOption.Builder(webClientId).build();
                    GetCredentialRequest ask = new GetCredentialRequest.Builder().addCredentialOption(google).build();
                    CredentialManager.create(activity).getCredentialAsync(activity, ask, new CancellationSignal(), direct,
                        new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                            @Override public void onResult(GetCredentialResponse answer) {
                                tell(listener, read(answer.getCredential()));
                            }

                            @Override public void onError(GetCredentialException problem) {
                                tell(listener, problem instanceof GetCredentialCancellationException ? "no:cancelled" : "no:failed");
                            }
                        });
                } catch (Throwable t) {
                    tell(listener, "no:failed");
                }
            }
        });
    }

    /** After a sign-out in the game: the next sign-in asks which account again. */
    public static void close() {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    CredentialManager.create(activity).clearCredentialStateAsync(new ClearCredentialStateRequest(), new CancellationSignal(),
                        new Executor() { @Override public void execute(Runnable r) { r.run(); } },
                        new CredentialManagerCallback<Void, ClearCredentialException>() {
                            @Override public void onResult(Void nothing) { }
                            @Override public void onError(ClearCredentialException problem) { }
                        });
                } catch (Throwable ignored) { }
            }
        });
    }

    private static String read(Credential credential) {
        try {
            if (credential instanceof CustomCredential
                    && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(credential.getType()))
                return "ok:" + GoogleIdTokenCredential.createFrom(credential.getData()).getIdToken();
        } catch (Throwable ignored) { }
        return "no:failed";
    }

    private static void tell(String listener, String message) {
        UnityPlayer.UnitySendMessage(listener, "GoogleAnswer", message);
    }
}
