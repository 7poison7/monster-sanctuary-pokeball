$root = "C:\ms_coop\tools"
$env:DOTNET_ROOT = "$root\dotnet"
$env:DOTNET_CLI_HOME = "$root\dotnet_home"
$env:NUGET_PACKAGES = "$root\nuget"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:Path = "$root\dotnet;" + $env:Path
$log = "C:\ms_pokeball\build.log"
"inicio $(Get-Date)" | Out-File $log
Set-Location C:\ms_pokeball\plugin
& "$root\dotnet\dotnet.exe" build MSPokeball.csproj -c Release -o C:\ms_pokeball\plugin\out *>> $log
"EXITCODE: $LASTEXITCODE" | Out-File $log -Append
"dll no jogo: $(Test-Path 'C:\Program Files (x86)\Steam\steamapps\common\Monster Sanctuary\BepInEx\plugins\MSPokeball.dll')" | Out-File $log -Append
"FIM" | Out-File $log -Append
