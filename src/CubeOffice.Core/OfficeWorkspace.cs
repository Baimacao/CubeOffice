namespace CubeOffice.Core;

/// <summary>
/// 一个窗口里的标签集合。WPS 式的多标签管理全部落在这里：
/// 排序、拖出成窗、跨窗口移动、关闭后选择下一个。
/// 这一层不碰 UI，所以可以脱离窗口单元测试。
/// </summary>
public sealed class OfficeWorkspace
{
    private readonly List<OfficeTab> _tabs = [];
    private int _activeIndex = -1;

    public IReadOnlyList<OfficeTab> Tabs => _tabs;

    public OfficeTab? ActiveTab => _activeIndex >= 0 && _activeIndex < _tabs.Count ? _tabs[_activeIndex] : null;

    public int ActiveIndex => _activeIndex;

    public OfficeTab Open(OfficeTab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (_tabs.Any(t => t.Id == tab.Id))
            throw new ArgumentException($"标签 Id 重复：{tab.Id}", nameof(tab));
        _tabs.Add(tab);
        _activeIndex = _tabs.Count - 1;
        return tab;
    }

    public bool Activate(string tabId)
    {
        var index = IndexOf(tabId);
        if (index < 0) return false;
        _activeIndex = index;
        return true;
    }

    /// <summary>把标签从 from 挪到 to，返回是否真的移动了。</summary>
    public bool Move(int from, int to)
    {
        if (_tabs.Count < 2) return false;
        if (from < 0 || from >= _tabs.Count) return false;
        if (to < 0 || to >= _tabs.Count) return false;
        if (from == to) return false;

        var active = ActiveTab;
        var tab = _tabs[from];
        _tabs.RemoveAt(from);
        _tabs.Insert(to, tab);
        if (active is not null) _activeIndex = _tabs.IndexOf(active);
        return true;
    }

    /// <summary>
    /// 把标签拖出成新窗口。返回被移出的标签，调用方负责建新窗口并把它装进去。
    /// 最后一个标签不允许拖出——空窗口没有意义。
    /// </summary>
    public OfficeTab? Detach(string tabId)
    {
        if (_tabs.Count <= 1) return null;
        var index = IndexOf(tabId);
        if (index < 0) return null;

        var tab = _tabs[index];
        _tabs.RemoveAt(index);
        if (_activeIndex >= _tabs.Count) _activeIndex = _tabs.Count - 1;
        else if (_activeIndex > index) _activeIndex--;
        return tab;
    }

    /// <summary>把另一个窗口的标签接过来，插到指定位置。返回是否接成功。</summary>
    public bool Attach(OfficeTab tab, int insertAt = -1)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (_tabs.Any(t => t.Id == tab.Id)) return false;
        var at = insertAt < 0 || insertAt > _tabs.Count ? _tabs.Count : insertAt;
        _tabs.Insert(at, tab);
        _activeIndex = at;
        return true;
    }

    /// <summary>关闭标签，并把活动标签挪到关闭位置的下一个（末尾则前一个）。</summary>
    public bool Close(string tabId)
    {
        var index = IndexOf(tabId);
        if (index < 0) return false;
        _tabs.RemoveAt(index);
        if (_tabs.Count == 0) { _activeIndex = -1; return true; }
        _activeIndex = Math.Min(index, _tabs.Count - 1);
        return true;
    }

    public int IndexOf(string tabId) => _tabs.FindIndex(t => t.Id == tabId);

    public IEnumerable<OfficeTab> ModifiedTabs => _tabs.Where(t => t.IsModified || !t.HasBeenSavedOnce);
}
