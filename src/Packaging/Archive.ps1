param(
    [Parameter(Mandatory = $true)][string]$PublishDirectory,
    [string]$RuntimeIdentifier = 'win-x64'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$publish = (Resolve-Path -LiteralPath $PublishDirectory).Path.TrimEnd('\')
$archiveDirectory = Join-Path $root 'bin\Release-Archives'
$runtimeDirectory = Join-Path $root 'runtime'
$python = Get-ChildItem -LiteralPath $runtimeDirectory -Directory -Filter 'cpython-*-windows-x86_64-none' |
    Where-Object { -not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -and
        (Test-Path -LiteralPath (Join-Path $_.FullName 'python.exe') -PathType Leaf) } |
    Select-Object -First 1
$weights = Join-Path $root 'models\FGAesQ.pt'
$exifTool = Join-Path $runtimeDirectory 'exiftool'
if (-not $python -or -not (Test-Path -LiteralPath $weights -PathType Leaf) -or
    -not (Test-Path -LiteralPath (Join-Path $exifTool 'exiftool.exe') -PathType Leaf) -or
    -not (Test-Path -LiteralPath (Join-Path $exifTool 'exiftool_files') -PathType Container)) {
    throw 'The bundled Python runtime, FGAesQ checkpoint, and ExifTool are required to archive a portable package.'
}

New-Item -ItemType Directory -Path $archiveDirectory -Force | Out-Null
$platformName = $RuntimeIdentifier.Split('-')[0]
$name = "FGAesQ-$platformName-portable-$(Get-Date -Format 'yyMMdd-HHmmss')"
$temporary = Join-Path $archiveDirectory "$name.partial.zip"
$destination = Join-Path $archiveDirectory "$name.zip"

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$compression = [IO.Compression.CompressionLevel]::Fastest
$archive = [IO.Compression.ZipFile]::Open($temporary, [IO.Compression.ZipArchiveMode]::Create)
function Add-File([string]$path, [string]$entry) {
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $path, $entry, $compression) | Out-Null
}
function Add-Tree([string]$path, [string]$prefix) {
    $path = $path.TrimEnd('\')
    Get-ChildItem -LiteralPath $path -File -Recurse | ForEach-Object {
        if ($_.FullName -notmatch '\\__pycache__\\|\.pyc$' -and
            ($prefix -ne 'src/Desktop' -or $_.FullName -notmatch '\\Desktop\\(?:obj|bin)\\')) {
            $relative = $_.FullName.Substring($path.Length + 1).Replace('\', '/')
            Add-File $_.FullName "$prefix/$relative"
        }
    }
}

try {
    Add-Tree $publish 'app'
    Add-Tree $python.FullName "runtime/$($python.Name)"
    Add-Tree $exifTool 'runtime/exiftool'
    Add-Tree (Join-Path $root 'src\Inference') 'src/Inference'
    Add-Tree (Join-Path $root 'src\Desktop') 'src/Desktop'
    Add-Tree (Join-Path $root 'src\Packaging') 'src/Packaging'
    Add-File $weights 'models/FGAesQ.pt'
    foreach ($file in @('FGAesQ.cmd', 'Open FGAesQ.cmd', 'README.md', 'README_CN.md')) {
        Add-File (Join-Path $root $file) $file
    }
}
finally {
    $archive.Dispose()
}
Move-Item -LiteralPath $temporary -Destination $destination
Write-Output "Portable archive: $destination"
