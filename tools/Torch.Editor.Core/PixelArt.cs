namespace Torch.Editor.Core;

public readonly record struct PixelRect(double X, double Y, double Width, double Height, string Color);

/// <summary>Shared, deterministic preview geometry for the bundled courtyard sample.</summary>
public static class PixelArt
{
    public static IReadOnlyList<PixelRect> Build(string kind, double width, double height, int seed = 1)
    {
        var result = new List<PixelRect>();
        void R(double x, double y, double w, double h, string c) => result.Add(new(x, y, w, h, c));
        var random = new Random(seed);
        switch (kind)
        {
            case "ground":
                R(0, 0, width, height, "#293C36");
                R(8, 8, width - 16, height - 16, "#54705A");
                for (int y = 12; y < height - 12; y += 8)
                    for (int x = 12; x < width - 12; x += 8)
                    {
                        var n = random.Next(12);
                        if (n < 4) R(x, y, 4, 4, n switch { 0 => "#638064", 1 => "#496650", 2 => "#5C795C", _ => "#405F4B" });
                    }
                // Stone walkway and its staggered pavers.
                var middle = Math.Floor(height * .53 / 4) * 4;
                R(0, middle - 28, width, 64, "#344944");
                R(0, middle - 24, width, 56, "#7D8170");
                for (int y = (int)middle - 20; y < middle + 28; y += 12)
                    for (int x = (y / 12 % 2 == 0 ? 0 : -12); x < width; x += 24)
                    {
                        var left = Math.Max(0, x + 2);
                        var right = Math.Min(width, x + 22);
                        if (right > left) R(left, y, right - left, 9, random.Next(3) switch
                        { 0 => "#96947D", 1 => "#898D76", _ => "#A09A80" });
                    }
                break;
            case "building":
                R(8, 16, width, height, "#34453D");
                R(0, 24, width, height - 24, "#695645");
                R(4, 28, width - 8, height - 36, "#AA8260");
                for (int y = 36; y < height - 8; y += 12)
                    for (int x = (y % 24 == 0 ? 4 : 12); x < width - 12; x += 24)
                        R(x, y, 18, 3, "#8D6B50");
                R(width / 2 - 16, height - 38, 32, 38, "#53483F");
                R(width / 2 - 12, height - 34, 24, 34, "#755A44");
                R(width / 2 + 5, height - 21, 4, 4, "#E4B66B");
                R(12, height - 38, 22, 18, "#4E5148");
                R(15, height - 35, 16, 11, "#8FA6A0");
                R(width - 34, height - 38, 22, 18, "#4E5148");
                R(width - 31, height - 35, 16, 11, "#8FA6A0");
                R(0, 8, width, 26, "#4E3934");
                R(4, 4, width - 8, 24, "#A1533E");
                R(8, 0, width - 16, 20, "#C16B4A");
                for (int x = 12; x < width - 8; x += 12) R(x, 2, 3, 17, "#D88055");
                R(4, 22, width - 8, 4, "#E08C5F");
                break;
            case "tree":
                R(width * .36, height * .64, width * .28, height * .35, "#594C3A");
                R(4, height * .63, width - 8, height * .2, "#34483A");
                R(width * .22, 0, width * .56, height * .65, "#354E3C");
                R(width * .1, height * .16, width * .8, height * .49, "#354E3C");
                R(0, height * .3, width, height * .28, "#354E3C");
                R(width * .23, height * .08, width * .5, height * .45, "#527653");
                R(width * .1, height * .24, width * .7, height * .29, "#64845A");
                for (int i = 0; i < 16; i++)
                {
                    var x = random.Next(2, Math.Max(3, (int)width - 7));
                    var y = random.Next(3, Math.Max(4, (int)(height * .5)));
                    R(x / 4 * 4, y / 4 * 4, 5, 4, i % 2 == 0 ? "#799666" : "#496C4D");
                }
                break;
            case "crate":
                R(4, 5, width, height, "#39453A");
                R(0, 0, width, height, "#614B38");
                R(3, 3, width - 6, height - 6, "#B48B59");
                R(6, 6, width - 12, height - 12, "#8B693F");
                for (int x = 9; x < width - 6; x += 8) R(x, 6, 2, height - 12, "#AA8251");
                R(5, 5, width - 10, 4, "#C49A65");
                R(5, height - 9, width - 10, 4, "#C49A65");
                break;
            case "actor":
                R(3, height - 7, width - 4, 6, "#35493D");
                R(5, height - 11, 5, 10, "#343E48"); R(width - 10, height - 11, 5, 10, "#343E48");
                R(3, 12, width - 6, height - 22, "#334C5B");
                R(6, 14, width - 12, height - 26, "#5A8790");
                R(5, 2, width - 10, 13, "#62463A"); R(7, 5, width - 14, 11, "#E2B480");
                R(4, 1, width - 8, 5, "#3A3934"); R(7, 0, width - 14, 4, "#C6784E");
                break;
            default:
                R(0, 0, width, height, "#647681");
                R(3, 3, Math.Max(0, width - 6), Math.Max(0, height - 6), "#8999A1");
                break;
        }
        return result;
    }
}
