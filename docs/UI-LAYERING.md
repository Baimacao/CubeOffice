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


---

## 试验记录：FluentTabView 能不能替代自拼标签条

2026-12-03，隔离工程 `_probe/TabProbe`，不碰主界面。

### 结论：能替代，但带着两个前提

**能。** `FluentTabView` 的 API 完整够用：`TabItems`（`FluentTabViewItemCollection`）、`SelectedIndex`、`SelectedItem`、`IsAddButtonVisible`、`AddTabButtonCommand`、`SelectionChanged`、`TabCloseRequested`、`AddTabButtonClick`。
`FluentTabViewItem` 有 `Header`、`IsClosable`、`Icon`。

实测渲染正确：三个标签、选中态与未选中态分明、可关闭的有独立关闭按钮位、内容区托管 `SelectedContent`。

### 前提一：必须显式指定主题

`FluentThemeManager.Apply(app)` 用默认的 `FluentThemeVariant.System` 时，这个隔离工程渲染成了全黑。
换成 `Apply(app, FluentThemeVariant.Light)` 后正常。

说明 `System` 这条路径依赖宿主环境（读系统深浅色），在裸环境下拿不到结果就落到深色。
**CubeOffice 的主界面必须显式给 Light / Dark**，不能靠 System 自动判断。

### 前提二：Segoe Fluent Icons 在 Windows 10 上不存在

关闭按钮渲染成了一个方框。查下来：

| 项 | 结果 |
| --- | --- |
| 系统 | Windows 10 专业工作站版 19045 |
| Segoe Fluent Icons | **未安装** |
| Segoe MDL2 Assets | 已安装 |
| FluentJalium 模板里的 `Segoe Fluent Icons` | 19 处，分布在 9 个文件 |
| FluentJalium 模板里的 `Segoe MDL2 Assets` | 0 处 |
| 仓库自带的字体 | `Fonts/FluentSystemIcons-{Filled,Regular}.ttf`，但 csproj 没打包，模板也没引用 |

受影响文件：BreadcrumbBar、DataGrid、Navigation、PersonPicture、RatingControl、SplitView、Surfaces、TabView、RatingControl(ThemeResources)。

**Segoe Fluent Icons 是 Windows 11 的字体。** 在 Win10 上，这 19 处字形全部会显示成方框或空白。

三条可选路：

1. **随包分发 FluentSystemIcons**。仓库里有这两个字体，加进 csproj 并改模板的 FontFamily。字体是 MIT/OFL 要核对许可，改动面 9 个文件。
2. **退回 Segoe MDL2 Assets**。Win10 自带，码位与 Fluent Icons 不完全重合，需要逐处映射。
3. **这些位置改用 Path 矢量绘制**。不依赖字体，但工作量最大。

推荐第 1 条：字体已在仓库里，最贴近 FluentJalium 的设计意图，也不用改字形语义。

### 对计划的影响

- 阶段 4「标签条改用 FluentTabView」可以继续，但要先解决字体问题，否则换上去也是一排方框。
- 阶段 5「动效」依赖 `FluentTabView` 的选中指示器动画（`Motion/NavigationIndicatorAnimator`），也得等主题显式化之后才稳定。
- 新增任务：图标字体方案。


---

## 图标字体：已解决（2026-12-03）

### 结论

**不打包字体，改用 Windows 10 自带的 `Segoe MDL2 Assets`。**

原来的判断是「随包分发 FluentSystemIcons」。实测推翻了它：

| 尝试 | 结果 |
| --- | --- |
| 系统 `Segoe MDL2 Assets` + TextBlock / FontIcon | **正常渲染** ✕ |
| 打包 `FluentSystemIcons-Regular.ttf`，pack URI 加载 | 方框 |
| 打包字体提取到临时文件，`FontFamily(路径)` | 方框 |
| 打包字体注册进 Windows 字体表后再用 | 方框 |
| 普通文字渲染对照（中文 + 拉丁） | 正常 |

字体本身没问题：cmap format 12 里 U+E711 映射到 gid 4340，是真实字形不是 .notdef。
`Fonts.GetFontFamilies` 也能识别它。但 Jalium 的渲染端始终拿不到它的字形。

**判定**：Jalium 的字体加载走系统字体表，从文件/资源加载的 family 能列出但画不出来。
这是上游行为，不是我们能在应用层绕过的。所以用系统已装的 MDL2。

### 码位兼容性（逐个核对过）

模板里 7 个码位在 MDL2 里全部存在：

| 码位 | MDL2 gid | 用途 |
| --- | --- | --- |
| U+E8BB | 349 | 关闭 |
| U+E72B | 132 | 返回 |
| U+E734 | 137 | 前一页 |
| U+E735 | 268 | 后一页 |
| U+E712 | 118 | 展开箭头 |
| U+E974 | 551 | 下拉 |
| U+F13F | 1137 | InfoBadge 图标 |

### 改动方式

`patches/0002-fluentjalium-icon-font-win10.patch`，8 个样式文件 + 1 个 ThemeResources，
把 19 处 `Segoe Fluent Icons` 换成 `Segoe MDL2 Assets`。构建时自动应用。

**注意 `PersonPicture` 那两处不是普通文字**：它是「进入 Group / NoPhotoOrInitials 状态时
把首字母换成图标字体」，默认走 `TemplateBinding FontFamily`。换掉不影响真实姓名显示。

### 验收

打完补丁后 `FluentTabView` 两个关闭按钮都渲染成 ✕，
`FluentInfoBar` 的圆形信息图标和右侧关闭按钮正常。截图确认过。
