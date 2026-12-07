using System.Text;
using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Rendering;

// Christmas Countdown: a Spectre.Console countdown with rotating facts, stats and falling snow.
// When the countdown hits zero, the screen swaps to a snowy "Merry Christmas" scene with Santa.
//
// Usage:
//   dotnet run                                  count down to the next Christmas
//   dotnet run -- --demo                        20-second countdown so you can see the finale
//   dotnet run -- --target "2026-12-25 00:00"   count down to any date/time
//   (or set COUNTDOWN_TARGET instead of --target)

var startedAt = DateTime.Now;
var target = ResolveTarget(args, startedAt);
var facts = LoadFacts();
var factOffset = Random.Shared.Next(facts.Count);
var snow = new SnowFall();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // let Live shut down cleanly so the cursor is restored
    cts.Cancel();
};

var layout = new Layout("Root").SplitRows(
    new Layout("Header").Size(2),
    new Layout("Clock").Size(9).SplitColumns(
        new Layout("Days"),
        new Layout("Hours"),
        new Layout("Minutes"),
        new Layout("Seconds")),
    new Layout("Body").SplitColumns(
        new Layout("Fact").Ratio(2),
        new Layout("Progress")),
    new Layout("Footer").Size(2));

layout["Header"].Update(
    new Rule($":christmas_tree: {GetSeasonalString("Christmas Countdown")} :christmas_tree:")
        .RuleStyle("green"));

layout["Footer"].Update(
    Align.Center(new Markup("[grey]Press Ctrl+C to leave the workshop[/]")));

// Fill in every region once so the first frame isn't empty.
UpdateLayout(layout, target - DateTime.Now, DateTime.Now);

// Build the finale up front (it renders Figlet text, which we don't want to do mid-animation).
var finaleScene = new FinaleScene();

await AnsiConsole.Live(layout)
    .AutoClear(false)
    .StartAsync(async ctx =>
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        var finaleShown = false;

        while (!cts.IsCancellationRequested)
        {
            var now = DateTime.Now;
            var remaining = target - now;

            if (remaining <= TimeSpan.Zero)
            {
                // Christmas! Swap to the finale scene and keep the snow falling until Ctrl+C.
                if (!finaleShown)
                {
                    finaleShown = true;
                    ctx.UpdateTarget(finaleScene.Snow);
                }

                finaleScene.Refresh();
                ctx.Refresh();
            }
            else
            {
                snow.Step();
                UpdateLayout(layout, remaining, now);
                ctx.Refresh();
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(cts.Token))
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    });

// ---------------------------------------------------------------------------

void UpdateLayout(Layout root, TimeSpan remaining, DateTime now)
{
    if (remaining < TimeSpan.Zero)
        remaining = TimeSpan.Zero;

    root["Days"].Update(Digits(remaining.Days, "Days", Color.Red));
    root["Hours"].Update(Digits(remaining.Hours, "Hours", Color.Green));
    root["Minutes"].Update(Digits(remaining.Minutes, "Minutes", Color.Red));
    root["Seconds"].Update(Digits(remaining.Seconds, "Seconds", Color.Gold1));

    // Rotate the fact every 10 seconds.
    var elapsedSeconds = (int)(now - startedAt).TotalSeconds;
    var fact = facts[(factOffset + elapsedSeconds / 10) % facts.Count];

    // Rows available inside the panel: terminal height minus the fixed header (2), clock (9),
    // footer (2) and the panel's own border (2).
    snow.Text = fact;
    snow.Height = Math.Max(5, AnsiConsole.Profile.Height - 15);

    root["Fact"].Update(
        new Panel(snow)
            .Header(" :sparkles: Did you know? ")
            .Border(BoxBorder.Rounded)
            .Expand());

    root["Progress"].Update(
        new Panel(BuildStats(now, remaining))
            .Header(" :christmas_tree: By the numbers ")
            .Border(BoxBorder.Rounded)
            .Expand());
}

Panel Digits(int value, string header, Color color) =>
    new Panel(new FigletText($"{value:00}").Centered().Color(color))
        .Header($" {header} ")
        .Border(BoxBorder.Rounded)
        .BorderColor(color)
        .Expand();

