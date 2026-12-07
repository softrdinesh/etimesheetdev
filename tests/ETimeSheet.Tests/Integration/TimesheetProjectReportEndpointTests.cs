using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using ETimeSheet.Application.Models;
using ETimeSheet.Application.Models.Entities;
using ETimeSheet.Shared.Utilities;
using ETimeSheet.Tests.Fixtures;
using ETimeSheet.Tests.Helpers;
using ETimeSheet.Tests.TestData;
using UglyToad.PdfPig;

namespace ETimeSheet.Tests.Integration;

/// <summary>
/// The three report PDFs - timesheet-download-logged-time-report,
/// timesheet-download-overtime-report and timesheet-download-budget-report -
/// end to end: real SQL Server, real EF queries, real headless Chromium.
/// <para>
/// Every test seeds one known week (Mon 02 Nov – Sun 08 Nov 2026) and then
/// reads the printed PDF's text back with PdfPig. Chrome lays text out freely -
/// a name may be split over two lines, a space dropped - so both sides are
/// compared with all whitespace removed (<see cref="Squash"/>).
/// </para>
/// <para>
/// The week, worked out by hand:
/// <list type="bullet">
/// <item>Wed 04 Nov is an organisation holiday; Sat/Sun are the weekend.</item>
/// <item>Asha (8h/day, Mon–Fri) logs 10h on Mon, Tue, Thu, Fri on Atlas: 40h
/// against 32h expected = +8h. A deleted 5h entry and a 3h entry on 30 Oct
/// are not in the week.</item>
/// <item>Ben (8h/day) is on approved leave Thu 05 Nov and logs 8h Mon, Tue,
/// Fri plus 4h on Saturday on Helios: 28h against 24h = +4h.</item>
/// <item>Dev (8h/day) logs 8h Mon, Tue, Thu, Fri on Atlas: exactly 32h, so
/// not overtime.</item>
/// <item>Cara has no timesheet setup and logs 6h on Monday.</item>
/// </list>
/// </para>
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationTestCollection.Name)]
public class TimesheetProjectReportEndpointTests : IntegrationTestBase
{
    private const string LoggedTimeUrl = "/api/v1/TimesheetProject/timesheet-download-logged-time-report";
    private const string OvertimeUrl = "/api/v1/TimesheetProject/timesheet-download-overtime-report";
    private const string BudgetUrl = "/api/v1/TimesheetProject/timesheet-download-budget-report";

    private const int OrganizationId = 1042;
    private const int OtherOrganizationId = 2042;
    private const string OrganizationName = "Northwind Test Org";

    private const int AshaId = 501;
    private const int BenId = 502;
    private const int CaraId = 503;
    private const int DevId = 504;
    private const int ApproverId = 590;
    private const int OtherOrganizationUserId = 601;

    private const int ClientId = 1;
    private const int AtlasProjectId = 11;      // weekly, with a budget line
    private const int HeliosProjectId = 12;     // monthly, budget from TotalBudget
    private const int OtherOrganizationProjectId = 13;
    private const int StatusId = 31;
    private const int CategoryId = 21;

    private const int ApprovedSheetId = 7001;
    private const int RejectedSheetId = 7003;
    private const int SubmittedSheetId = 7004;

    private static readonly DateTime WeekStart = new(2026, 11, 2);
    private static readonly DateTime WeekEnd = new(2026, 11, 8);
    private static readonly DateTime Holiday = new(2026, 11, 4);
    private static readonly DateTime BenLeave = new(2026, 11, 5);

    public TimesheetProjectReportEndpointTests(SqlServerFixture fixture)
        : base(fixture)
    {
    }

    // The endpoints are [AllowAnonymous] while authentication is off.
    private HttpClient Client() => Factory.CreateClient();

    private static TimesheetReportRequest Week(int? projectId = null, int? userId = null, int? submissionType = null) => new()
    {
        OrgId = OrganizationId,
        FromDate = WeekStart,
        ToDate = WeekEnd,
        ProjectId = projectId,
        UserId = userId,
        SubmissionType = submissionType,
    };

    private Task<HttpResponseMessage> PostAsync(string url, TimesheetReportRequest request) =>
        Client().PostAsJsonAsync(url, request);

    /// <summary>Posts, expects a PDF, and returns its text with all whitespace removed.</summary>
    private async Task<string> PdfTextAsync(string url, TimesheetReportRequest request)
    {
        var response = await PostAsync(url, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);

        var bytes = await response.Content.ReadAsByteArrayAsync();

        using var document = PdfDocument.Open(bytes);

        return Squash(string.Concat(document.GetPages().Select(page => page.Text)));
    }

