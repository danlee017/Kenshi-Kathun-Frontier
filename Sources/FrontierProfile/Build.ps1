# SPDX-License-Identifier: GPL-3.0-or-later
# PowerShell 7, Microsoft VC++ 2010 x64, Windows SDK 7.1, Boost 1.60, KenshiLib 0.5.0 headers.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$VC,
    [Parameter(Mandatory)][string]$SDK,
    [Parameter(Mandatory)][string]$Boost,
    [Parameter(Mandatory)][string]$KenshiInclude,
    [string]$VCInclude="$VC\include"
)
$ErrorActionPreference='Stop'
$bin="$VC\bin\amd64"
$ogre=[IO.Path]::GetFullPath("$KenshiInclude\..\Libraries\ogre\OgreMain_x64.lib")
if((Get-FileHash -LiteralPath $ogre).Hash -ne '97DB9603ACAA5FF19FA58F73BF7362E7298F99E96B36243563BEBA0334337928'){
    throw 'Check OgreMain_x64 import library from the KenshiLib SDK'
}
if((Get-Item -LiteralPath "$bin\cl.exe").VersionInfo.FileMajorPart -ne 16){throw 'Use VC10 x64'}
if(!(Select-String -LiteralPath "$Boost\boost\version.hpp" -Pattern '^#define BOOST_VERSION 106000$')){throw 'Use Boost 1.60'}
if((Get-FileHash -LiteralPath "$KenshiInclude\kenshi\GameWorld.h").Hash -ne '4077A0C180A997441A29D50672F32C737E733D99BC276F28768022BCC51FBB2B'){
    throw 'Check KenshiLib 0.5.0 headers (including line endings in GameWorld.h)'
}
$out=[IO.Directory]::CreateDirectory("$PSScriptRoot\build").FullName
$tmp=[IO.Directory]::CreateDirectory("$out\tmp").FullName
$override=@{
    PATH="$bin;$env:PATH"; TMP=$tmp; TEMP=$tmp
    INCLUDE="$KenshiInclude\ois;$KenshiInclude;$KenshiInclude\ogre;$VCInclude;$SDK\Include;$Boost"
    LIB="$VC\lib\amd64;$SDK\Lib\x64"
    CL=$null; _CL_=$null; LINK=$null; _LINK_=$null
}
$old=@{}
Push-Location -LiteralPath $out
try {
    foreach($key in $override.Keys) {
        $old[$key]=[Environment]::GetEnvironmentVariable($key)
        [Environment]::SetEnvironmentVariable($key,$override[$key])
    }
    # Import library only. No statically linked KenshiLib code or game object files.
    & "$bin\lib.exe" /nologo /machine:x64 /def:..\KenshiLib.def /out:KenshiLib.lib
    if($LASTEXITCODE){throw 'Import library failed'}
    & "$bin\cl.exe" /nologo /c /GL /MD /O2 /Gy /Oi /EHsc /DNDEBUG /DBOOST_ALL_NO_LIB /D_WINDOWS /D_USRDLL /D_UNICODE /DUNICODE /Zc:wchar_t /W2 ..\FrontierProfile.cpp
    if($LASTEXITCODE){throw 'Profile compile failed'}
    & "$bin\link.exe" /nologo /ltcg /dll /machine:x64 /subsystem:windows /opt:ref /opt:icf /incremental:no /manifest:no /out:FrontierProfile.dll FrontierProfile.obj KenshiLib.lib $ogre kernel32.lib advapi32.lib
    if($LASTEXITCODE){throw 'Profile link failed'}

    # VC10 lacks the reproducible-build switch. Give the two date fields of
    # our unsigned build product a fixed date, leaving all executable sections alone.
    $dll="$out\FrontierProfile.dll"
    $image=[IO.File]::ReadAllBytes($dll)
    $reader=[Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new($image,$false))
    try {
        $headers=$reader.PEHeaders
        $exports=0
        if(!$headers.IsDll -or $headers.PEHeader.CertificateTableDirectory.Size -or $headers.PEHeader.CheckSum -or
           !$headers.TryGetDirectoryOffset($headers.PEHeader.ExportTableDirectory,[ref]$exports)){throw 'Unexpected link output'}
        [Array]::Clear($image,($headers.CoffHeaderStartOffset+4),4)
        [Array]::Clear($image,($exports+4),4)
    } finally { $reader.Dispose() }
    [IO.File]::WriteAllBytes($dll,$image)
    Get-FileHash -LiteralPath $dll | Format-List
} finally {
    foreach($key in $old.Keys){[Environment]::SetEnvironmentVariable($key,$old[$key])}
    Pop-Location
}
