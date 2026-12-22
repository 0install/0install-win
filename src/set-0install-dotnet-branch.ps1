# Updates Directory.Build.props to the latest successful CI build of a 0install-dotnet branch.
# Requires the GitHub CLI (logged in) and NuGet credentials for https://nuget.pkg.github.com/0install/index.json.
Param ([Parameter(Mandatory)] [String]$Branch)
$ErrorActionPreference = "Stop"
pushd $PSScriptRoot

try {
    $sha = gh api -X GET repos/0install/0install-dotnet/actions/workflows/build.yml/runs -f branch=$Branch -f event=push -f status=success -f per_page=1 --jq '.workflow_runs[0].head_sha[0:7] // empty'
    if ($LASTEXITCODE -ne 0) {throw "Exit Code: $LASTEXITCODE"}
    if (!$sha) {throw "No successful build found for 0install-dotnet branch $Branch"}

    # Find package by commit rather than highest version, to ignore other branches and force-pushed commits
    $packages = dotnet package search ZeroInstall.Commands --exact-match --prerelease --source https://nuget.pkg.github.com/0install/index.json --format json
    if ($LASTEXITCODE -ne 0) {throw "Exit Code: $LASTEXITCODE`n$packages"}
    $version = ($packages | Out-String | ConvertFrom-Json).searchResult.packages.version |
        Where-Object {$_.EndsWith("-$sha")} | Select-Object -First 1
    if (!$version) {throw "No package found for 0install-dotnet commit $sha"}

    echo "Latest build of 0install-dotnet branch ${Branch}: $version"
    .\set-0install-dotnet-version.ps1 $version
} finally {
    popd
}
