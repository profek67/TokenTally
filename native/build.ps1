param(
    [string]$Html = "$PSScriptRoot/../build/TokenTally.html",
    [string]$Icon = "$PSScriptRoot/../build/app.ico",
    [switch]$Smoke
)
$ErrorActionPreference = 'Stop'
$Html = (Resolve-Path -LiteralPath $Html).Path
if ($Icon) { $Icon = (Resolve-Path -LiteralPath $Icon).Path }
Push-Location $PSScriptRoot
try {
    $version = '1.0.4402.50'
    if (!(Test-Path sdk.zip)) {
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile sdk.zip -UseBasicParsing
    }
    if ((Get-FileHash sdk.zip).Hash -ne 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B') {
        throw 'WebView2 package checksum mismatch.'
    }
    if (!(Test-Path sdk)) { Expand-Archive sdk.zip -DestinationPath sdk }
    $zstd = 'zstd-v1.6.0-win64'
    $dll = 'TokenTally.Zstd.1.6.0.dll'
    $license = 'Zstd-LICENSE.txt'
    if (!(Test-Path "../build/$zstd.zip")) {
        Invoke-WebRequest "https://github.com/meta/zstd/releases/download/v1.6.0/$zstd.zip" -OutFile "../build/$zstd.zip" -UseBasicParsing
    }
    if ((Get-FileHash "../build/$zstd.zip").Hash -ne 'D1B4337932739F4DCA65C9E98517D1DC6724D6F378DFFF2EBB0EAD81B9E6D4F2') {
        throw 'Zstandard package checksum mismatch.'
    }
    if (!(Test-Path "../build/$license")) {
        Invoke-WebRequest 'https://raw.githubusercontent.com/meta/zstd/v1.6.0/LICENSE' -OutFile "../build/$license" -UseBasicParsing
    }
    if ((Get-FileHash "../build/$license").Hash -ne '7055266497633C9025B777C78EB7235AF13922117480ED5C674677ADC381C9D8') {
        throw 'Zstandard license checksum mismatch.'
    }
    if (!(Test-Path "../build/$dll") -or (Get-FileHash "../build/$dll").Hash -ne 'B6B5DDE0F586616B7962EA53E47473E90F22EC800C991B23357593E9410059E0') {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path "../build/$zstd.zip").Path)
        try {
            $output = Join-Path $PSScriptRoot "../build/$dll"
            [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry("$zstd/dll/libzstd.dll"), $output, $true)
        } finally { $archive.Dispose() }
    }
    $options = @('/nologo', '/codepage:65001', '/target:winexe', '/platform:x64', '/optimize+', '/win32manifest:app.manifest',
        "/resource:../build/$dll,$dll", "/resource:../build/$license,$license",
        "/resource:$Html,home", '/resource:sdk/runtimes/win-x64/native/WebView2Loader.dll,WebView2Loader.dll',
        '/resource:sdk/LICENSE.txt,WebView2-LICENSE.txt', '/resource:sdk/NOTICE.txt,WebView2-NOTICE.txt')
    if ($Icon) { $options += "/win32icon:$Icon" }
    foreach ($module in 'Core', 'WinForms') {
        $dll = "Microsoft.Web.WebView2.$module.dll"
        $options += "/reference:sdk/lib/net462/$dll", "/resource:sdk/lib/net462/$dll,$dll"
    }
    if ($Smoke) { $options += '/define:SMOKE', '/out:Smoke.exe' }
    else { $options += '/out:TokenTally.exe' }
    $options += '/reference:System.Web.Extensions.dll,System.Security.dll,System.Net.Http.dll'
    & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" @options App.cs TrayMenu.cs Bridge.cs ChatWindows.cs ModelUsage.cs Profiles.cs CodexClient.cs Updater.cs
    if ($LASTEXITCODE) { throw 'Windows build failed.' }
    $file = if ($Smoke) { 'Smoke.exe' } else { 'TokenTally.exe' }
    $version = (Get-Content ../package.json -Raw | ConvertFrom-Json).version
    if ((Get-Item $file).VersionInfo.FileVersion -ne "$version.0") {
        throw "Windows file version does not match package version $version."
    }
} finally { Pop-Location }
