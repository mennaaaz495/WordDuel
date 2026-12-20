package com.wordduel.storyvoice;

import android.speech.tts.UtteranceProgressListener;

public final class DuelSpeechProgress extends UtteranceProgressListener {
    private volatile int character = -1;

    public int getCharacter() { return character; }

    @Override public void onStart(String id) { }
    @Override public void onDone(String id) { }
    @Override public void onError(String id) { }

    @Override public void onRangeStart(String id, int start, int end, int frame) {
        if (id == null || !id.startsWith("duel-story-")) return;
        try {
            character = Integer.parseInt(id.substring("duel-story-".length())) + start;
        } catch (NumberFormatException ignored) { }
    }
}
