package com.soundbuff.android;

import android.content.Context;
import android.media.AudioManager;
import android.media.AudioDeviceInfo;
import android.os.Build;
import android.widget.Toast;
import java.util.LinkedHashSet;

final class Volume {
    static final int MEDIA = AudioManager.STREAM_MUSIC;
    static final int[] STREAMS = {MEDIA, AudioManager.STREAM_RING, AudioManager.STREAM_NOTIFICATION,
        AudioManager.STREAM_ALARM, AudioManager.STREAM_VOICE_CALL};
    static final String[] LABELS = {"Medya", "Zil sesi", "Bildirimler", "Alarm", "Arama"};
    final AudioManager audio;
    private final Context context;

    Volume(Context context) {
        this.context = context;
        audio = context.getSystemService(AudioManager.class);
    }

    int min(int stream) { return Build.VERSION.SDK_INT >= 28 ? audio.getStreamMinVolume(stream) : 0; }
    int max(int stream) { return audio.getStreamMaxVolume(stream); }
    int level(int stream) { return audio.getStreamVolume(stream); }
    int percent(int stream) {
        int maximum = max(stream);
        return maximum > 0 ? Math.round(100f * level(stream) / maximum) : 0;
    }
    boolean muted(int stream) { return audio.isStreamMute(stream); }
    boolean adjustable(int stream) { return !audio.isVolumeFixed() && max(stream) > min(stream); }

    void set(int stream, int value) {
        if (!adjustable(stream)) return;
        try {
            audio.setStreamVolume(stream, Math.max(min(stream), Math.min(max(stream), value)), 0);
        } catch (SecurityException | IllegalArgumentException ex) {
            Toast.makeText(context, "Android bu ses değişikliğine izin vermedi.", Toast.LENGTH_SHORT).show();
        }
    }

    void step(int direction) { set(MEDIA, level(MEDIA) + direction); }

    void toggleMute() {
        if (!adjustable(MEDIA)) return;
        try {
            audio.adjustStreamVolume(MEDIA, muted(MEDIA) ? AudioManager.ADJUST_UNMUTE : AudioManager.ADJUST_MUTE, 0);
        } catch (RuntimeException ex) {
            Toast.makeText(context, "Ses durumu değiştirilemedi.", Toast.LENGTH_SHORT).show();
        }
    }

    String outputs() {
        LinkedHashSet<String> names = new LinkedHashSet<>();
        for (AudioDeviceInfo dev : audio.getDevices(AudioManager.GET_DEVICES_OUTPUTS)) {
            switch (dev.getType()) {
                case AudioDeviceInfo.TYPE_BUILTIN_SPEAKER: names.add("Telefon hoparlörü"); break;
                case AudioDeviceInfo.TYPE_BUILTIN_EARPIECE: break;
                case AudioDeviceInfo.TYPE_WIRED_HEADPHONES:
                case AudioDeviceInfo.TYPE_WIRED_HEADSET: names.add("Kablolu kulaklık"); break;
                case AudioDeviceInfo.TYPE_BLUETOOTH_A2DP:
                case AudioDeviceInfo.TYPE_BLUETOOTH_SCO:
                case AudioDeviceInfo.TYPE_BLE_HEADSET:
                case AudioDeviceInfo.TYPE_BLE_SPEAKER: names.add("Bluetooth"); break;
                case AudioDeviceInfo.TYPE_USB_DEVICE:
                case AudioDeviceInfo.TYPE_USB_HEADSET: names.add("USB ses aygıtı"); break;
                case AudioDeviceInfo.TYPE_HDMI: names.add("HDMI"); break;
                default: break;
            }
        }
        return names.isEmpty() ? "Android varsayılan çıkışı" : String.join(" · ", names);
    }
}
