$ErrorActionPreference = 'Stop'
$sha = 'A6820F2E507DA17CA63F7D27B0AB1DAE8481895F99F8F3192924C6C0FDDD2213'
$file = "$env:LOCALAPPDATA\Programs\OpenAI\Codex\bin\codex.exe"
if (!(Test-Path $file) -or (Get-FileHash $file).Hash -ne $sha) {
    $file = "$PSScriptRoot/../build/codex.exe"
    if (!(Test-Path $file) -or (Get-FileHash $file).Hash -ne $sha) {
        Invoke-WebRequest 'https://github.com/openai/codex/releases/download/rust-v0.179.0/codex-x86_64-pc-windows-msvc.exe' -OutFile $file
    }
}
if ((Get-FileHash $file).Hash -ne $sha) { throw 'Codex checksum mismatch' }
$inputFile = [IO.File]::OpenRead($file)
try {
    $outFile = [IO.File]::Create("$PSScriptRoot/../build/codex.gz.tmp")
    $zip = [IO.Compression.GZipStream]::new($outFile,[IO.Compression.CompressionLevel]::Optimal)
    try { $inputFile.CopyTo($zip) } finally { $zip.Dispose() }
} finally { $inputFile.Dispose() }
Move-Item -LiteralPath "$PSScriptRoot/../build/codex.gz.tmp" -Destination "$PSScriptRoot/../build/codex.gz" -Force
