<#
  给上游 submodule 打必要的补丁。

  为什么需要这一步：
  FluentJalium 的 InfoBadge.jalxaml 把 FontIcon / SymbolIcon 指到 FluentJalium.Controls，
  但这两个类型声明在 Jalium.UI.Managed 的 Jalium.UI.Controls 里。上游 pin 的是 Jalium.UI 26.11.0，
  没暴露这个问题；CubeOffice 必须用 26.11.1（Jalium.Works 钉死这个版本），于是启动即崩。

  这个脚本幂等：已经打过的补丁会跳过。
#>
[CmdletBinding()]
param(
    [string] $RepoRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

$submodule = Join-Path $RepoRoot 'external/FluentJalium'
$patchDir = Join-Path $RepoRoot 'patches'

if (-not (Test-Path $submodule)) {
    Write-Host "[patch] skip: submodule not initialized"
    exit 0
}
if (-not (Test-Path $patchDir)) {
    Write-Host "[patch] skip: no patches directory"
    exit 0
}

# git wants forward slashes; Join-Path produces backslashes on Windows
function To-GitPath([string] $p) { return $p.Replace('\', '/') }

$gitSub = To-GitPath $submodule

Get-ChildItem -Path $patchDir -Filter '*.patch' | Sort-Object Name | ForEach-Object {
    $patch = To-GitPath $_.FullName

    # reverse-apply check succeeding means the patch is already in the work tree
    & git -C $gitSub apply --reverse --check $patch 2>$null
    if ($LASTEXITCODE -eq 0) {
        Write-Host ("[patch] already applied: " + $_.Name)
        return
    }

    & git -C $gitSub apply --whitespace=nowarn $patch
    if ($LASTEXITCODE -ne 0) {
        Write-Error ("[patch] failed to apply: " + $_.Name)
        exit 1
    }
    Write-Host ("[patch] applied: " + $_.Name)
}

exit 0
