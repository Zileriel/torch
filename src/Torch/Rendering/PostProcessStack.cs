namespace Torch;

/// <summary>Named, ordered post-processing passes. Materials remain owned by the caller.</summary>
public sealed class PostProcessStack
{
    public sealed class Entry
    {
        internal Entry(string name, Material material) { Name = name; Material = material; }
        public string Name { get; }
        public Material Material { get; }
        public bool Enabled { get; set; } = true;
    }

    private readonly List<Entry> entries = [];
    public IReadOnlyList<Entry> Entries => entries.AsReadOnly();

    public Entry Add(string name, Material material)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(material);
        if (entries.Any(e => e.Name == name)) throw new InvalidOperationException("Post-process name already exists.");
        var entry = new Entry(name, material);
        entries.Add(entry);
        return entry;
    }

    public bool Remove(string name) => entries.RemoveAll(e => e.Name == name) != 0;
    public void Move(string name, int index)
    {
        if (index < 0 || index >= entries.Count) throw new ArgumentOutOfRangeException(nameof(index));
        var entry = entries.Find(e => e.Name == name) ?? throw new KeyNotFoundException(name);
        entries.Remove(entry);
        entries.Insert(index, entry);
    }

    internal IEnumerable<Material> Active => entries.Where(e => e.Enabled).Select(e => e.Material);
}
