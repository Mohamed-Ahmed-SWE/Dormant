param($S)
Add-Type -AssemblyName System.Runtime.WindowsRuntime
[Windows.Media.SpeechSynthesis.SpeechSynthesizer,Windows.Media.SpeechSynthesis,ContentType=WindowsRuntime] | Out-Null
$asTask=([System.WindowsRuntimeSystemExtensions].GetMethods() | ? { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
$sy=New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$voices=[Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices
foreach($l in (Get-Content "$S/tts/list.json" -Raw -Encoding UTF8 | ConvertFrom-Json)){
  $vs= if($l.who -eq 'nar'){@('Mark')}else{@('Zira','David')}
  foreach($vn in $vs){ $sy.Voice=($voices | ? { $_.DisplayName -like "*$vn*" })[0]
    $t=[System.Security.SecurityElement]::Escape($l.text) -replace '\.\.\.','<break time="420ms"/>' -replace '\. ','.<break time="380ms"/> '
    $rate= if($l.who -eq 'nar'){'-4%'}else{'-12%'}
    $x="<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-US'><prosody rate='$rate' pitch='-4%'>$t</prosody></speak>"
    $task=$asTask.MakeGenericMethod([Windows.Media.SpeechSynthesis.SpeechSynthesisStream]).Invoke($null,@($sy.SynthesizeSsmlToStreamAsync($x))); $task.Wait(); $st=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($task.Result); $f=[IO.File]::Create("$S/tts/raw/$($l.id)_$vn.wav"); $st.CopyTo($f); $f.Close() } }
(Get-ChildItem "$S/tts/raw").Count
