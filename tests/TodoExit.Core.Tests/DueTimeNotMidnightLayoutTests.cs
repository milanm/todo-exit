using System.Text.Json.Nodes;
using TodoExit.Core.Archive;
using TodoExit.Core.Export;
using TodoExit.Core.Model;

namespace TodoExit.Core.Tests;

/// <summary>
/// Holds the item blocks of the Todoist CSV section of report.md to their exact lines: one blank line around each list
/// heading, lists and tasks in archive order, the kinds of one task in the order they were reported.
/// </summary>
public class DueTimeNotMidnightLayoutTests
{
    // Due 25 Nov 2026, made in Belgrade: midnight there is 23:00 UTC the day before.
    private const string Due = """
        "dueDateTime": { "dateTime": "2026-11-24T23:00:00.0000000", "timeZone": "UTC" }
        """;

    private const string Reminder = """
        "isReminderOn": true, "reminderDateTime": { "dateTime": "2026-11-25T08:00:00.0000000", "timeZone": "UTC" }
        """;

    private const string Attachment = """
        "hasAttachments": true, "attachments": [ { "@odata.type": "#microsoft.graph.taskFileAttachment", "id": "a1", "name": "plan.png", "size": 10, "contentType": "image/png" } ]
        """;

    private static JsonObject Task(string title, string id, params string[] properties) =>
        TestData.Task(title, "{ " + string.Join(", ", [$"\"id\": \"{id}\"", .. properties]) + " }");

    // Neither the lists nor the tasks are in alphabetical order, and the first task has its kinds out of alphabetical
    // order too, so sorting by list, by task or by kind changes the lines.
    private static TodoArchiveDocument Document() =>
        TestData.Document(
            (TestData.List("Home"),
            [
                Task("Water plants", "t-water", Due, Reminder, Attachment),
                Task("Chore", "t-chore", Due),
            ]),
            (TestData.List("Bills"),
            [
                Task("Pay rent", "t-rent", Due, Reminder),
                Task("Electricity", "t-electricity", Due, Reminder),
            ]));

    private static string[] TodoistCsvItemLines(TimeZoneInfo zone)
    {
        var document = Document();
        var result = ExportService.Export(document, ArchiveParser.Parse(document, zone), new ExportOptions());
        var lines = result.Files.Single(f => f.Path == "report.md").GetText()
            .Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .ToArray();

        var heading = Array.IndexOf(lines, "### Todoist CSV");
        Assert.NotEqual(-1, heading);
        var nextSection = Array.FindIndex(lines, heading + 1, l => l.StartsWith("### ", StringComparison.Ordinal));
        Assert.NotEqual(-1, nextSection);
        var lastTableRow = Array.FindLastIndex(
            lines, nextSection - 1, nextSection - heading, l => l.StartsWith('|'));
        Assert.NotEqual(-1, lastTableRow);

        return lines[(lastTableRow + 1)..nextSection];
    }

    [Fact]
    public void Report_md_lists_items_in_archive_order_with_one_blank_line_around_each_list_heading()
    {
        string[] expected =
        [
            "",
            "#### Home",
            "",
            "- **Water plants**: Reminder at 2026-11-25 09:00 is not carried. Todoist reminders cannot be imported from CSV. (`reminder-not-carried`)",
            "- **Water plants**: Attachment content is not exported: plan.png (`attachment-not-carried`)",
            "",
            "#### Bills",
            "",
            "- **Pay rent**: Reminder at 2026-11-25 09:00 is not carried. Todoist reminders cannot be imported from CSV. (`reminder-not-carried`)",
            "- **Electricity**: Reminder at 2026-11-25 09:00 is not carried. Todoist reminders cannot be imported from CSV. (`reminder-not-carried`)",
            "",
        ];

        Assert.Equal(expected, TodoistCsvItemLines(TestData.Belgrade));
    }

    [Fact]
    public void Report_md_lists_the_due_time_items_in_archive_order_under_their_own_list_headings_after_the_other_kinds()
    {
        string[] expected =
        [
            "",
            "#### Home",
            "",
            "- **Water plants**: Reminder at 2026-11-25 08:00 is not carried. Todoist reminders cannot be imported from CSV. (`reminder-not-carried`)",
            "- **Water plants**: Attachment content is not exported: plan.png (`attachment-not-carried`)",
            "",
            "#### Bills",
            "",
            "- **Pay rent**: Reminder at 2026-11-25 08:00 is not carried. Todoist reminders cannot be imported from CSV. (`reminder-not-carried`)",
            "- **Electricity**: Reminder at 2026-11-25 08:00 is not carried. Todoist reminders cannot be imported from CSV. (`reminder-not-carried`)",
            "",
            "#### Home",
            "",
            "- **Water plants**: Due time 2026-11-24 23:00 is not midnight in the chosen time zone, so the due date can be a day off in Todoist. (`due-time-not-midnight`)",
            "- **Chore**: Due time 2026-11-24 23:00 is not midnight in the chosen time zone, so the due date can be a day off in Todoist. (`due-time-not-midnight`)",
            "",
            "#### Bills",
            "",
            "- **Pay rent**: Due time 2026-11-24 23:00 is not midnight in the chosen time zone, so the due date can be a day off in Todoist. (`due-time-not-midnight`)",
            "- **Electricity**: Due time 2026-11-24 23:00 is not midnight in the chosen time zone, so the due date can be a day off in Todoist. (`due-time-not-midnight`)",
            "",
        ];

        Assert.Equal(expected, TodoistCsvItemLines(TimeZoneInfo.Utc));
    }
}
