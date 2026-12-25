package com.soundbuff.android;

import android.content.Context;
import android.content.Intent;
import android.media.AudioAttributes;
import android.media.AudioFormat;
import android.media.AudioPlaybackCaptureConfiguration;
import android.media.AudioRecord;
import android.media.projection.MediaProjection;
import android.media.projection.MediaProjectionManager;
import android.os.Handler;
import android.os.Looper;
import java.io.File;
import java.io.IOException;
import java.io.RandomAccessFile;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;

/** Captures only Android playback streams whose owners allow capture. */
final class PlaybackRecording {
    private static final int RATE=44100;
    private static final int FRAME_BYTES=4;
    private static final long LIMIT=256L*1024*1024;
    private final File destination, partial;
    private final Runnable ended;
    private final Handler main=new Handler(Looper.getMainLooper());
    private MediaProjection projection;
    private AudioRecord input;
    private Thread worker;
    private volatile boolean stopping, paused, failure;
    private volatile long written;
    private final MediaProjection.Callback callback=new MediaProjection.Callback(){
        @Override public void onStop(){if(!stopping)ended.run();}
    };

    PlaybackRecording(File destination,Runnable ended) {
        this.destination=destination;
        partial=new File(destination.getAbsolutePath()+".part");
        this.ended=ended;
    }

    void start(Context context,int result,Intent token) throws IOException {
        if(android.os.Build.VERSION.SDK_INT<29)throw new IOException("Playback capture requires Android 10");
        if(context.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)!=android.content.pm.PackageManager.PERMISSION_GRANTED)throw new IOException("Audio recording permission missing");
        try{
            MediaProjectionManager manager=context.getSystemService(MediaProjectionManager.class);
            projection=manager.getMediaProjection(result,token);
            if(projection==null)throw new IOException("Projection unavailable");
            projection.registerCallback(callback,main);
            AudioPlaybackCaptureConfiguration configuration=new AudioPlaybackCaptureConfiguration.Builder(projection)
                .addMatchingUsage(AudioAttributes.USAGE_MEDIA).addMatchingUsage(AudioAttributes.USAGE_GAME)
                .addMatchingUsage(AudioAttributes.USAGE_UNKNOWN).build();
            AudioFormat format=new AudioFormat.Builder().setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                .setSampleRate(RATE).setChannelMask(AudioFormat.CHANNEL_IN_STEREO).build();
            int min=AudioRecord.getMinBufferSize(RATE,AudioFormat.CHANNEL_IN_STEREO,AudioFormat.ENCODING_PCM_16BIT);
            if(min<=0)throw new IOException("Audio format unavailable");
            input=new AudioRecord.Builder().setAudioFormat(format).setBufferSizeInBytes(Math.max(min*2,16384))
                .setAudioPlaybackCaptureConfig(configuration).build();
            if(input.getState()!=AudioRecord.STATE_INITIALIZED)throw new IOException("AudioRecord unavailable");
            input.startRecording();
            if(input.getRecordingState()!=AudioRecord.RECORDSTATE_RECORDING)throw new IOException("AudioRecord did not start");
            worker=new Thread(this::write,"SoundBuff-playback-recording");
            worker.start();
        }catch(RuntimeException | IOException ex){
            failure=true;
            finish();
            throw new IOException("Playback capture unavailable",ex);
        }
    }

    private void write(){
        try(RandomAccessFile file=new RandomAccessFile(partial,"rw")){
            file.setLength(0);
            file.write(new byte[44]);
            byte[] buffer=new byte[16384];
            while(!stopping && written+44<LIMIT){
                int count=input.read(buffer,0,buffer.length);
                if(count<0){
                    if(!stopping)failure=true;
                    break;
                }
                if(paused||stopping)continue;
                count=(int)Math.min(count,LIMIT-44-written);
                count -= count % FRAME_BYTES;
                if(count>0){file.write(buffer,0,count);written+=count;}
            }
            file.seek(0);
            file.write(header(written));
        }catch(IOException | RuntimeException ex){failure=true;}
        if(!stopping)main.post(ended);
    }

    private static byte[] header(long bytes){
        ByteBuffer b=ByteBuffer.allocate(44).order(ByteOrder.LITTLE_ENDIAN);
        b.put(new byte[]{'R','I','F','F'}).putInt((int)(36+bytes));
        b.put(new byte[]{'W','A','V','E','f','m','t',' '}).putInt(16).putShort((short)1).putShort((short)2);
        b.putInt(RATE).putInt(RATE*FRAME_BYTES).putShort((short)FRAME_BYTES).putShort((short)16);
        b.put(new byte[]{'d','a','t','a'}).putInt((int)bytes);
        return b.array();
    }

    boolean finish(){
        stopping=true;
        if(input!=null){
            try{input.stop();}catch(RuntimeException ignored){}
        }
        if(worker!=null){
            try{worker.join(2500);}catch(InterruptedException ex){Thread.currentThread().interrupt();failure=true;}
            if(worker.isAlive())failure=true;
        }
        if(input!=null){input.release();input=null;}
        if(projection!=null){
            projection.unregisterCallback(callback);
            projection.stop();projection=null;
        }
        if(!failure && written>0 && partial.renameTo(destination))return true;
        partial.delete();
        return false;
    }

    void togglePause(){paused=!paused;}
    boolean paused(){return paused;}
    long seconds(){return written/(RATE*FRAME_BYTES);}
    long bytes(){return written+44;}
    File file(){return destination;}
}
