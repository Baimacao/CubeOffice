# CubeOffice 界面分层

三个层次，各管各的，不许越界。

## 一、FluentJalium = UI 框架

**职责**：提供控件、控件模板、主题体系、配色令牌、无障碍。

它回答"这个按钮长什么样、被按下是什么状态、键盘焦点画在哪"。

具体包括：

- 控件本体：`FluentNavigationView`、`FluentTabView`、`FluentSplitView`、`FluentInfoBar`、`FluentBreadcrumbBar`、`FluentToggleSwitch`、`FluentPersonPicture`、`FluentProgressRing`、`FluentRatingControl`、`FluentPagerControl`、`FluentPipsPager`、`FluentSelectorBar`、`FluentItemsView`、`FluentTeachingTip`、`FluentInfoBadge`
- 105 个隐式默认样式（Button、CheckBox、ComboBox、ListBox、ScrollViewer、TextBox、TreeView、DataGrid、MenuBar 等）
- 主题门面：`FluentThemeManager.Apply` / `ApplyTheme` / `ApplyAccent` / `OverrideBrush` / `ReduceMotion`
- 材质门面：`FluentMaterial.ApplyAcrylic` / `ApplyWindowMaterial`（Mica、MicaAlt、系统 Acrylic）
- 调色板：`ThemeResources/Light.jalxaml`、`Dark.jalxaml`，键名逐字照抄 WinUI
- 度量与排印：`Metrics.jalxaml`、`Typography.jalxaml`
- 动效令牌：`Motion.jalxaml`（3 行时长）加 `Motion/NavigationIndicatorAnimator`、`ProgressRingAnimator`

**约束**：外壳控件的外观必须来自这里。不要为了省事在 C# 里写死颜色，那会把 FluentJalium 架空——第一版正是犯了这个错。

## 二、CSS = 补 FluentJalium 没有的东西

**职责**：FluentJalium 覆盖不到的部分，以及需要快速迭代的样式。

Jalium.UI 的 CSS 引擎在 `Jalium.UI.Styling`，798 个类型，447 个受支持属性，有 `@keyframes`、`@starting-style`、`transition`、`CssViewTransitionHost.StartViewTransition`。

**CSS 负责**：

1. 布局微调：间距、对齐、栅格。改一行不用重编译。
2. 我们自己的状态：`tab-active`、`tab-idle`、`doc-title`、`status-text` 这类业务类名。
3. 过渡与动画：hover 过渡、标签切换、面板展开。FluentJalium 只有 3 行时长和 2 个动画器，覆盖不了。
4. 实验：想试个效果先写 CSS，定型了再决定要不要落成控件模板。

**CSS 不负责**：

1. 控件模板内部（`ControlTemplate` 的部件）。CSS 进不去，这是引擎边界。
2. 已经设了本地属性的东西。本地值优先级最高，CSS 盖不过——实测结论。
3. Works 编辑器内部（Word 纸张、Excel 网格、PPT 舞台）。那是 Works 的模板。

## 三、Works 色键 = 文档区外观

**职责**：Works 编辑器内部的一切。

Foundation.jalxaml 的 57 个 `Works.*` 色键，由 `Themes/Palette.Light.jalxaml` 和 `Palette.Dark.jalxaml` 覆盖。

这是唯一能影响 Works 编辑器内部的入口。

## 优先级真相

实测得到，写进 `Shell.css` 头注释了：

```
本地值（C# 里 SetValue / XAML 里直接写属性）
  > CSS
    > 样式 Setter（Style/Setters）
      > 模板 TemplateBinding
```

**推论**：想让 CSS 或 FluentJalium 管某处外观，就不要在那里设本地值。

## 三条硬边界

来自 FluentJalium 的 `docs/astra/css-figma.md`，那是源码阅读结论：

1. 伪元素 `::before` / `::after` 整条规则被丢弃，不是降级。
2. CSS 不匹配 `ControlTemplate` 内部部件，`IncludeTemplateParts` 是空开关。
3. 层叠上 `ParentTemplateTrigger` / `ParentTemplate` 永远压过 CSS。

## 待定

- 外壳用 `FluentTabView` 还是继续自己拼 Button？前者拿到完整 Fluent 行为，后者可控但重复造轮子。
- Works 编辑器要不要也套 FluentJalium 容器（用 `FluentSplitView` 做左右分栏）？还是保持它自己的模板。
