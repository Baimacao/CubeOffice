using System.Collections.Immutable;
using CubeOffice.Core;
using Jalium.UI;
using Jalium.UI.Controls;
using Jalium.UI.Input;
using Jalium.UI.Media;
using Jalium.Works.Engine;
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

    public CubeOfficeWindow()
    {
        InitializeComponent();
        SeedSampleTabs();
        BuildToolStrip();
        RebuildTabStrip();
        ShowActiveDocument();
    }

    internal OfficeWorkspace Workspace => _workspace;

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
            ToolStrip.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 13,
                Margin = new Thickness(0, 0, 22, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Resource("Works.Secondary") ?? Brushes.Gray,
            });
        }
    }

    private void RebuildTabStrip()
    {
        TabStrip.Children.Clear();
        foreach (var tab in _workspace.Tabs)
            TabStrip.Children.Add(CreateTab(tab));

        var active = _workspace.ActiveTab;
        TitleText.Text = active is null ? string.Empty : active.Title;
        StatusText.Text = active is null
            ? "没有打开的文档"
            : $"{active.Kind} · {active.DocumentPath}";
    }

    /// <summary>把当前标签的文档托管到文档区。同一个会话只建一次，切换标签不重建。</summary>
    private void ShowActiveDocument()
    {
        var tab = _workspace.ActiveTab;
        DocumentHost.Children.Clear();

        if (tab is null || tab.Kind != OfficeDocumentKind.Word)
        {
            DocumentHost.Children.Add(new TextBlock
            {
                Text = tab is null ? "没有打开的文档" : $"{tab.Kind} 编辑器待接入",
                FontSize = 15,
                Foreground = Resource("Works.Muted") ?? Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
            return;
        }

        var session = GetOrCreateWordSession(tab.Id);
        var editor = new WordEditor { SdkSession = session, DataContext = session };
        DocumentHost.Children.Add(editor);
    }

    private WorksSession GetOrCreateWordSession(string tabId)
    {
        if (_sessions.TryGetValue(tabId, out var existing)) return existing;

        var document = SeedWordContent();
        var session = WordSdk.FromDocument(document);
        WordSdk.ApplyParagraphStyle(session, document.Paragraphs[0].Id, "Heading1");
        _sessions[tabId] = session;
        return session;
    }

    /// <summary>样例内容：先证明编辑器能渲染真文档，后面换成打开真实文件。</summary>
    private static TextDocument SeedWordContent()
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
