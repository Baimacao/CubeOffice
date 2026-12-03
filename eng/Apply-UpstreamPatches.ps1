<#
   给上游 submodule 打必要的补丁。

   为什么需要这一步：
   - FluentJalium 的 InfoBadge.jalxaml 把 FontIcon / SymbolIcon 指到 FluentJalium.Controls，
     但这两个类型声明在 Jalium.UI.Managed 的 Jalium.UI.Controls 里。上游 pin 的是 Jalium.UI 26.11.0，
     没暴露这个问题；CubeOffice 必须用 26.11.1（Jalium.Works 钉死这个版本），于是启动即崩。
   - FluentJalium 模板里有 19 处 Segoe Fluent Icons，那是 Windows 11 的字体，Win10 上全部渲染成方框。
   - Jalium.Works 的 Word / Pdf 页面模板把纸张写成 White、正文写成 #1B2921，
     深色主题下纸张不跟随，而且 Works.DocumentPaper 这几个键定义了却没有任何地方消费。

   补丁归属哪个 submodule 由它 diff 里的路径决定：动到 src/Jalium.Works.* 的进 Works，其余进 FluentJalium。

   这个脚本幂等：已经打过的补丁会跳过。
#>
[CmdletBinding()]
param(
    [string] $RepoRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

$patchDir = Join-Path $RepoRoot 'patches'

if (-not (Test-Path $patchDir)) {
    Write-Host "[patch] skip: no patches directory"
    exit 0
}

# git wants forward slashes; Join-Path produces backslashes on Windows
function To-GitPath([string] $p) { return $p.Replace('\', '/') }

$targets = @{
    'FluentJalium' = To-GitPath (Join-Path $RepoRoot 'external/FluentJalium')
    'JaliumWorks'  = To-GitPath (Join-Path $RepoRoot 'external/Jalium.Works')
}

foreach ($name in $targets.Keys) {
    if (-not (Test-Path $targets[$name])) {
        Write-Host ("[patch] skip " + $name + ": submodule not initialized")
        $targets.Remove($name)
    }
}
if ($targets.Count -eq 0) { exit 0 }

foreach ($file in Get-ChildItem -Path $patchDir -Filter '*.patch' | Sort-Object Name) {
    $patch = To-GitPath $file.FullName
    $head = Get-Content $file.FullName -TotalCount 40 | Out-String
    $target = if ($head -match '/src/Jalium\.Works\.') { 'JaliumWorks' } else { 'FluentJalium' }

    if (-not $targets.ContainsKey($target)) {
        Write-Host ("[patch] skip " + $file.Name + ": target " + $target + " not present")
        continue
    }

    $gitDir = $targets[$target]

    # reverse-apply check succeeding means the patch is already in the work tree
    & git -C $gitDir apply --reverse --check $patch 2>$null
    if ($LASTEXITCODE -eq 0) {
        Write-Host ("[patch] already applied: " + $file.Name)
        continue
    }

    & git -C $gitDir apply --whitespace=nowarn $patch
    if ($LASTEXITCODE -ne 0) {
        Write-Error ("[patch] failed to apply: " + $file.Name + " -> " + $target)
        exit 1
    }
    Write-Host ("[patch] applied: " + $file.Name + " -> " + $target)
}

exit 0