IRenderable BuildStats(DateTime now, TimeSpan remaining)
{
    // Counts run from today (inclusive) up to, but not including, the target date.
    var sleeps = Math.Max(0, (target.Date - now.Date).Days);
    int weekends = 0, workdays = 0, mondays = 0;

    for (var day = now.Date; day < target.Date; day = day.AddDays(1))
    {
        switch (day.DayOfWeek)
        {
            case DayOfWeek.Saturday:
                weekends++;
                break;
            case DayOfWeek.Sunday:
                break;
            case DayOfWeek.Monday:
                mondays++;
                workdays++;
                break;
            default:
                workdays++;
                break;
        }
    }

    // Rows available inside the panel: terminal height minus the fixed header (2), clock (9),
    // footer (2) and the panel's own border (2).
    var innerHeight = AnsiConsole.Profile.Height - 15;
    var roomy = innerHeight >= 16;

    var grid = new Grid()
        .AddColumn(new GridColumn().NoWrap().PadRight(3))
        .AddColumn(new GridColumn().NoWrap().RightAligned());

    void AddStat(string label, string value, string color)
    {
        grid.AddRow(new Markup($"[grey]{label}[/]"), new Markup($"[bold {color}]{value}[/]"));
        if (roomy)
            grid.AddEmptyRow();
    }

    // In the compact layout the sleeps count is just another row; in the roomy one it's the hero.
    if (!roomy)
        AddStat("Sleeps left", $"{sleeps:N0}", "red");

    AddStat("Weekends left", $"{weekends:N0}", "green");
    AddStat("Workdays left", $"{workdays:N0}", "red");
    AddStat("Mondays left", $"{mondays:N0}", "green");
    AddStat("Hours left", $"{(int)remaining.TotalHours:N0}", "gold1");

    if (!roomy)
        return Align.Center(grid, VerticalAlignment.Middle);

    return Align.Center(
        new Rows(
            Align.Center(new FigletText($"{sleeps:N0}").Color(Color.Red)),
            Align.Center(new Markup("[bold]SLEEPS LEFT[/]")),
            new Text(""),
            Align.Center(grid)),
        VerticalAlignment.Middle);
}

static DateTime ResolveTarget(string[] args, DateTime now)
{
    if (args.Contains("--demo"))
        return now.AddSeconds(20);

    var index = Array.IndexOf(args, "--target");
    var raw = index >= 0 && index + 1 < args.Length
        ? args[index + 1]
        : Environment.GetEnvironmentVariable("COUNTDOWN_TARGET");

    if (raw is not null && DateTime.TryParse(raw, out var custom))
        return custom;

    // Stay on Christmas Day itself (the finale shows) and only roll to next year once it has passed.
    var christmas = new DateTime(now.Year, 12, 25);
    if (now.Date > christmas.Date)
        christmas = christmas.AddYears(1);

    return christmas;
}

static IReadOnlyList<string> LoadFacts()
{
    var path = Path.Combine(AppContext.BaseDirectory, "facts.json");

    try
    {
        if (File.Exists(path))
        {
            var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path));
            if (list is { Count: > 0 })
                return list;
        }
    }
    catch (JsonException)
    {
        // fall through to the built-in list
    }

    return
    [
        "The first commercial Christmas card was sent in London in 1843.",
        "The 'X' in Xmas comes from the Greek letter chi.",
        "Christmas became a U.S. federal holiday in 1870."
    ];
}

// Alternates red and green letters on a white background, like a candy cane.
static string GetSeasonalString(string input, string evenColor = "red", string oddColor = "green")
{
    if (string.IsNullOrEmpty(input))
        return string.Empty;

    var sb = new StringBuilder(input.Length * 8);
    int visibleIndex = 0;

    foreach (var ch in input)
    {
        if (char.IsWhiteSpace(ch))
        {
            sb.Append($"[on white]{Markup.Escape(ch.ToString())}[/]");
            continue;
        }

        var baseColor = (visibleIndex % 2 == 0) ? evenColor : oddColor;
        sb.Append($"[{baseColor} on white]{Markup.Escape(ch.ToString())}[/]");
        visibleIndex++;
    }

    return sb.ToString();
}
