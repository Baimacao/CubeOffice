using System.Collections.Immutable;
using CubeOffice.Core;
using Jalium.UI;
using Jalium.UI.Controls;
using Jalium.UI.Input;
using Jalium.UI.Media;
using Jalium.Works.Engine;
using Jalium.Works.Excel;
using Jalium.Works.PowerPoint;
using Jalium.Works.Sdk;
using Jalium.Works.Word;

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
        var requested = OptionValue(args, "--tab");
        if (requested is not null) _workspace.Activate(requested);
        BuildToolStrip();
        RebuildTabStrip();
        ShowActiveDocument();
    }

    internal OfficeWorkspace Workspace => _workspace;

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

    private void BuildToolStrip()
    {
        ToolStrip.Children.Clear();
        foreach (var label in new[] { "开始", "插入", "页面", "审阅", "视图" })
        {
            var caption = new TextBlock
            {
                Text = label,
                FontSize = 13,
                Margin = new Thickness(0, 0, 22, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Jalium.UI.Styling.Css.SetClass(caption, "toolbar-label");
            ToolStrip.Children.Add(caption);
        }
    }

    private void RebuildTabStrip()
    {
        TabStrip.Children.Clear();
        foreach (var tab in _workspace.Tabs)
            TabStrip.Children.Add(CreateTab(tab));

        var active = _workspace.ActiveTab;
        TitleText.Text = active is null ? string.Empty : active.Title;
        Jalium.UI.Styling.Css.SetClass(TitleText, "doc-title");
        Jalium.UI.Styling.Css.SetClass(StatusText, "status-text");
        StatusText.Text = active is null
            ? "没有打开的文档"
            : $"{active.Kind} · {active.DocumentPath}";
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

    private static TextBlock Placeholder(string text) => new()
    {
        Text = text,
        FontSize = 15,
        Foreground = Resource("Works.Muted") ?? Brushes.Gray,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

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
    private Button CreateTab(OfficeTab tab)
    {
        var isActive = ReferenceEquals(tab, _workspace.ActiveTab);

        var (marker, markerBrush) = tab.State switch
        {
            OfficeTabState.Modified => ("\u25CF", Resource("Works.Accent") ?? Brushes.Black),
            OfficeTabState.NeverSaved => ("\u25CB", Resource("Works.Muted") ?? Brushes.Gray),
            _ => (string.Empty, Brushes.Transparent),
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = tab.Title,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Resource(isActive ? "Works.TabActiveInk" : "Works.TabInk") ?? Brushes.Black,
        });

        if (marker.Length > 0)
        {
            row.Children.Add(new TextBlock
            {
                Text = marker,
                FontSize = 8,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = markerBrush,
            });
        }

        var button = new Button
        {
            Content = row,
            Padding = new Thickness(13, 5, 13, 5),
            Margin = new Thickness(0, 0, 3, 0),
            MinWidth = 0,
            MinHeight = 0,
            Height = 30,
            CornerRadius = new CornerRadius(6),
            Background = isActive ? Resource("Works.TabActive") : Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
        };

        Jalium.UI.Styling.Css.SetClass(button, isActive ? "tab-active" : "tab-idle");
        button.Click += (_, _) =>
        {
            if (_workspace.Activate(tab.Id))
            {
                RebuildTabStrip();
                ShowActiveDocument();
            }
        };

        return button;
    }

    private static Brush? Resource(string key)
        => Application.Current is { } app && app.Resources.TryGetValue(key, out var value) && value is Brush brush
            ? brush
            : null;
}
