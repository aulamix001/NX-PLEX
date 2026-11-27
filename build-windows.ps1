$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'build-win'

cmake -S $PSScriptRoot -B $build -G 'Visual Studio 17 2022' -A x64
if ($LASTEXITCODE -ne 0) { throw 'Falha na configuração do CMake.' }

cmake --build $build --config Release --target NXPLEX_VST3 --parallel
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação do VST3.' }

$plugin = Join-Path $build 'NXPLEX_artefacts/Release/VST3/NX-PLEX.vst3'
$binary = Join-Path $plugin 'Contents/x86_64-win/NX-PLEX.vst3'
if (-not (Test-Path -LiteralPath $binary -PathType Leaf)) {
    throw "Binário VST3 x64 ausente: $binary"
}

Write-Output "VST3 gerado em: $plugin"
