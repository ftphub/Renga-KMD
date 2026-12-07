param([Parameter(Mandatory=$true)][string]$SdkZip)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $SdkZip).Path)
try {
  $dest=Join-Path $PSScriptRoot 'sdk'
  New-Item -ItemType Directory -Force -Path $dest | Out-Null
  foreach($n in @('RengaCOMAPI.tlb','Renga.NET8.PluginUtility.dll')) {
    $e=@($zip.Entries | Where-Object {$_.Name -eq $n})
    if($e.Count -ne 1){throw "Expected exactly one $n"}
    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e[0],(Join-Path $dest $n),$true)
  }
} finally {$zip.Dispose()}
