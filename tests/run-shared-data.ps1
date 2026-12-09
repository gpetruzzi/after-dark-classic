$ErrorActionPreference = 'Stop'
python (Join-Path $PSScriptRoot 'make_shared_fixture.py')
if ($LASTEXITCODE) { throw 'Fixture generation failed' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot '..\src'
$exe = Join-Path $PSScriptRoot 'bin\SharedDataTests.exe'
& $compiler /nologo /platform:x86 /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll "/out:$exe" "$PSScriptRoot\SharedDataTests.cs" "$source\Common.cs" "$source\MultiMonitor.cs" "$source\NativeEngine.cs" "$source\EnginePrivateData.cs"
if ($LASTEXITCODE) { throw 'Shared DATA test compilation failed' }
& $exe
if ($LASTEXITCODE) { throw 'Shared DATA tests failed' }
