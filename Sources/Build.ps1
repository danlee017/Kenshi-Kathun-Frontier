param([string]$Sdk='dotnet',[string]$Feed='https://api.nuget.org/v3/index.json',
      [switch]$Channel1401,[string]$OutDir="$PSScriptRoot\ViewerPack\Launcher")
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
foreach($key in 'DOTNET_CLI_HOME','NUGET_PACKAGES','TEMP','APPDATA','LOCALAPPDATA','DOTNET_BUNDLE_EXTRACT_BASE_DIR'){
  $p = [IO.Directory]::CreateDirectory("$PSScriptRoot\.build\$key").FullName
  [Environment]::SetEnvironmentVariable($key,$p,'Process')
}
$env:TMP=$env:TEMP
$extra=@()
if($Channel1401){$extra+='-p:DefineConstants=FRONTIER_1401'}
& $Sdk publish KenshiViewer.csproj @extra -c Release --source $Feed -p:NuGetAudit=false -p:UseSharedCompilation=false --disable-build-servers -o "$OutDir"
if($LASTEXITCODE){throw 'Launcher build failed'}

# Microsoft Roslyn provides deterministic PE headers and module identifiers.
$version=(& $Sdk --version).Trim()
if($LASTEXITCODE -or $version -ne '10.0.404'){throw 'Use the tested .NET SDK 10.0.404 x64'}
$compiler=Join-Path (Split-Path -Parent (Get-Command $Sdk).Source) "sdk\$version\Roslyn\bincore\csc.dll"
$fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$references=foreach($name in 'mscorlib','System','System.Core','System.IO.Compression','System.Xaml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework'){
  "/r:$fx\$name.dll"
}
$launcher=(Get-Item -LiteralPath $OutDir).FullName
$destination=Join-Path (Split-Path -Parent $launcher) 'Frontier Client.exe'
# Pin the complete apphost payload before generating the outer package index.
$pins=foreach($suffix in 'exe','dll','deps.json','runtimeconfig.json'){
  $name="KenshiViewer.$suffix"
  (Get-FileHash -LiteralPath (Join-Path $launcher $name) -Algorithm SHA256).Hash+"  Launcher/$name"
}
$index=Join-Path $PSScriptRoot '.build\Launcher.sha256'
[IO.File]::WriteAllText($index,($pins -join "`n")+"`n",[Text.UTF8Encoding]::new($false))
& $Sdk $compiler /nologo /noconfig /nostdlib+ /target:winexe /platform:x64 /optimize+ /deterministic+ /debug- @references `
  "/pathmap:$PSScriptRoot=Viewer" "/win32icon:$PSScriptRoot\Assets\Frontier.ico" "/win32manifest:$PSScriptRoot\Frontier.manifest" `
  "/resource:$index,Launcher.sha256" "/out:$destination" "$PSScriptRoot\Bootstrap\Prepare.cs" "$PSScriptRoot\Bootstrap\Activate.cs" "$PSScriptRoot\Bootstrap\Ticket.cs" "$PSScriptRoot\Bootstrap\ClientIssuer.cs"
if($LASTEXITCODE){throw 'Frontier Client bootstrap build failed'}
