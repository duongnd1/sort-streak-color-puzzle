@echo off
pushd "%~dp0.."
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; Add-Type -Path @('Assets/Scripts/RankRules.cs','Assets/Scripts/RankSeason.cs','Assets/Scripts/RankBot.cs','Assets/Scripts/RankCatalog.cs','Assets/Scripts/RankLikes.cs','Assets/Scripts/RankStreakDisplay.cs','Tests/RankRulesTests.cs'); [RankRulesTests]::Run(); 'PASS'"
set "rankExit=%errorlevel%"
popd
exit /b %rankExit%

