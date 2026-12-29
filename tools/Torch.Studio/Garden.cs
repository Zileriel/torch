using SkiaSharp;
namespace Studio;

static class Garden
{
    public static void Save(SKBitmap bitmap, string path)
    {
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path); encoded.SaveTo(stream);
    }
    public static string Create(string? destination = null)
    {
        var root = destination ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Torch", "Garden");
        if (Directory.Exists(root) && Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Any()) return root;
        Directory.CreateDirectory(root);
        string FileAt(string name) { string path = Path.Combine(root, name); Directory.CreateDirectory(Path.GetDirectoryName(path)!); return path; }
        using var sky = new SKBitmap(320, 180);
        using var hero = new SKBitmap(24, 28); using var enemy = new SKBitmap(24, 20);
        using var block = new SKBitmap(32, 16);
        SKBitmap target = sky;
        var rng = new Random(87);
        void R(int x, int y, int w, int h, string color)
        {
            var c = SKColor.Parse(color);
            for (int j = Math.Max(0, y); j < Math.Min(target.Height, y + h); j++) for (int i = Math.Max(0, x); i < Math.Min(target.Width, x + w); i++) target.SetPixel(i, j, c);
        }
        void Disk(int x, int y, int r, string color)
        {
            for (int j = -r; j <= r; j++) { int dx = (int)Math.Sqrt(r * r - j * j); R(x - dx, y + j, 2 * dx + 1, 1, color); }
        }
        for (int y = 0; y < 180; y++)
        {
            float t = Math.Min(1, y / 117f);
            var col = new SKColor((byte)(69 + 150 * t), (byte)(152 + 93 * t), (byte)(233 + 17 * t));
            for (int x = 0; x < 320; x++) sky.SetPixel(x, y, col);
        }
        foreach (var (cx, cy) in new[] { (130, 24), (233, 34), (291, 15), (60, 48), (165, 55) })
        {
            for (int i = 0; i < 11; i++) { int x = cx + rng.Next(-21, 21), h = rng.Next(2, 10); R(x, cy - h, 12, h, "#E7FAFF"); R(x + 2, cy - h - 2, 7, 3, "#FFFFFF"); }
            R(cx - 28, cy, 57, 2, "#C2E8FF");
        }
        for (int n = 0; n < 3; n++) for (int x = 0; x < 320; x++)
        {
            int y = (int)(74 + 18 * n + 13 * Math.Sin((x + n * 22) / 17.0) + 6 * Math.Cos(x / 7.0) + rng.Next(3));
            string[] hills = ["#80BCD9", "#5295BF", "#39759C"];
            R(x, y, 1, 180 - y, hills[n]);
            if (x % 4 == 0 && n > 0) for (int j = 0; j < 8; j++) R(x - j / 3, y - 9 + j, 1 + j * 2 / 3, 3, hills[n]);
        }
        for (int n = 0; n < 44; n++)
        {
            int x = rng.Next(320), y = rng.Next(112, 145); Disk(x, y, 13, "#285F75"); Disk(x, y + 3, 11, "#214A64");
        }
        void Cliff(int x, int y, int width)
        {
            R(x, y, width, 180 - y, "#36283E");
            for (int j = y + 5; j < 180; j += 7) for (int i = x; i < x + width; i += 9)
            {
                string[] soil = ["#573947", "#67424C", "#463148", "#493044", "#805242"];
                R(i, j, Math.Min(8, x + width - i), 6, soil[rng.Next(soil.Length)]);
            }
            for (int i = x; i < x + width; i += 4)
            {
                int h = rng.Next(6, 13); R(i, y, 4, h + 2, "#193941"); R(i, y, 4, h, "#398047"); R(i, y, 4, h - 3, "#82BF38"); R(i, y, 4, 3, "#CBEB56");
                if (rng.Next(4) == 0) R(i + 1, y - 3, 1, 4, "#9CD74A");
            }
        }
        Cliff(0, 129, 320); Cliff(252, 80, 68); Cliff(0, 112, 74);
        for (int y = 40; y < 113; y++) { int x = 36 + (int)(6 * Math.Sin(y * .06)); R(x, y, 18, 1, "#34273B"); R(x + 3, y, 10, 1, "#714044"); R(x + 3, y, 3, 1, "#AB6845"); }
        for (int i = 0; i < 45; i++) { int x = rng.Next(5, 86), y = rng.Next(7, 46), r = rng.Next(10, 21); Disk(x, y + 8, r, "#163E4B"); Disk(x, y, r, "#206451"); Disk(x, y - 5, r - 3, "#318B49"); }
        for (int i = 0; i < 48; i++) { int x = rng.Next(4, 86), y = rng.Next(0, 31); Disk(x, y, 9, "#57AA3E"); Disk(x - 2, y - 4, 6, "#97D637"); }
        for (int i = 0; i < 140; i++) R(rng.Next(93), rng.Next(32), 3, 2, "#C1E952");
        Save(sky, FileAt("Sprites/Highlands.png"));
        target = hero; hero.Erase(SKColors.Transparent);
        const string dark = "#221D34"; R(6, 15, 12, 10, dark); R(5, 24, 6, 4, dark); R(14, 24, 6, 4, dark);
        R(7, 17, 9, 6, "#445486"); R(9, 17, 5, 4, "#8EA7C7"); R(4, 5, 16, 11, dark); R(9, 6, 10, 9, "#FFC59F"); R(16, 9, 2, 4, dark);
        R(5, 3, 14, 6, dark); R(8, 1, 8, 3, dark); R(17, 5, 5, 3, dark); R(3, 8, 7, 5, dark); R(6, 4, 10, 3, "#69415C"); R(8, 3, 5, 2, "#966176");
        R(5, 15, 13, 3, "#F1484F"); R(1, 17, 6, 3, "#AC283F"); R(0, 19, 4, 2, "#E94645"); R(6, 19, 3, 3, "#FFBC8D");
        Save(hero, FileAt("Sprites/Scout.png"));
        target = enemy; enemy.Erase(SKColors.Transparent); Disk(11, 11, 9, dark); R(0, 13, 23, 7, dark); Disk(11, 11, 8, "#9158D8"); R(2, 13, 19, 5, "#9158D8"); Disk(10, 9, 6, "#C087F4"); R(5, 10, 2, 4, dark); R(13, 10, 2, 4, dark); R(9, 5, 4, 2, "#F1C9FF");
        Save(enemy, FileAt("Sprites/Slime.png"));
        target = block; R(0, 0, 32, 16, "#684339"); R(0, 0, 16, 6, "#8DD543"); R(0, 0, 16, 2, "#C8F55D"); R(17, 1, 14, 14, "#D38F4F"); for (int i = 1; i < 15; i++) R(16 + i, i, 1, 1, dark);
        Save(block, FileAt("Sprites/Forest.png"));
        Write(FileAt("Tiles/Forest.tileset.json"), new JsonObject { ["texture"] = "Sprites/Forest.png", ["tileSize"] = 16 });
        var doc = SceneDocument.Create();
        doc.Root["sceneSize"] = new JsonArray(640, 360); doc.Root["camera"]!["viewport"] = new JsonArray(0, 0, 640, 360);
        void Spawn(string name, string kind, int x, int y, int w, int h, int layer)
        {
            var state = new JsonObject { ["texture"] = "Sprites/" + name + ".png", ["size"] = new JsonArray(w, h), ["resourceKind"] = kind, ["type"] = "editor.shape", ["name"] = name };
            if (kind == "Object") { Write(FileAt("Objects/" + name + ".object.json"), state); state["resource"] = "Objects/" + name + ".object.json"; }
            doc.Add(name, "editor.shape", x, y, state, layer);
        }
        Spawn("Highlands", "Background", -320, -180, 640, 360, 0); Spawn("Scout", "Object", -108, 22, 48, 56, 3); Spawn("Slime", "Object", 64, 38, 48, 40, 3);
        doc.PaintTiles("Tiles/Forest.tileset.json", "Sprites/Forest.png", 16, 16, 0, [(224, -36), (240, -36)], false);
        doc.Save(FileAt("Garden.scene.json"));
        var demo = Path.Combine(AppContext.BaseDirectory, "Demo");
        foreach (var file in Directory.GetFiles(demo).Where(f => ProjectIndex.Kind(f) is "Script" or "Timeline" or "Shader" or "Audio mixer" or "State machine"))
            File.Copy(file, FileAt("Source/" + Path.GetFileName(file)));
        return root;
    }
}
