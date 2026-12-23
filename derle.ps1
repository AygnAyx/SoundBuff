param([string]$SpeexSource="",[switch]$RebuildDynamics,[string]$Zig="zig")
$ErrorActionPreference="Stop"
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Set-Location $PSScriptRoot
if($RebuildDynamics -or !(Test-Path -LiteralPath .\SesArtiDynamics.dll)){
 & $Zig cc -target x86_64-windows-gnu -Os -shared -s -Wall Dynamics.c -o SesArtiDynamics.dll
 if($LASTEXITCODE){throw "Dynamics build failed"}
}
if($SpeexSource){
 $src=(Resolve-Path -LiteralPath $SpeexSource).Path
 $units=@("mdf","preprocess","filterbank","fftwrap","smallft") | ForEach-Object {Join-Path $src "libspeexdsp/$_.c"}
 & $Zig cc -target x86_64-windows-gnu -O2 -s -shared "-I$src/include" "-I$src/libspeexdsp" -DFLOATING_POINT -DUSE_SMALLFT '-DEXPORT=' @units Voice.c -o SoundBuffVoice.dll
 if($LASTEXITCODE){throw "Voice build failed"}
}
& "$net\csc.exe" /nologo /target:exe /optimize+ /out:SoundBuffBridge.exe ChromeNativeHost.cs
if($LASTEXITCODE){throw "Chrome host build failed"}
$wm="$env:WINDIR\System32\WinMetadata"
& "$net\csc.exe" /nologo /r:"$net\System.Runtime.dll" /r:"$net\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"$net\System.Threading.Tasks.dll" /r:"$net\System.IO.dll" /r:"$net\System.Runtime.WindowsRuntime.dll" /r:"$wm\Windows.Foundation.winmd" /r:"$wm\Windows.Media.winmd" /r:"$wm\Windows.Storage.winmd" /platform:x64 /target:winexe /optimize+ /win32icon:ses.ico /out:SoundBuff.exe /resource:SesArtiDynamics.dll,SesArtiDynamics.dll /resource:SoundBuffVoice.dll,SoundBuffVoice.dll /resource:SpeexDSP-LICENSE.txt,SpeexDSP-LICENSE.txt /resource:ui.xaml,ui.xaml /resource:float.xaml,float.xaml /reference:"$net\WPF\PresentationFramework.dll" /reference:"$net\WPF\PresentationCore.dll" /reference:"$net\WPF\WindowsBase.dll" /reference:System.Net.Http.dll /reference:System.Runtime.Serialization.dll /reference:Microsoft.CSharp.dll /reference:System.Xaml.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /resource:SoundBuffBridge.exe,SoundBuffBridge.exe /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll SettingsTransfer.cs ChromeTabs.cs ChromeSetup.cs AudioCheck.cs AudioExtras.cs MicBehavior.cs VoiceFx.cs Voice.cs MicSettings.cs HoldKey.cs Microphone.cs Recording.cs RecordingMixer.cs RecordingUI.cs RecordingIndicator.cs RecordingPlan.cs FolderPicker.cs Mp3Export.cs MicStream.cs MicPanel.cs LevelMeter.cs PeakBars.cs MonoAudio.cs Balance.cs Sound.cs SessionAudio.cs AppRouting.cs ProcessAudio.cs RoutingMixer.cs MixFeedback.cs AppAudio.cs RoutePicker.cs Mixer.cs MixerMaster.cs Hotkeys.cs Endpoints.cs Profiles.cs DeviceUI.cs PreferredOutput.cs OutputMenu.cs Float.cs FloatMixer.cs Settings.cs AppOptions.cs Tests.cs ShellUI.cs Guard.cs Ses.cs
if($LASTEXITCODE){throw "Derleme başarısız"}







