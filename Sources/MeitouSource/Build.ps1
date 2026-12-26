# SPDX-License-Identifier: GPL-3.0-or-later
# Build the two MeitouClient v0.47.1 libraries and the offline RU2 text installer.
# Use a clean copy of this folder. This script never modifies an installed game or starts a client.
#requires -Version 7.2
param(
    [Parameter(Mandatory)][string]$ClientZip,
    [Parameter(Mandatory)][string]$Dotnet,
    [switch]$VerifyRelease
)
$ErrorActionPreference='Stop'
$Dotnet=(Resolve-Path -LiteralPath $Dotnet).Path
$ClientZip=(Resolve-Path -LiteralPath $ClientZip).Path
if((Get-FileHash -LiteralPath $ClientZip).Hash -ne '52e33d5cceddf39bbef60448e243447342a03907c8cecfa45e174b453622d0ed'){throw 'Expected the original Meitou-0.47.1-win-x64.zip'}
$root=$PSScriptRoot
Set-Location -LiteralPath $root
$env:DOTNET_ROOT=Split-Path -Parent $Dotnet
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
foreach($key in 'DOTNET_CLI_HOME','NUGET_PACKAGES','TEMP','APPDATA','LOCALAPPDATA','DOTNET_BUNDLE_EXTRACT_BASE_DIR','USERPROFILE'){
    $p=[IO.Directory]::CreateDirectory((Join-Path $root ".build\$key")).FullName
    [Environment]::SetEnvironmentVariable($key,$p,'Process')
}
$env:TMP=$env:TEMP
$feed=[IO.Directory]::CreateDirectory((Join-Path $root '.build\empty-feed')).FullName
if((& $Dotnet --version) -ne '11.0.101'){throw 'Expected the .NET 11.0.101 SDK'}
$folder='Meitou-0.47.1-win-x64'
$release=[IO.Directory]::CreateDirectory((Join-Path $root "Workspace\Meitou\$folder")).FullName
$zip=[IO.Compression.ZipFile]::OpenRead($ClientZip)
try{
    foreach($line in Get-Content -LiteralPath 'AnimalLab\references.txt'){
        $name,$hash=$line.Split(' ')
        if($name -eq 'Meitou.Simulation'){continue}
        if($name -notmatch '^[A-Za-z0-9.]+$'){throw 'Invalid reference'}
        $file=Join-Path $release "$name.dll"
        if(!(Test-Path -LiteralPath $file)){
            [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("$folder/$name.dll"),$file)
        }
        if((Get-FileHash -LiteralPath $file).Hash -ne $hash){throw "Unexpected reference $name"}
    }
}finally{$zip.Dispose()}

# The right-hand side is a virtual symbol name, never a path for I/O.
$pathMap="-p:PathMap=$root=A:\Games\KenshiStarWarsEdition"
$flags=@('-c','Release','--source',$feed,'-p:NuGetAudit=false','-p:UseSharedCompilation=false','--disable-build-servers',$pathMap)
Set-Location -LiteralPath (Join-Path $root 'Locale07\Core')
& $Dotnet build ReworkedRU.csproj @flags
if($LASTEXITCODE){throw 'Core build failed'}
Set-Location -LiteralPath (Join-Path $root 'Animal07')
& $Dotnet build Animal07.csproj @flags
if($LASTEXITCODE){throw 'Simulation build failed'}
Set-Location -LiteralPath (Join-Path $root 'RU2Tool')
& $Dotnet build RU2Tool.csproj @flags
if($LASTEXITCODE){throw 'RU2 installer build failed'}
Set-Location -LiteralPath $root
$products=[ordered]@{
    'Locale07\Core\bin\Release\net11.0\Meitou.Core.dll'='C0C2D81BB6BFDA742E41BAF0B269B3AE6A1EBDA33CABA3BF05B8447A8726112D'
    'Animal07\bin\Release\net11.0\Meitou.Simulation.dll'='9C66327D23391486C5684B892D83D109F6AEB94FAD6EB938FBEA0BDB619BC958'
    'RU2Tool\bin\Release\net11.0\win-x64\FrontierRU2.exe'='86300EDDFDF87A6DFE3E705EB65EA5DC54AABF93ECFDB5E89E51CE805C1D10B2'
    'RU2Tool\bin\Release\net11.0\win-x64\FrontierRU2.dll'='2ADC910AA2F51E45E3FCAFAC80A1C85673728D4A600BA545B755FF85B828F16D'
}
$matched=$true
foreach($file in $products.Keys){
    $actual=(Get-FileHash -LiteralPath $file).Hash
    "$actual  $file"
    if($actual -ne $products[$file]){$matched=$false}
}
if($VerifyRelease -and !$matched){throw 'Build completed, but did not byte-match this release.'}
