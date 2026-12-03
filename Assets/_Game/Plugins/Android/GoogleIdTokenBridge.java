package com.aliendefense3d.auth;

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
import androidx.credentials.exceptions.GetCredentialInterruptedException;
import androidx.credentials.exceptions.GetCredentialProviderConfigurationException;
import androidx.credentials.exceptions.GetCredentialUnsupportedException;
import androidx.credentials.exceptions.NoCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

import java.util.Locale;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * "Continue with Google" for AlienDefense3D: asks Android Credential Manager for a Google ID token with the
 * official Sign in with Google bottom sheet (GetSignInWithGoogleOption = the explicit button flow), audience = the
 * game's Web OAuth client ID (the one configured in the Unity Authentication "Google" identity provider).
 *
 * The token goes straight back to Unity (GoogleAccountAuthProvider) and is handed to Unity Authentication
 * (LinkWithGoogleAsync / SignInWithGoogleAsync). It is never logged or stored here.
 *
 * Result status (first field of the callback):
 *   success | cancelled | no_account | network | interrupted | failed:oauth_config | failed:provider_config |
 *   failed:unsupported | failed:no_activity | failed:parse | failed:unexpected_credential | failed:<type>
 * followed by "|<ExceptionClass>|<google status code>" - safe diagnostics, never the message text (Google's
 * messages can contain the developer's e-mail address).
 */
public final class GoogleIdTokenBridge {

    /** Implemented in C# with AndroidJavaProxy. */
    public interface Callback {
        /** displayName = the Google account's profile name (presentation only, may be null). */
        void onResult(String status, String idToken, String displayName);
    }

    private static final ExecutorService EXECUTOR = Executors.newSingleThreadExecutor();
    private static final Pattern STATUS_CODE = Pattern.compile("^\\s*\\[(\\d+)\\]");

    private GoogleIdTokenBridge() {
    }

    public static void requestIdToken(final Activity activity, final String webClientId, final Callback callback) {
        if (activity == null || activity.isFinishing() || activity.isDestroyed()) {
            callback.onResult("failed:no_activity|-|-", null, null);
            return;
        }

        if (webClientId == null || webClientId.isEmpty()) {
            callback.onResult("failed:oauth_config|NoWebClientId|-", null, null);
            return;
        }

        try {
            GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(webClientId).build();
            GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
            CredentialManager manager = CredentialManager.create(activity);
            manager.getCredentialAsync(activity, request, new CancellationSignal(), EXECUTOR,
                    new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                        @Override
                        public void onResult(GetCredentialResponse response) {
                            Credential credential = response.getCredential();
                            if (credential instanceof CustomCredential
                                    && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(credential.getType())) {
                                try {
                                    GoogleIdTokenCredential google =
                                            GoogleIdTokenCredential.createFrom(((CustomCredential) credential).getData());
                                    callback.onResult("success", google.getIdToken(), google.getDisplayName());
                                } catch (Exception e) {
                                    callback.onResult("failed:parse|" + e.getClass().getSimpleName() + "|-", null, null);
                                }
                            } else {
                                callback.onResult("failed:unexpected_credential|" + credential.getType() + "|-", null, null);
                            }
                        }

                        @Override
                        public void onError(GetCredentialException e) {
                            callback.onResult(classify(e) + "|" + e.getClass().getSimpleName() + "|" + statusCode(e), null, null);
                        }
                    });
        } catch (Throwable t) {
            callback.onResult("failed:" + t.getClass().getSimpleName() + "|" + t.getClass().getSimpleName() + "|-", null, null);
        }
    }

    /**
     * Player-initiated SIGN OUT: tells Credential Manager / Google identity providers to forget the selected account
     * for this app, so the next "Continue with Google" shows the account chooser again. Never removes the Google
     * account from the device and never signs out of Google Play Games.
     */
    public static void clearCredentialState(final Activity activity) {
        if (activity == null || activity.isFinishing() || activity.isDestroyed()) return;
        try {
            CredentialManager.create(activity).clearCredentialStateAsync(new ClearCredentialStateRequest(), new CancellationSignal(), EXECUTOR,
                    new CredentialManagerCallback<Void, ClearCredentialException>() {
                        @Override
                        public void onResult(Void result) {
                        }

                        @Override
                        public void onError(ClearCredentialException e) {
                        }
                    });
        } catch (Throwable ignored) {
            // best effort: signing out of the game never depends on it
        }
    }

    /**
     * Google reports several real failures as a cancellation: "[16] Cancelled by user." is a dismissal, but
     * "[16] Account reauth failed." means Google refused to issue the token for this app (OAuth consent screen in
     * Testing without the account as a test user, unverified app, missing Android client / SHA-1, wrong Web client).
     */
    static String classify(GetCredentialException e) {
        String message = e.getMessage() != null ? e.getMessage().toLowerCase(Locale.ROOT) : "";
        if (message.contains("reauth") || message.contains("28444") || message.contains("developer console")) return "failed:oauth_config";
        if (message.contains("network") || statusCode(e).equals("7")) return "network";
        if (e instanceof GetCredentialCancellationException) return "cancelled";
        if (e instanceof NoCredentialException) return "no_account";
        if (e instanceof GetCredentialInterruptedException) return "interrupted";
        if (e instanceof GetCredentialProviderConfigurationException) return "failed:provider_config";
        if (e instanceof GetCredentialUnsupportedException) return "failed:unsupported";
        return "failed:" + e.getType();
    }

    /** Leading Google status code "[16] ..." -> "16"; "-" when there is none. Never the message itself. */
    static String statusCode(GetCredentialException e) {
        if (e.getMessage() == null) return "-";
        Matcher m = STATUS_CODE.matcher(e.getMessage());
        return m.find() ? m.group(1) : "-";
    }
}
