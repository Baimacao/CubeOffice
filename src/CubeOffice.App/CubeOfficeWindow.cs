using System.Collections.Immutable;
using CubeOffice.Core;
using Jalium.UI.Controls.Primitives;
using FluentJalium.Controls;
using FluentJalium.Controls.Navigation;
using FluentJalium.Themes;
using Jalium.UI;
using Jalium.UI.Controls;
using Jalium.UI.Input;
using Jalium.UI.Media;
using Jalium.Works.Engine;
using Jalium.Works.Excel;
using Jalium.Works.PowerPoint;
using Jalium.Works.Sdk;
using Jalium.Works.Word;
using Jalium.Works.Sdk.UI;

namespace CubeOffice.App;

/// <summary>
/// CubeOffice 主窗口。标签的数据与操作在 <see cref="OfficeWorkspace"/> 里，
/// 文档区按当前标签的类型托管对应的 Works 编辑器。
/// </summary>
public partial class CubeOfficeWindow : Window
{
    private readonly OfficeWorkspace _workspace = new();
    private readonly Dictionary<string, WorksSession> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UIElement> _views = new(StringComparer.Ordinal);
    private UIElement? _placeholder;

    public CubeOfficeWindow() : this([]) { }

    /// <summary>
    /// 支持 --tab &lt;id&gt; 直接打开指定标签，用于自动化验收，避免依赖鼠标点击。
    /// </summary>
    public CubeOfficeWindow(string[] args)
    {
        InitializeComponent();
        TryAttachSheet();
        SeedSampleTabs();
        WireTabView();

        var requestedTheme = OptionValue(args, "--theme");
        if (requestedTheme is not null && Application.Current is CubeOfficeApplication host)
        {
            var mode = requestedTheme.ToLowerInvariant() switch
            {
                "dark" => Jalium.Works.Sdk.UI.WorksAppearanceMode.Dark,
                "contrast" or "highcontrast" => Jalium.Works.Sdk.UI.WorksAppearanceMode.HighContrast,
                _ => Jalium.Works.Sdk.UI.WorksAppearanceMode.Light,
            };
            host.ApplyAppearance(mode);
        }

        var requested = OptionValue(args, "--tab");
        if (requested is not null) _workspace.Activate(requested);
        RebuildTabStrip();
        ShowActiveDocument();

        BuildSettings();
    }

    /// <summary>
    /// 设置。标题栏那个齿轮打开它，外观是其中一项。
    ///
    /// 之前外观三档直接摊在标题栏上，那是为了自己验证方便，不该留在产品里：
    /// 标题栏是窗口 chrome，常驻配置项会把它撑成第二个工具栏。
    /// Windows 11 / Office 的做法都是 chrome 上只放入口，配置收进面板。
    /// </summary>
    private void BuildSettings()
    {
        var current = Application.Current is CubeOfficeApplication host
            ? host.Appearance
            : WorksAppearanceMode.Light;

        var modes = new[] { WorksAppearanceMode.Light, WorksAppearanceMode.Dark, WorksAppearanceMode.HighContrast };
        var picker = new FluentRadioButtons
        {
            MaxColumns = 3,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 14, 0, 0),
        };
        foreach (var mode in modes)
        {
            picker.Items.Add(new RadioButton
            {
                Content = LabelOf(mode),
                GroupName = "Appearance",
                FontSize = 13,
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        // 先设选中再挂事件，否则初始化这一下会被当成用户操作。
        picker.SelectedIndex = Array.IndexOf(modes, current);
        picker.SelectionChanged += (_, _) =>
        {
            var index = picker.SelectedIndex;
            if (index >= 0 && index < modes.Length) ApplyUserAppearance(modes[index]);
        };

        var caption = new TextBlock
        {
            Text = "外观",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        caption.SetResourceReference(TextBlock.ForegroundProperty, "Works.Ink");

        var hint = new TextBlock
        {
            Text = "浅色、深色、高对比。跟着系统的高对比设置走。",
            FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0),
        };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "Works.Muted");

        // 竖排而不是 FluentSettingsRow 两列：实测在 flyout 里那一列会把 picker 压成零宽，
        // 面板只剩文字。设置项本来就少，竖排更稳，也更符合 WinUI 设置页的读法（标题在上、控件在下）。
        var header = new StackPanel();
        header.Children.Add(caption);
        header.Children.Add(hint);

        // flyout 的尺寸由 Popup 协商，给这里设 Width / MinWidth 都不生效，
        // 面板会被压到内容自然宽度（实测 165）——三档选项和说明都被裁掉。
        // 不跟它较劲：把说明设成不换行，内容自然宽度就是它需要的宽度。
        hint.TextWrapping = TextWrapping.NoWrap;

        var panel = new StackPanel { Margin = new Thickness(20, 16, 20, 18) };
        panel.Children.Add(header);
        panel.Children.Add(picker);

        // Popup 量的是它的直接 child——框架自己的 FlyoutPresenter，不是我们这块 panel。
        // 所以宽度要设在 presenter 的样式上。
        // TargetType 必须写精确类型 Jalium.UI.Controls.FlyoutPresenter：写基类 ContentControl
        // 时框架不认（样式按 TargetType 严格匹配，不向上兼容），整条样式被静默丢弃。
        var presenterStyle = new Style(typeof(Jalium.UI.Controls.FlyoutPresenter));
        // 340 会让 flyout 贴到窗口右边缘时被裁掉第三档；320 刚好放得下三档加两侧留白。
        presenterStyle.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 320d));

