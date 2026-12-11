using TodoExit.Core.Export;
using TodoExit.Core.Model;

namespace TodoExit.Core.Tests;

public class RecurrenceTextTests
{
    private static Recurrence R(string type, int interval = 1, DayOfWeek[]? days = null, int dayOfMonth = 0,
        int month = 0, string? index = null, string range = "noEnd", DateOnly? end = null, int count = 0) => new()
    {
        PatternType = type,
        Interval = interval,
        DaysOfWeek = days ?? [],
        DayOfMonth = dayOfMonth,
        Month = month,
        Index = index,
        RangeType = range,
        RangeEndDate = end,
        NumberOfOccurrences = count,
    };

    // The Todoist exporter passes the due date as both the due date and the start of the rule.
    private static (string Text, string? Caveat) DescribeDueOn(Recurrence recurrence, DateOnly due) =>
        RecurrenceText.Describe(recurrence, due, due);

    [Theory]
    [InlineData(1, "every day")]
    [InlineData(3, "every 3 days")]
    public void Daily(int interval, string expected)
    {
        Assert.Equal((expected, null), RecurrenceText.Describe(R("daily", interval)));
    }

    [Fact]
    public void Weekly_lists_days_in_monday_first_order()
    {
        var result = RecurrenceText.Describe(R("weekly", days: [DayOfWeek.Wednesday, DayOfWeek.Monday]));
        Assert.Equal(("every mon, wed", (string?)null), result);
    }

    [Fact]
    public void Weekly_sunday_comes_last()
    {
        var result = RecurrenceText.Describe(R("weekly", days: [DayOfWeek.Sunday, DayOfWeek.Saturday, DayOfWeek.Tuesday]));
        Assert.Equal("every tue, sat, sun", result.Text);
    }

