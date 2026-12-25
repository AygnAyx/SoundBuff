package com.soundbuff.android;

import android.Manifest;
import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.content.res.ColorStateList;
import android.graphics.Typeface;
import android.media.MediaPlayer;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;
import android.view.Gravity;
import android.view.View;
import android.view.WindowInsets;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.SeekBar;
import android.widget.Switch;
import android.widget.TextView;
import android.widget.Toast;
import java.io.File;
import java.io.IOException;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Locale;

public final class MainActivity extends Activity {
    private static final int MIC_PERMISSION=11, NOTIFICATION_PERMISSION=12, OVERLAY_PERMISSION=13, SAVE_FILE=14, PLAYBACK_PERMISSION=15;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final List<VolumeRow> volumeRows=new ArrayList<>();
    private Ui ui;
    private Volume volume;
    private SharedPreferences prefs;
    private LinearLayout root, content, nav;
    private ScrollView scroll;
    private TextView status, mediaValue, mediaDb, outputText, recText, effectStatus, boostValue;
    private Button mute, record, pause, finish;
    private Switch floating, effects;
    private SeekBar boostSeek;
    private LinearLayout presets;
    private String effectsSignature="", recordingsSignature="";
    private int page;
    private File pendingExport;
    private MediaPlayer preview;
    private boolean rendering, changingBoost, waitingOverlay, capturePlayback;
    private String shownMessage="";

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        ui=new Ui(this);
        volume=new Volume(this);
        prefs=getSharedPreferences(SoundService.PREFS,MODE_PRIVATE);
        if(SoundService.current()==null) prefs.edit().putBoolean("floating",false).putBoolean("effects",false).apply();
        getWindow().setStatusBarColor(Ui.BG);
        getWindow().setNavigationBarColor(Ui.BG);
        setVolumeControlStream(Volume.MEDIA);
        if (state != null) {
            page=state.getInt("page");
            waitingOverlay=state.getBoolean("waitingOverlay");
            capturePlayback=state.getBoolean("capturePlayback");
            String path=state.getString("pendingExport");
            if (path!=null) pendingExport=new File(path);
        }
        build();
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        state.putInt("page",page);
        state.putBoolean("waitingOverlay",waitingOverlay);
        state.putBoolean("capturePlayback",capturePlayback);
        if (pendingExport!=null) state.putString("pendingExport",pendingExport.getAbsolutePath());
        super.onSaveInstanceState(state);
    }

    private void build() {
        root=ui.column();
        root.setBackgroundColor(Ui.BG);
        root.setPadding(ui.dp(16),ui.dp(14),ui.dp(16),ui.dp(12));
        if (Build.VERSION.SDK_INT >= 30) root.setOnApplyWindowInsetsListener((v,insets)->{
            android.graphics.Insets b=insets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout());
            root.setPadding(ui.dp(16)+b.left,ui.dp(14)+b.top,ui.dp(16)+b.right,ui.dp(12)+b.bottom);
            return insets;
        }); else root.setFitsSystemWindows(true);
        LinearLayout header=ui.row();
        ImageView logo=new ImageView(this);
        logo.setImageResource(R.drawable.logo);
        logo.setContentDescription("SoundBuff");
        header.addView(logo,new LinearLayout.LayoutParams(ui.dp(42),ui.dp(42)));
        LinearLayout brand=ui.column();
        brand.setPadding(ui.dp(11),0,0,0);
        TextView name=ui.title("SoundBuff",22);
        android.text.SpannableString styled=new android.text.SpannableString("SoundBuff");
        styled.setSpan(new android.text.style.ForegroundColorSpan(Ui.MINT),4,6,0);
        name.setText(styled);
        ui.add(brand,name);
        ui.add(brand,ui.text("Android",12,Ui.SUB));
        header.addView(brand,new LinearLayout.LayoutParams(0,-2,1));
        status=ui.text("Sistem sesi",12,Ui.MINT);
        status.setPadding(ui.dp(10),ui.dp(7),ui.dp(10),ui.dp(7));
        status.setBackground(ui.shape(0xff203e40,10));
        header.addView(status);
        ui.add(root,header);
        ui.spacer(root,17);
        nav=ui.row();
        nav.setPadding(ui.dp(3),ui.dp(3),ui.dp(3),ui.dp(3));
        nav.setBackground(ui.shape(Ui.CARD,14));
        ui.add(root,nav);
        ui.spacer(root,14);
        scroll=new ScrollView(this);
        scroll.setFillViewport(true);
        scroll.setClipToPadding(false);
        scroll.setVerticalScrollBarEnabled(false);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        setContentView(root);
        root.requestApplyInsets();
        render();
    }

    private void render() {
        rendering=true;
        volumeRows.clear();
        mediaValue=mediaDb=outputText=recText=effectStatus=boostValue=null;
        mute=record=pause=finish=null;
        floating=effects=null;
        boostSeek=null;presets=null;
        changingBoost=false;
        nav.removeAllViews();
        String[] labels={"Genel","Sesler","Kayıt","Ayarlar"};
        for(int i=0;i<labels.length;i++){
            final int target=i;
            ui.equal(nav,ui.button(labels[i],page==i,()->{
                if(page!=target){page=target;render();}
            }));
        }
        scroll.removeAllViews();
        content=ui.column();
        scroll.addView(content,new ScrollView.LayoutParams(-1,-2));
        switch(page) {
            case 0: general(); break;
            case 1: mixer(); break;
            case 2: recordingPage(); break;
            default: settingsPage(); break;
        }
        scroll.scrollTo(0,0);
        rendering=false;
        refresh();
    }

    private TextView note(LinearLayout parent,String value) {
        TextView t=ui.text(value,13,Ui.SUB);
        ui.spacer(parent,7);
        ui.add(parent,t);
        return t;
    }

    private void general() {
        LinearLayout card=ui.card(content);
        ui.add(card,ui.title("Genel ses",17));
        ui.spacer(card,10);
        LinearLayout controls=ui.row();
        controls.addView(ui.button("−",false,()->volume.step(-1)),new LinearLayout.LayoutParams(ui.dp(52),-2));
        LinearLayout readout=ui.column();
        mediaValue=ui.title("0%",46);
        mediaValue.setGravity(Gravity.CENTER);
        mediaValue.setTextColor(Ui.MINT);
        mediaDb=ui.text("",13,Ui.SUB);
        mediaDb.setGravity(Gravity.CENTER);
        ui.add(readout,mediaValue);ui.add(readout,mediaDb);
        controls.addView(readout,new LinearLayout.LayoutParams(0,-2,1));
        controls.addView(ui.button("+",true,()->volume.step(1)),new LinearLayout.LayoutParams(ui.dp(52),-2));
        ui.add(card,controls);
        volumeRows.add(new VolumeRow(card,Volume.MEDIA,null));
        LinearLayout buttons=ui.row();
        mute=ui.button("Sessize al",false,()->{volume.toggleMute();refresh();});
        ui.equal(buttons,mute);
        ui.equal(buttons,ui.button("Kayıt",false,()->{page=2;render();}));
        ui.add(card,buttons);
        note(card,"Telefonun medya sesi ve fiziksel ses tuşlarıyla eşzamanlı.");
        LinearLayout device=ui.card(content);
        ui.add(device,ui.title("Ses çıkışları",16));
        outputText=note(device,volume.outputs());
        ui.spacer(device,10);
        ui.add(device,ui.button("Android ses ayarları",false,()->openSettings(Settings.ACTION_SOUND_SETTINGS)));
        LinearLayout floatCard=ui.card(content);
        ui.add(floatCard,ui.title("Yüzen düğme",16));
        floating=toggle(floatCard,"Diğer uygulamaların üzerinde göster",prefs.getBoolean("floating",false),this::setFloating);
        note(floatCard,"Sürükleyerek taşı, dokunarak ses panelini aç.");
        effectCard();
    }

    private void mixer() {
        LinearLayout card=ui.card(content);
        ui.add(card,ui.title("Ses kanalları",18));
        note(card,"Telefonun gerçek ses seviyeleri");
        for(int i=0;i<Volume.STREAMS.length;i++) {
            ui.spacer(card,10);
            volumeRows.add(new VolumeRow(card,Volume.STREAMS[i],Volume.LABELS[i]));
        }
        note(card,"Bazı telefonlarda zil ve bildirim seviyeleri birbirine bağlıdır.");
        effectCard();
    }

    private void effectCard() {
        LinearLayout card=ui.card(content);
        ui.add(card,ui.title("Ses işleme",17));
        effects=toggle(card,"Android ses efektleri",prefs.getBoolean("effects",false),on->{
            prefs.edit().putBoolean("effects",on).apply();
            configureService();refresh();
        });
        effectStatus=note(card,"Efektler kapalı");
        LinearLayout line=ui.row();
        TextView title=ui.title("Yükseltme",15);
        line.addView(title,new LinearLayout.LayoutParams(0,-2,1));
        boostValue=ui.text("100% · 0 dB",13,Ui.MINT);
        line.addView(boostValue);
        ui.spacer(card,11);ui.add(card,line);
        boostSeek=ui.seek(400);
        boostSeek.setContentDescription("Ses yükseltme yüzde 100 ile 500");
        boostSeek.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            public void onStartTrackingTouch(SeekBar seek){changingBoost=true;}
            public void onProgressChanged(SeekBar seek,int p,boolean user){
                if(user) showBoost(100+p);
            }
            public void onStopTrackingTouch(SeekBar seek){
                changingBoost=false;
                int target=100+seek.getProgress();
                SoundEffects fx=currentEffects();
                if(fx==null){refresh();return;}
                if(target>fx.boostLevel() && target>100){
                    new AlertDialog.Builder(MainActivity.this).setTitle("Sesi yükselt")
                        .setMessage("Yükseltme yüksek ses veya bozulma oluşturabilir. "+target+"% uygulanacak.")
                        .setNegativeButton("Vazgeç",(d,w)->refresh())
                        .setPositiveButton("Uygula",(d,w)->applyBoost(target)).setOnCancelListener(d->refresh()).show();
                }else applyBoost(target);
            }
        });
        ui.add(card,boostSeek);
        ui.add(card,ui.title("Ekolayzır",15));
        presets=ui.row();
        ui.spacer(card,8);
        ui.add(card,presets);
        note(card,"Etkinlik ve duyulan sonuç, telefonun ses motoruna ve kullanılan uygulamaya bağlıdır.");
        effectsSignature="";
    }

    private void applyBoost(int level) {
        SoundEffects fx=currentEffects();
        if(fx==null || !fx.setBoost(level)) toast("Cihaz yükseltmeyi uygulamadı.");
        refresh();
    }
    private void showBoost(int level) {
        if(boostValue!=null)boostValue.setText(String.format(Locale.ROOT,"%d%% · %+.1f dB",level,SoundEffects.gainMb(level)/100.0));
    }
    private SoundEffects currentEffects() {
        SoundService service=SoundService.current();
        return service==null?null:service.effects();
    }

    private void recordingPage() {
        LinearLayout card=ui.card(content);
        ui.add(card,ui.title("Ses kaydı",18));
        LinearLayout sources=ui.row();
        ui.equal(sources,ui.button("Mikrofon",!capturePlayback,()->{if(SoundService.current()==null||!SoundService.current().isRecording()){capturePlayback=false;render();}}));
        Button media=ui.button("Telefon sesi",capturePlayback,()->{if(SoundService.current()==null||!SoundService.current().isRecording()){capturePlayback=true;render();}});
        media.setEnabled(Build.VERSION.SDK_INT>=29);ui.equal(sources,media);ui.spacer(card,9);ui.add(card,sources);
        recText=ui.title("00:00",31);
        recText.setGravity(Gravity.CENTER);
        ui.spacer(card,14);ui.add(card,recText);ui.spacer(card,14);
        record=ui.button("Kaydı başlat",true,this::requestRecord);
        pause=ui.button("Duraklat",false,()->serviceAction(SoundService.PAUSE_RECORD));
        finish=ui.button("Bitir",false,()->serviceAction(SoundService.FINISH_RECORD));
        LinearLayout controls=ui.row();
        ui.equal(controls,record);ui.equal(controls,pause);ui.equal(controls,finish);
        ui.add(card,controls);
        note(card,capturePlayback?"WAV · 44,1 kHz · Android’in izin verdiği medya sesi · 256 MB":"M4A / AAC · 128 kb/sn · en çok 256 MB");
        LinearLayout list=ui.card(content);
        ui.add(list,ui.title("Kayıtlar",17));
        File[] files=getRecordings();
        recordingsSignature=signature(files);
        if(files.length==0)note(list,"Henüz kayıt yok.");
        for(File file:files) {
            ui.spacer(list,12);
            ui.add(list,ui.text(file.getName(),13,Ui.INK));
            ui.add(list,ui.text(String.format(Locale.ROOT,"%.1f MB",file.length()/1048576.0),12,Ui.SUB));
            LinearLayout row=ui.row();
            ui.equal(row,ui.button("Dinle",false,()->play(file)));
            ui.equal(row,ui.button("Dışa aktar",false,()->export(file)));
            ui.equal(row,ui.button("Sil",false,()->new AlertDialog.Builder(this).setTitle("Kaydı sil?")
                .setNegativeButton("Vazgeç",null).setPositiveButton("Sil",(d,w)->{
                    stopPreview(); if(!file.delete())toast("Dosya silinemedi.");render();
                }).show()));
            ui.add(list,row);
        }
    }

    private File[] getRecordings() {
        File folder=new File(getFilesDir(),"recordings");
        File[] files=folder.listFiles((dir,name)->name.endsWith(".m4a")||name.endsWith(".wav"));
        if(files==null)return new File[0];
        // The active recording is not yet a finalized M4A.
        SoundService service=SoundService.current();
        if(service!=null && service.isRecording()) files=Arrays.stream(files)
            .filter(f->!f.equals(service.activeFile())).toArray(File[]::new);
        Arrays.sort(files,(a,b)->b.getName().compareTo(a.getName()));
        return files;
    }
    private String signature(File[] files) {
        StringBuilder result=new StringBuilder();
        for(File f:files)result.append(f.getName()).append(f.length());
        return result.toString();
    }

    private void play(File file) {
        stopPreview();
        try{
            preview=new MediaPlayer();
            preview.setAudioStreamType(Volume.MEDIA);
            preview.setDataSource(file.getAbsolutePath());
            preview.setOnCompletionListener(p->stopPreview());
            preview.prepare();preview.start();
            toast("Kayıt oynatılıyor.");
        }catch(Exception ex){stopPreview();toast("Kayıt açılamadı.");}
    }

    private void stopPreview() {
        if(preview!=null){preview.release();preview=null;}
    }

    private void export(File file) {
        pendingExport=file;
        Intent intent=new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
            .setType(file.getName().endsWith(".wav")?"audio/wav":"audio/mp4").putExtra(Intent.EXTRA_TITLE,file.getName());
        startActivityForResult(intent,SAVE_FILE);
    }

    private void settingsPage() {
        LinearLayout card=ui.card(content);
        ui.add(card,ui.title("Yüzen düğme",18));
        floating=toggle(card,"Yüzen düğmeyi kullan",prefs.getBoolean("floating",false),this::setFloating);
        ui.spacer(card,12);
        TextView opacity=ui.text("Opaklık  "+prefs.getInt("opacity",90)+"%",14,Ui.INK);
        ui.add(card,opacity);
        SeekBar s=ui.seek(65);
        s.setContentDescription("Yüzen düğme opaklığı");
        s.setProgress(prefs.getInt("opacity",90)-35);
        s.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            public void onStartTrackingTouch(SeekBar seek){}
            public void onProgressChanged(SeekBar seek,int n,boolean user){
                if(user){int value=n+35;opacity.setText(String.format(Locale.ROOT,"Opaklık  %d%%",value));prefs.edit().putInt("opacity",value).apply();}
            }
            public void onStopTrackingTouch(SeekBar seek){}
        });
        ui.add(card,s);
        ui.add(card,ui.button("Yüzen pencere izni",false,()->openOverlaySettings()));
        LinearLayout app=ui.card(content);
        ui.add(app,ui.title("Uygulama",17));
        note(app,"SoundBuff Android 0.1.0");
        ui.spacer(app,10);
        ui.add(app,ui.button("Ses denetimini kapat",false,()->{
            SoundService service=SoundService.current();
            if(service!=null && service.isRecording()){
                new AlertDialog.Builder(this).setMessage("Devam eden kayıt bitirilecek ve kaydedilecek.")
                    .setNegativeButton("Vazgeç",null).setPositiveButton("Kapat",(d,w)->stopServiceFeatures()).show();
            }else stopServiceFeatures();
        }));
        LinearLayout links=ui.card(content);
        ui.add(links,ui.title("Bağlantılar",17));
        note(links,"Windows bağlantısı · Hazırlanıyor");
    }

    private void stopServiceFeatures() {
        prefs.edit().putBoolean("floating",false).putBoolean("effects",false).apply();
        if(SoundService.current()!=null)serviceAction(SoundService.STOP);
        refresh();
    }

    private interface ToggleAction { void apply(boolean value); }
    private Switch toggle(LinearLayout parent,String label,boolean state,ToggleAction action) {
        Switch s=new Switch(this);
        s.setText(label);s.setTextSize(14);s.setTextColor(Ui.INK);
        s.setThumbTintList(new ColorStateList(new int[][]{new int[]{android.R.attr.state_checked},new int[]{}},new int[]{Ui.MINT,Ui.SUB}));
        s.setChecked(state);s.setPadding(0,ui.dp(8),0,ui.dp(8));
        s.setOnCheckedChangeListener((v,on)->{if(!rendering)action.apply(on);});
        ui.add(parent,s);
        return s;
    }

    private void setFloating(boolean enabled) {
        if(enabled && !Settings.canDrawOverlays(this)) {
            waitingOverlay=true;
            prefs.edit().putBoolean("floating",false).apply();
            openOverlaySettings();
            refresh();
            return;
        }
        prefs.edit().putBoolean("floating",enabled).apply();
        configureService();refresh();
    }

    private void openOverlaySettings(){
        try{startActivityForResult(new Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION,Uri.parse("package:"+getPackageName())),OVERLAY_PERMISSION);}
        catch(RuntimeException e){waitingOverlay=false;toast("Yüzen pencere ayarları açılamadı.");}
    }
    private void openSettings(String action){
        try{startActivity(new Intent(action));}catch(RuntimeException ex){toast("Ayarlar açılamadı.");}
    }

    private void configureService() {
        boolean wanted=prefs.getBoolean("floating",false)||prefs.getBoolean("effects",false);
        if(wanted||SoundService.current()!=null)serviceAction(SoundService.CONFIGURE);
        if(wanted)requestNotification();
    }

    private void requestNotification(){
        if(Build.VERSION.SDK_INT>=33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED
            && !prefs.getBoolean("notificationAsked",false)){
            prefs.edit().putBoolean("notificationAsked",true).apply();
            requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS},NOTIFICATION_PERMISSION);
        }
    }

    private void requestRecord(){
        if(checkSelfPermission(Manifest.permission.RECORD_AUDIO)!=PackageManager.PERMISSION_GRANTED)
            requestPermissions(new String[]{Manifest.permission.RECORD_AUDIO},MIC_PERMISSION);
        else startRecording();
    }
    private void startRecording(){
        stopPreview();
        if(capturePlayback && Build.VERSION.SDK_INT>=29){
            android.media.projection.MediaProjectionManager manager=getSystemService(android.media.projection.MediaProjectionManager.class);
            startActivityForResult(manager.createScreenCaptureIntent(),PLAYBACK_PERMISSION);
        }else{serviceAction(SoundService.RECORD);requestNotification();}
    }

    private void serviceAction(String command) {
        try{
            Intent intent=new Intent(this,SoundService.class).setAction(command);
            if(SoundService.current()==null)startForegroundService(intent);else startService(intent);
        }catch(RuntimeException ex){toast("SoundBuff arka plan hizmeti başlatılamadı.");}
    }

    @Override public void onRequestPermissionsResult(int code,String[] permissions,int[] results){
        super.onRequestPermissionsResult(code,permissions,results);
        if(code==MIC_PERMISSION){
            if(results.length>0 && results[0]==PackageManager.PERMISSION_GRANTED) startRecording();
            else toast("Mikrofon kaydı için izin gerekiyor.");
        }
    }

    @Override protected void onActivityResult(int code,int result,Intent data){
        super.onActivityResult(code,result,data);
        if(code==OVERLAY_PERMISSION && waitingOverlay){
            waitingOverlay=false;
            if(Settings.canDrawOverlays(this))setFloating(true);
            else toast("Yüzen düğme için izin gerekiyor.");
        }
        if(code==PLAYBACK_PERMISSION && result==RESULT_OK && data!=null){
            Intent command=new Intent(this,SoundService.class).setAction(SoundService.RECORD_PLAYBACK).putExtra("result",result).putExtra("token",data);
            try{if(SoundService.current()==null)startForegroundService(command);else startService(command);requestNotification();}
            catch(RuntimeException ex){toast("Medya kaydı başlatılamadı.");}
        }
        if(code==SAVE_FILE && pendingExport!=null){
            if(result==RESULT_OK && data!=null && data.getData()!=null){
                try(java.io.OutputStream out=getContentResolver().openOutputStream(data.getData())){
                    if(out==null)throw new IOException();
                    Files.copy(pendingExport.toPath(),out);
                    toast("Kayıt dışa aktarıldı.");
                }catch(IOException ex){toast("Kayıt dışa aktarılamadı.");}
            }
            pendingExport=null;
        }
    }

    private void toast(String text){Toast.makeText(this,text,Toast.LENGTH_SHORT).show();}

    private class VolumeRow {
        final int stream;
        final SeekBar slider;
        final TextView value;
        boolean dragging;
        VolumeRow(LinearLayout parent,int type,String name){
            stream=type;
            LinearLayout line=ui.row();
            TextView label=ui.text(name==null?"Medya düzeyi":name,14,Ui.INK);
            line.addView(label,new LinearLayout.LayoutParams(0,-2,1));
            value=ui.text("",13,Ui.MINT);
            line.addView(value);ui.add(parent,line);
            slider=ui.seek(Math.max(1,volume.max(stream)-volume.min(stream)));
            slider.setContentDescription(name==null?"Medya ses düzeyi":name+" ses düzeyi");
            slider.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
                public void onStartTrackingTouch(SeekBar seek){dragging=true;}
                public void onProgressChanged(SeekBar seek,int p,boolean user){
                    if(user){volume.set(stream,p+volume.min(stream));updateLabel();}
                }
                public void onStopTrackingTouch(SeekBar seek){dragging=false;refresh();}
            });
            ui.add(parent,slider);update();
        }
        void updateLabel(){value.setText(volume.muted(stream)?"Sessiz":volume.percent(stream)+"%");}
        void update(){
            slider.setEnabled(volume.adjustable(stream));
            slider.setMax(Math.max(1,volume.max(stream)-volume.min(stream)));
            if(!dragging)slider.setProgress(volume.level(stream)-volume.min(stream));
            updateLabel();
        }
    }

    private final Runnable poll=new Runnable(){
        @Override public void run(){refresh();handler.postDelayed(this,250);}
    };

    private void refresh(){
        if(root==null)return;
        SoundService service=SoundService.current();
        boolean isRecording=service!=null && service.isRecording();
        status.setText(isRecording?"● Kayıt":service!=null?"Aktif":"Sistem sesi");
        status.setTextColor(isRecording?Ui.RED:Ui.MINT);
        for(VolumeRow row:volumeRows)row.update();
        if(mediaValue!=null){
            int p=volume.percent(Volume.MEDIA);
            boolean muted=volume.muted(Volume.MEDIA);
            mediaValue.setText(muted?"0%":p+"%");
            mediaDb.setText(muted?"Sessiz":volume.level(Volume.MEDIA)+" / "+volume.max(Volume.MEDIA)+" kademe");
            mute.setText(muted?"Sesi aç":"Sessize al");
            mute.setEnabled(volume.adjustable(Volume.MEDIA));
        }
        if(outputText!=null)outputText.setText(volume.outputs());
        rendering=true;
        if(floating!=null)floating.setChecked(prefs.getBoolean("floating",false)&&Settings.canDrawOverlays(this));
        if(effects!=null)effects.setChecked(prefs.getBoolean("effects",false));
        rendering=false;
        if(effectStatus!=null){
            SoundEffects fx=currentEffects();
            boolean hasBoost=fx!=null&&fx.boostAvailable();
            boolean hasEq=fx!=null&&fx.eqAvailable();
            effectStatus.setText(fx==null?(prefs.getBoolean("effects",false)?"Efektler hazırlanıyor":"Efektler kapalı"):
                "Yükseltme: "+(hasBoost?"Kullanılabilir":"Kullanılamıyor")+" · EQ: "+(hasEq?"Kullanılabilir":"Kullanılamıyor"));
            boostSeek.setEnabled(hasBoost);
            if(!changingBoost){
                int p=hasBoost?fx.boostLevel():100;
                boostSeek.setProgress(p-100);showBoost(p);
            }
            int selected=hasEq?fx.preset():0;
            String next=hasEq+"/"+selected;
            if(!next.equals(effectsSignature)){
                effectsSignature=next;presets.removeAllViews();
                for(int i=0;i<SoundEffects.PRESETS.length;i++){
                    final int index=i;
                    Button b=ui.button(SoundEffects.PRESETS[i],hasEq&&selected==i,()->{
                        SoundEffects current=currentEffects();
                        if(current==null || !current.setPreset(index))toast("Ekolayzır uygulanamadı.");
                        refresh();
                    });
                    b.setTextSize(11);b.setPadding(ui.dp(3),0,ui.dp(3),0);b.setEnabled(hasEq);
                    ui.equal(presets,b);
                }
            }
        }
        if(recText!=null){
            long seconds=isRecording?service.elapsedSeconds():0;
            recText.setText(String.format(Locale.ROOT,"%02d:%02d",seconds/60,seconds%60));
            recText.setTextColor(isRecording?(service.isPaused()?0xffffcd48:Ui.RED):Ui.INK);
            record.setEnabled(!isRecording);pause.setEnabled(isRecording);finish.setEnabled(isRecording);
            pause.setText(isRecording&&service.isPaused()?"Sürdür":"Duraklat");
            if(!recordingsSignature.equals(signature(getRecordings()))) {render();return;}
        }
        if(!SoundService.message.equals(shownMessage)){
            shownMessage=SoundService.message;
            if(!shownMessage.isEmpty())toast(shownMessage);
        }
    }
    @Override protected void onResume(){
        super.onResume();
        setVolumeControlStream(Volume.MEDIA);
        handler.removeCallbacks(poll);handler.post(poll);
    }
    @Override protected void onPause(){
        handler.removeCallbacks(poll);
        stopPreview();
        super.onPause();
    }
    @Override protected void onDestroy(){handler.removeCallbacks(poll);stopPreview();super.onDestroy();}
}
