<#
.SYNOPSIS
  Windows 새 PC 에 펌웨어 개발 환경을 설치한다.

.DESCRIPTION
  Python 이 없으면 설치하고, 나머지는 tools\setup_tools.py 에 맡긴다. 여러 번 실행해도 된다.

      powershell -ExecutionPolicy Bypass -File tools\setup_windows.ps1                이 프로젝트에 필요한 것
      powershell -ExecutionPolicy Bypass -File tools\setup_windows.ps1 nxp ti zynq    제조사를 골라서
      powershell -ExecutionPolicy Bypass -File tools\setup_windows.ps1 all            전부

.PARAMETER ToolsDir
  zip 도구를 풀 폴더. 기본 C:\Dev\Tools (공백과 한글이 없는 경로).

.PARAMETER NoBuild
  설치 뒤 첫 빌드를 하지 않는다.
#>
param(
  [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
  [string[]]$Groups = @(),
  [string]$ToolsDir = "",
  [switch]$NoBuild
)

$ErrorActionPreference = "Stop"

function Find-Python {
  # 이름만 있는 Microsoft Store 바로가기(WindowsApps)를 거르려고 실제로 실행해 본다
  $found = @(Get-Command python.exe, py.exe -All -ErrorAction SilentlyContinue | ForEach-Object { $_.Source })
  $found += @(Get-Item "$env:LOCALAPPDATA\Programs\Python\Python3*\python.exe", "$env:ProgramFiles\Python3*\python.exe" -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
  foreach ($exe in $found) {
    try { $out = & $exe -c "import sys; print(int(sys.version_info >= (3, 8)))" 2>$null } catch { continue }
    if ("$out".Trim() -eq "1") { return $exe }
  }
  return $null
}

$python = Find-Python
if (-not $python) {
  if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
    throw "winget 이 없다. Microsoft Store 에서 '앱 설치 관리자(App Installer)' 를 설치한 뒤 다시 실행한다."
  }
  Write-Host "== Python 설치" -ForegroundColor Cyan
  & winget install --id Python.Python.3.13 -e --silent --accept-package-agreements --accept-source-agreements | Out-Host
  $python = Find-Python
  if (-not $python) { throw "Python 을 설치하지 못했다. https://www.python.org/downloads/ 에서 설치한 뒤 다시 실행한다." }
}

if ($ToolsDir) {
  # 다른 스크립트(gdbserver.py 등)도 같은 위치를 찾도록 사용자 환경변수로 남긴다
  $env:DEV_TOOLS_DIR = $ToolsDir
  [Environment]::SetEnvironmentVariable("DEV_TOOLS_DIR", $ToolsDir, "User")
}

$pyArgs = @((Join-Path $PSScriptRoot "setup_tools.py"), "--install")
if (-not $NoBuild) { $pyArgs += "--build" }
if ($Groups) { $pyArgs += $Groups }
& $python @pyArgs
exit $LASTEXITCODE
