using System.Text.Json.Nodes;
using TodoExit.Core.Archive;
using TodoExit.Core.Export;
using TodoExit.Core.Model;
using TodoExit.Core.Todoist;

namespace TodoExit.Core.Tests;

/// <summary>
/// To Do stores a due date as midnight in the zone the task was made in, written in UTC. Read in another zone, the due
/// time is not midnight and the date can be a day off, so each Todoist output reports such a task.
/// </summary>
public class DueTimeNotMidnightTests
{
    private const string Kind = "due-time-not-midnight";

    // Due 25 Nov 2026, made in Belgrade: midnight there is 23:00 UTC the day before.
    private const string DueJson = """
        { "id": "t-rent", "dueDateTime": { "dateTime": "2026-11-24T23:00:00.0000000", "timeZone": "UTC" } }
        """;

    private const string CompletedJson = """
        { "id": "t-rent", "status": "completed", "dueDateTime": { "dateTime": "2026-11-24T23:00:00.0000000", "timeZone": "UTC" } }
        """;

    private const string MessageInUtc =
        "Due time 2026-11-24 23:00 is not midnight in the chosen time zone, so the due date can be a day off in Todoist.";

    private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");

    private static TodoArchiveDocument Document(string taskJson) =>
        TestData.Document((TestData.List("Bills"), [TestData.Task("Pay rent", taskJson)]));

    private static TodoArchive Archive(string taskJson, TimeZoneInfo zone) => ArchiveParser.Parse(Document(taskJson), zone);

    private static List<Loss> CsvLosses(TodoArchive archive, bool includeCompleted = false)
    {
        var losses = new List<Loss>();
        TodoistCsvExporter.Export(archive, includeCompleted, losses);
        return losses.Where(l => l.Kind == Kind).ToList();
    }

    private static List<Loss> PlanLosses(TodoArchive archive, string timeZoneId)
    {
        var settings = new TodoistPlanSettings { TimeZoneId = timeZoneId, PlannedAt = TodoistTransferTests.Now };
        return TodoistPlanner.Build(archive, settings, account: null).Losses.Where(l => l.Kind == Kind).ToList();
    }

    private static ExportResult ExportAllFormats(TodoArchiveDocument document) =>
        ExportService.Export(document, ArchiveParser.Parse(document, TimeZoneInfo.Utc), new ExportOptions());

    private static string Text(ExportResult result, string path) => result.Files.Single(f => f.Path == path).GetText();

    private static List<JsonObject> ReportJsonEntries(ExportResult result) =>
        JsonNode.Parse(Text(result, "report.json"))!["losses"]!.AsArray()
            .Select(n => n!.AsObject())
            .Where(l => (string)l["kind"]! == Kind)
            .ToList();

    [Fact]
    public void Csv_reports_the_task_when_its_due_time_is_not_midnight_and_keeps_the_date()
    {
        var archive = Archive(DueJson, TimeZoneInfo.Utc);
        var losses = new List<Loss>();
        var csv = TodoistCsvExporter.Export(archive, includeCompleted: false, losses)[0].GetText();

        Assert.Contains("task,Pay rent,,4,1,,,2026-11-24,en,,,None\r\n", csv);
        var loss = Assert.Single(losses, l => l.Kind == Kind);
        Assert.Equal(
            ("todoist", "Bills", "Pay rent", 1, false, MessageInUtc),
            (loss.Format, loss.List, loss.Task, loss.Count, loss.Aggregated, loss.Message));
    }

    [Fact]
    public void Csv_reports_nothing_when_the_due_time_is_midnight_in_the_chosen_zone()
    {
        var archive = Archive(DueJson, TestData.Belgrade);
        var losses = new List<Loss>();
        var csv = TodoistCsvExporter.Export(archive, includeCompleted: false, losses)[0].GetText();

        Assert.DoesNotContain(losses, l => l.Kind == Kind);
        Assert.Contains("task,Pay rent,,4,1,,,2026-11-25,en,,,None\r\n", csv);
    }

    [Fact]
    public void Csv_reports_nothing_for_midnight_in_summer_time()
    {
        const string summerJson = """
            { "id": "t-rent", "dueDateTime": { "dateTime": "2027-06-29T22:00:00.0000000", "timeZone": "UTC" } }
            """;

        Assert.Empty(CsvLosses(Archive(summerJson, TestData.Belgrade)));
    }

    [Fact]
    public void Csv_reports_a_due_time_that_is_not_midnight_even_when_the_date_is_right()
    {
        var loss = Assert.Single(CsvLosses(Archive(DueJson, Tokyo)));

        Assert.Equal(
            "Due time 2026-11-25 08:00 is not midnight in the chosen time zone, so the due date can be a day off in Todoist.",
            loss.Message);
    }

