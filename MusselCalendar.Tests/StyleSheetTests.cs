namespace MusselCalendar;

using System.Text.RegularExpressions;

public sealed partial class StyleSheetTests
{
    [Fact]
    public void EveryThemeVariableIsDeclaredWithoutSpecificity()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselCalendar", "wwwroot", "MusselCalendar.css"));

        var selectors = Rule().Matches(css)
            .Where(static x => Declaration().IsMatch(x.Groups["body"].Value))
            .SelectMany(static x => TopLevelComma().Split(x.Groups["selector"].Value))
            .Select(static x => x.Trim())
            .ToList();

        Assert.NotEmpty(selectors);
        Assert.All(selectors, static x => Assert.Matches(WhereOnly(), x));
    }

    [Fact]
    public void DaysOffHaveAShadeInBothThemes()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselCalendar", "wwwroot", "MusselCalendar.css"));

        var selectors = Rule().Matches(css)
            .Where(static x => x.Groups["body"].Value.Contains("--mussel-calendar-off:", StringComparison.Ordinal))
            .Select(static x => x.Groups["selector"].Value.Trim())
            .ToList();

        Assert.Contains(":where(.mussel-calendar)", selectors);
        Assert.Contains(selectors, static x => x.Contains(".mussel-dark", StringComparison.Ordinal));
    }

    [Fact]
    public void TheDarkThemeHasDarkScrollbars()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselCalendar", "wwwroot", "MusselCalendar.css"));

        var selectors = Rule().Matches(css)
            .Where(static x => x.Groups["body"].Value.Contains("color-scheme: dark;", StringComparison.Ordinal))
            .Select(static x => x.Groups["selector"].Value.Trim())
            .ToList();

        Assert.Contains(selectors, static x => x.Contains(":where(.mussel-calendar.mussel-dark)", StringComparison.Ordinal));
    }

    [Fact]
    public void AMonthTitleButtonOfTheYearKeepsTheLookOfTheTitleAndShowsItsFocus()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselCalendar", "wwwroot", "MusselCalendar.css"));
        var rules = Rule().Matches(css).ToList();

        var button = rules.Single(static x => x.Groups["selector"].Value.Trim() == ".mussel-calendar button.mc-year-title").Groups["body"].Value;
        Assert.Contains("display: block;", button, StringComparison.Ordinal);
        Assert.Contains("text-align: start;", button, StringComparison.Ordinal);
        Assert.Contains("font-family: inherit;", button, StringComparison.Ordinal);
        Assert.DoesNotContain("font:", button, StringComparison.Ordinal);
        Assert.Contains(rules, static x => TopLevelComma().Split(x.Groups["selector"].Value).Select(static y => y.Trim()).Contains(".mussel-calendar button.mc-year-title:focus-visible") && x.Groups["body"].Value.Contains("outline: 2px solid", StringComparison.Ordinal));
    }

    [Fact]
    public void WorkingHoursShadeTheRestWithTheColorOfDaysOffUnderTheHourLines()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselCalendar", "wwwroot", "MusselCalendar.css"));
        var rules = Rule().Matches(css).ToDictionary(static x => x.Groups["selector"].Value.Trim(), static x => Spaces().Replace(x.Groups["body"].Value, " "), StringComparer.Ordinal);

        const string lines = "linear-gradient(to bottom, var(--mussel-calendar-line) 1px, transparent 1px),";
        Assert.Contains(lines, rules[".mussel-calendar .mc-column.mc-work"], StringComparison.Ordinal);
        Assert.Contains("linear-gradient(to bottom, var(--mussel-calendar-off) var(--mc-work-start), transparent var(--mc-work-start) var(--mc-work-end), var(--mussel-calendar-off) var(--mc-work-end));", rules[".mussel-calendar .mc-column.mc-work"], StringComparison.Ordinal);
        Assert.Contains("background-size: 100% var(--mussel-calendar-hour-height), 100% 100%;", rules[".mussel-calendar .mc-column.mc-work"], StringComparison.Ordinal);
        Assert.Contains(lines, rules[".mussel-calendar .mc-column.mc-work-night"], StringComparison.Ordinal);
        Assert.Contains("linear-gradient(to bottom, transparent var(--mc-work-end), var(--mussel-calendar-off) var(--mc-work-end) var(--mc-work-start), transparent var(--mc-work-start));", rules[".mussel-calendar .mc-column.mc-work-night"], StringComparison.Ordinal);
    }

    [Fact]
    public void PastItemsAreMixedWithTheBackgroundInsteadOfMadeTransparent()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselCalendar", "wwwroot", "MusselCalendar.css"));
        var past = Rule().Matches(css).Where(static x => x.Groups["selector"].Value.Contains(".mc-past", StringComparison.Ordinal)).ToList();

        var body = Assert.Single(past).Groups["body"].Value;
        Assert.Contains("--mc-shown: color-mix(in srgb, var(--mc-color, var(--mussel-calendar-event)) 50%, var(--mussel-calendar-background));", body, StringComparison.Ordinal);
        Assert.Contains("--mc-fill-text: initial;", body, StringComparison.Ordinal);
        Assert.DoesNotContain("opacity", body, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}")]
    private static partial Regex Rule();

    [GeneratedRegex(@"(?:^|;)\s*--mussel-[a-z0-9-]+\s*:")]
    private static partial Regex Declaration();

    [GeneratedRegex(@",(?![^(]*\))")]
    private static partial Regex TopLevelComma();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?::where\([^()]*\)\s*)+$")]
    private static partial Regex WhereOnly();
}
