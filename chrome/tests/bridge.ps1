$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$folder=(Resolve-Path "$PSScriptRoot\..\..").Path
if(!(Test-Path -LiteralPath "$folder\derle.ps1")){$folder=Join-Path $folder 'SoundBuff'}
$asm=[Reflection.Assembly]::LoadFrom("$folder\SoundBuff.exe")
$t=$asm.GetType('Ses')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$xaml=[IO.File]::ReadAllText("$folder\ui.xaml")
$w=[Windows.Markup.XamlReader]::Parse($xaml)
$t.GetField('w',$flags).SetValue($null,$w)
$t.GetMethod('Theme',$flags).Invoke($null,@())
$t.GetField('testing',$flags).SetValue($null,$true)
$t.GetMethod('ListenChrome',$flags).Invoke($null,@())
$info=New-Object Diagnostics.ProcessStartInfo
$info.FileName="$folder\SoundBuffBridge.exe"
$info.Arguments='chrome-extension://hgolalmofnempnkkdkmhelgimeabokfo/ --test'
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.RedirectStandardInput=$true
$info.RedirectStandardOutput=$true
$proc=[Diagnostics.Process]::Start($info)
function Read-TabMessage{
 $bytes=New-Object byte[] 4
 $stream=$proc.StandardOutput.BaseStream
 $task=$stream.ReadAsync($bytes,0,4)
 if(!$task.Wait(6000) -or $task.Result -ne 4){throw 'No response'}
 $n=[BitConverter]::ToInt32($bytes,0)
 $message=New-Object byte[] $n
 $pos=0
 while($pos -lt $n){$num=$stream.Read($message,$pos,$n-$pos);if(!$num){throw 'Not a complete message'};$pos+=$num}
 [Text.Encoding]::UTF8.GetString($message) | ConvertFrom-Json
}
try{
 if(!(Read-TabMessage).ready){throw 'Bridge not connected'}
 $data=[Text.Encoding]::UTF8.GetBytes('{"tabs":[{"id":93,"host":"music.test","level":180,"cap":250,"mute":false}],"master":150,"active":true}')
 $proc.StandardInput.BaseStream.Write([BitConverter]::GetBytes($data.Length),0,4)
 $proc.StandardInput.BaseStream.Write($data,0,$data.Length)
 $proc.StandardInput.BaseStream.Flush()
 $rows=$w.FindName('chromeRows')
 for($i=0;$i -lt 50 -and ($rows.Children.Count -lt 1 -or $rows.Children[0].Child.Children.Count -lt 3);$i++){
   Start-Sleep -Milliseconds 50
   $frame=New-Object Windows.Threading.DispatcherFrame
   [void]$w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background,[Action]{$frame.Continue=$false})
   [Windows.Threading.Dispatcher]::PushFrame($frame)
 }
 if($rows.Children.Count -ne 1){throw 'No Chrome group'}
 $group=$rows.Children[0].Child
 if($group.Children[1].Children[1].Text -ne '%150'){throw 'Master mismatch'}
 $group.Children[1].Children[2].RaiseEvent((New-Object Windows.RoutedEventArgs([Windows.Controls.Button]::ClickEvent)))
 $msg=Read-TabMessage
 if(!$msg.muted -or $msg.master -ne 150){throw 'Missing master mute'}
 $grid=$group.Children[2]
 if($grid.Children[1].Text -ne '%180'){throw 'Level mismatch'}
 $grid.Children[2].RaiseEvent((New-Object Windows.RoutedEventArgs([Windows.Controls.Button]::ClickEvent)))
 $msg=Read-TabMessage
 if(!$msg.mute -or $msg.id -ne 93 -or $msg.host -ne 'music.test'){throw 'Missing mute command'}
 $bar=$grid.Children[0].Children[1]
 $bar.Value=190
 if($grid.Children[1].Text -ne '%250'){throw 'Cap ignored'}
 $t.GetMethod('ChromeCommand',$flags).Invoke($null,@(@{apps=@(@{name='VLC';level=75;muted=$false})}))
 $apps=Read-TabMessage
 if($apps.apps[0].name -ne 'VLC' -or $apps.apps[0].level -ne 75){throw 'Application snapshot'}
 $group.Children[0].RaiseEvent((New-Object Windows.RoutedEventArgs([Windows.Controls.Button]::ClickEvent)))
 if($rows.Children[0].Child.Children.Count -ne 2){throw 'Fold failed'}
 $proc.StandardInput.Close()
 for($i=0;$i -lt 50 -and $rows.Children.Count -gt 0;$i++){
   Start-Sleep -Milliseconds 50
   $frame=New-Object Windows.Threading.DispatcherFrame
   [void]$w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background,[Action]{$frame.Continue=$false})
   [Windows.Threading.Dispatcher]::PushFrame($frame)
 }
 if($rows.Children.Count -ne 0){throw 'Disconnect left stale tabs'}
 Write-Output 'PASS native framing, master, tab mute and cap, app list, fold and disconnect'
}finally{
 $proc.StandardInput.Close()
 if(!$proc.WaitForExit(1500)){$proc.Kill()}
 $t.GetMethod('StopChrome',$flags).Invoke($null,@($false))
 $w.Close()
}
