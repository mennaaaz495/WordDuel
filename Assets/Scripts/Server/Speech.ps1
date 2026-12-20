param([string]$Mode, [string]$Path, [string]$Expected, [string]$Alternatives = "")
$ErrorActionPreference = 'Stop'
$shared = Join-Path $PSScriptRoot '../../StreamingAssets/WordDuel/Speech.ps1'
& $shared $Mode $Path $Expected $Alternatives