    private static string Squash(string text) => Regex.Replace(text, @"\s+", string.Empty);

    private static void AssertPrinted(string pdfText, params string[] expected)
    {
        foreach (var value in expected)
        {
            Assert.True(pdfText.Contains(Squash(value), StringComparison.Ordinal), $"Expected the PDF to print \"{value}\".");
        }
    }

    private static void AssertNotPrinted(string pdfText, params string[] unexpected)
    {
        foreach (var value in unexpected)
        {
            Assert.False(pdfText.Contains(Squash(value), StringComparison.Ordinal), $"Expected the PDF not to print \"{value}\".");
        }
    }

    // ============================================================ arrange

    private async Task SeedWeekAsync()
    {
        await Factory.SeedRowsAsync(
            new Organization { OrganizationId = OrganizationId, OrganizationName = OrganizationName },
            new Organization { OrganizationId = OtherOrganizationId, OrganizationName = "Someone Else Ltd" });

        await Factory.SeedEmployeesAsync(
            Person(AshaId, "Asha Rao"),
            Person(BenId, "Ben Cole"),
            Person(CaraId, "Cara Diaz"),
            Person(DevId, "Dev Patel"),
            Person(ApproverId, "Riya Approver"),
            Person(OtherOrganizationUserId, "Outside User", OtherOrganizationId));

        var client = MasterAdminTestData.Client(
            ClientId, "CL0001", "Atlas Retail Group",
            countryId: MasterAdminTestData.UnitedStatesCountryId,
            currencyId: MasterAdminTestData.UnitedStatesCurrencyId);
        client.OrganizationId = OrganizationId;
        await Factory.SeedClientsAsync(client);

        await Factory.SeedRowsAsync(new TimesheetProjectStatus { StatusId = StatusId, Status = "In progress", OrganizationId = OrganizationId });

        await Factory.SeedRowsAsync(
            Project(AtlasProjectId, "PR0011", "Atlas HR Portal", Constants.TimesheetProject.SubmissionFrequency.Weekly,
                new DateTime(2026, 10, 1), new DateTime(2026, 12, 31), totalBudget: null),
            Project(HeliosProjectId, "PR0012", "Helios Mobile App", Constants.TimesheetProject.SubmissionFrequency.Monthly,
                new DateTime(2026, 9, 1), new DateTime(2027, 8, 31), totalBudget: 9000),
            Project(OtherOrganizationProjectId, "PR0013", "Elsewhere Project", Constants.TimesheetProject.SubmissionFrequency.Weekly,
                new DateTime(2026, 1, 1), new DateTime(2027, 1, 1), totalBudget: 100, organizationId: OtherOrganizationId));

        await Factory.SeedRowsAsync(new TimesheetProjectCategory { CategoryId = CategoryId, CategoryName = "Development", OrganizationId = OrganizationId });

        // Atlas: 100h × $50 = $5,000. Helios has no lines and falls back to TotalBudget.
        await Factory.SeedRowsAsync(new TimesheetProjectBudget
        {
            BudgetId = 1, ProjectId = AtlasProjectId, ProjectCode = "PR0011", ProjectCategoryId = CategoryId,
            AllocatedHours = 100, HourlyRate = 50, AllocatedAmount = 5000,
        });

        // Cara logs on Atlas without an assignment: no cost rate.
        await Factory.SeedRowsAsync(
            Member(1, AshaId, AtlasProjectId, costRate: 20, billRate: 40),
            Member(2, DevId, AtlasProjectId, costRate: 10, billRate: null),
            Member(3, BenId, HeliosProjectId, costRate: 30, billRate: 60));

        var logId = 9000;
        TimesheetProjectTimeLog Log(int userId, int projectId, string code, DateTime day, int hours, string description, int isDelete = 0) =>
            new()
            {
                TimesheetProjectTimeLogId = ++logId, UserId = userId, ProjectId = projectId, OrganizationId = OrganizationId,
                SheetSubmissionCode = code, LogDate = day, HoursLogged = hours, Description = description,
                IsDelete = isDelete, CreateDate = Factory.Clock.UtcNow, CreatedBy = userId, IsRemoteLog = false,
            };

        var monday = WeekStart;
        var tuesday = WeekStart.AddDays(1);
        var thursday = WeekStart.AddDays(3);
        var friday = WeekStart.AddDays(4);
        var saturday = WeekStart.AddDays(5);

        await Factory.SeedRowsAsync(
            Log(AshaId, AtlasProjectId, "PSHT0001", monday, 10, "Asha built the login page"),
            Log(AshaId, AtlasProjectId, "PSHT0001", tuesday, 10, "Asha built the login page"),
            Log(AshaId, AtlasProjectId, "PSHT0001", thursday, 10, "Asha built the login page"),
            Log(AshaId, AtlasProjectId, "PSHT0001", friday, 10, "Asha built the login page"),
            Log(AshaId, AtlasProjectId, "PSHT0001", monday, 5, "DELETED ENTRY", isDelete: 1),
            Log(AshaId, AtlasProjectId, "PSHT0000", new DateTime(2026, 10, 30), 3, "OUT OF RANGE ENTRY"),
            Log(BenId, HeliosProjectId, "PSHT0002", monday, 8, "Ben wrote the API"),
            Log(BenId, HeliosProjectId, "PSHT0002", tuesday, 8, "Ben wrote the API"),
            Log(BenId, HeliosProjectId, "PSHT0002", friday, 8, "Ben wrote the API"),
            Log(BenId, HeliosProjectId, "PSHT0002", saturday, 4, "Ben fixed a release"),
            Log(DevId, AtlasProjectId, "PSHT0003", monday, 8, "Dev tested the flow"),
            Log(DevId, AtlasProjectId, "PSHT0003", tuesday, 8, "Dev tested the flow"),
            Log(DevId, AtlasProjectId, "PSHT0003", thursday, 8, "Dev tested the flow"),
            Log(DevId, AtlasProjectId, "PSHT0003", friday, 8, "Dev tested the flow"),
            Log(CaraId, AtlasProjectId, "PSHT0004", monday, 6, "Cara reviewed designs"));

        // Ben's monthly sheet (PSHT0002) has no submission row: "Not submitted".
        await Factory.SeedRowsAsync(
            Submission(ApprovedSheetId, "PSHT0001", AshaId, Constants.TimesheetProjectSubmission.Status.Approved, approvedBy: ApproverId),
            Submission(RejectedSheetId, "PSHT0003", DevId, Constants.TimesheetProjectSubmission.Status.Rejected, rejectedBy: ApproverId,
                reason: "Split the Monday entry"),
            Submission(SubmittedSheetId, "PSHT0004", CaraId, Constants.TimesheetProjectSubmission.Status.Submitted));

        // Cara deliberately has no setup.
        await Factory.SeedSetupsAsync(Setup(AshaId), Setup(BenId), Setup(DevId));

        await Factory.SeedRowsAsync(new TimesheetHolidaySetup
        {
            TimesheetHolidaySetupId = 1, HolidayDate = Holiday, Description = "Founders Day",
            OrganizationId = OrganizationId, IsDelete = false,
        });

        await Factory.SeedRowsAsync(new TimesheetWeekendSetup
        {
            TimeSheetWeekendSetupId = 1, OrganizationId = OrganizationId,
            IsSaturdayWeekend = true, IsSundayWeekend = true, IsDelete = false,
        });

        // 2 = Approved in the TimesheetLeaveStatus_Lookup rows the schema seeds.
        await Factory.SeedRowsAsync(new TimesheetLeaveUserApply
        {
            TimesheetLeaveUserApplyId = 1, LeaveId = 1, UserId = BenId, OrganizationId = OrganizationId,
            StartDate = BenLeave, EndDate = BenLeave, NoOfDays = 1, LeaveStatus = 2,
        });
    }

