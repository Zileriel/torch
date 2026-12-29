namespace Torch.UI;

public sealed class UiTreeNode(string text)
{
    public string Text { get; set; } = text;
    public bool Expanded { get; set; }
    public IList<UiTreeNode> Children { get; } = new List<UiTreeNode>();
}

public sealed class UiTreeView : UiScrollView
{
    private readonly List<UiTreeNode> roots = [];
    public IReadOnlyList<UiTreeNode> Roots => roots;
    public UiTreeNode? Selected { get; private set; }
    public float RowHeight { get; set; } = 28;
    public float Indent { get; set; } = 16;
    public event Action<UiTreeNode>? SelectionChanged;

    public void SetRoots(IEnumerable<UiTreeNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        roots.Clear();
        roots.AddRange(nodes);
        Selected = null;
        Refresh();
    }

    public void Refresh()
    {
        foreach (var child in Content.Children.ToArray())
            Content.Remove(child);
        var index = 0;
        foreach (var root in roots)
            AddNode(root, 0, ref index, new HashSet<UiTreeNode>());
        ContentSize = new(0, index * RowHeight);
    }

    private void AddNode(UiTreeNode node, int depth, ref int index, HashSet<UiTreeNode> path)
    {
        if (!path.Add(node))
            throw new InvalidOperationException("A UI tree cannot contain a cycle.");
        var row = Content.Add(new UiButton { Text = (node.Children.Count == 0 ? "  " : node.Expanded ? "- " : "+ ") + node.Text,
            Position = new(depth * Indent, index++ * RowHeight), Width = 180, Height = RowHeight, FontSize = 15, IsSelected = Selected == node });
        row.Clicked += () =>
        {
            Selected = node;
            if (node.Children.Count > 0)
                node.Expanded = !node.Expanded;
            SelectionChanged?.Invoke(node);
            Refresh();
        };
        if (node.Expanded)
            foreach (var child in node.Children)
                AddNode(child, depth + 1, ref index, path);
        path.Remove(node);
    }
}
