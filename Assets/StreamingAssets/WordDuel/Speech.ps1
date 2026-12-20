param([string]$Mode, [string]$Path, [string]$Expected, [string]$Alternatives = "")
$ErrorActionPreference = 'Stop'
if ($Mode -eq 'phonics') {
    if ($Expected -cnotmatch '^[A-Z_][AEIOU]$') { throw 'Invalid phonics target.' }
    $source = Join-Path $PSScriptRoot '../../Scripts/Core/PhonicsAcoustics.cs'
    $sounds = Join-Path $PSScriptRoot '../../Resources/Phonics'
    Add-Type -Path $source
    $assessment = [PhonicsAcoustics]::GradeFiles($Path, $Expected, $sounds)
    @{ status = $assessment.Status; stars = $assessment.Stars } | ConvertTo-Json -Compress
    return
}
Add-Type -AssemblyName System.Speech

if ($Mode -eq 'story') {
    $rateText, $pauseText, $pitchText = ($Alternatives -replace "^rate=", "") -split ':', 3
    $rate = [int]$rateText
    $pause = [double]::Parse($pauseText, [Globalization.CultureInfo]::InvariantCulture)
    Add-Type -ReferencedAssemblies ([System.Speech.Synthesis.SpeechSynthesizer].Assembly.Location) -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
public static class DuelStoryAudio {
    public static string Render(string text, string wav, int rate, double pause, int pitch) {
        var times = new List<double>();
        using (var voice = new SpeechSynthesizer()) {
            var english = voice.GetInstalledVoices().FirstOrDefault(v=>v.Enabled && v.VoiceInfo.Culture.Name=="en-US");
            if (english == null) throw new InvalidOperationException("English voice unavailable.");
            voice.SelectVoice(english.VoiceInfo.Name);
            voice.SetOutputToWaveFile(wav, new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
            voice.Rate = Math.Max(-10,Math.Min(10,rate));
            voice.BookmarkReached += (sender, marker) => times.Add(marker.AudioPosition.TotalSeconds);
            var prompt = new StringBuilder("<speak version='1.0' xml:lang='en-US' xmlns='http://www.w3.org/2001/10/synthesis'><prosody pitch='");
            prompt.Append(Math.Max(-35,Math.Min(35,pitch)).ToString("+0;-0;0",CultureInfo.InvariantCulture)).Append("%'>");
            int index=0;
            foreach (Match word in Regex.Matches(text,@"\S+")) {
                prompt.Append("<mark name='word").Append(index++).Append("'/>");
                prompt.Append(SecurityElement.Escape(word.Value)).Append(' ');
                if (Regex.IsMatch(word.Value,@"[.!?][""')\u201d\u2019]*$"))
                    prompt.Append("<break time='").Append((int)(pause*1000)).Append("ms'/>");
            }
            voice.SpeakSsml(prompt.Append("</prosody></speak>").ToString());
        }
        return string.Join(",", times.Select(t=>t.ToString(CultureInfo.InvariantCulture)).ToArray());
    }
}
"@
    [DuelStoryAudio]::Render([IO.File]::ReadAllText($Expected), $Path, $rate, $pause, [int]$pitchText)
    return
}
if ($Mode -eq 'speak') {
    $voice = New-Object System.Speech.Synthesis.SpeechSynthesizer
    try {
        $format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
        $voice.SetOutputToWaveFile($Path, $format)
        $voice.Rate = -2
        $voice.Speak($Expected)
    } finally { $voice.Dispose() }
} elseif ($Mode -eq 'recognize') {
    $recognizer = [System.Speech.Recognition.SpeechRecognitionEngine]::InstalledRecognizers() |
        Where-Object { $_.Culture.Name -eq 'en-US' } | Select-Object -First 1
    if (!$recognizer) { throw 'An offline English (United States) speech recognizer is required.' }
    $engine = [System.Speech.Recognition.SpeechRecognitionEngine]::new($recognizer.Id)
    try {
        # Give the engine other credible answers so it cannot simply echo the target.
        $common = 'apple ant bed bee cat cab cap car cut coat kit kick cake dog egg fish goat hat ink jam kite lamp map nest olive pig queen road sun top umbrella van web box xylophone yes zip mat rat chat bat book good banana no hello help red blue'.Split(' ')
        $options = @($Expected) + $Alternatives.Split(' ') + $common
        $choices = [System.Speech.Recognition.Choices]::new()
        $choices.Add([string[]]($options | Where-Object { $_ -match '^[a-z]+$' } | Select-Object -Unique))
        $builder = [System.Speech.Recognition.GrammarBuilder]::new()
        $builder.Culture = $recognizer.Culture
        $word = [System.Speech.Recognition.GrammarBuilder]::new()
        $word.Culture = $recognizer.Culture
        $word.Append($choices)
        $builder.Append($word, 1, 3)
        $engine.LoadGrammar([System.Speech.Recognition.Grammar]::new($builder))
        $engine.MaxAlternates = 4
        $engine.SetInputToWaveFile($Path)
        $result = $engine.Recognize()
        $transcript = ''
        $confident = $false
        if ($result) {
            $transcript = $result.Text.ToLowerInvariant()
            $confident = $result.Confidence -ge .80
            foreach ($alternate in $result.Alternates) {
                if ($alternate.Text -ne $result.Text -and $result.Confidence - $alternate.Confidence -lt .025) {
                    $confident = $false
                }
            }
            if ($engine.Recognize()) { $confident = $false }

            # Open-vocabulary dictation can veto a confident, unrelated phrase
            # that the small vocabulary otherwise forced into a known word.
            if ($confident -and $transcript -eq $Expected) {
                $engine.SetInputToNull()
                $engine.UnloadAllGrammars()
                $engine.LoadGrammar([System.Speech.Recognition.DictationGrammar]::new())
                $engine.SetInputToWaveFile($Path)
                $free = $engine.Recognize()
                if ($free -and $free.Confidence -ge .65) {
                    $plain = ($free.Text.ToLowerInvariant() -replace '[^a-z]+',' ').Trim()
                    if ($plain -ne $Expected) {
                        $confident = $false
                        $transcript = $plain
                    }
                }
            }
        }
        @{ text = $transcript; confident = $confident } | ConvertTo-Json -Compress
    } finally { $engine.Dispose() }
} else {
    throw 'Unknown speech action.'
}
