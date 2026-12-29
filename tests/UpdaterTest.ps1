$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sandbox = New-Item -ItemType Directory -Path (Join-Path $root "build/update-$([guid]::NewGuid().ToString('N'))")
$fixture = Join-Path $sandbox.FullName 'TokenTally.exe'
$candidate = Join-Path $root 'native/TokenTally.exe'
$hash = (Get-FileHash -LiteralPath $candidate).Hash
try {
    & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /platform:x64 "/out:$fixture" /r:System.Net.Http.dll,System.Web.Extensions.dll "$root\native\Updater.cs" "$PSScriptRoot\UpdaterTest.cs"
    if ($LASTEXITCODE) { throw 'Updater test compilation failed.' }
    $oldHash = (Get-FileHash -LiteralPath $fixture).Hash
    & $fixture $candidate
    if ($LASTEXITCODE -or (Get-FileHash -LiteralPath $fixture).Hash -ne $hash -or
        (Get-FileHash -LiteralPath "$fixture.previous").Hash -ne $oldHash) {
        throw 'Updater swap or backup did not match.'
    }
    Write-Host 'PASS release validation, downgrade protection, tamper check, atomic swap and backup'
} finally {
    Remove-Item -LiteralPath $fixture,"$fixture.previous" -Force -ErrorAction SilentlyContinue
    [IO.Directory]::Delete($sandbox.FullName)
}