    [Fact]
    public void Csv_reports_nothing_for_a_task_without_a_due_date()
    {
        Assert.Empty(CsvLosses(Archive("""{ "id": "t-rent" }""", TimeZoneInfo.Utc)));
    }

    [Fact]
    public void Csv_reports_a_recurring_task_once()
    {
        const string recurringJson = """
            { "id": "t-rent", "dueDateTime": { "dateTime": "2026-11-24T23:00:00.0000000", "timeZone": "UTC" },
              "recurrence": { "pattern": { "type": "weekly", "interval": 1, "daysOfWeek": ["monday", "thursday"] }, "range": { "type": "noEnd" } } }
            """;

        var loss = Assert.Single(CsvLosses(Archive(recurringJson, TimeZoneInfo.Utc)));

        Assert.Equal(("Pay rent", MessageInUtc), (loss.Task, loss.Message));
    }

    [Fact]
    public void Csv_reports_nothing_for_a_completed_task_that_is_not_written()
    {
        Assert.Empty(CsvLosses(Archive(CompletedJson, TimeZoneInfo.Utc), includeCompleted: false));
    }

    [Fact]
    public void Csv_reports_a_completed_task_when_completed_tasks_are_written()
    {
        var loss = Assert.Single(CsvLosses(Archive(CompletedJson, TimeZoneInfo.Utc), includeCompleted: true));

        Assert.Equal(("Pay rent", MessageInUtc), (loss.Task, loss.Message));
    }

    [Fact]
    public void Report_json_has_one_entry_for_the_task_under_todoist_only()
    {
        var entry = Assert.Single(ReportJsonEntries(ExportAllFormats(Document(DueJson))));

        Assert.Equal("todoist", (string)entry["format"]!);
        Assert.Equal("Bills", (string)entry["list"]!);
        Assert.Equal("Pay rent", (string)entry["task"]!);
        Assert.Equal(1, (int)entry["count"]!);
        Assert.Equal(MessageInUtc, (string)entry["message"]!);
    }

    [Fact]
    public void Report_md_counts_the_kind_and_lists_the_task()
    {
        var md = Text(ExportAllFormats(Document(DueJson)), "report.md");

        Assert.Contains(md.Split('\n'), line => line.StartsWith("| due-time-not-midnight | 1 | ", StringComparison.Ordinal));
        Assert.Contains($"- **Pay rent**: {MessageInUtc} (`due-time-not-midnight`)", md);
    }

    [Fact]
    public void Catalog_explains_the_kind()
    {
        var meaning = LossCatalog.Meaning(Kind);

        Assert.NotEqual(Kind, meaning);
        Assert.Contains("midnight", meaning);
    }

    [Fact]
    public void Every_task_gets_its_own_entry_and_report_md_stops_at_200()
    {
        var tasks = Enumerable.Range(0, 250)
            .Select(i => TestData.Task($"Bill {i}", DueJson.Replace("t-rent", $"t-{i}", StringComparison.Ordinal)))
            .ToArray();
        var result = ExportAllFormats(TestData.Document((TestData.List("Bills"), tasks)));

        var entries = ReportJsonEntries(result);
        Assert.Equal(250, entries.Count);
        Assert.All(entries, e => Assert.Equal(1, (int)e["count"]!));
        Assert.Contains("... and 50 more, see report.json.", Text(result, "report.md"));
    }

    [Fact]
    public void Transfer_plan_reports_the_task_when_its_due_time_is_not_midnight()
    {
        var loss = Assert.Single(PlanLosses(Archive(DueJson, TimeZoneInfo.Utc), "UTC"));

        Assert.Equal(
            ("todoist-api", "Bills", "Pay rent", 1, false, MessageInUtc),
            (loss.Format, loss.List, loss.Task, loss.Count, loss.Aggregated, loss.Message));
    }

    [Fact]
    public void Transfer_plan_reports_nothing_when_the_due_time_is_midnight_in_the_chosen_zone()
    {
        Assert.Empty(PlanLosses(Archive(DueJson, TestData.Belgrade), "Europe/Belgrade"));
    }

    [Theory]
    [InlineData(1, "1 due date can be a day off in Todoist: its due time is not midnight in the chosen time zone. Check this task in Todoist.")]
    [InlineData(2, "2 due dates can be a day off in Todoist: their due time is not midnight in the chosen time zone. Check these tasks in Todoist.")]
    public void Plan_text_says_how_many_due_dates_can_be_a_day_off(int count, string expected)
    {
        Assert.Equal(expected, TodoistPlanText.LossLine(Kind, count));
    }
}
