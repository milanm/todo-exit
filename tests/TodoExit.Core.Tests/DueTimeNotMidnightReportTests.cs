using System.Text.Json.Nodes;
using TodoExit.Core.Archive;
using TodoExit.Core.Export;
using TodoExit.Core.Model;
using TodoExit.Core.Todoist;

namespace TodoExit.Core.Tests;

/// <summary>
/// With a wrong time zone every task with a due date gets a due-time-not-midnight entry. These tests hold the readable
/// report to listing the other kinds first, each block with its own limit of 200, and the check to minute precision.
/// </summary>
public class DueTimeNotMidnightReportTests
{
    private const string Kind = "due-time-not-midnight";

    // Due 25 Nov 2026, made in Belgrade: midnight there is 23:00 UTC the day before.
    private const string Due = """
        "dueDateTime": { "dateTime": "2026-11-24T23:00:00.0000000", "timeZone": "UTC" }
        """;

    private const string Reminder = """
        "isReminderOn": true, "reminderDateTime": { "dateTime": "2026-11-25T08:00:00.0000000", "timeZone": "UTC" }
        """;

    private const string DueItem = "(`due-time-not-midnight`)";
    private const string ReminderItem = "(`reminder-not-carried`)";

    private static JsonObject Bill(int number, params string[] properties) =>
        TestData.Task($"Bill {number}", "{ " + string.Join(", ", [$"\"id\": \"t{number}\"", .. properties]) + " }");

    private static TodoArchiveDocument Bills(int count, params string[] properties) =>
        TestData.Document((TestData.List("Bills"), Enumerable.Range(0, count).Select(i => Bill(i, properties)).ToArray()));

    private static TodoArchive Archive(TodoArchiveDocument document, TimeZoneInfo zone) => ArchiveParser.Parse(document, zone);

    private static TodoArchive OneBill(TimeZoneInfo zone, params string[] properties) => Archive(Bills(1, properties), zone);

    private static List<Loss> CsvLosses(TodoArchive archive)
    {
        var losses = new List<Loss>();
        TodoistCsvExporter.Export(archive, includeCompleted: false, losses);
        return losses;
    }

    private static string[] ReportMdLines(int tasks)
    {
        var document = Bills(tasks, Due, Reminder);
        var result = ExportService.Export(document, Archive(document, TimeZoneInfo.Utc), new ExportOptions());
        return Lines(result.Files.Single(f => f.Path == "report.md").GetText());
    }

    private static TodoistPlan Plan(TodoArchive archive, bool includeCompleted = false) =>
        TodoistPlanner.Build(
            archive,
            new TodoistPlanSettings { TimeZoneId = "UTC", IncludeCompleted = includeCompleted, PlannedAt = TodoistTransferTests.Now },
            null);

    private static LossReport TransferReport(TodoistTransferState? state)
    {
        var archive = Archive(Bills(250, Due), TimeZoneInfo.Utc);
        return TodoistTransferReport.Losses(archive, Plan(archive), state);
    }

    private static string[] Lines(string text) => text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();

    private static int Count(string[] lines, string item) => lines.Count(l => l.Contains(item, StringComparison.Ordinal));

    [Fact]
    public void Report_md_lists_every_item_of_both_kinds_when_each_kind_fits_its_own_limit()
    {
        var lines = ReportMdLines(tasks: 150);

        Assert.Equal((150, 150), (Count(lines, ReminderItem), Count(lines, DueItem)));
    }

    [Fact]
    public void Report_md_lists_the_other_kinds_before_the_due_time_items()
    {
        var lines = ReportMdLines(tasks: 150);

        var lastReminder = Array.FindLastIndex(lines, l => l.Contains(ReminderItem, StringComparison.Ordinal));
        var firstDueTime = Array.FindIndex(lines, l => l.Contains(DueItem, StringComparison.Ordinal));
        Assert.NotEqual(-1, lastReminder);
        Assert.NotEqual(-1, firstDueTime);
        Assert.True(
            lastReminder < firstDueTime,
            $"The last reminder item is on line {lastReminder}, the first due-time item on line {firstDueTime}.");
    }

    [Fact]
    public void Report_md_stops_each_kind_block_at_its_own_200()
    {
        var lines = ReportMdLines(tasks: 250);

        Assert.Equal((200, 200), (Count(lines, ReminderItem), Count(lines, DueItem)));
    }

