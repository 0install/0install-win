# Sets the Zero Install .NET version in Directory.Build.props, along with the NanoByte.Common version it depends on.
Param ([Parameter(Mandatory)] [String]$Version)
$ErrorActionPreference = "Stop"
pushd $PSScriptRoot

$tempDir = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid())
try {
    dotnet nuget locals http-cache --clear
    dotnet package download "ZeroInstall.Model@$Version" --prerelease --output $tempDir --verbosity quiet
    if ($LASTEXITCODE -ne 0) {throw "Exit Code: $LASTEXITCODE"}

    [xml]$nuspec = Get-Content "$tempDir\zeroinstall.model\$Version\zeroinstall.model.nuspec"
    $nanoByteCommonVersion = $nuspec.package.metadata.dependencies.group.dependency |
        Where-Object id -eq "NanoByte.Common" | Select-Object -First 1 -ExpandProperty version
    if (!$nanoByteCommonVersion) {throw "ZeroInstall.Model $Version has no dependency on NanoByte.Common"}

    $propsFile = "$PSScriptRoot\Directory.Build.props"
    $props = [IO.File]::ReadAllText($propsFile) `
        -replace '(?<=<ZeroInstallVersion>)[^<]*', $Version `
        -replace '(?<=<NanoByteCommonVersion>)[^<]*', $nanoByteCommonVersion
    [IO.File]::WriteAllText($propsFile, $props)
} finally {
    if (Test-Path $tempDir) {Remove-Item -Recurse -Force $tempDir}
    popd
}
