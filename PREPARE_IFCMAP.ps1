param([Parameter(Mandatory=$true)][string]$Directory)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $Directory).Path
$dest = Join-Path $PSScriptRoot 'src\IFCMap'
$names = @('export_type.json','export_attr_qto_pset.json','export_layer.json')
foreach ($n in $names) {
  $file = Join-Path $source $n
  if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing IFC mapping: $file" }
  Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json | Out-Null
}
New-Item -ItemType Directory -Force -Path $dest | Out-Null
foreach ($n in $names) {
  $from = Join-Path $source $n; $to = Join-Path $dest $n
  if ([IO.Path]::GetFullPath($from) -ne [IO.Path]::GetFullPath($to)) { Copy-Item -LiteralPath $from -Destination $to -Force }
}
Write-Host 'Local IFC mapping prepared.'