    private static EmployeeListTestData.SignupRow Person(int userId, string name, int organizationId = OrganizationId) =>
        new(userId, name, $"user{userId}@etimesheet.test", EmployeeListTestData.SignupEmployeeRoleId, organizationId);

    private static TimesheetProject Project(
        int projectId, string code, string name, int frequency, DateTime start, DateTime end, decimal? totalBudget,
        int organizationId = OrganizationId) => new()
    {
        ProjectId = projectId, Code = code, ProjectName = name, ClientId = ClientId, OrganizationId = organizationId,
        StartDate = start, EndDate = end, SubmissionFrequency = frequency, TotalBudget = totalBudget,
        Status = StatusId, CurrencyCode = MasterAdminTestData.UnitedStatesCurrencyId,
    };

    private static TimesheetUserProjectSetup Member(int id, int userId, int projectId, decimal costRate, decimal? billRate) => new()
    {
        TimesheetUserProjectSetupId = id, UserId = userId, ProjectId = projectId,
        CostRate = costRate, BillRate = billRate, MaxLogHoursPerDay = 8, IsDelete = 0,
    };

    private static TimesheetProjectSubmission Submission(
        int id, string code, int userId, int statusId, int? approvedBy = null, int? rejectedBy = null, string? reason = null) => new()
    {
        TimesheetProjectSubmissionId = id, SheetSubmissionCode = code, UserId = userId, ProjectId = AtlasProjectId,
        OrganizationId = OrganizationId, StatusId = statusId, PeriodStartDate = WeekStart, PeriodEndDate = WeekEnd,
        SubmittedBy = userId, SubmittedDate = WeekEnd,
        ApprovedBy = approvedBy, ApprovedDate = approvedBy is null ? null : new DateTime(2026, 11, 9),
        RejectedBy = rejectedBy, RejectedDate = rejectedBy is null ? null : new DateTime(2026, 11, 10),
        RejectionReason = reason, IsDelete = 0, IsAutoApprove = 0,
    };