    [Fact]
    public void Weekly_all_weekdays_is_every_weekday()
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        Assert.Equal(("every weekday", (string?)null), RecurrenceText.Describe(R("weekly", days: days)));
    }

    [Fact]
    public void Weekly_all_seven_days_is_every_day()
    {
        Assert.Equal(("every day", (string?)null), RecurrenceText.Describe(R("weekly", days: Enum.GetValues<DayOfWeek>())));
    }

    [Fact]
    public void Weekly_interval_with_one_day_has_no_caveat()
    {
        Assert.Equal(("every 2 weeks", (string?)null), RecurrenceText.Describe(R("weekly", 2, [DayOfWeek.Friday])));
    }

    [Fact]
    public void Weekly_interval_caveat_when_day_differs_from_due_date()
    {
        // 2026-11-27 is a Friday.
        Assert.Equal(
            ("every 2 weeks starting 2026-11-27",
                (string?)"To Do repeats on wed every 2 weeks; Todoist will repeat on the due date's day (fri)"),
            RecurrenceText.Describe(R("weekly", 2, [DayOfWeek.Wednesday]), new DateOnly(2026, 11, 27), new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void Weekly_interval_no_caveat_when_day_matches_due_date()
    {
        // 2026-11-25 is a Wednesday.
        Assert.Equal(("every 2 weeks", (string?)null),
            RecurrenceText.Describe(R("weekly", 2, [DayOfWeek.Wednesday]), new DateOnly(2026, 11, 25)));
    }

    [Fact]
    public void Weekly_interval_with_several_days_names_lost_days()
    {
        var (text, caveat) = RecurrenceText.Describe(R("weekly", 2, [DayOfWeek.Thursday, DayOfWeek.Tuesday]));
        Assert.Equal("every 2 weeks", text);
        Assert.NotNull(caveat);
        Assert.Contains("tue, thu", caveat);
    }

    [Fact]
    public void Weekly_caveat_when_due_date_is_not_the_listed_day()
    {
        // 2026-11-27 is a Friday.
        Assert.Equal(
            ("every wed starting 2026-11-27",
                (string?)"To Do repeats on wed every week, but the task is due on fri; Todoist will move the first occurrence to the next matching day"),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Wednesday]), new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void Weekly_caveat_names_every_listed_day_when_due_date_is_none_of_them()
    {
        // 2026-11-24 is a Tuesday.
        Assert.Equal(
            ("every mon, thu starting 2026-11-24",
                (string?)"To Do repeats on mon, thu every week, but the task is due on tue; Todoist will move the first occurrence to the next matching day"),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Monday, DayOfWeek.Thursday]), new DateOnly(2026, 11, 24)));
    }

    [Fact]
    public void Weekly_every_weekday_caveat_when_due_date_is_in_the_weekend()
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };

        // 2026-11-28 is a Saturday.
        Assert.Equal(
            ("every weekday starting 2026-11-28",
                (string?)"To Do repeats on mon, tue, wed, thu, fri every week, but the task is due on sat; Todoist will move the first occurrence to the next matching day"),
            DescribeDueOn(R("weekly", days: days), new DateOnly(2026, 11, 28)));
    }

    [Fact]
    public void Weekly_no_caveat_when_due_date_is_the_listed_day()
    {
        // 2026-11-25 is a Wednesday.
        Assert.Equal(("every wed starting 2026-11-25", (string?)null),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Wednesday]), new DateOnly(2026, 11, 25)));
    }

    [Fact]
    public void Weekly_no_caveat_when_due_date_is_one_of_the_listed_days()
    {
        // 2026-11-26 is a Thursday.
        Assert.Equal(("every mon, thu starting 2026-11-26", (string?)null),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Monday, DayOfWeek.Thursday]), new DateOnly(2026, 11, 26)));
    }

    [Fact]
    public void Weekly_without_days_has_no_caveat_whatever_the_due_date()
    {
        Assert.Equal(("every week starting 2026-11-27", (string?)null),
            DescribeDueOn(R("weekly"), new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void Weekly_all_seven_days_has_no_caveat_whatever_the_due_date()
    {
        Assert.Equal(("every day starting 2026-11-27", (string?)null),
            DescribeDueOn(R("weekly", days: Enum.GetValues<DayOfWeek>()), new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void Weekly_no_caveat_when_there_is_no_due_date()
    {
        Assert.Equal(("every wed", (string?)null), RecurrenceText.Describe(R("weekly", days: [DayOfWeek.Wednesday])));
    }

    [Fact]
    public void Todoist_export_reports_weekly_rule_when_due_date_is_not_the_listed_day()
    {
        // 23:00 UTC on 26 November is midnight on Friday 27 November in Belgrade.
        var archive = TestData.Archive((TestData.List("L"), [
            TestData.Task("Water plants", """
                { "dueDateTime": { "dateTime": "2026-11-26T23:00:00.0000000", "timeZone": "UTC" },
                  "recurrence": { "pattern": { "type": "weekly", "interval": 1, "daysOfWeek": ["wednesday"] }, "range": { "type": "noEnd" } } }
                """),
        ]));

        var losses = new List<Loss>();
        var csv = TodoistCsvExporter.Export(archive, includeCompleted: false, losses)[0].GetText();

        var row = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries)[1];
        Assert.Equal("task,Water plants,,4,1,,,every wed starting 2026-11-27,en,,,None", row);

        var approximated = losses.Where(l => l.Kind == LossKinds.RecurrenceApproximated).Select(l => (l.Task, l.Message));
        Assert.Equal(
            [("Water plants",
                "Recurrence written as \"every wed starting 2026-11-27\": To Do repeats on wed every week, but the task is due on fri; Todoist will move the first occurrence to the next matching day")],
            approximated);
    }

    [Theory]
    [InlineData(1, "every 1st")]
    [InlineData(2, "every 2nd")]
    [InlineData(3, "every 3rd")]
    [InlineData(4, "every 4th")]
    [InlineData(11, "every 11th")]
    [InlineData(12, "every 12th")]
    [InlineData(13, "every 13th")]
    [InlineData(15, "every 15th")]
    [InlineData(21, "every 21st")]
    [InlineData(22, "every 22nd")]
    [InlineData(23, "every 23rd")]
    [InlineData(31, "every 31st")]
    public void Absolute_monthly_uses_ordinal(int day, string expected)
    {
        Assert.Equal((expected, null), RecurrenceText.Describe(R("absoluteMonthly", dayOfMonth: day)));
    }

    [Fact]
    public void Absolute_monthly_interval_caveat_when_day_differs_from_due_date()
    {
        var (text, caveat) = RecurrenceText.Describe(R("absoluteMonthly", 3, dayOfMonth: 15), new DateOnly(2026, 11, 20));
        Assert.Equal("every 3 months", text);
        Assert.NotNull(caveat);
    }

    [Fact]
    public void Absolute_monthly_interval_no_caveat_when_day_matches_or_unknown()
    {
        Assert.Equal(("every 3 months", (string?)null),
            RecurrenceText.Describe(R("absoluteMonthly", 3, dayOfMonth: 15), new DateOnly(2026, 11, 15)));
        Assert.Equal(("every 3 months", (string?)null),
            RecurrenceText.Describe(R("absoluteMonthly", 3, dayOfMonth: 15)));
    }

    [Theory]
    [InlineData("first", DayOfWeek.Monday, "every 1st mon")]
    [InlineData("second", DayOfWeek.Tuesday, "every 2nd tue")]
    [InlineData("third", DayOfWeek.Wednesday, "every 3rd wed")]
    [InlineData("fourth", DayOfWeek.Thursday, "every 4th thu")]
    [InlineData("last", DayOfWeek.Friday, "every last fri")]
    public void Relative_monthly(string index, DayOfWeek day, string expected)
    {
        Assert.Equal((expected, null), RecurrenceText.Describe(R("relativeMonthly", days: [day], index: index)));
    }

    [Fact]
    public void Relative_monthly_interval_adds_caveat()
    {
        var (text, caveat) = RecurrenceText.Describe(R("relativeMonthly", 2, [DayOfWeek.Tuesday], index: "second"));
        Assert.Equal("every 2nd tue", text);
        Assert.NotNull(caveat);
    }

    [Fact]
    public void Absolute_yearly()
    {
        Assert.Equal(("every 8 mar", (string?)null), RecurrenceText.Describe(R("absoluteYearly", dayOfMonth: 8, month: 3)));
        var (text, caveat) = RecurrenceText.Describe(R("absoluteYearly", 2, dayOfMonth: 8, month: 3));
        Assert.Equal("every 8 mar", text);
        Assert.NotNull(caveat);
    }

    [Fact]
    public void Relative_yearly_is_every_year_with_caveat_describing_rule()
    {
        var (text, caveat) = RecurrenceText.Describe(R("relativeYearly", days: [DayOfWeek.Sunday], month: 10, index: "last"));
        Assert.Equal("every year", text);
        Assert.NotNull(caveat);
        Assert.Contains("last sun", caveat);
        Assert.Contains("October", caveat);
    }

    [Fact]
    public void End_date_range_is_appended()
    {
        var result = RecurrenceText.Describe(R("daily", range: "endDate", end: new DateOnly(2027, 6, 30)));
        Assert.Equal(("every day ending 2027-06-30", (string?)null), result);
    }

    [Fact]
    public void Starting_date_goes_before_ending()
    {
        var result = RecurrenceText.Describe(
            R("daily", range: "endDate", end: new DateOnly(2027, 6, 30)),
            startingFrom: new DateOnly(2026, 11, 25));
        Assert.Equal(("every day starting 2026-11-25 ending 2027-06-30", (string?)null), result);
    }

    [Fact]
    public void Starting_date_without_end()
    {
        var result = RecurrenceText.Describe(R("weekly", days: [DayOfWeek.Monday]), startingFrom: new DateOnly(2026, 11, 23));
        Assert.Equal("every mon starting 2026-11-23", result.Text);
    }

    [Fact]
    public void Numbered_range_adds_caveat()
    {
        var (text, caveat) = RecurrenceText.Describe(R("daily", range: "numbered", count: 10));
        Assert.Equal("every day", text);
        Assert.NotNull(caveat);
        Assert.Contains("10", caveat);
    }

    [Fact]
    public void Unknown_pattern_returns_empty_text_with_caveat()
    {
        var (text, caveat) = RecurrenceText.Describe(R("hourly"));
        Assert.Equal(string.Empty, text);
        Assert.NotNull(caveat);
    }
}
