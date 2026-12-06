package com.rushingtech.playcloud;

import android.app.Activity;
import android.util.Base64;
import android.util.Log;

import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;
import com.google.android.gms.games.SnapshotsClient;
import com.google.android.gms.games.snapshot.Snapshot;
import com.google.android.gms.games.snapshot.SnapshotMetadataChange;
import com.unity3d.player.UnityPlayer;

/**
 * Google Play Games for the C# side (PlayCloud.cs): sign-in and one saved game ("snapshot") that holds the save.
 * Nothing here returns a value: every answer goes back to Unity's main thread through UnitySendMessage, to the game
 * object named in begin(). Saved-game bytes travel as base64 strings.
 *
 *   OnSignedIn("playerId\nname")   signed in (at launch Play Games does it by itself; signIn() asks)
 *   OnSignedOut("why")             not signed in
 *   OnLoaded("base64")             the saved game as it is now ("" = empty or new)
 *   OnLoadFailed("why")
 *   OnSaved("id\nbase64")          written
 *   OnChanged("id\nbase64")        NOT written: the saved game is no longer what the caller last saw (another device)
 *   OnSaveFailed("id\nwhy")
 * (id: the number the caller gave the write, so a late answer to a write it has given up on can be told apart)
 */
public final class PlayCloud {
    private static final String TAG = "PlayCloud";
    private static final int POLICY = SnapshotsClient.RESOLUTION_POLICY_MOST_RECENTLY_MODIFIED;
    private static String sReceiver = "PlayCloud";
    private static boolean sInit;

    private PlayCloud() {}

    private static void send(String method, String arg) {
        try {
            UnityPlayer.UnitySendMessage(sReceiver, method, arg == null ? "" : arg);
        } catch (Throwable t) {
            Log.w(TAG, method + " not delivered", t);
        }
    }

    private static String why(Throwable t) {
        if (t == null) return "unknown";
        String m = t.getMessage();
        return m == null || m.isEmpty() ? t.getClass().getSimpleName() : m;
    }

    private static Activity activity() {
        return UnityPlayer.currentActivity;
    }

    /** Starts Play Games and reports whether the player is signed in (Play Games signs in by itself at launch). */
    public static void begin(String receiver) {
        sReceiver = receiver;
        final Activity a = activity();
        if (a == null) { send("OnSignedOut", "no activity"); return; }
        a.runOnUiThread(() -> {
            try {
                if (!sInit) { PlayGamesSdk.initialize(a.getApplicationContext()); sInit = true; }
                PlayGames.getGamesSignInClient(a).isAuthenticated().addOnCompleteListener(task -> {
                    boolean in = task.isSuccessful() && task.getResult() != null && task.getResult().isAuthenticated();
                    if (in) player(a); else send("OnSignedOut", task.isSuccessful() ? "" : why(task.getException()));
                });
            } catch (Throwable t) {
                send("OnSignedOut", why(t));
            }
        });
    }

    /** Asks the player to sign in (the button in Settings). */
    public static void signIn() {
        final Activity a = activity();
        if (a == null) { send("OnSignedOut", "no activity"); return; }
        a.runOnUiThread(() -> {
            try {
                if (!sInit) { PlayGamesSdk.initialize(a.getApplicationContext()); sInit = true; }
                PlayGames.getGamesSignInClient(a).signIn().addOnCompleteListener(task -> {
                    boolean in = task.isSuccessful() && task.getResult() != null && task.getResult().isAuthenticated();
                    if (in) player(a); else send("OnSignedOut", task.isSuccessful() ? "cancelled" : why(task.getException()));
                });
            } catch (Throwable t) {
                send("OnSignedOut", why(t));
            }
        });
    }

    private static void player(Activity a) {
        try {
            PlayGames.getPlayersClient(a).getCurrentPlayer().addOnCompleteListener(task -> {
                if (task.isSuccessful() && task.getResult() != null)
                    send("OnSignedIn", task.getResult().getPlayerId() + "\n" + task.getResult().getDisplayName());
                else send("OnSignedIn", "\n");
            });
        } catch (Throwable t) {
            send("OnSignedIn", "\n");
        }
    }

    /** Reads the saved game (creating an empty one the first time). */
    public static void load(final String name) {
        final Activity a = activity();
        if (a == null) { send("OnLoadFailed", "no activity"); return; }
        a.runOnUiThread(() -> {
            try {
                final SnapshotsClient client = PlayGames.getSnapshotsClient(a);
                client.open(name, true, POLICY).addOnCompleteListener(task -> {
                    try {
                        if (!task.isSuccessful()) { send("OnLoadFailed", why(task.getException())); return; }
                        SnapshotsClient.DataOrConflict<Snapshot> r = task.getResult();
                        if (r == null || r.isConflict() || r.getData() == null) { send("OnLoadFailed", "conflict"); return; }
                        Snapshot s = r.getData();
                        byte[] now = s.getSnapshotContents().readFully();
                        client.discardAndClose(s);
                        send("OnLoaded", encode(now));
                    } catch (Throwable t) {
                        send("OnLoadFailed", why(t));
                    }
                });
            } catch (Throwable t) {
                send("OnLoadFailed", why(t));
            }
        });
    }

    /**
     * Writes the saved game, unless it is no longer what the caller last saw ({@code expect}, base64): then another
     * device has written it since, nothing is written and OnChanged carries what is there. {@code force} skips that check.
     * Every answer starts with {@code id} and a newline.
     */
    public static void save(final String name, final String data, final String expect, final boolean force, final String description, final int id) {
        final String n = id + "\n";
        final Activity a = activity();
        if (a == null) { send("OnSaveFailed", n + "no activity"); return; }
        a.runOnUiThread(() -> {
            try {
                final SnapshotsClient client = PlayGames.getSnapshotsClient(a);
                client.open(name, true, POLICY).addOnCompleteListener(task -> {
                    try {
                        if (!task.isSuccessful()) { send("OnSaveFailed", n + why(task.getException())); return; }
                        SnapshotsClient.DataOrConflict<Snapshot> r = task.getResult();
                        if (r == null || r.isConflict() || r.getData() == null) { send("OnSaveFailed", n + "conflict"); return; }
                        Snapshot s = r.getData();
                        String now = encode(s.getSnapshotContents().readFully());
                        if (!force && !now.equals(expect == null ? "" : expect)) {
                            client.discardAndClose(s);
                            send("OnChanged", n + now);
                            return;
                        }
                        if (!s.getSnapshotContents().writeBytes(Base64.decode(data, Base64.NO_WRAP))) {
                            client.discardAndClose(s);
                            send("OnSaveFailed", n + "write refused");
                            return;
                        }
                        SnapshotMetadataChange change = new SnapshotMetadataChange.Builder()
                                .setDescription(description == null ? "" : description).build();
                        client.commitAndClose(s, change).addOnCompleteListener(done -> {
                            if (done.isSuccessful()) send("OnSaved", n + data);
                            else send("OnSaveFailed", n + why(done.getException()));
                        });
                    } catch (Throwable t) {
                        send("OnSaveFailed", n + why(t));
                    }
                });
            } catch (Throwable t) {
                send("OnSaveFailed", n + why(t));
            }
        });
    }

    private static String encode(byte[] b) {
        return b == null || b.length == 0 ? "" : Base64.encodeToString(b, Base64.NO_WRAP);
    }
}
