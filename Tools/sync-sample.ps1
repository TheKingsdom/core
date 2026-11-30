# Copies the Game assembly of this project into the "Game Starter" sample of the package.
# With -Check the script changes nothing. It fails if the sample is different from the sources.
param([switch]$Check)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$sample = Join-Path $root 'Packages/com.thekingsdom.core/Samples~/Game'

# Source path in the project -> path in the sample. Each entry also has a .meta file.
$entries = [ordered]@{
    'Assets/Scripts/Game'               = 'Scripts'
    'Assets/Resources/RecordsStorage.asset' = 'Resources/RecordsStorage.asset'
    'Assets/Scenes/ClientScene.unity'   = 'Scenes/ClientScene.unity'
}

function Copy-Sample([string]$destination)
{
    foreach ($entry in $entries.GetEnumerator())
    {
        $source = Join-Path $root $entry.Key
        $target = Join-Path $destination $entry.Value
        New-Item -ItemType Directory -Force (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath $source -Destination $target -Recurse
        Copy-Item -LiteralPath "$source.meta" -Destination "$target.meta"
    }
}

function Get-Snapshot([string]$directory)
{
    if (-not (Test-Path -LiteralPath $directory))
    {
        return @()
    }

    $prefix = (Resolve-Path -LiteralPath $directory).Path.Length
    Get-ChildItem -LiteralPath $directory -Recurse -File | ForEach-Object {
        $text = [IO.File]::ReadAllText($_.FullName).Replace("`r`n", "`n")
        "$($_.FullName.Substring($prefix))`n$text"
    } | Sort-Object
}

if ($Check)
{
    $temporary = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
    try
    {
        Copy-Sample $temporary
        $expected = (Get-Snapshot $temporary) -join "`n"
        $actual = (Get-Snapshot $sample) -join "`n"
    }
    finally
    {
        Remove-Item -LiteralPath $temporary -Recurse -Force -ErrorAction SilentlyContinue
    }

    if ($expected -cne $actual)
    {
        Write-Host 'The sample is out of date. Run Tools/sync-sample.ps1.'
        exit 1
    }

    Write-Host 'The sample is up to date.'
    exit 0
}

if (Test-Path -LiteralPath $sample)
{
    Remove-Item -LiteralPath $sample -Recurse -Force
}

Copy-Sample $sample
Write-Host "Sample updated: $sample"
