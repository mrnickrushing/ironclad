package com.rushingtech.ironclad;

import android.app.Activity;

import com.google.android.play.core.review.ReviewInfo;
import com.google.android.play.core.review.ReviewManager;
import com.google.android.play.core.review.ReviewManagerFactory;

/** Google Play's in-app review for Ironclad (UI/Cab.Review.cs). Play decides whether its card actually shows. */
public final class CommentBook {
    private CommentBook() {}

    /** 0 while a request is under way, 1 once Play's flow is being launched, -1 if Play couldn't prepare it. */
    private static volatile int sOutcome = -1;

    public static int outcome() { return sOutcome; }

    public static void open(final Activity activity) {
        sOutcome = 0;
        activity.runOnUiThread(() -> {
            try {
                final ReviewManager book = ReviewManagerFactory.create(activity);
                book.requestReviewFlow().addOnCompleteListener(ready -> {
                    if (!ready.isSuccessful()) { sOutcome = -1; return; }
                    ReviewInfo page = ready.getResult();
                    sOutcome = 1;   // counted as Play is handed the card, so leaving mid-review still counts it
                    book.launchReviewFlow(activity, page);
                });
            } catch (Throwable ignored) {
                sOutcome = -1;
            }
        });
    }
}