        var flyout = new FluentFlyout
        {
            Content = panel,
            FlyoutPresenterStyle = presenterStyle,
            Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
        };
        SettingsButton.Click += (_, _) => flyout.ShowAt(SettingsButton);
    }

    /// <summary>用户选了一个外观。失败必须报出来而不是静默吞掉。</summary>
    private static void ApplyUserAppearance(WorksAppearanceMode mode)
    {
        if (Application.Current is not CubeOfficeApplication host) return;

        try
        {
            host.ApplyAppearance(mode);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("[CubeOffice] 切换外观失败：" + error.Message);
        }
    }

    private static string LabelOf(WorksAppearanceMode mode) => mode switch
    {
        WorksAppearanceMode.Dark => "深色",
        WorksAppearanceMode.HighContrast => "高对比",
        _ => "浅色",
    };

    internal OfficeWorkspace Workspace => _workspace;

    /// <summary>把 FluentTabView 的事件接回 OfficeWorkspace。</summary>
    private void WireTabView()
    {
        TabView.SelectionChanged += (_, _) =>
        {
            var tab = TabView.SelectedItem?.Tag as string;
            if (tab is null || !_workspace.Activate(tab)) return;

            // 不能在这里同步重建文档视图。
            // SelectionChanged 是从 OnSelectedItemChanged 里同步发的，那一刻控件还夹在
            // 自己的布局/选中收尾中间；在这里把旧编辑器摘掉再挂新的，会把这次布局拖成
            // 十几秒的无响应（实测：点标签后 Responding=False，19.1s 才恢复；
            // 直接以 Excel 启动只要 6.7s，差的 12s 就是这次多余的重排）。
            //
            // 推迟到队列末尾，并且先让当前布局跑完一帧再动可视树。
            if (Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke((Action)(() =>
            {
                if (!ReferenceEquals(_workspace.ActiveTab?.Id, tab)) return;
                ShowActiveDocument();
                UpdateStatus();
            }), Jalium.UI.Threading.DispatcherPriority.Background);
        };

        TabView.TabCloseRequested += (_, args) =>
        {
            if (args.Item.Tag is not string id) return;
            var index = _workspace.IndexOf(id);

            // 关掉对应会话与视图，否则 Excel 那种重控件会一直占着内存
            if (_views.Remove(id, out var view) && view is IDisposable disposable) disposable.Dispose();
            if (_sessions.Remove(id, out var session)) DisposeSessionAsync(session);

            _workspace.Close(id);
            RebuildTabStrip();
            ShowActiveDocument();
            UpdateStatus();
            _ = index;
        };

        TabView.AddTabButtonClick += (_, _) => OpenNewTab();

        // 标签条的选中过渡。FluentJalium 的模板只给 TabContainer 写了过渡，
        // 外壳这一层没有节奏；这里把它纳入我们的令牌，和页面带保持同一档。
        ApplyMotion(TabView, "Background, BorderBrush");

        if (Environment.GetCommandLineArgs().Contains("--check-motion", StringComparer.OrdinalIgnoreCase))
        {
            // 自检"减少动效"真的落到时长上：正常 167ms，关掉后 0ms，再开回来还要 167ms。
            // 来回切一遍——只测单向会漏掉"关得掉但开不回"。
            var normal = TabView.TransitionDuration.TimeSpan.TotalMilliseconds;

            FluentThemeManager.ReduceMotion = true;
            ApplyMotion(TabView, "Background, BorderBrush");
            var reduced = TabView.TransitionDuration.TimeSpan.TotalMilliseconds;

            FluentThemeManager.ReduceMotion = false;
            ApplyMotion(TabView, "Background, BorderBrush");
            var restored = TabView.TransitionDuration.TimeSpan.TotalMilliseconds;

            Console.WriteLine("[motion] normal=" + normal + " reduced=" + reduced + " restored=" + restored);
            var ok = Math.Abs(normal - 167) < 0.5 && reduced == 0 && Math.Abs(restored - 167) < 0.5;
            Console.WriteLine(ok ? "[motion] PASS" : "[motion] FAIL");
            if (!ok) Environment.ExitCode = 6;
            Console.Out.Flush();
        }

        // 点击标签切过去。
        //
        // 为什么必须在这一层补：FluentTabViewItem 内部挂了 MouseLeftButtonUp（源码 79-81 行），
        // 但它是气泡阶段的事件，会被模板里更内层的控件先处理掉。
        // 实测：在 TabView 上挂 PreviewMouseLeftButtonUp，事件到得了；
        // 挂普通的 MouseLeftButtonUp，一次都收不到。所以上游那个处理器永远不触发。
        //
        // 这里用隧道阶段接住，调它自己的 SelectFromPointer()——那是它公开给"指针选中"的入口，
        // 会走 Owner.SelectItem 这条正规路径，不绕过任何状态维护。
        TabView.AddHandler(
            UIElement.PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler(OnTabStripPointerUp),
            handledEventsToo: true);
    }

    private void OnTabStripPointerUp(object sender, MouseButtonEventArgs args)
    {
        if (args.OriginalSource is not DependencyObject source) return;
        if (FindAncestorTabItem(source) is not { } item) return;
        if (IsInsideButton(source, item)) return;
        if (!item.IsEnabled) return;

        // SelectFromPointer 是 internal，外部调不到。它内部做的事就是 Owner.SelectItem(this)，
        // 等价于把 SelectedIndex 设成这个条目的位置。选中状态、邻居标记、
        // SelectedContent 都由控件的 OnSelectedIndexChanged/OnSelectedItemChanged 维护。
        var index = TabView.TabItems.IndexOf(item);
        if (index >= 0) TabView.SelectedIndex = index;
    }

    private static FluentTabViewItem? FindAncestorTabItem(DependencyObject source)
    {
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is FluentTabViewItem item) return item;
        }
        return null;
    }

    /// <summary>关闭按钮自己有 Click 语义，点它时不要顺带把标签切过去。</summary>
    private static bool IsInsideButton(DependencyObject source, FluentTabViewItem item)
    {
        for (var node = source; node is not null && !ReferenceEquals(node, item); node = VisualTreeHelper.GetParent(node))
        {
            if (node is Button) return true;
        }
        return false;
    }

    /// <summary>
    /// 给一个元素套上动效令牌。
    ///
    /// 三个属性必须一起设：只设 Duration 不设 TransitionProperty 等于没开过渡
    /// （框架不知道该过渡哪个属性），只设 TransitionProperty 不设 Duration
    /// 会落到框架默认的 180ms，和其余部分节奏不一致。
    ///
    /// 读不到令牌直接抛，不静默用默认值——那样调完根本看不出来到底生效没有。
    /// </summary>
    private static void ApplyMotion(UIElement element, string properties)
    {
        element.TransitionProperty.Add(properties);

        // 减少动效的用户偏好走 FluentJalium 已有的那条：它跟着系统"显示动画"开关走，
        // 并且会在关掉时把令牌时长改写成 0（时长 0 = 框架直接跳过过渡）。
        // 这里不再另造一套开关，否则两条路径迟早会不同步。
        element.TransitionDuration = FluentThemeManager.ReduceMotion
            ? new Duration(TimeSpan.Zero)
            : Application.Current?.TryFindResource("CubeMotion.Normal") is Duration duration
                ? duration
                : throw new InvalidOperationException("动效令牌 CubeMotion.Normal 读不到。");

        element.TransitionTimingFunction = Application.Current?.TryFindResource("CubeMotion.Ease") is TransitionTimingFunction easing
            ? easing
            : throw new InvalidOperationException("动效令牌 CubeMotion.Ease 读不到。");
    }

    /// <summary>
    /// 释放会话。ValueTask 只能消费一次，不能写成 `_ = x.DisposeAsync()`——
    /// 那样既丢了返回值也可能根本没执行。异常在这里吞掉：关标签失败不该拖垮界面。
    /// </summary>
    private static async void DisposeSessionAsync(WorksSession session)
    {
        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("[CubeOffice] 释放会话失败：" + error.Message);
        }
    }

    private void OpenNewTab()
    {
        var index = _workspace.Tabs.Count + 1;
        var tab = new OfficeTab
        {
            Id = "new-" + Guid.NewGuid().ToString("N")[..8],
            Title = $"未命名 {index}.docx",
            DocumentPath = $"未命名 {index}.docx",
            Kind = OfficeDocumentKind.Word,
        };
        _workspace.Open(tab);
        RebuildTabStrip();
        ShowActiveDocument();
        UpdateStatus();
    }

    /// <summary>标题与状态栏跟着活动标签走。状态栏条目必须是 StatusBarItem，
    /// 直接往 Items 里塞字符串拿不到 AstraStatusBarItemStyle。</summary>
    /// <summary>把 OfficeWorkspace 的标签同步到 FluentTabView。
    /// 容器、关闭按钮、选中指示器都由控件的模板负责，这里只喂数据。</summary>
    private void RebuildTabStrip()
    {
        TabView.TabItems.Clear();
        foreach (var tab in _workspace.Tabs)
        {
            TabView.TabItems.Add(new FluentTabViewItem
            {
                Header = tab.Title,
                IsClosable = true,
                // Content 留空：文档视图由 DocumentHost 托管。
                // 塞模型对象会被控件的 ToString 画成一行类名。
                Tag = tab.Id,
            });
        }

        var active = _workspace.ActiveTab;
        if (active is not null)
        {
            var index = _workspace.IndexOf(active.Id);
            if (index >= 0 && TabView.SelectedIndex != index) TabView.SelectedIndex = index;
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var active = _workspace.ActiveTab;
        // 标题栏同时显示产品名与当前文档，和其他 office 产品一致
        AppTitleBar.Title = active is null ? "CubeOffice" : $"CubeOffice · {active.Title}";

        StatusBar.Items.Clear();
        if (active is null)
        {
            StatusBar.Items.Add(new StatusBarItem { Content = "没有打开的文档" });
            return;
        }

        StatusBar.Items.Add(new StatusBarItem { Content = active.Kind.ToString() });
        StatusBar.Items.Add(new StatusBarItem { Content = active.DocumentPath });
        StatusBar.Items.Add(new StatusBarItem
        {
            Content = active.State switch
            {
                OfficeTabState.Modified => "已修改",
                OfficeTabState.NeverSaved => "未保存",
                _ => "已保存",
            },
        });
    }

    private void TryAttachSheet()
    {
        try
        {
            var path = System.IO.Path.Combine(AppContext.BaseDirectory, "Themes", "Shell.css");
            if (!System.IO.File.Exists(path)) return;
            var sheet = Jalium.UI.Styling.CssStyleSheet.Parse(System.IO.File.ReadAllText(path), "Shell.css");
            Jalium.UI.Styling.Css.SetStyleSheets(this, new Jalium.UI.Styling.CssStyleSheetCollection { sheet });
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("[CubeOffice] 窗口样式表挂载失败：" + error.Message);
        }
    }

    private static string? OptionValue(string[] args, string name)
    {
        for (var index = 0; index < args.Length - 1; index++)
            if (string.Equals(args[index], name, StringComparison.OrdinalIgnoreCase)) return args[index + 1];
        return null;
    }

    private void SeedSampleTabs()
    {
        _workspace.Open(new OfficeTab
        {
            Id = "sample-word",
            Title = "季度报告.docx",
            DocumentPath = "sample.docx",
            Kind = OfficeDocumentKind.Word,
            HasBeenSavedOnce = true,
        });
        _workspace.Open(new OfficeTab
        {
            Id = "sample-excel",
            Title = "预算表.xlsx",
            DocumentPath = "sample.xlsx",
            Kind = OfficeDocumentKind.Excel,
            HasBeenSavedOnce = true,
            IsModified = true,
        });
        _workspace.Open(new OfficeTab
        {
            Id = "sample-ppt",
            Title = "演示稿.pptx",
            DocumentPath = "sample.pptx",
            Kind = OfficeDocumentKind.PowerPoint,
        });
    }

    /// <summary>把当前标签的文档托管到文档区。同一个会话只建一次，切换标签不重建。</summary>
    private void ShowActiveDocument()
    {
        var tab = _workspace.ActiveTab;

        // 视图常驻宿主，切换只改可见性，不再 Clear()+Add()。
        //
        // 理由：每次重新挂载都会让控件重新走一遍模板展开，而首次展开的代价
        // 是 11-19s（框架层，见 docs/UI-LAYERING.md 阶段 6 的欠账）。
        // 第一份代价躲不掉，但切回已经打开过的标签必须是即刻的——
        // 旧写法每次都重挂，等于每切一次都重付一次。
        if (tab is null)
        {
            HideAllViews();
            ShowPlaceholder();
            return;
        }

        var view = GetOrCreateView(tab);
        if (!DocumentHost.Children.Contains(view)) DocumentHost.Children.Add(view);

        foreach (var child in DocumentHost.Children.OfType<UIElement>())
        {
            child.Visibility = ReferenceEquals(child, view) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 每个标签的编辑器只建一次。重建会把上一份的可视树一起丢掉，
    /// Excel 这种重控件重建一次要好几秒，切标签就卡死。
    /// </summary>
    private UIElement GetOrCreateView(OfficeTab tab)
    {
        if (_views.TryGetValue(tab.Id, out var cached)) return cached;

        var session = GetOrCreateSession(tab);
        UIElement view = tab.Kind switch
        {
            OfficeDocumentKind.Word => new WordEditor { SdkSession = session, DataContext = session },
            OfficeDocumentKind.Excel => new ExcelEditor { SdkSession = session, DataContext = session },
            OfficeDocumentKind.PowerPoint => new PowerPointEditor { SdkSession = session, DataContext = session },
            _ => Placeholder($"{tab.Kind} 编辑器待接入"),
        };
        _views[tab.Id] = view;
        return view;
    }

    /// <summary>没有打开文档时把所有视图收起来，露出画布。</summary>
    private void HideAllViews()
    {
        foreach (var child in DocumentHost.Children.OfType<UIElement>()) child.Visibility = Visibility.Collapsed;
    }

    /// <summary>空状态提示只建一次，之后只切可见性。</summary>
    private void ShowPlaceholder()
    {
        _placeholder ??= Placeholder("没有打开的文档");
        if (!DocumentHost.Children.Contains(_placeholder)) DocumentHost.Children.Add(_placeholder);
        _placeholder.Visibility = Visibility.Visible;
    }

    private static TextBlock Placeholder(string text)
    {
        var block = new TextBlock
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Jalium.UI.Styling.Css.SetClass(block, "placeholder-text");
        return block;
    }

    private WorksSession GetOrCreateSession(OfficeTab tab)
    {
        if (_sessions.TryGetValue(tab.Id, out var existing)) return existing;

        var session = tab.Kind switch
        {
            OfficeDocumentKind.Word => CreateWordSession(),
            OfficeDocumentKind.Excel => CreateExcelSession(),
            OfficeDocumentKind.PowerPoint => CreatePresentationSession(),
            _ => WordSdk.Create(),
        };
        _sessions[tab.Id] = session;
        return session;
    }

    private static WorksSession CreateWordSession()
    {
        var document = SeedWordDocument();
        var session = WordSdk.FromDocument(document);
        WordSdk.ApplyParagraphStyle(session, document.Paragraphs[0].Id, "Heading1");
        return session;
    }

    private static WorksSession CreateExcelSession()
    {
        var heading = new CellStyle(Bold: true, Color: "#FFFFFF", Fill: "#2B5FD9");
        var cells = ImmutableDictionary<CellAddress, Cell?>.Empty
            .Add(new CellAddress(0, 0), new Cell("项目", CellValueKind.Text, heading))
            .Add(new CellAddress(0, 1), new Cell("预算", CellValueKind.Text, heading))
            .Add(new CellAddress(0, 2), new Cell("实际", CellValueKind.Text, heading))
            .Add(new CellAddress(0, 3), new Cell("差额", CellValueKind.Text, heading))
            .Add(new CellAddress(1, 0), new Cell("设计与开发"))
            .Add(new CellAddress(1, 1), new Cell("120000"))
            .Add(new CellAddress(1, 2), new Cell("98000"))
            .Add(new CellAddress(1, 3), new Cell("=B2-C2"))
            .Add(new CellAddress(2, 0), new Cell("测试与验收"))
            .Add(new CellAddress(2, 1), new Cell("45000"))
            .Add(new CellAddress(2, 2), new Cell("41000"))
            .Add(new CellAddress(2, 3), new Cell("=B3-C3"))
            .Add(new CellAddress(3, 0), new Cell("合计", CellValueKind.Text, heading))
            .Add(new CellAddress(3, 1), new Cell("=SUM(B2:B3)", Style: heading))
            .Add(new CellAddress(3, 2), new Cell("=SUM(C2:C3)", Style: heading))
            .Add(new CellAddress(3, 3), new Cell("=SUM(D2:D3)", Style: heading));

        var sheet = Worksheet.Create("预算") with { Cells = cells! };
        return ExcelSdk.FromDocument(new WorkbookDocument(Guid.NewGuid(), ImmutableArray.Create(sheet)));
    }

    private static WorksSession CreatePresentationSession()
    {
        var title = new SlideObject(Guid.NewGuid(), SlideObjectKind.Text, new(60, 120, 840, 120), PointSize: 40);
        var subtitle = new SlideObject(Guid.NewGuid(), SlideObjectKind.Text, new(60, 260, 840, 80), PointSize: 20);
        var slide = DocumentFactory.CreateSlide() with { Objects = ImmutableArray.Create(title, subtitle) };
        var document = new PresentationDocument(Guid.NewGuid(), ImmutableArray.Create(slide), 960, 540);
        var session = PowerPointSdk.FromDocument(document);

        PowerPointSdk.SetRichText(session, slide.Id, title.Id,
            new SlideRichText([new([new("CubeOffice")], SpaceAfter: 0)]),
            new SlideTextBox(4, 3, 4, 3, Fit: SlideTextFit.ShrinkText));
        PowerPointSdk.SetRichText(session, slide.Id, subtitle.Id,
            new SlideRichText([new([new("用 Jalium.Works 与 FluentJalium 做的开源办公套件")])]),
            new SlideTextBox(4, 3, 4, 3, Fit: SlideTextFit.ShrinkText));
        return session;
    }

    /// <summary>样例内容：先证明编辑器能渲染真文档，后面换成打开真实文件。</summary>
    private static TextDocument SeedWordDocument()
    {
        var paragraphs = ImmutableArray.Create(
            TextParagraph.Create("CubeOffice 季度报告"),
            TextParagraph.Create(
                "这是 CubeOffice 的第一份文档。编辑器来自 Jalium.Works，外观由 CubeOffice 自己的色板控制。"),
            TextParagraph.Create("排版、公式、图表、批注都已经在引擎里，我们要做的是把它变成自己的界面。"));
        return new TextDocument(Guid.NewGuid(), paragraphs, new PageSetup());
    }

}