Set-Location (Join-Path $PSScriptRoot "..")
$d="$env:TEMP\WordDuelCourses15"
New-Item -ItemType Directory -Force $d|Out-Null
Copy-Item Assets/Scripts/Core/OfflinePhones.cs,Assets/Scripts/Core/PhonicsAcoustics.cs,Assets/Scripts/Audio/DuelVoicePcm.cs $d
Copy-Item OfflineCoach/VariantChecks.cs "$d/Program.cs"
'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>'|Set-Content "$d/coach.csproj"
dotnet run --project "$d/coach.csproj" |Tee-Object -FilePath OfflineCoach/variant-results.txt
