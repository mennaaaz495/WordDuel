param([string]$Topic="speech service timeout and retry budget", [switch]$Brief)
$ErrorActionPreference="Stop"
Push-Location (Split-Path $PSScriptRoot)
try {
    $cli=Join-Path (Split-Path (Get-Location)) "WordDuel-Tools/wa-50c09ef/dist/cli.js"
    if (!(Test-Path -LiteralPath $cli)) {throw "Project-local wa CLI missing. See RESUME.md"}
    $match=node $cli skills route $Topic --json | ConvertFrom-Json
    if ($LASTEXITCODE){throw "Routing failed"}
    if ($match.recommended.name) {
        $match.recommended.name
        if ($Brief){node $cli skills brief $match.recommended.name}
    }
    node $cli check run resilience-patterns retry-budget -- OfflineCoach/lingolix-chain.json
    if ($LASTEXITCODE){throw "Retry budget check failed"}
    python -B -m unittest test_lingolix test_speech_bridge
    if ($LASTEXITCODE){throw "Speech regression tests failed"}
} finally { Pop-Location }
