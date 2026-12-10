param([string]$SdkZip)
$ErrorActionPreference='Stop'
Start-Transcript -Path (Join-Path $PSScriptRoot 'build-log.txt') -Force | Out-Null
try {
  if($SdkZip) { & (Join-Path $PSScriptRoot 'PREPARE_SDK.ps1') -SdkZip $SdkZip }
  foreach($n in @('RengaCOMAPI.tlb','Renga.NET8.PluginUtility.dll')) {if(!(Test-Path (Join-Path $PSScriptRoot ('sdk\'+$n)))){throw "Missing SDK $n"}}
  $msbuild=Get-Command msbuild.exe -ErrorAction Stop
  & $msbuild.Source (Join-Path $PSScriptRoot 'src\RengaKMD.Lab.csproj') /restore /t:Rebuild '/p:Configuration=Release;Platform=x64' /verbosity:minimal
  if($LASTEXITCODE -ne 0){throw 'MSBuild failed. See build-log.txt'}
  $out=Join-Path $PSScriptRoot '_build\RengaKMD.Lab'
  foreach($n in @('RengaKMD.Lab.dll','RengaKMD.Lab.rndesc','Renga.NET8.PluginUtility.dll')) {if(!(Test-Path (Join-Path $out $n))){throw "Missing $n"}}
  if(@(Get-ChildItem (Join-Path $out 'Fixtures') -Filter '*.step' -ErrorAction Stop).Count -ne 8) {throw 'Expected 8 STEP fixtures'}
  $ref=Join-Path $out 'Reference\KMD_reference.rnp'
  if(!(Test-Path $ref)){throw 'Missing reference RNP'}
  if((Get-FileHash $ref -Algorithm SHA256).Hash -ne '302ba5edad75049141d4dbc8cfb98a40e3bb0b1f118156f0f270a91bf51cc72d'){throw 'Reference RNP SHA256 mismatch'}
  [xml]$desc=Get-Content (Join-Path $out 'RengaKMD.Lab.rndesc') -Raw
  if($desc.RengaPlugin.Version -ne '1.5.0.0'){throw 'Invalid descriptor version'}
  foreach($n in @('Assets\kmd.png','Assets\kmd-toolbar.png')) {if(!(Test-Path (Join-Path $out $n))){throw "Missing $n"}}
  foreach($ext in @('rst','json','lua')) {if(@(Get-ChildItem (Join-Path $out 'Fasteners') -Filter ('*.'+$ext) -ErrorAction Stop).Count -ne 7){throw "Expected seven Fasteners .$ext files"}}
  foreach($ext in @('rst','json','lua')) {if(@(Get-ChildItem (Join-Path $out 'STDL_Library') -Filter ('*.'+$ext) -ErrorAction Stop).Count -ne 104){throw "Expected 104 STDL_Library .$ext files"}}
  foreach($n in @('export_type.json','export_attr_qto_pset.json','export_layer.json')) {if(!(Test-Path (Join-Path $out ('IFCMap\'+$n)))){throw "Missing IFCMap $n"}}
  Write-Host "Build output: $out" -ForegroundColor Green
} finally {Stop-Transcript | Out-Null}
