#Requires -Version 7.4
param([string] $Destination=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$own = !$env:CODEX_PROJECT_TEMP
if ($own) {
    $parent = Split-Path -Parent $PSScriptRoot
    $scratch = Join-Path $parent ('.codex-tmp-' + [guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $scratch
    $prev = @($env:TEMP,$env:TMP,$env:TMPDIR)
    $env:TEMP=$env:TMP=$env:TMPDIR=$scratch
} else { $scratch=$env:CODEX_PROJECT_TEMP }
try {
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$source = Join-Path $PSScriptRoot 'Source'
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','Accessibility.dll','WPF\WindowsBase.dll','WPF\UIAutomationClient.dll','WPF\UIAutomationTypes.dll') | ForEach-Object { '/reference:' + (Join-Path $fx $_) }
# Flyouts use native backgrounds. Explorer has a separate wallpaper texture.
$files = (Get-ChildItem -LiteralPath $source -Filter '*.cs' | Where-Object Name -NotIn @('TrayGlass.cs','PanelArt.cs')).FullName
$cs=Join-Path $fx 'csc.exe'
$ic=Join-Path $scratch 'Glass.ico'
$artist=Join-Path $scratch 'MakeIcon.exe'
$bin=Join-Path $scratch 'Glacier.exe'
$pkg=Join-Path $Destination 'Glacier-Setup-x64.exe'
& $cs /nologo /utf8output /langversion:5 /codepage:65001 /reference:System.Drawing.dll ('/out:'+$artist) (Join-Path $PSScriptRoot 'Installer\MakeIcon.cs')
& $artist $ic
$opts=@('/nologo','/utf8output','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/langversion:5',('/win32manifest:' + (Join-Path $source 'app.manifest')),('/win32icon:'+$ic))
& $cs @opts ('/out:'+$bin) @refs @files
& $cs @opts ('/out:'+$pkg) ('/resource:'+$bin+',Glacier.exe') /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'Installer\Setup.cs') (Join-Path $source 'Lens.cs') (Join-Path $source 'WindowEdges.cs')
Get-Item -LiteralPath $pkg | Select-Object Name,Length
} finally {
    if ($own) {
        $env:TEMP,$env:TMP,$env:TMPDIR=$prev
        $d=Get-Item -LiteralPath $scratch -Force
        if($d.Parent.FullName -ne $parent -or ($d.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $d.FullName -ne $scratch){throw 'Check build folder'}
        [IO.Directory]::Delete($scratch,$true)
        if(Test-Path -LiteralPath $scratch){throw 'Build folder cleanup failed'}
    }
}
