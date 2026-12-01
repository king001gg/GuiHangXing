param(
    [switch]$Wait
)

$ErrorActionPreference = 'Stop'
$projectPath = $PSScriptRoot

$searchRoots = @(
    'C:\Program Files\Unity\Hub\Editor',
    'D:\Program Files\Unity\Hub\Editor',
    'E:\Program Files\Unity\Hub\Editor',
    (Join-Path $env:LOCALAPPDATA 'Unity\Hub\Editor')
)

# Unity Hub 的编辑器也可能安装在自定义目录，读取 Hub 的 secondaryInstallPath。
$secondaryPathFile = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
if (Test-Path $secondaryPathFile) {
    try {
        $secondaryPath = Get-Content $secondaryPathFile -Raw | ConvertFrom-Json
        if ($secondaryPath) { $searchRoots += [string]$secondaryPath }
    } catch {
        # 忽略无法解析的 Hub 配置；下面仍会搜索默认目录。
    }
}

$unityExecutables = @()
foreach ($root in $searchRoots) {
    if (-not (Test-Path $root)) { continue }
    $directEditor = Join-Path $root 'Editor\Unity.exe'
    if (Test-Path $directEditor) {
        $unityExecutables += $directEditor
    }
    $unityExecutables += Get-ChildItem -Path $root -Directory -ErrorAction SilentlyContinue |
        ForEach-Object { Join-Path $_.FullName 'Editor\Unity.exe' } |
        Where-Object { Test-Path $_ }
}

# 如果 Hub 把编辑器放在自定义目录，也尝试从 Unity.exe 所在目录的标准父级查找一次。
$unityExecutables += Get-ChildItem -Path 'E:\APP','D:\APP','E:\Unity','D:\Unity' -Directory -ErrorAction SilentlyContinue |
    ForEach-Object { Join-Path $_.FullName 'Editor\Unity.exe' } |
    Where-Object { Test-Path $_ }

$unityExecutables = $unityExecutables | Select-Object -Unique

# 优先选择 2022.3 系列。
$unity = $unityExecutables |
    Sort-Object { if ($_ -match '\\2022\.3\.') { 0 } else { 1 } }, @{ Expression = { $_ }; Descending = $true } |
    Select-Object -First 1

if (-not $unity) {
    Write-Host ''
    Write-Host 'Unity Editor was not found on this machine.' -ForegroundColor Yellow
    Write-Host 'Install Unity Hub and Unity 2022.3 LTS, then run this launcher again.' -ForegroundColor Yellow
    Write-Host ''
    Write-Host 'Unity Hub: https://unity.com/download'
    Write-Host ('Project:   ' + $projectPath)
    Write-Host ''
    if ($Wait) { Read-Host 'Press Enter to close' | Out-Null }
    exit 2
}

Write-Host ('Starting Unity with project: ' + $projectPath) -ForegroundColor Green
$arguments = @('-projectPath', ('"' + $projectPath + '"'))
if ($Wait) {
    & $unity @arguments
} else {
    Start-Process -FilePath $unity -ArgumentList $arguments
}
