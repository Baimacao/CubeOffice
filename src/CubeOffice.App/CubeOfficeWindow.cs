using System.Collections.Specialized;
using CubeOffice.Core;
using Jalium.UI;
using Jalium.UI.Controls;
using Jalium.UI.Input;
using Jalium.UI.Media;

namespace CubeOffice.App;

/// <summary>
/// CubeOffice 的主窗口。标签的数据与操作全在 <see cref="OfficeWorkspace"/> 里，
/// 这里只做两件事：把状态画出来，把点击接回去。
/// </summary>
public partial class CubeOfficeWindow : Window
{
    private readonly OfficeWorkspace _workspace = new();

    public CubeOfficeWindow()
    {
        InitializeComponent();
        SeedSampleTabs();
        RebuildTabStrip();
    }

    internal OfficeWorkspace Workspace => _workspace;

    /// <summary>第一阶段没有文件对话框，先用内存样例验证标签条与状态呈现。</summary>
    private void SeedSampleTabs()
    {
        // 三个样例分别覆盖三种状态，否则标签条上只能看到一种标记。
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

    private void RebuildTabStrip()
    {
        TabStrip.Children.Clear();
        foreach (var tab in _workspace.Tabs)
            TabStrip.Children.Add(CreateTabButton(tab));
    }

    private Border CreateTabButton(OfficeTab tab)
    {
        var isActive = ReferenceEquals(tab, _workspace.ActiveTab);

        // 三种状态必须都能看出来：已保存 = 实线，已修改 = 实心点，从未保存 = 空心点。
        // 之前只判了 Modified，导致 NeverSaved 的标签什么都不显示——渲染截图时发现的。
        var (marker, markerBrush) = tab.State switch
        {
            OfficeTabState.Modified => ("●", Resource("Works.Accent") ?? Brushes.Black),
            OfficeTabState.NeverSaved => ("○", Resource("Works.Muted") ?? Brushes.Gray),
            _ => (string.Empty, Brushes.Transparent),
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = tab.Title,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Resource("Works.Ink") ?? Brushes.Black,
        });

        if (marker.Length > 0)
        {
            row.Children.Add(new TextBlock
            {
                Text = marker,
                FontSize = 9,
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = markerBrush,
            });
        }

        var label = row;

        var plate = new Border
        {
            Child = label,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 4, 0),
            CornerRadius = new CornerRadius(7),
            Background = isActive ? Resource("Works.Paper") : Brushes.Transparent,
            BorderThickness = new Thickness(isActive ? 1 : 0),
            BorderBrush = isActive ? Resource("Works.Line") : Brushes.Transparent,
            Cursor = Cursors.Hand,
        };

        plate.PointerPressed += (_, _) =>
        {
            if (_workspace.Activate(tab.Id))
                RebuildTabStrip();
        };

        return plate;
    }

    private static Brush? Resource(string key)
        => Application.Current is { } app && app.Resources.TryGetValue(key, out var value) && value is Brush brush
            ? brush
            : null;
}
