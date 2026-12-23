# Run from PowerShell to build the Windows x64 release with its desktop runtime.
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Clothesline.csproj'
$version = [version]([xml](Get-Content -Raw -LiteralPath $project)).Project.PropertyGroup.Version
$tag = if ($version.Build -eq 0) { $version.ToString(2) } else { $version.ToString(3) }
$runtime = '8.0.34'
$out = Join-Path $PSScriptRoot "dist/v$tag-win-x64"
$zip = Join-Path $PSScriptRoot "dist/Clothesline-v$tag-win-x64-portable.zip"
$cache = Join-Path $PSScriptRoot 'obj/portable-cache'
$paths = @{
    DOTNET_CLI_HOME = $PSScriptRoot
    TEMP = "$cache/tmp"
    TMP = "$cache/tmp"
    NUGET_PACKAGES = "$cache/packages"
    NUGET_HTTP_CACHE_PATH = "$cache/http"
    NUGET_SCRATCH = "$cache/scratch"
}
$saved = @{}
try {
    New-Item -ItemType Directory -Force -Path $paths.TEMP, $out | Out-Null
    foreach ($key in $paths.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key)
        [Environment]::SetEnvironmentVariable($key, $paths[$key])
    }
    dotnet publish $project -c Release -r win-x64 --self-contained true --nologo -o $out `
        "-p:RuntimeFrameworkVersion=$runtime" -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
    $core = Join-Path $env:NUGET_PACKAGES "microsoft.netcore.app.runtime.win-x64/$runtime"
    $desktop = Join-Path $env:NUGET_PACKAGES "microsoft.windowsdesktop.app.runtime.win-x64/$runtime"
    $notices = Join-Path $out 'Runtime-Notices.txt'
    Get-Content -LiteralPath "$core/LICENSE.TXT","$desktop/LICENSE","$core/THIRD-PARTY-NOTICES.TXT" -Encoding UTF8 |
        Set-Content -LiteralPath $notices -Encoding UTF8
    # Never package local workspace settings or old files that may be in the output directory.
    $exe = Join-Path $out 'Clothesline.exe'
    $license = Join-Path $out 'LICENSE'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination $license -Force
    Compress-Archive -LiteralPath $exe,$license,$notices -DestinationPath $zip -CompressionLevel Fastest -Force
    $digest = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$zip.sha256" -Encoding ASCII -Value "$digest  $([IO.Path]::GetFileName($zip))"
    Get-FileHash -LiteralPath $exe,$zip -Algorithm SHA256
} finally {
    foreach ($key in $saved.Keys) {
        [Environment]::SetEnvironmentVariable($key, $saved[$key])
    }
}
