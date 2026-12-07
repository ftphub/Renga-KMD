param([Parameter(Mandatory=$true)][string]$OutputDir)
$ErrorActionPreference='Stop'
$dir=[System.IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$log=Join-Path $dir 'rst-build.log'
$stage=Join-Path $dir ('.stage-'+[Guid]::NewGuid().ToString('N'))
$builder=Join-Path $PSScriptRoot 'tools\RstBuilder\RstBuilder.exe'
if (!(Test-Path -LiteralPath $builder)) {
  $ready = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src\Fasteners') -Filter '*.rst' -File)
  if ($ready.Count -ne 7) { throw 'RstBuilder missing and seven supplied RST templates not found.' }
  foreach ($f in $ready) { Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $dir $f.Name) -Force }
  'Using seven supplied RST templates; optional RstBuilder not installed.' | Set-Content -Encoding UTF8 $log
  exit 0
}
try {
  'STDL SDK RstBuilder; output templates built from the supplied source, no original files overwritten.' | Set-Content -Encoding UTF8 $log
  New-Item -ItemType Directory -Force -Path $stage | Out-Null
  $folders=@(Get-ChildItem (Join-Path $PSScriptRoot 'src\Fasteners') -Filter '*.json' | Sort-Object Name)
  if($folders.Count -ne 7){throw 'Expected seven source schemas'}
  foreach($f in $folders){
    $rst=Join-Path $stage ($f.BaseName+'.rst')
    $config=$f.FullName; $lua=[System.IO.Path]::ChangeExtension($config,'.lua')
    & $builder $config $lua -s 1.0 -o $rst 2>&1 | Out-File -Encoding UTF8 -Append $log
    if($LASTEXITCODE -ne 0 -or !(Test-Path $rst) -or (Get-Item $rst).Length -lt 100){throw ('RstBuilder failed: '+$f.Name)}
    ('OK '+$f.Name) | Add-Content -Encoding UTF8 $log
  }
  foreach($f in Get-ChildItem $stage -Filter '*.rst'){Copy-Item $f.FullName (Join-Path $dir $f.Name) -Force}
  'SUCCESS: all seven templates rebuilt.' | Add-Content -Encoding UTF8 $log
} catch {
  ('FAILED: '+$_) | Add-Content -Encoding UTF8 $log
  Write-Warning ('RST rebuild failed; supplied RST archives remain available. See '+$log)
  exit 1
} finally {if(Test-Path $stage){Remove-Item -LiteralPath $stage -Recurse -Force}}
