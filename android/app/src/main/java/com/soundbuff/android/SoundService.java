package com.soundbuff.android;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.ServiceInfo;
import android.content.res.Configuration;
import android.graphics.PixelFormat;
import android.media.MediaRecorder;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.SystemClock;
import android.provider.Settings;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.WindowManager;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.io.File;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

public final class SoundService extends Service {
    static final String CONFIGURE = "soundbuff.configure";
    static final String RECORD = "soundbuff.record";
    static final String RECORD_PLAYBACK = "soundbuff.record_playback";
    static final String PAUSE_RECORD = "soundbuff.pause_record";
    static final String FINISH_RECORD = "soundbuff.finish_record";
    static final String STOP = "soundbuff.stop";
    static final String PREFS = "soundbuff";
    private static java.lang.ref.WeakReference<SoundService> instance = new java.lang.ref.WeakReference<>(null);
    static SoundService current() { return instance.get(); }
    static String message = "";
    private final Handler handler = new Handler(Looper.getMainLooper());
    private SharedPreferences prefs;
    private Volume volume;
    private Ui ui;
    private WindowManager windows;
    private WindowManager.LayoutParams position;
    private LinearLayout overlay;
    private FloatingLabel floatingValue;
    private static final class FloatingLabel extends TextView {
        FloatingLabel(android.content.Context context) { super(context); }
        @Override public boolean performClick() { return super.performClick(); }
    }
    private int shownLevel = -1;
    private boolean shownMute;
    private boolean expanded;
    private boolean overlayFailed;
    private SoundEffects effects;
    private MediaRecorder recorder;
    private PlaybackRecording playback;
    private File recording;
    private long secondsBeforePause;
    private long startedAt;
    private boolean paused;

    @Override public void onCreate() {
        super.onCreate();
        instance = new java.lang.ref.WeakReference<>(this);
        prefs = getSharedPreferences(PREFS, MODE_PRIVATE);
        volume = new Volume(this);
        ui = new Ui(this);
        windows = getSystemService(WindowManager.class);
        getSystemService(NotificationManager.class).createNotificationChannel(
            new NotificationChannel("soundbuff", "SoundBuff", NotificationManager.IMPORTANCE_LOW));
        handler.post(poll);
    }

    @Override public int onStartCommand(Intent intent, int flags, int startId) {
        String action = intent == null ? CONFIGURE : intent.getAction();
        if (STOP.equals(action)) {
            prefs.edit().putBoolean("floating", false).putBoolean("effects", false).apply();
            finishRecording();
            stopSelf();
            return START_NOT_STICKY;
        }
        try {
            foreground(RECORD.equals(action) || recorder != null, RECORD_PLAYBACK.equals(action) || playback != null);
        } catch (RuntimeException ex) {
            message = "Android arka plan çalışmasına izin vermedi.";
            stopSelf();
            return START_NOT_STICKY;
        }
        if (RECORD.equals(action)) startRecording();
        else if (RECORD_PLAYBACK.equals(action)) {
            Intent token=Build.VERSION.SDK_INT >= 33 ? intent.getParcelableExtra("token",Intent.class) : intent.getParcelableExtra("token");
            startPlayback(intent.getIntExtra("result",0),token);
        }
        else if (PAUSE_RECORD.equals(action)) pauseRecording();
        else if (FINISH_RECORD.equals(action)) finishRecording();
        else overlayFailed = false;
        configure();
        return START_NOT_STICKY;
    }

