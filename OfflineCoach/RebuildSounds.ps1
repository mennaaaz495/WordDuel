$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try{
$env:DUEL_VOICES=Join-Path $env:TEMP ("DuelReference-"+[guid]::NewGuid())
$root=$env:DUEL_VOICES
Copy-Item -LiteralPath .\phrases.txt -Destination (New-Item -ItemType Directory -Path $root).FullName
Copy-Item -LiteralPath .\voice.ps1 -Destination $root
foreach($voice in 'David','Zira'){
 $dest="$root/$voice"
 New-Item -ItemType Directory -Force $dest|Out-Null
 Copy-Item "$root/phrases.txt" $dest
 $rate=if($voice -eq 'David'){'-4'}else{'0'}
 (Get-Content "$root/voice.ps1" -Raw).Replace('Zira',$voice).Replace('Rate=-3',"Rate=$rate")|Set-Content "$dest/voice.ps1"
 powershell.exe -NoProfile -File "$dest/voice.ps1"
}

python references.py sounds
if($LASTEXITCODE){throw "Reference extraction failed"}
}finally{Pop-Location}
