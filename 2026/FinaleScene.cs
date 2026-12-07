using Spectre.Console;
using Spectre.Console.Rendering;

/// <summary>
/// The finale: snow falling over a MERRY CHRISTMAS banner and Santa saying "Ho! Ho! Ho!".
/// Call Refresh() every frame; it moves the snow and picks a layout that fits the terminal.
/// </summary>
public sealed class FinaleScene
{
    private readonly List<(char Ch, Style Style)[]> _compact;
    private readonly List<(char Ch, Style Style)[]> _withSanta;

    public SnowFall Snow { get; } = new();

    public FinaleScene()
    {
        var gold = new Style(Color.Gold1, decoration: Decoration.Bold);

        var merry = FigletLines("Merry", Color.Red);
        var christmas = FigletLines("Christmas", Color.Green);
        var santa = BuildSanta(gold);
        var message = new List<(char Ch, Style Style)[]> { Cells("Happy holidays!", gold) };
        var hint = new List<(char Ch, Style Style)[]>
        {
            Cells("Press Ctrl+C to leave the workshop", new Style(Color.Grey))
        };
        var blank = new List<(char Ch, Style Style)[]> { Array.Empty<(char Ch, Style Style)>() };

        var width = new[] { merry, christmas, santa, message, hint }.Max(BlockWidth);

        _compact = Stack(width, merry, christmas, blank, message, blank, hint);
        _withSanta = Stack(width, merry, christmas, blank, santa, blank, message, blank, hint);
    }

    public void Refresh()
    {
        Snow.Height = Math.Max(5, AnsiConsole.Profile.Height - 2);

        // Only show Santa when the terminal is tall enough to fit him.
        Snow.Overlay = Snow.Height >= _withSanta.Count + 2 ? _withSanta : _compact;
        Snow.Step();
    }

    private static List<(char Ch, Style Style)[]> BuildSanta(Style bubbleStyle)
    {
        var white = new Style(Color.White);
        var red = new Style(Color.Red);
        var skin = new Style(new Color(255, 205, 160));

        string[] art =
        [
            @"      (o)",
            @"     /   \",
            @"    /     \",
            @"   (_______)",
            @"   ( o   o )",
            @"   (   >   )",
            @"    \ ~~~ /",
            @"   .'~~~~~'.",
            @"  (  ~~~~~  )",
            @"   '-.___.-'"
        ];

        Style[] artStyles = [white, red, red, white, skin, skin, white, white, white, white];

        // The bubble sits beside Santa's face, pointing at it with "<".
        var inner = " Ho! Ho! Ho! ";
        var bubbleWidth = inner.Length + 2;
        string[] bubble =
        [
            " ." + new string('-', bubbleWidth - 4) + ".",
            "<" + inner + ")",
            " '" + new string('-', bubbleWidth - 4) + "'"
        ];

        var artWidth = art.Max(a => a.Length);
        var lines = new List<(char Ch, Style Style)[]>();

        for (var i = 0; i < art.Length; i++)
        {
            var line = Cells(art[i].PadRight(artWidth), artStyles[i]);

            var bubbleRow = i - 3;
            if (bubbleRow >= 0 && bubbleRow < bubble.Length)
                line = [.. line, .. Cells("  ", Style.Plain), .. Cells(bubble[bubbleRow], bubbleStyle)];

            lines.Add(line);
        }

        return lines;
    }

    /// <summary>Renders Spectre's own Figlet text and captures it as styled characters.</summary>
    private static List<(char Ch, Style Style)[]> FigletLines(string text, Color color)
    {
        var figlet = new FigletText(text).Color(color);
        var lines = new List<(char Ch, Style Style)[]>();

        foreach (var line in Segment.SplitLines(figlet.GetSegments(AnsiConsole.Console)))
        {
            var cells = new List<(char Ch, Style Style)>();
            foreach (var segment in line)
                foreach (var ch in segment.Text)
                    cells.Add((ch, segment.Style));

            while (cells.Count > 0 && cells[^1].Ch == ' ')
                cells.RemoveAt(cells.Count - 1);

            lines.Add(cells.ToArray());
        }

        while (lines.Count > 0 && lines[0].Length == 0)
            lines.RemoveAt(0);
        while (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);

        return lines;
    }

    private static (char Ch, Style Style)[] Cells(string text, Style style) =>
        text.Select(ch => (Ch: ch, Style: style)).ToArray();

    private static int BlockWidth(List<(char Ch, Style Style)[]> block) =>
        block.Count == 0 ? 0 : block.Max(l => l.Length);

    /// <summary>Stacks blocks vertically, centering each one horizontally within the given width.</summary>
    private static List<(char Ch, Style Style)[]> Stack(
        int width,
        params List<(char Ch, Style Style)[]>[] blocks)
    {
        var result = new List<(char Ch, Style Style)[]>();

        foreach (var block in blocks)
        {
            var pad = (width - BlockWidth(block)) / 2;

            foreach (var line in block)
            {
                if (line.Length == 0)
                {
                    result.Add(line);
                }
                else
                {
                    result.Add([.. Cells(new string(' ', pad), Style.Plain), .. line]);
                }
            }
        }

        return result;
    }
}