    private PendingIntent action(String action, int id) {
        return PendingIntent.getService(this, id, new Intent(this, SoundService.class).setAction(action),
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
    }

    private Notification notification() {
        PendingIntent open = PendingIntent.getActivity(this, 1, new Intent(this, MainActivity.class)
            .addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP | Intent.FLAG_ACTIVITY_CLEAR_TOP),
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
        Notification.Builder b = new Notification.Builder(this, "soundbuff")
            .setSmallIcon(android.R.drawable.ic_lock_silent_mode_off).setContentTitle("SoundBuff")
            .setContentText(isRecording() ? (isPaused() ? "Kayıt duraklatıldı" : playback != null ? "Medya kaydediliyor" : "Mikrofon kaydediliyor")
                : "Ses denetimi etkin")
            .setContentIntent(open).setOngoing(true).setOnlyAlertOnce(true);
        if (isRecording()) b.addAction(new Notification.Action.Builder(null, "Kaydı bitir", action(FINISH_RECORD, 2)).build());
        else b.addAction(new Notification.Action.Builder(null, "Kapat", action(STOP, 3)).build());
        return b.build();
    }

    private void foreground(boolean microphone, boolean capturing) {
        if (Build.VERSION.SDK_INT >= 29) {
            int types = Build.VERSION.SDK_INT >= 34 ? ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE : 0;
            if (microphone && Build.VERSION.SDK_INT >= 30) types |= ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE;
            if (capturing) types |= ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION;
            startForeground(42, notification(), types);
        } else startForeground(42, notification());
    }

    SoundEffects effects() { return effects; }
    boolean isFloating() { return overlay != null; }
    boolean isRecording() { return recorder != null || playback != null; }
    boolean isPaused() { return playback != null ? playback.paused() : paused; }
    File activeFile() { return playback != null ? playback.file() : recording; }
    long elapsedSeconds() {
        if(playback != null)return playback.seconds();
        return recorder == null ? 0 : (secondsBeforePause + (paused ? 0 : SystemClock.elapsedRealtime() - startedAt)) / 1000;
    }
    long bytes() { return playback != null ? playback.bytes() : recording == null ? 0 : recording.length(); }

    private void configure() {
        if (prefs.getBoolean("effects", false)) {
            if (effects == null) {
                effects = new SoundEffects();
                effects.open();
            }
        } else if (effects != null) {
            effects.close();
            effects = null;
        }
        if (prefs.getBoolean("floating", false) && Settings.canDrawOverlays(this)) {
            if (overlay == null && !overlayFailed) showOverlay();
        } else removeOverlay();
        if (!isRecording() && overlay == null && effects == null) {
            stopSelf();
        } else foreground(recorder != null, playback != null);
    }

    private final Runnable poll = new Runnable() {
        @Override public void run() {
            if (overlay != null) {
                if (!Settings.canDrawOverlays(SoundService.this)) {
                    prefs.edit().putBoolean("floating", false).apply();
                    configure();
                } else paintOverlay();
            }
            handler.postDelayed(this, overlay != null ? 250 : 1000);
        }
    };

    private void showOverlay() {
        overlay = ui.column();
        overlay.setPadding(ui.dp(6),ui.dp(6),ui.dp(6),ui.dp(6));
        overlay.setBackground(ui.shape(Ui.CARD, 21));
        floatingValue = new FloatingLabel(this);
        floatingValue.setTextSize(18);
        floatingValue.setTypeface(android.graphics.Typeface.DEFAULT,android.graphics.Typeface.BOLD);
        floatingValue.setGravity(Gravity.CENTER);
        floatingValue.setContentDescription("SoundBuff ses denetimi. Dokunarak aç, sürükleyerek taşı.");
        floatingValue.setBackground(ui.shape(Ui.BUTTON, 16));
        overlay.addView(floatingValue, new LinearLayout.LayoutParams(ui.dp(62),ui.dp(52)));
        position = new WindowManager.LayoutParams(-2, -2, WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE | WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN,
            PixelFormat.TRANSLUCENT);
        overlay.setLayoutDirection(View.LAYOUT_DIRECTION_LTR);
        position.gravity = Gravity.TOP | Gravity.START;
        position.x = prefs.getInt("floatX", metricWidth() - ui.dp(78));
        position.y = prefs.getInt("floatY", ui.dp(180));
        position.alpha = prefs.getInt("opacity", 90) / 100f;
        floatingValue.setOnTouchListener(new View.OnTouchListener() {
            float downX, downY;
            int baseX, baseY;
            boolean moved;
            @Override public boolean onTouch(View v, MotionEvent e) {
                switch (e.getActionMasked()) {
                    case MotionEvent.ACTION_DOWN:
                        downX=e.getRawX(); downY=e.getRawY(); baseX=position.x; baseY=position.y; moved=false; return true;
                    case MotionEvent.ACTION_MOVE:
                        float dx=e.getRawX()-downX, dy=e.getRawY()-downY;
                        if (Math.abs(dx)+Math.abs(dy)>ui.dp(8)) moved=true;
                        if (moved) {
                            position.x=baseX+Math.round(dx); position.y=baseY+Math.round(dy);
                            boundPosition(); windows.updateViewLayout(overlay,position);
                        }
                        return true;
                    case MotionEvent.ACTION_UP:
                        if (moved) prefs.edit().putInt("floatX",position.x).putInt("floatY",position.y).apply();
                        else v.performClick();
                        return true;
                    case MotionEvent.ACTION_CANCEL: return true;
                    default: return false;
                }
            }
        });
        floatingValue.setOnClickListener(v -> {
            expanded = !expanded;
            rebuildPanel();
        });
        boundPosition();
        try { windows.addView(overlay, position); }
        catch (RuntimeException ex) {
            overlay = null;
            overlayFailed = true;
            message = "Yüzen pencere açılamadı.";
            return;
        }
        shownLevel = -1;
        paintOverlay();
    }

    private int metricWidth() { return getResources().getDisplayMetrics().widthPixels; }
    private void boundPosition() {
        int width = ui.dp(expanded ? 238 : 74);
        int height = ui.dp(expanded ? 166 : 64);
        android.graphics.Rect area = Build.VERSION.SDK_INT >= 30
            ? windows.getCurrentWindowMetrics().getBounds()
            : new android.graphics.Rect(0,0,metricWidth(),getResources().getDisplayMetrics().heightPixels);
        position.x = Math.max(0,Math.min(area.width()-width,position.x));
        position.y = Math.max(ui.dp(32),Math.min(area.height()-height-ui.dp(50),position.y));
    }

    private void rebuildPanel() {
        while (overlay.getChildCount() > 1) overlay.removeViewAt(1);
        floatingValue.getLayoutParams().width = ui.dp(expanded ? 220 : 62);
        if (expanded) {
            LinearLayout row = ui.row();
            ui.equal(row, ui.button("−", false, () -> {volume.step(-1); paintOverlay();}));
            ui.equal(row, ui.button("+", true, () -> {volume.step(1); paintOverlay();}));
            ui.add(overlay,row);
            ui.spacer(overlay,4);
            LinearLayout actions = ui.row();
            ui.equal(actions, ui.button("Sessiz", false, () -> {volume.toggleMute(); paintOverlay();}));
            ui.equal(actions, ui.button("Aç", false, () -> startActivity(new Intent(this,MainActivity.class)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_SINGLE_TOP))));
            ui.add(overlay,actions);
        }
        boundPosition();
        windows.updateViewLayout(overlay,position);
        shownLevel=-1;
        paintOverlay();
    }

