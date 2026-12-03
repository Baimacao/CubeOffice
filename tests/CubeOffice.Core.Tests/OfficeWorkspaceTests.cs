using CubeOffice.Core;

namespace CubeOffice.Core.Tests;

public class OfficeWorkspaceTests
{
    private static OfficeTab Tab(string id, string title = "doc") => new()
    {
        Id = id,
        Title = title,
        DocumentPath = "/tmp/" + id + ".docx",
        Kind = OfficeDocumentKind.Word,
    };

    [Fact]
    public void Open_AddsTab_AndActivatesIt()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("a"));
        ws.Open(Tab("b"));
        Assert.Equal(2, ws.Tabs.Count);
        Assert.Equal("b", ws.ActiveTab!.Id);
    }

    [Fact]
    public void Open_RejectsDuplicateId()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("a"));
        Assert.Throws<ArgumentException>(() => ws.Open(Tab("a")));
    }

    [Fact]
    public void Move_ReordersAndKeepsActiveTab()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("a"));
        ws.Open(Tab("b"));
        ws.Open(Tab("c"));
        ws.Activate("b");

        Assert.True(ws.Move(0, 2)); // a -> end
        Assert.Equal(["b", "c", "a"], ws.Tabs.Select(t => t.Id));
        Assert.Equal("b", ws.ActiveTab!.Id);
    }

    [Fact]
    public void Move_RejectsOutOfRangeAndNoOp()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("a"));
        ws.Open(Tab("b"));

        Assert.False(ws.Move(0, 0));
        Assert.False(ws.Move(-1, 0));
        Assert.False(ws.Move(0, 5));
    }

    [Fact]
    public void Move_OnSingleTab_IsNoOp()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("only"));
        Assert.False(ws.Move(0, 0));
    }

    [Fact]
    public void Detach_RefusesLastTab()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("only"));
        Assert.Null(ws.Detach("only"));
        Assert.Single(ws.Tabs);
    }

    [Fact]
    public void Detach_RemovesTabAndKeepsActiveValid()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("a"));
        ws.Open(Tab("b"));
        ws.Open(Tab("c"));
        ws.Activate("c");

        var detached = ws.Detach("c");
        Assert.NotNull(detached);
        Assert.Equal("c", detached!.Id);
        Assert.Equal(2, ws.Tabs.Count);
        Assert.Equal("b", ws.ActiveTab!.Id);
    }

    [Fact]
    public void Attach_InsertsAtRequestedIndex()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("a"));
        ws.Open(Tab("b"));

        Assert.True(ws.Attach(Tab("x"), 1));
        Assert.Equal(["a", "x", "b"], ws.Tabs.Select(t => t.Id));
        Assert.Equal("x", ws.ActiveTab!.Id);
    }

    [Fact]
    public void Attach_RejectsDuplicateAcrossWindows()
    {
        var left = new OfficeWorkspace();
        var right = new OfficeWorkspace();
        left.Open(Tab("a"));
        right.Open(Tab("a"));

        Assert.False(left.Attach(right.Tabs[0]));
        Assert.Single(left.Tabs);
    }

    [Fact]
    public void Close_MovesActiveToNextThenPrevious()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("a"));
        ws.Open(Tab("b"));
        ws.Open(Tab("c"));

        ws.Activate("b");
        Assert.True(ws.Close("b"));
        Assert.Equal("c", ws.ActiveTab!.Id); // next

        ws.Activate("c");
        Assert.True(ws.Close("c"));
        Assert.Equal("a", ws.ActiveTab!.Id); // previous, since c was last
    }

    [Fact]
    public void Close_LastTab_LeavesNoActive()
    {
        var ws = new OfficeWorkspace();
        ws.Open(Tab("only"));
        Assert.True(ws.Close("only"));
        Assert.Empty(ws.Tabs);
        Assert.Null(ws.ActiveTab);
        Assert.Equal(-1, ws.ActiveIndex);
    }

    [Fact]
    public void TabState_TracksSavedAndModified()
    {
        var tab = Tab("a");
        Assert.Equal(OfficeTabState.NeverSaved, tab.State);

        tab.HasBeenSavedOnce = true;
        Assert.Equal(OfficeTabState.Saved, tab.State);

        tab.IsModified = true;
        Assert.Equal(OfficeTabState.Modified, tab.State);
    }

    [Theory]
    [InlineData("a.docx", OfficeDocumentKind.Word)]
    [InlineData("a.DOCX", OfficeDocumentKind.Word)]
    [InlineData("a.xlsx", OfficeDocumentKind.Excel)]
    [InlineData("a.pptx", OfficeDocumentKind.PowerPoint)]
    [InlineData("a.pdf", OfficeDocumentKind.Pdf)]
    [InlineData("a.jnotes", OfficeDocumentKind.Notes)]
    [InlineData("a.txt", OfficeDocumentKind.Unknown)]
    [InlineData("", OfficeDocumentKind.Unknown)]
    public void KindResolver_MapsExtensions(string path, OfficeDocumentKind expected)
        => Assert.Equal(expected, OfficeDocumentKindResolver.FromPath(path));

    [Fact]
    public void Stress_RandomOperations_NeverCorruptsInvariants()
    {
        var random = new Random(20261203);
        var ws = new OfficeWorkspace();
        var live = new List<string>();

        for (var step = 0; step < 5000; step++)
        {
            switch (random.Next(6))
            {
                case 0:
                    var id = "t" + step;
                    ws.Open(Tab(id));
                    live.Add(id);
                    break;
                case 1:
                    if (live.Count > 0) ws.Close(live[random.Next(live.Count)]);
                    live = ws.Tabs.Select(t => t.Id).ToList();
                    break;
                case 2:
                    if (live.Count > 1) ws.Move(random.Next(live.Count), random.Next(live.Count));
                    break;
                case 3:
                    if (live.Count > 1) ws.Detach(live[random.Next(live.Count)]);
                    live = ws.Tabs.Select(t => t.Id).ToList();
                    break;
                case 4:
                    if (live.Count > 0) ws.Activate(live[random.Next(live.Count)]);
                    break;
                case 5:
                    ws.Attach(Tab("x" + step), random.Next(0, Math.Max(1, ws.Tabs.Count)));
                    live = ws.Tabs.Select(t => t.Id).ToList();
                    break;
            }

            // 不变式：Id 唯一、活动下标合法、活动标签与下标一致
            Assert.Equal(ws.Tabs.Count, ws.Tabs.Select(t => t.Id).Distinct().Count());
            if (ws.Tabs.Count == 0)
            {
                Assert.Equal(-1, ws.ActiveIndex);
                Assert.Null(ws.ActiveTab);
            }
            else
            {
                Assert.InRange(ws.ActiveIndex, 0, ws.Tabs.Count - 1);
                Assert.Equal(ws.Tabs[ws.ActiveIndex].Id, ws.ActiveTab!.Id);
            }
        }
    }
}
