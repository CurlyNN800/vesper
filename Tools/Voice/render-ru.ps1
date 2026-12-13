param([string]$Manifest, [string]$Output)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null=[Windows.Media.SpeechSynthesis.SpeechSynthesizer,Windows.Media.SpeechSynthesis,ContentType=WindowsRuntime]
$null=[Windows.Media.SpeechSynthesis.SpeechSynthesisStream,Windows.Media.SpeechSynthesis,ContentType=WindowsRuntime]
$asTask=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
 $_.Name -eq 'AsTask' -and $_.IsGenericMethodDefinition -and $_.GetParameters().Length -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
} | Select-Object -First 1
$synth=New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$synth.Voice=[Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | Where-Object {$_.Id -match 'Pavel'} | Select-Object -First 1
if ($synth.Voice.Language -notlike 'ru*') { throw 'Russian voice unavailable' }
try {
 foreach ($row in (Get-Content -Encoding UTF8 -Raw $Manifest | ConvertFrom-Json)) {
  $rate=$row.rate
  $pitch=$row.pitch
  $escaped=[Security.SecurityElement]::Escape($row.spoken)
  # Fix name and stressed vowels in terms reused throughout the script.
  $pronunciations=@{
    'Веспер'='ˈvɛspʲɪr'
    'дрезина'='drʲɪˈzʲinə'
    'дрезину'='drʲɪˈzʲɪnu'
    'дрезины'='drʲɪˈzʲɪnɨ'
    'рычаг'='rɨˈtɕak'
    'предплечье'='prʲɪtˈplʲetɕjɪ'
    'третьи'='ˈtrʲetʲjɪ'
  }
  $escaped=[regex]::Replace($escaped,'(?i)\b(Веспер|дрезина|дрезину|дрезины|рычаг|предплечье|третьи)\b',{
    param($match)
    '<phoneme alphabet="ipa" ph="' + $pronunciations[$match.Value] + '">' + $match.Value + '</phoneme>'
  }).Replace('…','<break time="270ms"/>')
  $ssml='<speak version="1.0" xml:lang="ru-RU" xmlns="http://www.w3.org/2001/10/synthesis"><prosody rate="' + $rate + '" pitch="' + $pitch + '">' + $escaped + '</prosody></speak>'
  $task=$asTask.MakeGenericMethod([Windows.Media.SpeechSynthesis.SpeechSynthesisStream]).Invoke($null,@($synth.SynthesizeSsmlToStreamAsync($ssml)))
  $raw=$task.GetAwaiter().GetResult()
  $stream=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($raw)
  $file=[System.IO.File]::Create((Join-Path $Output ($row.id+'.wav')))
  try {$stream.CopyTo($file)} finally {$file.Dispose(); $stream.Dispose()}
 }
} finally { $synth.Dispose() }
