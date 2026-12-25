package com.soundbuff.android;

import android.media.audiofx.AudioEffect;
import android.media.audiofx.Equalizer;
import android.media.audiofx.LoudnessEnhancer;

final class SoundEffects {
    private LoudnessEnhancer boost;
    private Equalizer eq;
    private int requested = 100;
    private int preset = 0;
    static final String[] PRESETS = {"Düz", "Bas", "Konuşma", "Müzik", "Gece"};
    static final int[][] BANDS = {{0,0,0,0,0}, {5,4,1,0,-1}, {-5,-3,1,3,2}, {3,2,-1,2,3}, {-4,-2,0,1,-2}};

    void open() {
        try { boost = new LoudnessEnhancer(0); } catch (RuntimeException ignored) {}
        try { eq = new Equalizer(0, 0); } catch (RuntimeException ignored) {}
    }

    static int gainMb(int percent) {
        double gain = 1 + (Math.max(100, Math.min(500, percent)) - 100) * 9.0 / 400;
        return (int)Math.round(2000 * Math.log10(gain));
    }

    boolean boostAvailable() {
        try { return boost != null && boost.hasControl(); } catch (RuntimeException ex) { return false; }
    }
    boolean eqAvailable() {
        try { return eq != null && eq.hasControl(); } catch (RuntimeException ex) { return false; }
    }
    int boostLevel() { return requested; }
    int preset() { return preset; }

    boolean setBoost(int percent) {
        if (!boostAvailable()) return false;
        try {
            int target = gainMb(percent);
            boost.setTargetGain(target);
            if (boost.setEnabled(target > 0) != AudioEffect.SUCCESS ||
                boost.getEnabled() != (target > 0) || Math.abs(boost.getTargetGain() - target) > 10) {
                boost.setEnabled(false);
                requested = 100;
                return false;
            }
            requested = percent;
            return true;
        } catch (RuntimeException ex) {
            try { if(boost.hasControl())boost.setEnabled(false); } catch(RuntimeException ignored){}
            requested = 100;
            return false;
        }
    }

    boolean setPreset(int index) {
        if (!eqAvailable() || index < 0 || index >= PRESETS.length) return false;
        try {
            short count = eq.getNumberOfBands();
            short[] range = eq.getBandLevelRange();
            for (short band = 0; band < count; band++) {
                int pos = count == 1 ? 2 : Math.round(4f * band / (count - 1));
                int target = BANDS[index][pos] * 100;
                eq.setBandLevel(band, (short)Math.max(range[0], Math.min(range[1], target)));
            }
            if (eq.setEnabled(index != 0) != AudioEffect.SUCCESS || eq.getEnabled() != (index != 0)) {
                eq.setEnabled(false);
                preset=0;
                return false;
            }
            preset = index;
            return true;
        } catch (RuntimeException ex) {
            try { if(eq.hasControl())eq.setEnabled(false); } catch(RuntimeException ignored){}
            preset=0;
            return false;
        }
    }

    void close() {
        release(boost);
        release(eq);
        boost = null;
        eq = null;
        requested = 100;
        preset = 0;
    }

    private void release(AudioEffect effect) {
        if (effect == null) return;
        try { if (effect.hasControl()) effect.setEnabled(false); } catch (RuntimeException ignored) {}
        effect.release();
    }
}
