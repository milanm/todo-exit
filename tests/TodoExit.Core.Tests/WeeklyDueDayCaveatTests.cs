using TodoExit.Core.Export;
using TodoExit.Core.Model;
using TodoExit.Core.Todoist;

namespace TodoExit.Core.Tests;

public class WeeklyDueDayCaveatTests
{
    private static Recurrence R(string type, int interval = 1, DayOfWeek[]? days = null, string range = "noEnd",
        DateOnly? end = null, int count = 0) => new()
    {
        PatternType = type,
        Interval = interval,
        DaysOfWeek = days ?? [],
        RangeType = range,
        RangeEndDate = end,
        NumberOfOccurrences = count,
    };

    // The Todoist exporter passes the due date as both the due date and the start of the rule.
    private static (string Text, string? Caveat) DescribeDueOn(Recurrence recurrence, DateOnly due) =>
        RecurrenceText.Describe(recurrence, due, due);

    [Fact]
    public void Caveat_lists_the_days_once_each_in_week_order_whatever_the_input_order()
    {
        // 2026-11-24 is a Tuesday.
        Assert.Equal(
            ("every mon, thu starting 2026-11-24",
                (string?)"To Do repeats on mon, thu every week, but the task is due on tue; Todoist will move the first occurrence to the next matching day"),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Thursday, DayOfWeek.Monday, DayOfWeek.Thursday]), new DateOnly(2026, 11, 24)));
    }

    [Fact]
    public void Monday_to_friday_has_no_caveat_when_the_due_date_is_a_weekday()
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };

        // 2026-11-25 is a Wednesday.
        Assert.Equal(("every weekday starting 2026-11-25", (string?)null),
            DescribeDueOn(R("weekly", days: days), new DateOnly(2026, 11, 25)));
    }

    [Fact]
    public void No_caveat_when_the_due_date_is_the_first_of_several_listed_days()
    {
        // 2026-11-23 is a Monday.
        Assert.Equal(("every mon, wed, fri starting 2026-11-23", (string?)null),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]), new DateOnly(2026, 11, 23)));
    }

    [Fact]
    public void No_caveat_when_the_due_date_is_a_middle_one_of_several_listed_days()
    {
        // 2026-11-25 is a Wednesday.
        Assert.Equal(("every mon, wed, fri starting 2026-11-25", (string?)null),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]), new DateOnly(2026, 11, 25)));
    }

    [Fact]
    public void Interval_zero_gets_the_same_caveat_as_interval_one()
    {
        // 2026-11-27 is a Friday.
        Assert.Equal(
            ("every wed starting 2026-11-27",
                (string?)"To Do repeats on wed every week, but the task is due on fri; Todoist will move the first occurrence to the next matching day"),
            DescribeDueOn(R("weekly", interval: 0, days: [DayOfWeek.Wednesday]), new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void Numbered_range_caveat_follows_the_due_day_caveat()
    {
        // 2026-11-27 is a Friday.
        Assert.Equal(
            ("every wed starting 2026-11-27",
                (string?)"To Do repeats on wed every week, but the task is due on fri; Todoist will move the first occurrence to the next matching day; the series ends after 5 occurrences in To Do; the occurrence count is not carried"),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Wednesday], range: "numbered", count: 5), new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void End_date_is_written_in_the_text_and_leaves_the_due_day_caveat_alone()
    {
        // 2026-11-27 is a Friday.
        Assert.Equal(
            ("every wed starting 2026-11-27 ending 2027-06-30",
                (string?)"To Do repeats on wed every week, but the task is due on fri; Todoist will move the first occurrence to the next matching day"),
            DescribeDueOn(R("weekly", days: [DayOfWeek.Wednesday], range: "endDate", end: new DateOnly(2027, 6, 30)), new DateOnly(2026, 11, 27)));
    }

    [Fact]
    public void Todoist_transfer_plan_reports_weekly_rule_when_due_date_is_not_the_listed_day()
    {
        // 23:00 UTC on 26 November is midnight on Friday 27 November in Belgrade.
        var archive = TestData.Archive((TestData.List("L"), [
            TestData.Task("Water plants", """
                { "dueDateTime": { "dateTime": "2026-11-26T23:00:00.0000000", "timeZone": "UTC" },
                  "recurrence": { "pattern": { "type": "weekly", "interval": 1, "daysOfWeek": ["wednesday"] }, "range": { "type": "noEnd" } } }
                """),
        ]));

        var plan = TodoistPlanner.Build(archive,
            new TodoistPlanSettings { TimeZoneId = "Europe/Belgrade", PlannedAt = TodoistTransferTests.Now }, null);

        var approximated = plan.Losses.Where(l => l.Kind == "recurrence-approximated").Select(l => (l.Format, l.Task, l.Message));
        Assert.Equal(
            [("todoist-api", "Water plants",
                "Recurrence written as \"every wed starting 2026-11-27\": To Do repeats on wed every week, but the task is due on fri; Todoist will move the first occurrence to the next matching day")],
            approximated);
    }
}
