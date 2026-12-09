$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$destination = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
& $compiler /nologo /target:winexe /platform:x86 /r:System.Drawing.dll /r:System.Windows.Forms.dll "/out:$destination\FakeEngine.exe" "$PSScriptRoot\FakeEngine.cs"
if ($LASTEXITCODE) { throw 'Fake engine compilation failed' }
& $compiler /nologo /platform:x86 "/win32manifest:$PSScriptRoot\..\src\app.manifest" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Core.dll /r:System.Xml.dll "/out:$destination\MonitorTests.exe" "$PSScriptRoot\MonitorTests.cs" "$PSScriptRoot\..\src\MultiMonitor.cs" "$PSScriptRoot\..\src\NativeEngine.cs" "$PSScriptRoot\..\src\EnginePrivateData.cs" "$PSScriptRoot\..\src\MonitorModules.cs" "$PSScriptRoot\..\src\Common.cs"
if ($LASTEXITCODE) { throw 'Test compilation failed' }
& "$destination\MonitorTests.exe"
if ($LASTEXITCODE) { throw 'Monitor integration tests failed' }