    private static TimesheetMasterSetup Setup(int userId) => new()
    {
        UserId = userId, OrganizationId = OrganizationId, MaxTimeInHrs = TimeSpan.FromHours(8),
        StartDay = Constants.DayMaster.DayId.Monday, EndDay = Constants.DayMaster.DayId.Friday,
        ContractType = Constants.TimesheetMasterSetup.ContractType.FullTime, IsDelete = false,
    };

    // ========================================================= validation

    [Theory]
    [InlineData(LoggedTimeUrl)]
    [InlineData(OvertimeUrl)]
    [InlineData(BudgetUrl)]
    public async Task MissingOrganizationAndDatesAre400(string url)
    {
        var response = await PostAsync(url, new TimesheetReportRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var envelope = await response.ReadEnvelopeAsync<object>();

        Assert.False(envelope.Success);
        Assert.Contains(envelope.Errors, error => error.Contains("OrgId", StringComparison.Ordinal));
        Assert.Contains(envelope.Errors, error => error.Contains("FromDate", StringComparison.Ordinal));
        Assert.Contains(envelope.Errors, error => error.Contains("ToDate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ADateRangeThatRunsBackwardsIs400()
    {
        var request = Week();
        request.FromDate = WeekEnd;
        request.ToDate = WeekStart;

        var response = await PostAsync(LoggedTimeUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            (await response.ReadEnvelopeAsync<object>()).Errors,
            error => error.Contains("ToDate must not be earlier than FromDate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARangeLongerThanAYearIs400()
    {
        var request = Week();
        request.ToDate = WeekStart.AddDays(366);

        var response = await PostAsync(OvertimeUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(2)] // every 15 days: a stored frequency, but not one the reports filter by
    [InlineData(9)]
    public async Task ASubmissionTypeOtherThanWeeklyOrMonthlyIs400(int submissionType)
    {
        var response = await PostAsync(BudgetUrl, Week(submissionType: submissionType));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            (await response.ReadEnvelopeAsync<object>()).Errors,
            error => error.Contains("SubmissionType", StringComparison.Ordinal));
    }

    // ======================================================== not found

    [Theory]
    [InlineData(LoggedTimeUrl)]
    [InlineData(OvertimeUrl)]
    [InlineData(BudgetUrl)]
    public async Task AnUnknownOrganizationIs404(string url)
    {
        await SeedWeekAsync();

        var request = Week();
        request.OrgId = 99999;

        var response = await PostAsync(url, request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False((await response.ReadEnvelopeAsync<object>()).Success);
    }

    [Fact]
    public async Task AProjectOfAnotherOrganizationIs404()
    {
        await SeedWeekAsync();

        var response = await PostAsync(LoggedTimeUrl, Week(projectId: OtherOrganizationProjectId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AUserOfAnotherOrganizationIs404()
    {
        await SeedWeekAsync();

        var response = await PostAsync(OvertimeUrl, Week(userId: OtherOrganizationUserId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ====================================================== the download

    [Theory]
    [InlineData(LoggedTimeUrl, "logged-time-report_20261102-20261108.pdf")]
    [InlineData(OvertimeUrl, "overtime-report_20261102-20261108.pdf")]
    [InlineData(BudgetUrl, "budget-report_20261102-20261108.pdf")]
    public async Task EachReportIsADownloadablePdf(string url, string fileName)
    {
        await SeedWeekAsync();

        var response = await PostAsync(url, Week());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);

        var disposition = response.Content.Headers.ContentDisposition;
        Assert.NotNull(disposition);
        Assert.Equal("attachment", disposition!.DispositionType);
        Assert.Equal(fileName, (disposition.FileNameStar ?? disposition.FileName)?.Trim('"'));

        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    // ================================================ logged time report

    [Fact]
    public async Task LoggedTimeReportPrintsEveryEmployeeSheetAndEntry()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(LoggedTimeUrl, Week());

        AssertPrinted(text,
            OrganizationName,
            "Asha Rao", "Ben Cole", "Cara Diaz", "Dev Patel",
            "Atlas HR Portal", "Helios Mobile App",
            "PSHT0001", "PSHT0002", "PSHT0003", "PSHT0004",
            "Asha built the login page", "Ben fixed a release",
            // 40 + 28 + 32 + 6
            "106h");
    }

    [Fact]
    public async Task LoggedTimeReportPrintsEachSheetsIdStatusAndReviewer()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(LoggedTimeUrl, Week());

        AssertPrinted(text,
            $"Sheet ID #{ApprovedSheetId}", "Approved by Riya Approver · 09 Nov 2026",
            $"Sheet ID #{RejectedSheetId}", "Rejected by Riya Approver · 10 Nov 2026", "Split the Monday entry",
            $"Sheet ID #{SubmittedSheetId}", "awaiting approval",
            // Ben's monthly sheet has no submission row: its period comes from
            // the project's frequency, and it has no Sheet ID yet.
            "Not yet submitted", "01 Nov 2026 – 30 Nov 2026");
    }

    [Fact]
    public async Task LoggedTimeReportLeavesOutDeletedEntriesAndDaysOutsideTheRange()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(LoggedTimeUrl, Week());

        AssertNotPrinted(text, "DELETED ENTRY", "OUT OF RANGE ENTRY", "PSHT0000");
    }

    [Fact]
    public async Task LoggedTimeReportCanBeNarrowedToOneUser()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(LoggedTimeUrl, Week(userId: AshaId));

        AssertPrinted(text, "Asha Rao", "Employee: Asha Rao", "40h");
        AssertNotPrinted(text, "Ben Cole", "Dev Patel", "Cara Diaz", "Helios Mobile App");
    }

    [Fact]
    public async Task LoggedTimeReportCanBeNarrowedToMonthlyProjects()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(LoggedTimeUrl, Week(submissionType: Constants.TimesheetProject.SubmissionFrequency.Monthly));

        AssertPrinted(text, "Helios Mobile App", "Ben Cole", "Submission: Monthly");
        AssertNotPrinted(text, "Atlas HR Portal", "Asha Rao", "Dev Patel");
    }

    [Fact]
    public async Task LoggedTimeReportCanBeNarrowedToOneProject()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(LoggedTimeUrl, Week(projectId: AtlasProjectId));

        AssertPrinted(text, "Project: Atlas HR Portal", "Asha Rao", "Dev Patel", "Cara Diaz");
        AssertNotPrinted(text, "Ben Cole", "Helios Mobile App");
    }

    // ============================================================ no data

    private async Task AssertNotFoundAsync(string url, TimesheetReportRequest request, string message)
    {
        var response = await PostAsync(url, request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var envelope = await response.ReadEnvelopeAsync<object>();

        Assert.False(envelope.Success);
        Assert.Equal(message, envelope.Message);
    }

    private static TimesheetReportRequest EmptyWeek()
    {
        var request = Week();
        request.FromDate = new DateTime(2026, 1, 5);
        request.ToDate = new DateTime(2026, 1, 11);
        return request;
    }

    [Theory]
    [InlineData(LoggedTimeUrl)]
    [InlineData(OvertimeUrl)]
    public async Task AWeekWithNothingLoggedIs404(string url)
    {
        await SeedWeekAsync();

        await AssertNotFoundAsync(url, EmptyWeek(),
            "No time was logged between 05 Jan 2026 and 11 Jan 2026 for the selected filters.");
    }

    [Fact]
    public async Task OvertimeReportIs404WhenNobodyWorkedOverTheirHours()
    {
        await SeedWeekAsync();

        // Dev logged exactly his expected 32h.
        await AssertNotFoundAsync(OvertimeUrl, Week(userId: DevId),
            "No employee logged more than their expected hours between 02 Nov 2026 and 08 Nov 2026 for the selected filters.");
    }

    [Fact]
    public async Task OvertimeReportIs404WhenNobodyHasATimesheetSetup()
    {
        await SeedWeekAsync();

        // Cara logged time but has no setup, so no expected hours.
        await AssertNotFoundAsync(OvertimeUrl, Week(userId: CaraId),
            "None of the employees who logged time between 02 Nov 2026 and 08 Nov 2026 has a timesheet setup " +
            "(daily hours and working week), so their expected hours cannot be worked out.");
    }

    [Fact]
    public async Task BudgetReportIs404WhenNoProjectMatchesTheFilters()
    {
        await SeedWeekAsync();

        // Atlas is weekly, so asking for it among monthly projects matches nothing.
        await AssertNotFoundAsync(BudgetUrl,
            Week(projectId: AtlasProjectId, submissionType: Constants.TimesheetProject.SubmissionFrequency.Monthly),
            "No project matches the selected filters.");
    }

    [Fact]
    public async Task BudgetReportIs404WhenTheProjectsHaveNoBudgetAndNoTime()
    {
        await SeedWeekAsync();
        await Factory.SeedRowsAsync(
            Project(14, "PR0014", "Idle Project", Constants.TimesheetProject.SubmissionFrequency.Weekly,
                new DateTime(2026, 10, 1), new DateTime(2026, 12, 31), totalBudget: null));

        await AssertNotFoundAsync(BudgetUrl, Week(projectId: 14),
            "No budget or logged time was found for the selected projects up to 08 Nov 2026.");
    }

    // =================================================== overtime report

    [Fact]
    public async Task OvertimeReportRanksEmployeesOverTheirExpectedHours()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(OvertimeUrl, Week());

        // Ranking rows: name, contract, daily, work days, expected, logged, extra, % over.
        // Asha: the holiday is not expected, so 4 days × 8h = 32h against 40h.
        AssertPrinted(text, "Asha Rao Full time 8h 4 32h 40h +8h +25%");

        // Ben: holiday and approved leave not expected, so 3 × 8h = 24h; the
        // Saturday's 4h count in full as extra.
        AssertPrinted(text, "Ben Cole Full time 8h 3 24h 28h +4h +17%");

        // Highest first.
        Assert.True(text.IndexOf("AshaRao", StringComparison.Ordinal) < text.IndexOf("BenCole", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OvertimeReportLeavesOutEmployeesAtTheirHoursAndThoseWithoutASetup()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(OvertimeUrl, Week());

        // Dev logged exactly his expected 32h; Cara has no setup, so no expected hours.
        AssertNotPrinted(text, "Dev Patel", "Cara Diaz");
        AssertPrinted(text,
            "1 employee logged within their expected hours",
            "1 employee has no timesheet setup");
    }

    [Fact]
    public async Task OvertimeReportShowsHolidaysAndLeaveInTheCalendar()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(OvertimeUrl, Week(userId: BenId));

        AssertPrinted(text, "Ben Cole", "Holiday", "Leave", "Weekend", "04 Nov");
        AssertNotPrinted(text, "Asha Rao");
    }

    // ===================================================== budget report

    [Fact]
    public async Task BudgetReportShowsEachProjectsBudgetUsedAndRemaining()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(BudgetUrl, Week());

        // Atlas: budget from its one line, 100h × $50. Used to date counts every
        // log up to the last day, the 30 Oct one included:
        // Asha 43h × $20 + Dev 32h × $10 + Cara 6h × no rate = $1,180.
        AssertPrinted(text, "Atlas HR Portal", "$5,000", "$1,180", "$3,820");

        // Helios: no lines, so its TotalBudget; Ben 28h × $30.
        AssertPrinted(text, "Helios Mobile App", "$9,000", "$840", "$8,160");

        // Portfolio totals.
        AssertPrinted(text, "$14,000", "$2,020", "$11,980");

        AssertNotPrinted(text, "Elsewhere Project");
    }

    [Fact]
    public async Task BudgetReportShowsEachEmployeesExpectedAndUsedCost()
    {
        await SeedWeekAsync();

        var text = await PdfTextAsync(BudgetUrl, Week(projectId: AtlasProjectId));

        // Asha on Atlas: max 8h × 4 working days (weekend and holiday excluded)
        // = 32h planned at $20 = $640 expected; 40h logged = $800 used.
        AssertPrinted(text, "Asha Rao", "$20/h", "32h", "$640", "40h", "$800", "−$160");

        // Cara logged on Atlas without an assignment.
        AssertPrinted(text, "Cara Diaz", "not set");

        AssertNotPrinted(text, "Helios Mobile App");
    }
}
