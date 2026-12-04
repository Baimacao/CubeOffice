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

## 色板怎么定（2026-12-03 实测）

### 一套词表，不造第二套

外壳和文档区共用 `Works.*` 那 43 个画刷键。曾经建过一套 `Astra.*` 并行色板，结果是同一个"机身色"
存在两个键里、改一个忘一个，启动直接抛 `KeyNotFoundException`。现在只有一张表：
`CubeOfficeApplication.ShellPlaceholders`（CSS 占位符 → Works 键）和 `ShellTokens`（Works 键 → FluentJalium 令牌）。

### 面的层级：从远到近

两个主题的排法一样，只是整体压暗/提亮。数字是实测的相对亮度（相对亮度，不是 HEX 排序）。

| 层 | 浅色 | 深色 | 浅色 L | 深色 L |
| --- | --- | --- | --- | --- |
| Stage（画布） | `#E4E7EC` | `#0F1115` | 0.797 | 0.0056 |
| Rail（标题栏/标签条/状态栏） | `#EFF1F4` | `#17191F` | 0.878 | 0.0098 |
| Surface（次级工具栏） | `#F8F9FB` | `#1B1E25` | 0.947 | 0.0130 |
| Paper（主工具栏 + 选中标签 + 页面带） | `#FFFFFF` | `#22262E` | 1.000 | 0.0192 |
| DocumentPaper（纸张） | `#FFFFFF` | `#2B303A` | 1.000 | 0.0293 |

两条硬约束：

1. **选中的标签必须和它下面的页面带同色**（都取 `Works.Paper`）。视觉上连成一片，
   读者一眼看出"这个文档归这条工具栏管"。实测浅色和深色都成立。
2. **DocumentPaper 必须是纸张那一侧最亮的层**。深色下也一样。之前深色下纸面比工具栏还暗，
   文档看着像陷进桌子里。

### 正文颜色不是 CSS，是代码

`WordEditor.cs` 里正文的颜色原本写死 `#1B2921`。模板层改主题碰不到它，深色下就成了深底深字。
改成 `flow.SetResourceReference(TextElement.ForegroundProperty, "Works.DocumentInk")`，
取不到键才退回上游那个绿黑（`TryFindResource` 判空）。这样它才跟着主题走。

实测对比度：浅色 17.8:1，深色 11.0:1，都远高于 WCAG AA 的 4.5:1。

### 补丁 0003

`Word.jalxaml` / `Pdf.jalxaml` 里纸张写死 `White`、正文写死 `#1B2921`，
而 `Works.DocumentPaper` / `Works.DocumentInk` / `Works.DocumentSelection` 这几个键
定义了却没有任何地方消费。补丁把这几处换成动态资源引用，颜色才算真的能被主题控制。

补丁脚本按 diff 里的路径决定打到哪个 submodule：动到 `src/Jalium.Works.*` 的进 Works，其余进 FluentJalium。

## 动效与交互（2026-12-04 实测）

### 动效令牌只能长成"时长 + 缓动档 + 属性名"

Jalium 的 `UIElement` 只发布三个可动画旋钮：`TransitionProperty`（字符串集合）、
`TransitionDuration`（`Duration`）、`TransitionTimingFunction`（五档枚举：Recommended / Linear /
EaseIn / EaseOut / EaseInOut）。它没有关键帧播放器，也没有样条曲线，所以令牌写成别的形状落不到任何属性上。

`Themes/Motion.jalxaml` 只发布四个时长（83 / 167 / 250 / 333ms）和两个缓动档。
这四个数是 `CubeOfficeApplication.VerifyMotionTokens` 启动时逐个读回比对的——读不到、或值不对，启动直接抛。
反向对照做过两次：把 167 改成 180 会红，把 Fast 整个删掉也会红。

CSS 那条路走不通：`CssAuthoring.AnalyzeStyleSheet` 对**任何**输入都返回零诊断
（喂 `nonsense-xyzzy: 42` 也是零），所以它不能用来判断支持范围。

### 点标签切不过去：一个真实的缺陷

`FluentTabViewItem` 在构造函数里挂了 `MouseLeftButtonUp`（源码 79-81 行），
但那是气泡阶段的事件，会被模板里更内层的控件先处理掉。

实测证据：在 `TabView` 上挂 `PreviewMouseLeftButtonUp`，事件到得了；
挂普通的 `MouseLeftButtonUp`，一次都收不到。所以上游那个处理器永远不触发，点标签无反应。

修法：在窗口层挂 `PreviewMouseLeftButtonUp`（隧道阶段），找到事件源链上最近的
`FluentTabViewItem`，设 `SelectedIndex`。
`SelectFromPointer()` 是 internal 调不到，它内部做的就是 `Owner.SelectItem(this)`，等价。

