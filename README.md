# CubeOffice

开源办公套件。Windows 与 Linux 双平台，基于 [Jalium.Works](https://github.com/VeryJokerJal/Jalium.Works) 的办公引擎与 [FluentJalium](https://github.com/wwiinnddyy/FluentJalium) 的 Fluent 外观层，底层运行时是 [Jalium.UI](https://github.com/VeryJokerJal/Jalium.UI) 26.11.1。

## 项目要求

1. 必须用 Jalium.Works + FluentJalium 两个库
2. 极致审美
3. 动效
4. 运行效率
5. 跨平台（Windows + Linux）
6. 类似 WPS 的多标签页窗口管理 + 强直觉 UI 交互

## 当前状态

第一阶段骨架已跑通：窗口能启动、标签条能渲染、三种标签状态（已保存 / 已修改 / 从未保存）分别可见。

还没做：文档编辑器接入、色板替换、动效、跨平台构建。

## 环境要求

- .NET SDK 10.0.404 或更高（`global.json` 钉死 `latestFeature`）
- Windows 构建需要 Visual Studio C++ 桌面工具与 Windows SDK（Native AOT 发布时需要）

## 构建

两个上游库以 submodule 形式挂在 `external/` 下，首次克隆后要初始化。

```sh
git clone --recurse-submodules https://github.com/Lincube-org/CubeOffice.git
cd CubeOffice
dotnet build CubeOffice.slnx -c Release
```

只跑了部分命令、submodule 还没拉的情况：

```sh
git submodule update --init --recursive
```

## 运行

```sh
dotnet run --project src/CubeOffice.App -c Release
```

## 测试

```sh
dotnet test tests/CubeOffice.Core.Tests -c Release
```

## 目录结构

```
src/CubeOffice.Core/   与 UI 无关的核心层：标签/窗口模型、文档类型判定
src/CubeOffice.App/    Jalium 宿主：窗口、外观、模板
tests/                 单元测试
external/              上游 submodule（Jalium.Works、FluentJalium）
```

## 上游版本

| 库 | 钉住的提交 |
| --- | --- |
| Jalium.Works | `e7d63c5`（v0.37.0-108-ge7d63c5） |
| FluentJalium | `d50946f` |
| Jalium.UI | NuGet 26.11.1 |

FluentJalium 上游默认用 Jalium.UI 26.11.0，这里通过 `Directory.Build.props` 的 `JaliumPackageVersion` 统一到 26.11.1——同一进程不能并存两份 Jalium.UI.Managed。

## 许可证

GPL-3.0-or-later。上游 Jalium.Works 为 Apache-2.0，FluentJalium 与 Jalium.UI 为 MIT。
