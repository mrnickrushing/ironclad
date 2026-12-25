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
 * Sign-in and load answers start with the ticket of their request and a newline; save answers with the write's id.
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
    public static void begin(String receiver, final String ticket) {
        sReceiver = receiver;
        final Activity a = activity();
        if (a == null) { send("OnSignedOut", ticket + "\n" + "no activity"); return; }
        a.runOnUiThread(() -> {
            try {
                if (!sInit) { PlayGamesSdk.initialize(a.getApplicationContext()); sInit = true; }
                PlayGames.getGamesSignInClient(a).isAuthenticated().addOnCompleteListener(task -> {
                    boolean in = task.isSuccessful() && task.getResult() != null && task.getResult().isAuthenticated();
                    if (in) player(a, ticket); else send("OnSignedOut", ticket + "\n" + (task.isSuccessful() ? "" : why(task.getException())));
                });
            } catch (Throwable t) {
                send("OnSignedOut", ticket + "\n" + why(t));
            }
        });
    }

    /** Asks the player to sign in (the button in Settings). */
    public static void signIn(final String ticket) {
        final Activity a = activity();
        if (a == null) { send("OnSignedOut", ticket + "\n" + "no activity"); return; }
        a.runOnUiThread(() -> {
            try {
                if (!sInit) { PlayGamesSdk.initialize(a.getApplicationContext()); sInit = true; }
                PlayGames.getGamesSignInClient(a).signIn().addOnCompleteListener(task -> {
                    boolean in = task.isSuccessful() && task.getResult() != null && task.getResult().isAuthenticated();
                    if (in) player(a, ticket); else send("OnSignedOut", ticket + "\n" + (task.isSuccessful() ? "cancelled" : why(task.getException())));
                });
            } catch (Throwable t) {
                send("OnSignedOut", ticket + "\n" + why(t));
            }
        });
    }

    private static void player(Activity a, final String ticket) {
        try {
            PlayGames.getPlayersClient(a).getCurrentPlayer().addOnCompleteListener(task -> {
                if (task.isSuccessful() && task.getResult() != null)
                    send("OnSignedIn", ticket + "\n" + task.getResult().getPlayerId() + "\n" + task.getResult().getDisplayName());
                else send("OnSignedOut", ticket + "\n" + "player not read");
            });
        } catch (Throwable t) {
            send("OnSignedOut", ticket + "\n" + why(t));
        }
    }

    /** Reads the saved game (creating an empty one the first time). */
    public static void load(final String name, final String ticket) {
        final Activity a = activity();
        if (a == null) { send("OnLoadFailed", ticket + "\n" + "no activity"); return; }
        a.runOnUiThread(() -> {
            try {
                final SnapshotsClient client = PlayGames.getSnapshotsClient(a);
                client.open(name, true, POLICY).addOnCompleteListener(task -> {
                    try {
                        if (!task.isSuccessful()) { send("OnLoadFailed", ticket + "\n" + why(task.getException())); return; }
                        SnapshotsClient.DataOrConflict<Snapshot> r = task.getResult();
                        if (r == null || r.isConflict() || r.getData() == null) { send("OnLoadFailed", ticket + "\n" + "conflict"); return; }
                        Snapshot s = r.getData();
                        byte[] now = s.getSnapshotContents().readFully();
                        client.discardAndClose(s);
                        send("OnLoaded", ticket + "\n" + encode(now));
                    } catch (Throwable t) {
                        send("OnLoadFailed", ticket + "\n" + why(t));
                    }
                });
            } catch (Throwable t) {
                send("OnLoadFailed", ticket + "\n" + why(t));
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

    // ---- leaderboards and achievements (FrontierBoards.cs): answered OnPosted("ticket\n1|0") ----

    /** Posts a score to a Play Games leaderboard (Play keeps the best, and the day's and week's). */
    public static void score(final String board, final long value, final String ticket) {
        final Activity a = activity();
        if (a == null) { send("OnPosted", ticket + "\n0"); return; }
        a.runOnUiThread(() -> {
            try {
                PlayGames.getLeaderboardsClient(a).submitScoreImmediate(board, value)
                    .addOnCompleteListener(task -> send("OnPosted", ticket + "\n" + (task.isSuccessful() ? "1" : "0")));
            } catch (Throwable t) {
                send("OnPosted", ticket + "\n0");
            }
        });
    }

    /** Unlocks a Play Games achievement (a second unlock is harmless). */
    public static void unlock(final String honour, final String ticket) {
        final Activity a = activity();
        if (a == null) { send("OnPosted", ticket + "\n0"); return; }
        a.runOnUiThread(() -> {
            try {
                PlayGames.getAchievementsClient(a).unlockImmediate(honour)
                    .addOnCompleteListener(task -> send("OnPosted", ticket + "\n" + (task.isSuccessful() ? "1" : "0")));
            } catch (Throwable t) {
                send("OnPosted", ticket + "\n0");
            }
        });
    }

    /** Play Games' own screen: one leaderboard ({@code board}, on its weekly view if asked) or all of them (empty). */
    public static void showLadderToday(final String board) {
        final Activity a = activity();
        if (a == null) return;
        a.runOnUiThread(() -> {
            try {
                PlayGames.getLeaderboardsClient(a).getLeaderboardIntent(board, com.google.android.gms.games.leaderboard.LeaderboardVariant.TIME_SPAN_DAILY)
                    .addOnSuccessListener(intent -> a.startActivityForResult(intent, 7311))
                    .addOnFailureListener(t -> Log.w(TAG, "leaderboards", t));
            } catch (Throwable t) {
                Log.w(TAG, "leaderboards", t);
            }
        });
    }

    public static void showLadders(final String board, final boolean weekly) {
        final Activity a = activity();
        if (a == null) return;
        a.runOnUiThread(() -> {
            try {
                com.google.android.gms.games.LeaderboardsClient c = PlayGames.getLeaderboardsClient(a);
                (board == null || board.isEmpty() ? c.getAllLeaderboardsIntent()
                    : weekly ? c.getLeaderboardIntent(board, com.google.android.gms.games.leaderboard.LeaderboardVariant.TIME_SPAN_WEEKLY)
                    : c.getLeaderboardIntent(board))
                    .addOnSuccessListener(intent -> a.startActivityForResult(intent, 7311))
                    .addOnFailureListener(t -> Log.w(TAG, "leaderboards", t));
            } catch (Throwable t) {
                Log.w(TAG, "leaderboards", t);
            }
        });
    }

    /** Play Games' own achievements screen. */
    public static void showHonours() {
        final Activity a = activity();
        if (a == null) return;
        a.runOnUiThread(() -> {
            try {
                PlayGames.getAchievementsClient(a).getAchievementsIntent()
                    .addOnSuccessListener(intent -> a.startActivityForResult(intent, 7312))
                    .addOnFailureListener(t -> Log.w(TAG, "achievements", t));
            } catch (Throwable t) {
                Log.w(TAG, "achievements", t);
            }
        });
    }
}