关闭按钮要排除：点关闭不该顺带切过去。

### 已关闭真实缺陷，但留下一个性能问题

切标签后会出现 17-19 秒的无响应。拆开量过：

| 阶段 | 耗时 |
| --- | --- |
| 清空宿主 | 15-37ms |
| 编辑器构建 | 170-225ms |
| 空宿主跑完布局 | 229ms |
| **把视图挂进宿主** | **11.7s** |

对比：直接以 Excel 启动整窗只要 6.7s。所以开销在 Excel 编辑器自身的**首次布局**，
不在切换路径上（宿主清空并单独跑完布局后，挂上去仍要 11.7s）。

堆栈抓过了（dotnet-dump collect + clrstack，在冻结期间采样），真正的位置比"布局"更具体：

    List.AddWithResize
      MultiTrigger.Attach
        Control.ExpandTemplateContent
          Control.ApplyTemplateCore
            Control.OnTemplateChanged
              Style.Apply
                FrameworkElement.OnStyleChanged
                  DeferredTemplateBindingExpression.Deactivate
                    Control.ReleaseTemplateOwner
                      Control.ClearTemplateContent      <- 来回反复
      ScrollBar.OnVisualParentChanged
        ...
          XamlReader.ParseElement                    <- 逐元素解析

所以这 19 秒是**模板实例化的开销**，不是布局重排：
每个控件套用 Style 时会重新展开 ControlTemplate，而 ClearTemplateContent /
ExpandTemplateContent 在同一条栈上反复出现，说明模板在被反复释放和重建。
Excel 编辑器模板里控件数量大，乘起来就是十几秒。

换渲染引擎（Vello）结果一样 19.0s，进一步排除了 GPU 侧。

### 试过但失败的绕法（别再走一遍）

**预热模板**：在窗口显示后把三种编辑器各造一个、塞进一个 1x1 隐藏容器里跑一次布局，
指望把解析代价提前付清。实测更差：

| 做法 | 首次挂载耗时 |
| --- | --- |
| 不预热 | Word 11.9s |
| 预热后 | 预热自身 41.2s（Word 11.5 + Excel 19.4 + PPT 9.6），预热完再挂还要 29.4s |

结论：模板解析没有被缓存复用。预热只是把同一份代价付了更多次。
这条写进文档，免得下次又想到"预热一下就行了"。

**只切可见性、不重新挂载**：把 Clear()+Add() 换成常驻 + 切 Visibility。
结果 19.8s，没变。因为开销在**第一次**挂载，切换本身不是重活。

**换渲染引擎**：Vello 19.0s，与 GPU 无关。

所以界面层没有可做的优化。要么上游改，要么在阶段 6 用完全不同的手段
（例如把编辑器放进独立进程或离屏渲染，绕开它自己的模板展开）。
现在记在这里，不假装它不存在。

## 设置面板与 flyout 尺寸（2026-12-04）

外观切换从标题栏挪进了设置。标题栏是窗口 chrome，常驻的三档选项会把它撑成第二个工具栏；
Windows 11 / Office 的做法都是 chrome 上只放入口（一个齿轮），配置收进面板。

### 一个卡了四轮的坑：Style 的 TargetType 不做向上兼容

给 flyout 设宽度时试了三种写法，前三种**都静默失效**：

| 写法 | 结果 |
| --- | --- |
| StackPanel { Width = 320 } | 无效，面板仍 165 |
| StackPanel { MinWidth = 320 } | 无效 |
| Style(typeof(ContentControl)) 设 MinWidth | 无效 |
| **Style(typeof(Jalium.UI.Controls.FlyoutPresenter))** | **生效** |

根因：框架把样式按 `TargetType` **精确匹配**，子类型不认父类型。
`new Style(typeof(ContentControl))` 挂在 `FlyoutPresenter` 上整条样式被丢弃，
而且**没有任何报错**——这类静默失败只能靠量像素发现。

判据：给某个控件设 Style 之前，先反射出它的**实际类型全名**，不要用基类。

### 还没解决的：贴边裁切

`FlyoutPlacementMode.BottomEdgeAlignedRight` 让 flyout 贴窗口右边缘，
宽度一上去第三档（高对比）就被裁掉。现在回到自然宽度，只显示第一档。

这属于「面板宽度」和「锚点位置」的联动问题，没在本轮解决。
下一步要么改成居中锚点（`Full` 或 `Bottom` 加偏移），要么用 `Popup` 的
`ShouldConstrainToRootBounds` 之外的方式重算位置。**不靠继续调数字蒙。**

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