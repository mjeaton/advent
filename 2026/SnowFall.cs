using System.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

/// <summary>
/// A renderable that draws drifting snowflakes with something drawn on top of them.
/// The "something" is either a block of wrapped text (Text) or pre-styled lines of
/// characters (Overlay), for example Figlet output or ASCII art.
/// Call Step() once per frame to move the flakes, then let Live refresh.
/// </summary>
public sealed class SnowFall : IRenderable
{
    private sealed class Flake
    {
        public double X;
        public double Y;
        public double Speed;
        public char Glyph;
    }

    private static readonly char[] Glyphs = ['*', '.', '.', '+', '*'];

    private readonly List<Flake> _flakes = [];
    private int _width;
    private int _height;

    /// <summary>Wrapped, italic, centered text. Ignored when Overlay is set.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Styled lines drawn over the snow as one centered block. Takes priority over Text.</summary>
    public IReadOnlyList<(char Ch, Style Style)[]>? Overlay { get; set; }

    /// <summary>Number of rows to draw. The caller sets this from the available space.</summary>
    public int Height { get; set; } = 8;

    public void Step()
    {
        if (_width <= 0 || _height <= 0)
            return;

        foreach (var flake in _flakes)
        {
            flake.Y += flake.Speed;
            flake.X += (Random.Shared.NextDouble() - 0.5) * 0.6; // gentle sideways drift

            if (flake.Y >= _height)
            {
                flake.Y = 0;
                flake.X = Random.Shared.NextDouble() * _width;
            }

            flake.X = ((flake.X % _width) + _width) % _width;
        }
    }

    public Measurement Measure(RenderOptions options, int maxWidth) =>
        new(maxWidth, maxWidth);

    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        var width = Math.Max(1, maxWidth);
        var height = Math.Max(1, Height);
        EnsureField(width, height);

        var snowStyle = new Style(Color.White);
        var chars = new char[height][];
        var styles = new Style[height][];
        for (var y = 0; y < height; y++)
        {
            chars[y] = Enumerable.Repeat(' ', width).ToArray();
            styles[y] = Enumerable.Repeat(snowStyle, width).ToArray();
        }

        foreach (var flake in _flakes)
        {
            var x = (int)flake.X;
            var y = (int)flake.Y;
            if (x >= 0 && x < width && y >= 0 && y < height)
                chars[y][x] = flake.Glyph;
        }

        DrawOverlay(Overlay ?? TextToOverlay(Text, width - 2), chars, styles, width, height);

        // Emit one segment per run of identically styled cells.
        for (var y = 0; y < height; y++)
        {
            var sb = new StringBuilder();
            var current = styles[y][0];

            for (var x = 0; x < width; x++)
            {
                if (!styles[y][x].Equals(current))
                {
                    yield return new Segment(sb.ToString(), current);
                    sb.Clear();
                    current = styles[y][x];
                }

                sb.Append(chars[y][x]);
            }

            yield return new Segment(sb.ToString(), current);

            if (y < height - 1)
                yield return Segment.LineBreak;
        }
    }

    private static void DrawOverlay(
        IReadOnlyList<(char Ch, Style Style)[]> lines,
        char[][] chars,
        Style[][] styles,
        int width,
        int height)
    {
        if (lines.Count == 0)
            return;

        var blockWidth = lines.Max(l => l.Length);
        var blockLeft = Math.Max(0, (width - blockWidth) / 2);
        var top = Math.Max(0, (height - lines.Count) / 2);

        for (var i = 0; i < lines.Count; i++)
        {
            var row = top + i;
            if (row >= height)
                break;

            var line = lines[i];
            var first = Array.FindIndex(line, c => c.Ch != ' ');
            if (first < 0)
                continue; // blank line: let the snow show through

            var last = Array.FindLastIndex(line, c => c.Ch != ' ');

            // Clear a one-cell margin around the line so no flake touches a letter.
            for (var x = blockLeft + first - 1; x <= blockLeft + last + 1; x++)
            {
                if (x >= 0 && x < width)
                {
                    chars[row][x] = ' ';
                    styles[row][x] = Style.Plain;
                }
            }

            for (var j = first; j <= last; j++)
            {
                var x = blockLeft + j;
                if (x >= width)
                    break;

                chars[row][x] = line[j].Ch;
                styles[row][x] = line[j].Style;
            }
        }
    }

    private static List<(char Ch, Style Style)[]> TextToOverlay(string text, int width)
    {
        var wrapped = Wrap(text, width);
        var blockWidth = wrapped.Count == 0 ? 0 : wrapped.Max(l => l.Length);
        var style = new Style(decoration: Decoration.Italic);

        var result = new List<(char Ch, Style Style)[]>();
        foreach (var line in wrapped)
        {
            // Leading spaces center each line within the block.
            var padded = new string(' ', (blockWidth - line.Length) / 2) + line;
            result.Add(padded.Select(ch => (Ch: ch, Style: style)).ToArray());
        }

        return result;
    }

    private void EnsureField(int width, int height)
    {
        if (width == _width && height == _height)
            return;

        _width = width;
        _height = height;
        _flakes.Clear();

        var count = Math.Max(1, width * height / 18);
        for (var i = 0; i < count; i++)
        {
            _flakes.Add(new Flake
            {
                X = Random.Shared.NextDouble() * width,
                Y = Random.Shared.NextDouble() * height,
                Speed = 0.15 + Random.Shared.NextDouble() * 0.35,
                Glyph = Glyphs[Random.Shared.Next(Glyphs.Length)]
            });
        }
    }

    private static List<string> Wrap(string text, int width)
    {
        width = Math.Max(width, 8);
        var lines = new List<string>();
        var current = new StringBuilder();

        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > width)
            {
                lines.Add(current.ToString());
                current.Clear();
            }

            if (current.Length > 0)
                current.Append(' ');

            current.Append(word);
        }

        if (current.Length > 0)
            lines.Add(current.ToString());

        return lines;
    }
}