    [Fact]
    public void Transfer_report_still_lists_a_refused_task_when_250_due_times_are_not_midnight()
    {
        var state = new TodoistTransferState();
        state.Errors.Add(new TransferError(
            LossKinds.TodoistError, "item_add", "t:t249", "Bills", "Bill 249", "INVALID_ARGUMENT", "Todoist refused the task: INVALID_ARGUMENT."));

        var md = TransferReport(state).ToMarkdown("x");

        Assert.Contains("- **Bill 249**: Todoist refused the task: INVALID_ARGUMENT. (`todoist-error`)", Lines(md));
    }

    [Fact]
    public void Csv_reports_nothing_when_the_due_time_is_midnight_with_seconds()
    {
        var archive = OneBill(
            TimeZoneInfo.Utc,
            """ "dueDateTime": { "dateTime": "2026-11-25T00:00:30.0000000", "timeZone": "UTC" } """);

        Assert.DoesNotContain(CsvLosses(archive), l => l.Kind == Kind);
    }

    [Fact]
    public void Csv_reports_a_due_time_half_an_hour_past_midnight_in_a_half_hour_zone_mismatch()
    {
        // Midnight on 25 Nov in Asia/Kolkata (UTC+5:30), read in Asia/Dhaka (UTC+6).
        var archive = OneBill(
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka"),
            """ "dueDateTime": { "dateTime": "2026-11-24T18:30:00.0000000", "timeZone": "UTC" } """);

        var loss = Assert.Single(CsvLosses(archive), l => l.Kind == Kind);

        Assert.Equal(
            "Due time 2026-11-25 00:30 is not midnight in the chosen time zone, so the due date can be a day off in Todoist.",
            loss.Message);
    }

    [Fact]
    public void Csv_puts_the_due_time_entry_after_the_recurrence_entry_and_before_the_rest_of_the_task()
    {
        var archive = OneBill(
            TimeZoneInfo.Utc,
            Due,
            """ "recurrence": { "pattern": { "type": "weekly", "interval": 2, "daysOfWeek": ["monday", "thursday"] }, "range": { "type": "noEnd" } } """,
            Reminder,
            """ "startDateTime": { "dateTime": "2026-11-20T23:00:00.0000000", "timeZone": "UTC" } """,
            """ "hasAttachments": true """);

        var kinds = CsvLosses(archive).Where(l => l.Task == "Bill 0").Select(l => l.Kind);

        Assert.Equal(
            ["recurrence-approximated", "due-time-not-midnight", "reminder-not-carried", "start-date-not-carried", "attachment-not-carried"],
            kinds);
    }

    [Fact]
    public void Transfer_report_md_counts_the_kind()
    {
        var md = TransferReport(state: null).ToMarkdown("x");

        Assert.Contains(Lines(md), line => line.StartsWith("| due-time-not-midnight | 250 | ", StringComparison.Ordinal));
    }

    [Fact]
    public void Transfer_report_json_has_one_entry_for_every_task()
    {
        var json = TransferReport(state: null).ToJsonBytes();

        var entries = JsonNode.Parse(json)!["losses"]!.AsArray()
            .Select(n => n!.AsObject())
            .Where(l => (string)l["kind"]! == Kind)
            .ToList();
        Assert.Equal(250, entries.Count);
        Assert.All(entries, e => Assert.Equal(("todoist-api", 1), ((string)e["format"]!, (int)e["count"]!)));
    }

    [Fact]
    public void Transfer_plan_reports_nothing_for_a_completed_task_that_is_not_transferred()
    {
        var archive = OneBill(TimeZoneInfo.Utc, """ "status": "completed" """, Due);

        Assert.DoesNotContain(Plan(archive, includeCompleted: false).Losses, l => l.Kind == Kind);
    }

    [Fact]
    public void Transfer_plan_reports_a_completed_task_when_completed_tasks_are_transferred()
    {
        var archive = OneBill(TimeZoneInfo.Utc, """ "status": "completed" """, Due);

        var loss = Assert.Single(Plan(archive, includeCompleted: true).Losses, l => l.Kind == Kind);

        Assert.Equal("todoist-api", loss.Format);
    }

    [Fact]
    public void Catalog_explains_the_kind_for_the_transfer()
    {
        var meaning = LossCatalog.Meaning("due-time-not-midnight", "todoist-api");

        Assert.NotEqual(Kind, meaning);
        Assert.Contains("midnight", meaning);
    }
}
