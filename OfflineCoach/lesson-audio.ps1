$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Speech
$v=New-Object System.Speech.Synthesis.SpeechSynthesizer
$v.SelectVoice('Microsoft Zira Desktop')
$v.Rate=-3
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
foreach($row in Get-Content "$PSScriptRoot/lesson-audio.txt"){
$k,$ph=$row.Split('|')
if($k.StartsWith("word_")){$dest="PhonicsWords/"+$k.Substring(5)}else{$dest="CardSounds/"+$k}
$v.SetOutputToWaveFile("$PSScriptRoot/../Assets/Resources/$dest.wav",$fmt)
$v.SpeakSsml('<speak version="1.0" xmlns="http://www.w3.org/2001/10/synthesis" xml:lang="en-US"><phoneme alphabet="x-microsoft-sapi" ph="'+$ph+'">'+$k+'</phoneme></speak>')
$v.SetOutputToNull()
}
$v.Dispose()

