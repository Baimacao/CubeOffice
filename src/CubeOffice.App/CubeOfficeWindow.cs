using System.Collections.Immutable;
using CubeOffice.Core;
using Jalium.UI.Controls.Primitives;
using FluentJalium.Controls;
using FluentJalium.Controls.Navigation;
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

        BuildAppearancePicker();
    }

    /// <summary>
    /// 标题栏的外观选择器。三档互斥，用 FluentRadioButtons 而不是菜单：
    /// 这版运行时里 MenuFlyout 没有隐式样式，菜单项渲染成零尺寸的空白条（实测打开的是一条空带）。
    /// FluentRadioButtons 有完整样式，而且它自己是 ItemsControl，选中态由控件维护。
    /// 当前档取自 Appearance 而不是 --theme：用户从界面切过之后，参数就不代表现状了。
    /// </summary>
    private void BuildAppearancePicker()
    {
        var current = Application.Current is CubeOfficeApplication host
            ? host.Appearance
            : WorksAppearanceMode.Light;

        var modes = new[] { WorksAppearanceMode.Light, WorksAppearanceMode.Dark, WorksAppearanceMode.HighContrast };
        foreach (var mode in modes)
        {
            AppearancePicker.Items.Add(new RadioButton
            {
                Content = LabelOf(mode),
                GroupName = "Appearance",
                FontSize = 12,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        // 先设选中再挂事件，否则初始化这一下会被当成用户操作。
        AppearancePicker.SelectedIndex = Array.IndexOf(modes, current);
        AppearancePicker.SelectionChanged += (_, _) =>
        {
            var index = AppearancePicker.SelectedIndex;
            if (index >= 0 && index < modes.Length) ApplyUserAppearance(modes[index]);
        };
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
            if (tab is not null && _workspace.Activate(tab))
            {
                ShowActiveDocument();
                UpdateStatus();
            }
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
        DocumentHost.Children.Clear();

        if (tab is null)
        {
            DocumentHost.Children.Add(Placeholder("没有打开的文档"));
            return;
        }

        DocumentHost.Children.Add(GetOrCreateView(tab));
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