    private void paintOverlay() {
        if (overlay == null) return;
        float opacity = prefs.getInt("opacity", 90) / 100f;
        if (Math.abs(opacity - position.alpha) > .01f) {
            position.alpha = opacity;
            // The window alpha is the actual opacity, keep the content fully opaque.
            windows.updateViewLayout(overlay, position);
        }
        int level=volume.percent(Volume.MEDIA);
        boolean mute=volume.muted(Volume.MEDIA);
        if (level==shownLevel && mute==shownMute) return;
        shownLevel=level;
        shownMute=mute;
        floatingValue.setText(mute ? "Sessiz" : level+"%");
        floatingValue.setTextColor(mute ? Ui.RED : Ui.MINT);
    }

    private void removeOverlay() {
        if (overlay != null) {
            try { windows.removeViewImmediate(overlay); } catch (RuntimeException ignored) {}
        }
        overlay=null; floatingValue=null; expanded=false;
    }

    @Override public void onConfigurationChanged(Configuration newConfig) {
        super.onConfigurationChanged(newConfig);
        if (overlay != null) { boundPosition(); windows.updateViewLayout(overlay,position); }
    }

    static File recordings(Service service) { return new File(service.getFilesDir(), "recordings"); }

    private void startRecording() {
        if (isRecording()) return;
        File folder=recordings(this);
        if (!folder.isDirectory() && !folder.mkdirs()) { message="Kayıt klasörü açılamadı."; return; }
        recording=new File(folder,"SoundBuff-"+new SimpleDateFormat("yyyyMMdd-HHmmss-SSS",Locale.ROOT).format(new Date())+".m4a");
        try {
            recorder = Build.VERSION.SDK_INT >= 31 ? new MediaRecorder(this) : new MediaRecorder();
            recorder.setAudioSource(MediaRecorder.AudioSource.MIC);
            recorder.setOutputFormat(MediaRecorder.OutputFormat.MPEG_4);
            recorder.setAudioEncoder(MediaRecorder.AudioEncoder.AAC);
            recorder.setAudioSamplingRate(44100);
            recorder.setAudioEncodingBitRate(128000);
            recorder.setMaxFileSize(256L*1024*1024);
            recorder.setOutputFile(recording.getAbsolutePath()+".part");
            recorder.setOnInfoListener((r,what,extra) -> {
                if (what == MediaRecorder.MEDIA_RECORDER_INFO_MAX_FILESIZE_REACHED) {
                    finishRecording(); configure();
                }
            });
            recorder.setOnErrorListener((r,what,extra) -> { finishRecording(); configure(); });
            recorder.prepare();
            recorder.start();
            startedAt=SystemClock.elapsedRealtime(); secondsBeforePause=0; paused=false; message="";
        } catch (Exception ex) {
            if (recorder != null) recorder.release();
            recorder=null;
            new File(recording.getAbsolutePath()+".part").delete(); recording=null;
            message="Mikrofon kaydı başlatılamadı. İzni ve mikrofon kullanımını kontrol et.";
        }
    }

    private void startPlayback(int result,Intent token){
        if(isRecording() || Build.VERSION.SDK_INT<29 || token==null)return;
        File folder=recordings(this);
        if(!folder.isDirectory()&&!folder.mkdirs()){message="Kayıt klasörü açılamadı.";return;}
        File file=new File(folder,"SoundBuff-"+new SimpleDateFormat("yyyyMMdd-HHmmss-SSS",Locale.ROOT).format(new Date())+".wav");
        playback=new PlaybackRecording(file,()->{if(playback!=null){finishRecording();configure();}});
        try{playback.start(this,result,token);message="";}catch(Exception ex){playback=null;message="Android medya kaydı başlatılamadı.";}
    }

    private void pauseRecording() {
        if(playback!=null){playback.togglePause();return;}
        if (recorder == null) return;
        try {
            if (paused) {
                recorder.resume();
                startedAt=SystemClock.elapsedRealtime();
            } else {
                recorder.pause();
                secondsBeforePause += SystemClock.elapsedRealtime()-startedAt;
            }
            paused=!paused;
        } catch (RuntimeException ex) { message="Kayıt durumu değiştirilemedi."; }
    }

    private void finishRecording() {
        if(playback!=null){
            PlaybackRecording active=playback;playback=null;
            message=active.finish()?"Kayıt kaydedildi.":"Medya kaydı tamamlanamadı.";
            return;
        }
        if (recorder == null) return;
        try {
            recorder.stop();
            File temporary=new File(recording.getAbsolutePath()+".part");
            message=temporary.renameTo(recording)?"Kayıt kaydedildi.":"Kayıt dosyası oluşturulamadı.";
        } catch (RuntimeException ex) {
            if (recording != null) new File(recording.getAbsolutePath()+".part").delete();
            message="Kayıt tamamlanamadı veya çok kısa.";
        } finally {
            recorder.release();
            recorder=null; recording=null; paused=false;
        }
    }

    @Override public IBinder onBind(Intent i) { return null; }
    @Override public void onDestroy() {
        handler.removeCallbacks(poll);
        removeOverlay();
        finishRecording();
        if (effects != null) effects.close();
        effects=null; instance.clear();
        prefs.edit().putBoolean("effects",false).putBoolean("floating",false).apply();
        super.onDestroy();
    }
}
