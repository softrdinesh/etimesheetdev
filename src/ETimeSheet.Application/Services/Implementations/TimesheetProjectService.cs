using System.Globalization;
using System.Net;
using System.Net.Mail;
using ETimeSheet.Application.Common;
using ETimeSheet.Application.Common.Mapping;
using ETimeSheet.Application.Interfaces.Repositories;
using ETimeSheet.Application.Interfaces.Services;
using ETimeSheet.Application.Models;
using ETimeSheet.Application.Models.Entities;
using ETimeSheet.Application.Services.Interfaces;
using ETimeSheet.Shared.Configuration;
using ETimeSheet.Shared.Constants;
using ETimeSheet.Shared.Exceptions;
using ETimeSheet.Shared.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETimeSheet.Application.Services.Implementations;

/// <summary>
/// Business logic for the TimesheetProject module.
/// <para>
/// It owns the validation of every payload, the add-or-update decision, and
/// what a remove means. It reaches the database only through
/// <see cref="ITimesheetProjectRepository"/>, and never sees <c>Context</c>.
/// </para>
/// <para>
/// <b>No authorisation check</b>, as in <c>AdminService</c>: authentication
/// is switched off for this project for now.
/// </para>
/// </summary>
public class TimesheetProjectService : ITimesheetProjectService
{
    /// <summary><c>dbo.TimesheetProject.Projectname</c> is <c>nvarchar(100)</c>.</summary>
    private const int ProjectNameMaximumLength = 100;

    /// <summary><c>dbo.TimesheetProjectStatus.Status</c> is <c>nvarchar(20)</c>.</summary>
    private const int StatusNameMaximumLength = 20;

    // dbo.Timesheet_Leavetype_Setup: LeaveType nvarchar(50), NoofLeaveAllocated decimal(4,2).
    private const int LeaveTypeMaximumLength = 50;

    private const decimal NoOfLeaveAllocatedMaximum = 99.99m;

    // dbo.TimesheetLeaveStatus_Lookup.Text of the leave statuses the rules turn
    // on. The lookup owns the ids; the API names a status only to find its
    // Value, and never hard-codes it.
    private const string LeaveStatusApprovedText = "Approved";

    private const string LeaveStatusRejectedText = "Rejected";

    private const string LeaveStatusSubmittedText = "Submitted";

    /// <summary><c>dbo.TimesheetProjectStatus.Colorcode</c> is <c>nvarchar(25)</c>.</summary>
    private const int ColorCodeMaximumLength = 25;

    /// <summary><c>dbo.TimesheetHolidaysetup.Description</c> is <c>nvarchar(100)</c>.</summary>
    private const int HolidayDescriptionMaximumLength = 100;

    /// <summary><c>spc_Signup_timesheet_user</c>'s <c>@Fullname</c> is <c>nvarchar(50)</c>; a longer name would be cut short silently.</summary>
    private const int FullNameMaximumLength = 50;

    /// <summary><c>dbo.Signup.Email</c> is <c>nvarchar(50)</c>.</summary>
    private const int EmailMaximumLength = 50;

    /// <summary>
    /// <c>dbo.Timesheet_Users_Project_setup.ProjectlocLatitude</c> and
    /// <c>ProjectlocLongtitude</c> - and the procedure's <c>@Projectloclatitude</c>
    /// and <c>@Projectloclongtitude</c> - are <c>nvarchar(25)</c>.
    /// </summary>
    private const int CoordinateMaximumLength = 25;

    /// <summary>The largest value a <c>decimal(18,2)</c> column holds.</summary>
    private const decimal RateMaximum = 9999999999999999.99m;

    /// <summary>
    /// The most <c>Max_log_hour_day</c> may be: a day holds no more hours than
    /// this, so a larger cap could never bind.
    /// </summary>
    private const int MaxLogHoursPerDayMaximum = 24;

    /// <summary>
    /// <c>dbo.Timesheet_Users_Project_setup.IsTimeLogDisabled</c> when the
    /// assignment works normally. The column's default, and what null is read
    /// as.
    /// </summary>
    private const int TimeLogEnabled = 0;

    /// <summary>
    /// <c>IsTimeLogDisabled</c> when an administrator has turned the
    /// assignment's time logging off: no entry may be added, changed or
    /// removed on it, and its sheets may not be submitted.
    /// </summary>
    private const int TimeLogDisabled = 1;

    // dbo.TimesheetUserSelfieAttendance: the selfie paths and the coordinates
    // are all nvarchar(500).
    private const int SelfieAttendanceTextMaximumLength = 500;

    // dbo.TimesheetProjectTimeLog.IsLoggedFromMobile: 1 = logged from the app.
    private const int LoggedFromMobile = 1;

    private const string SelfieCheckIn = "CheckIn";

    private const string SelfieCheckOut = "CheckOut";

    /// <summary>The welcome email for a new account, in <c>Infrastructure/Assets/EmailTemplates/</c>.</summary>
    private const string WelcomeEmailTemplateName = "WelcomeUserTemplate.html";

    /// <summary>The email to a project's approver when a sheet is submitted, in <c>Infrastructure/Assets/EmailTemplates/</c>.</summary>
    private const string ProjectSheetSubmittedEmailTemplateName = "ProjectSheetSubmittedTemplate.html";

    private const string ProjectSheetSubmittedEmailSubject = "Timesheet Submitted for Approval";

    /// <summary>The email to an organisation's leave approvers when leave is applied for, in <c>Infrastructure/Assets/EmailTemplates/</c>.</summary>
    private const string LeaveAppliedEmailTemplateName = "LeaveAppliedTemplate.html";

    private const string LeaveAppliedEmailSubject = "Leave Applied for Approval";

    private readonly ITimesheetProjectRepository _timesheetProjectRepository;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IEmailSender _emailSender;
    private readonly IEmailTemplateStore _emailTemplateStore;
    private readonly IDocumentUploader _documentUploader;
    private readonly WelcomeEmailSettings _welcomeEmailSettings;
    private readonly DefaultPasswordSettings _defaultPasswordSettings;
    private readonly ILogger<TimesheetProjectService> _logger;

    /// <summary>Prints the report PDFs.</summary>
    private readonly IPdfRenderer _pdfRenderer;

    public TimesheetProjectService(
        ITimesheetProjectRepository timesheetProjectRepository,
        IDateTimeProvider dateTimeProvider,
        IEmailSender emailSender,
        IEmailTemplateStore emailTemplateStore,
        IDocumentUploader documentUploader,
        IOptions<WelcomeEmailSettings> welcomeEmailSettings,
        IOptions<DefaultPasswordSettings> defaultPasswordSettings,
        IPdfRenderer pdfRenderer,
        ILogger<TimesheetProjectService> logger)
    {
        _pdfRenderer = pdfRenderer;
        _timesheetProjectRepository = timesheetProjectRepository;
        _dateTimeProvider = dateTimeProvider;
        _emailSender = emailSender;
        _emailTemplateStore = emailTemplateStore;
        _documentUploader = documentUploader;
        _welcomeEmailSettings = welcomeEmailSettings.Value;
        _defaultPasswordSettings = defaultPasswordSettings.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<TimesheetProjectResponse>> GetListByOrganizationIdAsync(
        int organizationId,
        CancellationToken cancellationToken = default)
    {
        // Checked here rather than by a route constraint: a 0 is told what is
        // wrong with it instead of missing the route.
        if (organizationId <= 0)
        {
            throw new ValidationException(
                "orgID",
                "orgID is required and must be greater than 0.");
        }

        var projects = await _timesheetProjectRepository.GetListByOrganizationIdAsync(
            organizationId,
            cancellationToken);

        return projects.Select(project => project.ToResponse()).ToList();
    }

    public async Task<TimesheetProjectResponse> SaveAsync(
        TimesheetProjectSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in
        // one 400, keyed on the field names it sent.
        var projectName = string.IsNullOrWhiteSpace(request.ProjectName) ? null : request.ProjectName.Trim();
        var failures = new Dictionary<string, string[]>();

        if (request.ProjectId < 0)
        {
            failures[nameof(TimesheetProjectSaveRequest.ProjectId)] = new[]
            {
                "ProjectId must be 0 (or left out) to add a project, or the id of the project to update."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetProjectSaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (projectName?.Length > ProjectNameMaximumLength)
        {
            failures[nameof(TimesheetProjectSaveRequest.ProjectName)] = new[]
            {
                $"ProjectName must be {ProjectNameMaximumLength} characters or fewer."
            };
        }

        if (request.TotalBudget < 0)
        {
            failures[nameof(TimesheetProjectSaveRequest.TotalBudget)] = new[]
            {
                "TotalBudget must not be negative."
            };
        }

        if (request.TotalHours < 0)
        {
            failures[nameof(TimesheetProjectSaveRequest.TotalHours)] = new[]
            {
                "TotalHours must not be negative."
            };
        }

        if (request.StartDate is not null && request.EndDate is not null && request.EndDate < request.StartDate)
        {
            failures[nameof(TimesheetProjectSaveRequest.EndDate)] = new[]
            {
                "EndDate must not be before StartDate."
            };
        }

        if (request.Status <= 0)
        {
            failures[nameof(TimesheetProjectSaveRequest.Status)] = new[]
            {
                "Status must be greater than 0 when sent."
            };
        }

        // Checked here rather than left to the column's CHECK constraint, which
        // would surface as a 500 instead of a 400 naming the field.
        if (request.SubmissionFrequency is { } submissionFrequency
            && !ProjectSubmissionPeriod.Frequencies.Contains(submissionFrequency))
        {
            failures[nameof(TimesheetProjectSaveRequest.SubmissionFrequency)] = new[]
            {
                "SubmissionFrequency must be 1 (weekly) or 3 (monthly) when sent. 2 (every 15 days) is " +
                "not supported: submission periods follow the calendar, and no calendar block is 15 days long."
            };
        }

        // Optional: null - left out of the payload - is how a project says it
        // does not auto-approve, and is saved as null. A value that is sent is
        // saved as it arrives, and only a negative one is refused here rather
        // than left to the column's CHECK constraint, which would surface as a
        // 500 instead of a 400 naming the field.
        if (request.AutoApproveInDays < 0)
        {
            failures[nameof(TimesheetProjectSaveRequest.AutoApproveInDays)] = new[]
            {
                "AutoApproveInDays must be 0 or greater when sent."
            };
        }

        if (request.ClientId <= 0)
        {
            failures[nameof(TimesheetProjectSaveRequest.ClientId)] = new[]
            {
                "ClientId is required and must be greater than 0."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database: the column is NOT NULL with no foreign key, so
        // nothing else stops a project naming a client that is not there. The
        // project's currency is the client's, so the one lookup does both.
        var currencyCode = await _timesheetProjectRepository.GetClientCurrencyCodeAsync(request.ClientId, cancellationToken)
            ?? throw new ValidationException(
                nameof(TimesheetProjectSaveRequest.ClientId),
                "The selected client does not exist or has been removed.");

        // Null and 0 both mean "add" - a negative id was refused above.
        var projectId = request.ProjectId is > 0 ? request.ProjectId : null;

        // Only an update can come back empty: the project it names does not
        // exist or belongs to another organisation.
        var saved = await _timesheetProjectRepository.SaveAsync(
                projectId,
                request.OrganizationId,
                projectName,
                request.TotalBudget,
                request.TotalHours,
                request.StartDate,
                request.EndDate,
                currencyCode,
                request.Status,
                request.ClientId,
                request.SubmissionFrequency,
                request.AutoApproveInDays,
                cancellationToken)
            ?? throw NotFoundException.For("Project", projectId ?? 0);

        _logger.LogInformation(
            "Project {ProjectId} {Action} for organization {OrganizationId}.",
            saved.ProjectId,
            projectId is null ? "added" : "updated",
            request.OrganizationId);

        return saved.ToResponse();
    }

    public async Task DeleteAsync(
        TimesheetProjectDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked before anything is read, and every failure is
        // reported together.
        var failures = new Dictionary<string, string[]>();

        if (request.ProjectId <= 0)
        {
            failures[nameof(TimesheetProjectDeleteRequest.ProjectId)] = new[]
            {
                "ProjectId is required and must be greater than 0."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetProjectDeleteRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository matches on the organisation too, so a project of
        // another organisation is a 404 - never removed.
        var project = await _timesheetProjectRepository.GetForUpdateAsync(
                request.ProjectId,
                request.OrganizationId,
                cancellationToken)
            ?? throw new NotFoundException(
                "The project was not found. It may have been removed - please refresh and try again.");

        // The project's budget goes with it - every row, duplicates included -
        // so no budget is left pointing at a project that no longer exists.
        // No foreign key does this for us.
        var budgets = await _timesheetProjectRepository.GetBudgetListForUpdateByProjectIdAsync(
            project.ProjectId,
            cancellationToken);

        // A hard delete: dbo.TimesheetProject has no soft-delete column, so
        // there is nothing to mark - the row goes, with its budget, together.
        await _timesheetProjectRepository.DeleteAsync(project, budgets, cancellationToken);

        _logger.LogInformation(
            "Project {ProjectId} of organization {OrganizationId} deleted, with {BudgetCount} budget row(s).",
            project.ProjectId,
            request.OrganizationId,
            budgets.Count);
    }

    public async Task<IReadOnlyList<TimesheetProjectBudgetResponse>> GetBudgetListByProjectIdAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        // Checked here rather than by a route constraint: a 0 is told what is
        // wrong with it instead of missing the route.
        if (projectId <= 0)
        {
            throw new ValidationException(
                "projectID",
                "projectID is required and must be greater than 0.");
        }

        var budgets = await _timesheetProjectRepository.GetBudgetListByProjectIdAsync(
            projectId,
            cancellationToken);

        return budgets.Select(budget => budget.ToResponse()).ToList();
    }

    public async Task<TimesheetProjectBudgetResponse> SaveBudgetAsync(
        TimesheetProjectBudgetSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // The shape of the payload first, every failure collected into one 400.
        var failures = new Dictionary<string, string[]>();

        if (request.ProjectId <= 0)
        {
            failures[nameof(TimesheetProjectBudgetSaveRequest.ProjectId)] = new[]
            {
                "ProjectId is required and must be greater than 0."
            };
        }

        if (request.ProjectCategoryId <= 0)
        {
            failures[nameof(TimesheetProjectBudgetSaveRequest.ProjectCategoryId)] = new[]
            {
                "ProjectCategoryId must be greater than 0 when sent."
            };
        }

        if (request.AllocatedHours < 0)
        {
            failures[nameof(TimesheetProjectBudgetSaveRequest.AllocatedHours)] = new[]
            {
                "AllocatedHours must not be negative."
            };
        }

        if (request.HourlyRate < 0)
        {
            failures[nameof(TimesheetProjectBudgetSaveRequest.HourlyRate)] = new[]
            {
                "HourlyRate must not be negative."
            };
        }

        // The columns are date, so only the date part is compared and stored.
        var periodStart = request.PeriodStart?.Date;
        var periodEnd = request.PeriodEnd?.Date;

        if (periodStart is not null && periodEnd is not null && periodEnd < periodStart)
        {
            failures[nameof(TimesheetProjectBudgetSaveRequest.PeriodEnd)] = new[]
            {
                "PeriodEnd must not be before PeriodStart."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database: the project must exist, and a category must be a
        // live one of the project's own organisation.
        var project = await _timesheetProjectRepository.GetByIdAsync(request.ProjectId, cancellationToken)
            ?? throw NotFoundException.For("Project", request.ProjectId);

        if (request.ProjectCategoryId is int projectCategoryId
            && (project.OrganizationId is not int organizationId
                || !await _timesheetProjectRepository.ProjectCategoryExistsAsync(
                    projectCategoryId,
                    organizationId,
                    cancellationToken)))
        {
            throw new ValidationException(
                nameof(TimesheetProjectBudgetSaveRequest.ProjectCategoryId),
                "The selected project category does not belong to this project's organization.");
        }

        // Worked out, never sent: the amount is the hours at the rate, rounded
        // to the column's two decimal places. Either one missing means no amount.
        decimal? allocatedAmount = request.AllocatedHours is decimal hours && request.HourlyRate is decimal rate
            ? Math.Round(hours * rate, 2, MidpointRounding.AwayFromZero)
            : null;

        // A project has one budget, so there is no budget id to decide with:
        // the procedure updates the project's budget if it has one and adds it
        // if not, under a lock so two saves cannot both add. It always returns
        // the saved row; empty would mean the project vanished since the check
        // above.
        var saved = await _timesheetProjectRepository.SaveBudgetAsync(
                request.ProjectId,
                request.ProjectCategoryId,
                request.AllocatedHours,
                request.HourlyRate,
                allocatedAmount,
                periodStart,
                periodEnd,
                cancellationToken)
            ?? throw NotFoundException.For("Project", request.ProjectId);

        _logger.LogInformation(
            "Budget {BudgetId} saved for project {ProjectId}.",
            saved.BudgetId,
            request.ProjectId);

        return saved.ToResponse();
    }

    public async Task DeleteBudgetAsync(
        TimesheetProjectBudgetDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.BudgetId <= 0)
        {
            throw new ValidationException(
                nameof(TimesheetProjectBudgetDeleteRequest.BudgetId),
                "BudgetId is required and must be greater than 0.");
        }

        var budget = await _timesheetProjectRepository.GetBudgetForUpdateAsync(
                request.BudgetId,
                cancellationToken)
            ?? throw NotFoundException.For("Budget", request.BudgetId);

        // A hard delete: the table has no soft-delete column.
        await _timesheetProjectRepository.DeleteBudgetAsync(budget, cancellationToken);

        _logger.LogInformation(
            "Budget {BudgetId} of project {ProjectId} deleted.",
            budget.BudgetId,
            budget.ProjectId);
    }

    public async Task<IReadOnlyList<TimesheetProjectStatusResponse>> GetStatusListByOrganizationIdAsync(
        int organizationId,
        CancellationToken cancellationToken = default)
    {
        // Checked here rather than by a route constraint: a 0 is told what is
        // wrong with it instead of missing the route.
        if (organizationId <= 0)
        {
            throw new ValidationException(
                "orgID",
                "orgID is required and must be greater than 0.");
        }

        var statuses = await _timesheetProjectRepository.GetStatusListByOrganizationIdAsync(
            organizationId,
            cancellationToken);

        return statuses.Select(status => status.ToResponse()).ToList();
    }

    public async Task<TimesheetProjectStatusResponse> SaveStatusAsync(
        TimesheetProjectStatusSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in one
        // 400, keyed on the field names it sent.
        var statusName = request.Status?.Trim();
        var colorCode = string.IsNullOrWhiteSpace(request.ColorCode) ? null : request.ColorCode.Trim();
        var failures = new Dictionary<string, string[]>();

        if (request.StatusId < 0)
        {
            failures[nameof(TimesheetProjectStatusSaveRequest.StatusId)] = new[]
            {
                "StatusId must be 0 (or left out) to add a status, or the id of the status to edit."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetProjectStatusSaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (string.IsNullOrEmpty(statusName))
        {
            failures[nameof(TimesheetProjectStatusSaveRequest.Status)] = new[] { "Status is required." };
        }
        else if (statusName.Length > StatusNameMaximumLength)
        {
            failures[nameof(TimesheetProjectStatusSaveRequest.Status)] = new[]
            {
                $"Status must be {StatusNameMaximumLength} characters or fewer."
            };
        }

        if (colorCode?.Length > ColorCodeMaximumLength)
        {
            failures[nameof(TimesheetProjectStatusSaveRequest.ColorCode)] = new[]
            {
                $"ColorCode must be {ColorCodeMaximumLength} characters or fewer."
            };
        }

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetProjectStatusSaveRequest.UserId)] = new[]
            {
                "UserId is required: the row records who created or last updated it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Null and 0 both mean "add" - a negative id was refused above.
        var statusId = request.StatusId is > 0 ? request.StatusId : null;

        // Only an edit can come back empty: the status it names does not
        // exist, is deleted, or belongs to another organisation.
        var saved = await _timesheetProjectRepository.SaveStatusAsync(
                statusId,
                request.OrganizationId,
                statusName!,
                colorCode,
                request.UserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("Project status", statusId ?? 0);

        _logger.LogInformation(
            "Project status {StatusId} {Action} for organization {OrganizationId} by user {UserId}.",
            saved.StatusId,
            statusId is null ? "added" : "updated",
            request.OrganizationId,
            request.UserId);

        return saved.ToResponse();
    }

    public async Task DeleteStatusAsync(
        TimesheetProjectStatusDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked before anything is read, and every failure is
        // reported together.
        var failures = new Dictionary<string, string[]>();

        if (request.StatusId <= 0)
        {
            failures[nameof(TimesheetProjectStatusDeleteRequest.StatusId)] = new[]
            {
                "StatusId is required and must be greater than 0."
            };
        }

        if (request.DeletedBy <= 0)
        {
            failures[nameof(TimesheetProjectStatusDeleteRequest.DeletedBy)] = new[]
            {
                "DeletedBy is required: a soft delete records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository hides deleted statuses, so one deleted already is a
        // 404 - never re-stamped over the first DeletedDate.
        var status = await _timesheetProjectRepository.GetStatusForUpdateAsync(request.StatusId, cancellationToken)
            ?? throw NotFoundException.For("Project status", request.StatusId);

        // A soft delete, never a DELETE statement: the row stays, and the
        // entity's query filter and both status procedures stop returning it.
        status.DeletedDate = _dateTimeProvider.UtcNow;
        status.DeletedBy = request.DeletedBy;

        await _timesheetProjectRepository.UpdateStatusAsync(status, cancellationToken);

        _logger.LogInformation(
            "Project status {StatusId} of organization {OrganizationId} soft-deleted by user {DeletedBy}.",
            status.StatusId,
            status.OrganizationId,
            request.DeletedBy);
    }

    public async Task<IReadOnlyList<TimesheetProjectBudgetByOrgResponse>> GetBudgetListByOrganizationIdAsync(
        int organizationId,
        CancellationToken cancellationToken = default)
    {
        // Checked here rather than by a route constraint: a 0 is told what is
        // wrong with it instead of missing the route.
        if (organizationId <= 0)
        {
            throw new ValidationException(
                "orgID",
                "orgID is required and must be greater than 0.");
        }

        var budgets = await _timesheetProjectRepository.GetBudgetListByOrganizationIdAsync(
            organizationId,
            cancellationToken);

        return budgets.Select(budget => budget.ToResponse()).ToList();
    }

    public async Task<TimesheetUserCreateResponse> CreateTimesheetUserAsync(
        TimesheetUserCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every shape rule first, every failure collected - the caller is told
        // about all of them in one 400, keyed on the field names it sent.
        var fullName = string.IsNullOrWhiteSpace(request.FullName) ? null : request.FullName.Trim();
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        var address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        var failures = new Dictionary<string, string[]>();

        AddFullNameFailure(failures, nameof(TimesheetUserCreateRequest.FullName), fullName);
        AddEmailFailure(failures, nameof(TimesheetUserCreateRequest.Email), email);

        if (request.CountryId <= 0)
        {
            failures[nameof(TimesheetUserCreateRequest.CountryId)] = new[]
            {
                "CountryId must be greater than 0 when sent."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetUserCreateRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        var projectDetails = ValidateProjectDetails(
            failures,
            nameof(TimesheetUserCreateRequest.ProjectDetails),
            request.ProjectDetails);

        if (request.CreatedBy <= 0)
        {
            failures[nameof(TimesheetUserCreateRequest.CreatedBy)] = new[]
            {
                "CreatedBy is required: the assignment records who created it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database. No foreign key protects any of these columns, and
        // the procedure checks none of them, so a wrong id would be saved as is.
        if (!await _timesheetProjectRepository.OrganizationExistsAsync(request.OrganizationId, cancellationToken))
        {
            failures[nameof(TimesheetUserCreateRequest.OrganizationId)] = new[]
            {
                "The selected organization does not exist."
            };
        }

        if (request.CountryId is { } countryId
            && !await _timesheetProjectRepository.CountryExistsAsync(countryId, cancellationToken))
        {
            failures[nameof(TimesheetUserCreateRequest.CountryId)] = new[]
            {
                "The selected country does not exist."
            };
        }

        await AddProjectDetailsFailuresAsync(
            failures,
            nameof(TimesheetUserCreateRequest.ProjectDetails),
            projectDetails,
            request.OrganizationId,
            cancellationToken);

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The procedure matches an existing user by email whatever their state
        // or organisation, and would put them on this project regardless. Only
        // a live user of this organisation may be assigned that way.
        var existingUser = await _timesheetProjectRepository.GetUserByEmailAsync(email!, cancellationToken);

        if (existingUser is not null)
        {
            if (existingUser.IsDelete != 0)
            {
                throw new ConflictException($"The user with email '{email}' has been removed.");
            }

            if (existingUser.OrganizationId != request.OrganizationId)
            {
                throw new ConflictException($"The user with email '{email}' belongs to another organization.");
            }
        }

        // One call to the procedure per project: the first creates the user,
        // their login row and the assignment, every later one finds the user
        // by email and adds only the assignment. Each call is its own
        // transaction, so a failure part way through leaves the assignments
        // already made - the payload's own ids were all checked above, so that
        // needs the database to fail mid-call.
        foreach (var detail in projectDetails)
        {
            // The procedure's existing-user branch always inserts, so a user
            // already on the project would get a second row for it.
            if (existingUser is not null
                && await _timesheetProjectRepository.UserProjectSetupExistsAsync(
                    existingUser.UserId,
                    detail.ProjectId,
                    0,
                    cancellationToken))
            {
                _logger.LogInformation(
                    "User {UserId} is already on project {ProjectId}; the assignment was kept, not added again.",
                    existingUser.UserId,
                    detail.ProjectId);
                continue;
            }

            await _timesheetProjectRepository.CreateTimesheetUserAsync(
                fullName!,
                email!,
                request.CountryId,
                address,
                request.OrganizationId,
                detail.ProjectRoleId,
                detail.JobType,
                detail.CostRate!.Value,
                detail.BillRate!.Value,
                request.CreatedBy,
                detail.WorkLocationRange,
                detail.ProjectId,
                detail.ProjectLocationLatitude,
                detail.ProjectLocationLongitude,
                detail.MaxLogHoursPerDay,

                // Left out means the assignment works normally: the column
                // defaults to 0, and 1 is what turns logging off.
                detail.IsTimeLogDisabled ?? TimeLogEnabled,

                // The procedure hashes this into dbo.Signup.Pwd, and only on
                // the branch that creates the user: an existing user put on a
                // second project keeps the password they already have. The
                // value itself is never logged.
                _defaultPasswordSettings.Plain,
                cancellationToken);
        }

        // The procedure returns nothing, so the user is read back.
        var user = await _timesheetProjectRepository.GetUserByEmailAsync(email!, cancellationToken)
            ?? throw new InvalidOperationException(
                "spc_Signup_timesheet_user completed without error but the user cannot be found.");

        _logger.LogInformation(
            "User {UserId} put on project(s) {ProjectIds} of organization {OrganizationId} by user {CreatedBy} ({Outcome}).",
            user.UserId,
            string.Join(", ", projectDetails.Select(detail => detail.ProjectId)),
            request.OrganizationId,
            request.CreatedBy,
            existingUser is null ? "new user" : "existing user");

        // The default password is the procedure's own work now - it hashes
        // @Password into dbo.Signup.Pwd inside the same transaction as the
        // insert, so there is nothing to write back here and no window in
        // which an account exists with a different password. An existing user
        // keeps the password they already have; an edit never touches it
        // either, so adding someone to a second project cannot lock them out.

        // Only a new account is welcomed; an existing user was only put on
        // another project. Sent to the address as the caller typed it - the
        // stored one is upper case.
        var welcomeEmailSent = existingUser is null
            && await SendWelcomeEmailAsync(user.UserId, user.Name, email!);

        return new TimesheetUserCreateResponse
        {
            UserId = user.UserId,
            Name = user.Name,
            Email = user.Email,
            OrganizationId = user.OrganizationId,
            ProjectDetails = projectDetails,
            IsNewUser = existingUser is null,
            WelcomeEmailSent = welcomeEmailSent,
        };
    }

    /// <summary>
    /// Sends the welcome email to a new account, directly through the email
    /// service - nothing is queued or stored. It carries the account's sign-in
    /// address and the plain default password, and asks the user to change it.
    /// Never throws: the account exists
    /// by now, and failing the request would invite a retry that, finding the
    /// email taken, only adds a second project assignment. A failure is logged
    /// and reported as <see langword="false"/>.
    /// </summary>
    private async Task<bool> SendWelcomeEmailAsync(int userId, string userName, string emailAddress)
    {
        try
        {
            var body = await _emailTemplateStore.GetAsync(WelcomeEmailTemplateName, CancellationToken.None);

            // Every value is HTML-encoded: a name with a '<' in it is text, not
            // markup - and so is a password with an '&' or a '<' in it.
            var values = new Dictionary<string, string>
            {
                ["UserName"] = userName,
                ["NexoraLoginURL"] = _welcomeEmailSettings.LoginUrl,
                ["SupportEmail"] = _welcomeEmailSettings.SupportEmail,
                ["UserEmail"] = emailAddress,

                // The plain password, never the stored one. This is the only
                // place it leaves the application, and it is never logged.
                ["DefaultPassword"] = _defaultPasswordSettings.Plain,
            };

            foreach (var (placeholder, value) in values)
            {
                body = body.Replace($"{{{{{placeholder}}}}}", WebUtility.HtmlEncode(value), StringComparison.Ordinal);
            }

            // CancellationToken.None: the account is already created, so a
            // caller that disconnects now must not cost the user their email.
            // The email service's own timeout still bounds the wait.
            var result = await _emailSender.SendAsync(
                new EmailMessage(emailAddress, _welcomeEmailSettings.Subject, body),
                CancellationToken.None);

            if (!result.Succeeded)
            {
                _logger.LogWarning(
                    "Welcome email to new user {UserId} was not sent: {Error}",
                    userId,
                    result.Error);
            }

            return result.Succeeded;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Welcome email to new user {UserId} could not be built or sent.", userId);
            return false;
        }
    }

    public async Task<TimesheetUserResponse> UpdateTimesheetUserAsync(
        TimesheetUserUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every shape rule first, every failure collected - the caller is told
        // about all of them in one 400, keyed on the field names it sent.
        var fullName = string.IsNullOrWhiteSpace(request.FullName) ? null : request.FullName.Trim();
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        var address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        var failures = new Dictionary<string, string[]>();

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetUserUpdateRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetUserUpdateRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        AddFullNameFailure(failures, nameof(TimesheetUserUpdateRequest.FullName), fullName);
        AddEmailFailure(failures, nameof(TimesheetUserUpdateRequest.Email), email);

        if (request.CountryId <= 0)
        {
            failures[nameof(TimesheetUserUpdateRequest.CountryId)] = new[]
            {
                "CountryId must be greater than 0 when sent."
            };
        }

        var projectDetails = ValidateProjectDetails(
            failures,
            nameof(TimesheetUserUpdateRequest.ProjectDetails),
            request.ProjectDetails);

        if (request.UpdatedBy <= 0)
        {
            failures[nameof(TimesheetUserUpdateRequest.UpdatedBy)] = new[]
            {
                "UpdatedBy is required: an edit records who made it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The user must exist, be live and belong to the organisation -
        // otherwise it is a 404, as for another organisation's user.
        var user = await _timesheetProjectRepository.GetUserForUpdateAsync(request.UserId, cancellationToken);

        if (user is null || user.IsDelete != 0 || user.OrganizationId != request.OrganizationId)
        {
            throw NotFoundException.For("Timesheet user", request.UserId);
        }

        // Then what the payload names. No foreign key protects these columns.
        if (request.CountryId is { } countryId
            && !await _timesheetProjectRepository.CountryExistsAsync(countryId, cancellationToken))
        {
            failures[nameof(TimesheetUserUpdateRequest.CountryId)] = new[]
            {
                "The selected country does not exist."
            };
        }

        await AddProjectDetailsFailuresAsync(
            failures,
            nameof(TimesheetUserUpdateRequest.ProjectDetails),
            projectDetails,
            request.OrganizationId,
            cancellationToken);

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // dbo.Signup is touched only when the name, email, country or address
        // actually changes. The email is compared - and stored - as
        // spc_Signup_timesheet_user does: upper case, without surrounding
        // spaces.
        var normalizedEmail = email!.ToUpperInvariant();
        var emailChanged = !string.Equals(user.Email.Trim(), normalizedEmail, StringComparison.OrdinalIgnoreCase);
        var nameChanged = !string.Equals(user.Name, fullName, StringComparison.Ordinal);
        var countryChanged = user.CountryId != request.CountryId;
        var addressChanged = !string.Equals(user.Address, address, StringComparison.Ordinal);

        if (emailChanged)
        {
            // Any other user, removed or not: the procedure matches an email
            // whatever the user's state, so two rows must never share one.
            var emailOwner = await _timesheetProjectRepository.GetUserByEmailAsync(normalizedEmail, cancellationToken);

            if (emailOwner is not null && emailOwner.UserId != user.UserId)
            {
                throw new ConflictException($"The email '{email}' is already used by another user.");
            }

            user.Email = normalizedEmail;
        }

        if (nameChanged)
        {
            user.Name = fullName!;
        }

        // The country and the address are overwritten as sent, like the
        // assignment's fields: one left out clears the stored value.
        if (countryChanged)
        {
            user.CountryId = request.CountryId;
        }

        if (addressChanged)
        {
            user.Address = address;
        }

        var now = _dateTimeProvider.UtcNow;

        if (emailChanged || nameChanged || countryChanged || addressChanged)
        {
            user.UpdatedDate = now;
            user.UpdateBy = request.UpdatedBy;
        }

        // The projects are reconciled, not overwritten: the payload names the
        // whole set the user should be on when this returns.
        //   - a project they are on that the payload names too is left exactly
        //     as it is, down to its role and rates;
        //   - a project the payload names that they are not on is added;
        //   - a project they are on that the payload leaves out is
        //     soft-deleted.
        var existingSetups = await _timesheetProjectRepository.GetUserProjectSetupsForUpdateAsync(
            user.UserId,
            cancellationToken);

        var requestedProjectIds = projectDetails
            .Select(detail => detail.ProjectId)
            .ToHashSet();

        var keptSetups = new List<TimesheetUserProjectSetup>();
        var removedSetups = new List<TimesheetUserProjectSetup>();

        foreach (var existingSetup in existingSetups)
        {
            // A row with no ProjectID names no project, so the payload can
            // neither keep nor drop it: it is left alone.
            if (existingSetup.ProjectId is not { } existingProjectId)
            {
                continue;
            }

            if (requestedProjectIds.Contains(existingProjectId))
            {
                // IsTimeLogDisabled is the ONE field an edit may change on an
                // assignment the user already has. Every other field here
                // describes the assignment as it was agreed - its role, its
                // rates - and changing those is the two-call dance gap 89
                // describes. This one is an administrator's switch: a block
                // that could only be applied by removing the assignment and
                // adding it back, losing the row's id and its CreateDate,
                // would not be a usable block at all.
                //
                // Sent, it is applied; left out, the assignment keeps what it
                // has - so a payload written before this field existed cannot
                // silently unblock anyone.
                var requested = projectDetails
                    .First(detail => detail.ProjectId == existingProjectId)
                    .IsTimeLogDisabled;

                if (requested is { } isTimeLogDisabled)
                {
                    existingSetup.IsTimeLogDisabled = isTimeLogDisabled;
                }

                keptSetups.Add(existingSetup);
                continue;
            }

            // A soft delete, never a DELETE statement, as remove-timesheet-user
            // does it: the row stays and the query filter stops returning it.
            existingSetup.IsDelete = 1;
            existingSetup.DeletedDate = now;
            existingSetup.DeletedBy = request.UpdatedBy;
            removedSetups.Add(existingSetup);
        }

        var keptProjectIds = keptSetups
            .Select(keptSetup => keptSetup.ProjectId!.Value)
            .ToHashSet();

        // Added rows carry the values their own item of the payload sent; the
        // kept rows keep their own, apart from IsTimeLogDisabled above - which
        // is why an edit cannot change anything else about them.
        var addedSetups = projectDetails
            .Where(detail => !keptProjectIds.Contains(detail.ProjectId))
            .Select(detail => new TimesheetUserProjectSetup
            {
                UserId = user.UserId,
                ProjectId = detail.ProjectId,
                ProjectRoleId = detail.ProjectRoleId,
                JobType = detail.JobType,
                CostRate = detail.CostRate,
                BillRate = detail.BillRate,
                WorkLocationRange = detail.WorkLocationRange,
                ProjectLocationLatitude = detail.ProjectLocationLatitude,
                ProjectLocationLongitude = detail.ProjectLocationLongitude,
                MaxLogHoursPerDay = detail.MaxLogHoursPerDay,
                IsTimeLogDisabled = detail.IsTimeLogDisabled ?? TimeLogEnabled,
                CreateDate = now,
                CreatedBy = request.UpdatedBy,
                IsDelete = 0,
            })
            .ToList();

        // One save: the user, the rows taken off them and the rows added all
        // go together, or none does.
        await _timesheetProjectRepository.SaveTimesheetUserAssignmentsAsync(addedSetups, cancellationToken);

        _logger.LogInformation(
            "Timesheet user {UserId} edited by user {UpdatedBy}: {KeptCount} project(s) kept, {AddedCount} added, "
            + "{RemovedCount} removed; dbo.Signup {SignupOutcome}.",
            user.UserId,
            request.UpdatedBy,
            keptSetups.Count,
            addedSetups.Count,
            removedSetups.Count,
            emailChanged || nameChanged || countryChanged || addressChanged ? "updated" : "unchanged");

        return new TimesheetUserResponse
        {
            UserId = user.UserId,
            Name = user.Name,
            Email = user.Email,
            OrganizationId = user.OrganizationId,
            CountryId = user.CountryId,
            Address = user.Address,
            ProjectDetails = keptSetups
                .Select(keptSetup => ToAssignmentResponse(keptSetup, isNewAssignment: false))
                .Concat(addedSetups.Select(addedSetup => ToAssignmentResponse(addedSetup, isNewAssignment: true)))
                .OrderBy(assignment => assignment.ProjectId)
                .ToList(),
        };
    }

    /// <summary>
    /// One assignment row as <c>edit-timesheet-user</c> returns it. Private:
    /// the mapping belongs to this endpoint, not to the service's contract.
    /// </summary>
    private static TimesheetUserAssignmentResponse ToAssignmentResponse(
        TimesheetUserProjectSetup setup,
        bool isNewAssignment) =>
        new()
        {
            TimesheetUserProjectSetupId = setup.TimesheetUserProjectSetupId,
            ProjectId = setup.ProjectId,
            ProjectRoleId = setup.ProjectRoleId,
            JobType = setup.JobType,
            CostRate = setup.CostRate,
            BillRate = setup.BillRate,
            WorkLocationRange = setup.WorkLocationRange,
            ProjectLocationLatitude = setup.ProjectLocationLatitude,
            ProjectLocationLongitude = setup.ProjectLocationLongitude,
            MaxLogHoursPerDay = setup.MaxLogHoursPerDay,
            IsTimeLogDisabled = setup.IsTimeLogDisabled,
            IsNewAssignment = isNewAssignment,
        };

    public async Task DeleteTimesheetUserAsync(
        TimesheetUserDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetUserDeleteRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (request.ProjectId <= 0)
        {
            failures[nameof(TimesheetUserDeleteRequest.ProjectId)] = new[]
            {
                "ProjectId is required and must be greater than 0."
            };
        }

        if (request.DeletedBy <= 0)
        {
            failures[nameof(TimesheetUserDeleteRequest.DeletedBy)] = new[]
            {
                "DeletedBy is required: a soft delete records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Every live assignment of the user to the project - normally one;
        // create-timesheet-user does not stop duplicates, and leaving one
        // behind would leave the user on the project.
        var setups = await _timesheetProjectRepository.GetUserProjectSetupListForUpdateAsync(
            request.UserId,
            request.ProjectId,
            cancellationToken);

        // The repository hides deleted assignments, so a user removed already
        // is a 404 - never re-stamped over the first DeletedDate.
        if (setups.Count == 0)
        {
            throw new NotFoundException(
                "This user is not assigned to the selected project.");
        }

        // A soft delete, never a DELETE statement: the rows stay, and the
        // entity's query filter stops returning them.
        var now = _dateTimeProvider.UtcNow;

        foreach (var setup in setups)
        {
            setup.IsDelete = 1;
            setup.DeletedDate = now;
            setup.DeletedBy = request.DeletedBy;
        }

        await _timesheetProjectRepository.UpdateTimesheetUsersAsync(setups, cancellationToken);

        _logger.LogInformation(
            "User {UserId} taken off project {ProjectId} by user {DeletedBy} ({Count} assignment row(s) soft-deleted).",
            request.UserId,
            request.ProjectId,
            request.DeletedBy,
            setups.Count);
    }

    /// <summary>
    /// The shape rules of a <c>projectDetails</c> list, shared by
    /// <c>create-timesheet-user</c> and <c>edit-timesheet-user</c>: at least
    /// one project, every id positive, no project twice, and every term the
    /// item assigns the project on - job type, rates, range, coordinates and
    /// daily cap - within its own limits. Returns the list to work with -
    /// empty when it failed, so the caller's later steps are no-ops until the
    /// 400 is thrown.
    /// <para>
    /// Each item's coordinates are trimmed in place, so what is validated is
    /// what is stored and echoed back.
    /// </para>
    /// </summary>
    private static List<TimesheetUserProjectDetail> ValidateProjectDetails(
        Dictionary<string, string[]> failures,
        string field,
        List<TimesheetUserProjectDetail>? projectDetails)
    {
        if (projectDetails is null || projectDetails.Count == 0)
        {
            failures[field] = new[] { $"{field} is required and must name at least one project." };
            return new List<TimesheetUserProjectDetail>();
        }

        var itemFailed = false;

        for (var index = 0; index < projectDetails.Count; index++)
        {
            var detail = projectDetails[index];

            if (detail is null)
            {
                failures[$"{field}[{index}]"] = new[] { "A project is required." };
                itemFailed = true;
                continue;
            }

            // Every failure of this item is keyed on the item the caller sent,
            // so a 400 names the project the value belongs to.
            var itemField = $"{field}[{index}]";
            var failureCountBeforeItem = failures.Count;

            if (detail.ProjectId <= 0)
            {
                failures[$"{itemField}.{nameof(TimesheetUserProjectDetail.ProjectId)}"] = new[]
                {
                    "ProjectId is required and must be greater than 0."
                };
            }

            if (detail.ProjectRoleId <= 0)
            {
                failures[$"{itemField}.{nameof(TimesheetUserProjectDetail.ProjectRoleId)}"] = new[]
                {
                    "ProjectRoleId must be greater than 0 when sent."
                };
            }

            if (detail.JobType <= 0)
            {
                failures[$"{itemField}.{nameof(TimesheetUserProjectDetail.JobType)}"] = new[]
                {
                    "JobType must be greater than 0 when sent."
                };
            }

            AddRateFailure(
                failures,
                $"{itemField}.{nameof(TimesheetUserProjectDetail.CostRate)}",
                detail.CostRate);

            AddRateFailure(
                failures,
                $"{itemField}.{nameof(TimesheetUserProjectDetail.BillRate)}",
                detail.BillRate);

            if (detail.WorkLocationRange < 0)
            {
                failures[$"{itemField}.{nameof(TimesheetUserProjectDetail.WorkLocationRange)}"] = new[]
                {
                    "WorkLocationRange must not be negative."
                };
            }

            AddMaxLogHoursPerDayFailure(
                failures,
                $"{itemField}.{nameof(TimesheetUserProjectDetail.MaxLogHoursPerDay)}",
                detail.MaxLogHoursPerDay);

            // The column is an int, so the payload could carry any number. Only
            // two of them mean anything, and a 7 stored here would be read as
            // "not 1" - not blocked - by this service and as something else by
            // the next reader.
            if (detail.IsTimeLogDisabled is { } isTimeLogDisabled
                && isTimeLogDisabled != TimeLogEnabled
                && isTimeLogDisabled != TimeLogDisabled)
            {
                failures[$"{itemField}.{nameof(TimesheetUserProjectDetail.IsTimeLogDisabled)}"] = new[]
                {
                    $"{nameof(TimesheetUserProjectDetail.IsTimeLogDisabled)} must be " +
                    $"{TimeLogEnabled} (time logging allowed) or {TimeLogDisabled} (disabled) when sent."
                };
            }

            // Trimmed on the item itself: the value validated here is the one
            // written to dbo.Timesheet_Users_Project_setup and the one the
            // create response echoes back.
            detail.ProjectLocationLatitude = string.IsNullOrWhiteSpace(detail.ProjectLocationLatitude)
                ? null
                : detail.ProjectLocationLatitude.Trim();

            detail.ProjectLocationLongitude = string.IsNullOrWhiteSpace(detail.ProjectLocationLongitude)
                ? null
                : detail.ProjectLocationLongitude.Trim();

            AddCoordinateFailure(
                failures,
                $"{itemField}.{nameof(TimesheetUserProjectDetail.ProjectLocationLatitude)}",
                detail.ProjectLocationLatitude,
                90m);

            AddCoordinateFailure(
                failures,
                $"{itemField}.{nameof(TimesheetUserProjectDetail.ProjectLocationLongitude)}",
                detail.ProjectLocationLongitude,
                180m);

            if (failures.Count > failureCountBeforeItem)
            {
                itemFailed = true;
            }
        }

        if (itemFailed)
        {
            return new List<TimesheetUserProjectDetail>();
        }

        // Refused rather than deduplicated: two entries for one project with
        // different roles say two different things, and silently keeping one
        // of them would be a guess.
        var duplicateProjectIds = projectDetails
            .GroupBy(detail => detail.ProjectId)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        if (duplicateProjectIds.Count > 0)
        {
            failures[field] = new[]
            {
                "The same project has been selected more than once. Each project may appear only once."
            };

            return new List<TimesheetUserProjectDetail>();
        }

        return projectDetails;
    }

    /// <summary>
    /// The database rules of a <c>projectDetails</c> list: every project must
    /// belong to the organisation and every role it names must be a live role
    /// of it. No foreign key protects either column, so a wrong id would
    /// otherwise be saved as sent. Every failure is collected, keyed on the
    /// item the caller sent.
    /// </summary>
    private async Task AddProjectDetailsFailuresAsync(
        Dictionary<string, string[]> failures,
        string field,
        IReadOnlyList<TimesheetUserProjectDetail> projectDetails,
        int organizationId,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < projectDetails.Count; index++)
        {
            var detail = projectDetails[index];
            var project = await _timesheetProjectRepository.GetByIdAsync(detail.ProjectId, cancellationToken);

            if (project is null || project.OrganizationId != organizationId)
            {
                failures[$"{field}[{index}].{nameof(TimesheetUserProjectDetail.ProjectId)}"] = new[]
                {
                    "The selected project does not exist in your organization."
                };
            }

            if (detail.ProjectRoleId is { } projectRoleId
                && !await _timesheetProjectRepository.UserRoleExistsAsync(projectRoleId, organizationId, cancellationToken))
            {
                failures[$"{field}[{index}].{nameof(TimesheetUserProjectDetail.ProjectRoleId)}"] = new[]
                {
                    "The selected role does not exist in your organization or has been removed."
                };
            }
        }
    }

    private static void AddFullNameFailure(Dictionary<string, string[]> failures, string field, string? fullName)
    {
        if (fullName is null)
        {
            failures[field] = new[] { $"{field} is required." };
        }
        else if (fullName.Length > FullNameMaximumLength)
        {
            failures[field] = new[] { $"{field} must be {FullNameMaximumLength} characters or fewer." };
        }
    }

    private static void AddEmailFailure(Dictionary<string, string[]> failures, string field, string? email)
    {
        if (email is null)
        {
            failures[field] = new[] { $"{field} is required." };
        }
        else if (email.Length > EmailMaximumLength)
        {
            failures[field] = new[] { $"{field} must be {EmailMaximumLength} characters or fewer." };
        }
        else if (!IsEmailAddress(email))
        {
            failures[field] = new[] { $"{field} must be a valid email address." };
        }
    }

    /// <summary>A latitude (<paramref name="limit"/> 90) or longitude (180), sent as text and stored as text.</summary>
    private static void AddCoordinateFailure(Dictionary<string, string[]> failures, string field, string? coordinate, decimal limit)
    {
        if (coordinate is null)
        {
            return;
        }

        if (coordinate.Length > CoordinateMaximumLength)
        {
            failures[field] = new[] { $"{field} must be {CoordinateMaximumLength} characters or fewer." };
        }
        else if (!decimal.TryParse(coordinate, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                 || parsed < -limit
                 || parsed > limit)
        {
            failures[field] = new[] { $"{field} must be a number from -{limit} to {limit}." };
        }
    }

    private static void AddRateFailure(Dictionary<string, string[]> failures, string field, decimal? rate)
    {
        if (rate is null)
        {
            failures[field] = new[] { $"{field} is required." };
        }
        else if (rate < 0)
        {
            failures[field] = new[] { $"{field} must not be negative." };
        }
        else if (rate > RateMaximum)
        {
            failures[field] = new[] { $"{field} must not be greater than {RateMaximum}." };
        }
    }

    /// <summary>
    /// <c>Max_log_hour_day</c> is a whole number of hours and optional: left
    /// out, the assignment sets no cap. Negative is refused, and so is a value
    /// no day could reach.
    /// </summary>
    private static void AddMaxLogHoursPerDayFailure(
        Dictionary<string, string[]> failures,
        string field,
        int? maxLogHoursPerDay)
    {
        if (maxLogHoursPerDay is not { } hours)
        {
            return;
        }

        if (hours < 0)
        {
            failures[field] = new[] { $"{field} must not be negative." };
        }
        else if (hours > MaxLogHoursPerDayMaximum)
        {
            failures[field] = new[]
            {
                $"{field} must not be greater than {MaxLogHoursPerDayMaximum}: a day holds no more hours."
            };
        }
    }

    private static bool IsEmailAddress(string email) =>
        // Address == email rejects what MailAddress quietly accepts, such as a
        // display name ("Priya <priya@example.com>").
        MailAddress.TryCreate(email, out var address) && address.Address == email;

    public async Task<IReadOnlyList<TimesheetUserListResponse>> GetTimesheetUserListByOrganizationIdAsync(
        int organizationId,
        CancellationToken cancellationToken = default)
    {
        // Checked here rather than by a route constraint: a 0 is told what is
        // wrong with it instead of missing the route.
        if (organizationId <= 0)
        {
            throw new ValidationException(
                "orgID",
                "orgID is required and must be greater than 0.");
        }

        var users = await _timesheetProjectRepository.GetTimesheetUserListByOrganizationIdAsync(
            organizationId,
            cancellationToken);

        var usersOnLeave = users.Count == 0
            ? new HashSet<int>()
            : await GetUsersOnLeaveTodayAsync(organizationId, null, cancellationToken);

        // The procedure returns one row per assignment; the user is repeated on
        // each. Grouped so a user appears once, with their projects - GroupBy
        // keeps the procedure's order, by user name then project name.
        return users
            .GroupBy(user => user.UserId)
            .Select(rowsOfUser =>
            {
                var response = rowsOfUser.First().ToUserListResponse(
                    rowsOfUser.Select(row => row.ToUserListProjectResponse()).ToList());

                response.IsOnLeave = usersOnLeave.Contains(rowsOfUser.Key);
                return response;
            })
            .ToList();
    }

    /// <summary>
    /// The users - of an organisation, or one user - on approved leave today,
    /// each judged on their own date in the time zone of their timesheet setup
    /// (UTC without one, or with a zone this system does not recognise).
    /// Approved is the <c>dbo.TimesheetLeaveStatus_Lookup</c> row named so; a
    /// lookup without one means nobody is on leave.
    /// </summary>
    private async Task<HashSet<int>> GetUsersOnLeaveTodayAsync(
        int? organizationId,
        int? userId,
        CancellationToken cancellationToken)
    {
        var usersOnLeave = new HashSet<int>();

        var approvedStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(
            LeaveStatusApprovedText,
            cancellationToken);

        if (approvedStatus is null)
        {
            return usersOnLeave;
        }

        // Every time zone's today lies within a day of UTC's, so one query for
        // that window finds every leave that could cover anyone's today; each
        // is then checked against its own user's date.
        var utcNow = _dateTimeProvider.UtcNow;
        var leaves = await _timesheetProjectRepository.GetLeaveApplyOverlappingAsync(
            organizationId,
            userId,
            approvedStatus.Value,
            utcNow.Date.AddDays(-1),
            utcNow.Date.AddDays(1),
            cancellationToken);

        if (leaves.Count == 0)
        {
            return usersOnLeave;
        }

        var leaveUserIds = leaves
            .Where(leave => leave.UserId is not null)
            .Select(leave => leave.UserId!.Value)
            .Distinct()
            .ToList();

        var timeZones = await _timesheetProjectRepository.GetUserTimeZonesAsync(leaveUserIds, cancellationToken);

        foreach (var leave in leaves)
        {
            if (leave.UserId is not { } leaveUserId || leave.StartDate is not { } startDate || leave.EndDate is not { } endDate)
            {
                continue;
            }

            var zone = EmployeeClock.FindZone(timeZones.GetValueOrDefault(leaveUserId));
            var today = EmployeeClock.At(utcNow, zone).Today;

            if (startDate.Date <= today && endDate.Date >= today)
            {
                usersOnLeave.Add(leaveUserId);
            }
        }

        return usersOnLeave;
    }

    public async Task<TimesheetUserDetailsResponse> GetTimesheetUserDetailsAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        // Checked here rather than by a route constraint: a 0 is told what is
        // wrong with it instead of missing the route.
        if (userId <= 0)
        {
            throw new ValidationException(
                "userID",
                "userID is required and must be greater than 0.");
        }

        // The current timesheet period is the one the user is in on their own
        // date, as the submit judges it.
        var clock = await ClockForUserAsync(userId, cancellationToken);

        var rows = await _timesheetProjectRepository.GetTimesheetUserDetailsAsync(
            userId,
            clock.Today,
            cancellationToken);

        // The procedure reads from dbo.Timesheet_Users_Project_setup, so a row
        // IS an assignment: no rows means the user has no live one. That
        // covers a user who was never put on a project, one whose every
        // assignment has been removed, and one who does not exist at all -
        // the result cannot tell them apart, so they share this 404.
        if (rows.Count == 0)
        {
            throw NotFoundException.For("Timesheet user", userId);
        }

        var projects = rows
            .Select(row => row.ToUserProjectResponse(
                row.CurrentSheetStatusId is { } statusId ? ProjectSheetStatus.NameOf(statusId) : null))
            .ToList();

        var details = rows[0].ToUserDetailsResponse(projects);
        details.IsOnLeave = (await GetUsersOnLeaveTodayAsync(null, userId, cancellationToken)).Contains(userId);

        return details;
    }

    public async Task<IReadOnlyList<TimesheetHolidaySetupResponse>> GetHolidaySetupListAsync(
        int? organizationId,
        int? projectId,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (organizationId < 0)
        {
            failures["orgID"] = new[] { "orgID must be greater than 0, or left out." };
        }

        if (projectId < 0)
        {
            failures["projectID"] = new[] { "projectID must be greater than 0, or left out." };
        }

        // Null and 0 both mean "not filtered". With neither filter the whole
        // table would come back, across every organisation - refused.
        var organizationFilter = organizationId is > 0 ? organizationId : null;
        var projectFilter = projectId is > 0 ? projectId : null;

        if (failures.Count == 0 && organizationFilter is null && projectFilter is null)
        {
            failures["orgID"] = new[] { "orgID or projectID is required." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var holidays = await _timesheetProjectRepository.GetHolidaySetupListAsync(
            organizationFilter,
            projectFilter,
            cancellationToken);

        return holidays.Select(holiday => holiday.ToResponse()).ToList();
    }

    public async Task<TimesheetHolidaySetupResponse> SaveHolidaySetupAsync(
        TimesheetHolidaySetupSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in one
        // 400, keyed on the field names it sent.
        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetHolidaySetupId < 0)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.TimesheetHolidaySetupId)] = new[]
            {
                "TimesheetHolidaySetupId must be 0 (or left out) to add a holiday, or the id of the holiday to edit."
            };
        }

        if (request.HolidayDate is null)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.HolidayDate)] = new[] { "HolidayDate is required." };
        }

        if (description?.Length > HolidayDescriptionMaximumLength)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.Description)] = new[]
            {
                $"Description must be {HolidayDescriptionMaximumLength} characters or fewer."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.CountryId <= 0)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.CountryId)] = new[]
            {
                "CountryId must be greater than 0, or left out."
            };
        }

        if (request.ClientId <= 0)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.ClientId)] = new[]
            {
                "ClientId must be greater than 0, or left out."
            };
        }

        if (request.ProjectId <= 0)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.ProjectId)] = new[]
            {
                "ProjectId must be greater than 0, or left out."
            };
        }

        if (request.CreatedBy <= 0)
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.CreatedBy)] = new[]
            {
                "CreatedBy is required: the row records who created it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database. No foreign key protects any of these columns, and
        // the procedure checks none of them, so a wrong id would be saved as is.
        if (request.CountryId is { } countryId
            && !await _timesheetProjectRepository.CountryExistsAsync(countryId, cancellationToken))
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.CountryId)] = new[]
            {
                "The selected country does not exist."
            };
        }

        if (request.ClientId is { } clientId
            && !await _timesheetProjectRepository.ClientExistsAsync(clientId, request.OrganizationId, cancellationToken))
        {
            failures[nameof(TimesheetHolidaySetupSaveRequest.ClientId)] = new[]
            {
                "The selected client does not exist in your organization or has been removed."
            };
        }

        if (request.ProjectId is { } projectId)
        {
            var project = await _timesheetProjectRepository.GetByIdAsync(projectId, cancellationToken);

            if (project is null || project.OrganizationId != request.OrganizationId)
            {
                failures[nameof(TimesheetHolidaySetupSaveRequest.ProjectId)] = new[]
                {
                    "The selected project does not exist in your organization."
                };
            }
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Null and 0 both mean "add" - a negative id was refused above.
        var timesheetHolidaySetupId = request.TimesheetHolidaySetupId is > 0 ? request.TimesheetHolidaySetupId : null;

        // Only an edit can come back empty: the holiday it names does not
        // exist, is deleted, or belongs to another organisation.
        var saved = await _timesheetProjectRepository.SaveHolidaySetupAsync(
                timesheetHolidaySetupId,
                request.HolidayDate!.Value.Date,
                description,
                request.OrganizationId,
                request.CountryId,
                request.ClientId,
                request.ProjectId,
                request.CreatedBy,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("Holiday", timesheetHolidaySetupId ?? 0);

        _logger.LogInformation(
            "Holiday {TimesheetHolidaySetupId} {Action} for organization {OrganizationId} by user {UserId}.",
            saved.TimesheetHolidaySetupId,
            timesheetHolidaySetupId is null ? "added" : "updated",
            request.OrganizationId,
            request.CreatedBy);

        return saved.ToResponse();
    }

    public async Task DeleteHolidaySetupAsync(
        TimesheetHolidaySetupDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetHolidaySetupId <= 0)
        {
            failures[nameof(TimesheetHolidaySetupDeleteRequest.TimesheetHolidaySetupId)] = new[]
            {
                "TimesheetHolidaySetupId is required and must be greater than 0."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetHolidaySetupDeleteRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository hides deleted holidays, so one deleted already is a
        // 404 rather than a silent success.
        var holiday = await _timesheetProjectRepository.GetHolidaySetupForUpdateAsync(
                request.TimesheetHolidaySetupId,
                request.OrganizationId,
                cancellationToken)
            ?? throw NotFoundException.For("Holiday", request.TimesheetHolidaySetupId);

        // A soft delete, never a DELETE statement: the row stays, and the
        // entity's query filter and both holiday procedures stop returning it.
        // The table has no delete date or "deleted by" column to stamp.
        holiday.IsDelete = true;

        await _timesheetProjectRepository.UpdateHolidaySetupAsync(holiday, cancellationToken);

        _logger.LogInformation(
            "Holiday {TimesheetHolidaySetupId} of organization {OrganizationId} soft-deleted.",
            holiday.TimesheetHolidaySetupId,
            holiday.OrganizationId);
    }

    public async Task<IReadOnlyList<TimesheetWeekendSetupResponse>> GetWeekendSetupListAsync(
        int? organizationId,
        int? projectId,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (organizationId < 0)
        {
            failures["orgID"] = new[] { "orgID must be greater than 0, or left out." };
        }

        if (projectId < 0)
        {
            failures["projectID"] = new[] { "projectID must be greater than 0, or left out." };
        }

        // Null and 0 both mean "not filtered". With neither filter the whole
        // table would come back, across every organisation - refused.
        var organizationFilter = organizationId is > 0 ? organizationId : null;
        var projectFilter = projectId is > 0 ? projectId : null;

        if (failures.Count == 0 && organizationFilter is null && projectFilter is null)
        {
            failures["orgID"] = new[] { "orgID or projectID is required." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var setups = await _timesheetProjectRepository.GetWeekendSetupListAsync(
            organizationFilter,
            projectFilter,
            cancellationToken);

        return setups.Select(setup => setup.ToResponse()).ToList();
    }

    public async Task<TimesheetWeekendSetupResponse> SaveWeekendSetupAsync(
        TimesheetWeekendSetupSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in one
        // 400, keyed on the field names it sent.
        var failures = new Dictionary<string, string[]>();

        if (request.TimeSheetWeekendSetupId < 0)
        {
            failures[nameof(TimesheetWeekendSetupSaveRequest.TimeSheetWeekendSetupId)] = new[]
            {
                "TimeSheetWeekendSetupId must be 0 (or left out) to add a setup, or the id of the setup to edit."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetWeekendSetupSaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.ClientId <= 0)
        {
            failures[nameof(TimesheetWeekendSetupSaveRequest.ClientId)] = new[]
            {
                "ClientId must be greater than 0, or left out."
            };
        }

        if (request.ProjectId <= 0)
        {
            failures[nameof(TimesheetWeekendSetupSaveRequest.ProjectId)] = new[]
            {
                "ProjectId is required and must be greater than 0."
            };
        }

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetWeekendSetupSaveRequest.UserId)] = new[]
            {
                "UserId is required: the row records who created or last updated it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database. No foreign key protects any of these columns, and
        // the procedure checks none of them, so a wrong id would be saved as is.
        if (request.ClientId is { } clientId
            && !await _timesheetProjectRepository.ClientExistsAsync(clientId, request.OrganizationId, cancellationToken))
        {
            failures[nameof(TimesheetWeekendSetupSaveRequest.ClientId)] = new[]
            {
                "The selected client does not exist in your organization or has been removed."
            };
        }

        var project = await _timesheetProjectRepository.GetByIdAsync(request.ProjectId, cancellationToken);

        if (project is null || project.OrganizationId != request.OrganizationId)
        {
            failures[nameof(TimesheetWeekendSetupSaveRequest.ProjectId)] = new[]
            {
                "The selected project does not exist in your organization."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Null and 0 both mean "add" - a negative id was refused above.
        var timeSheetWeekendSetupId = request.TimeSheetWeekendSetupId is > 0 ? request.TimeSheetWeekendSetupId : null;

        // One setup per project. The setup being edited is excluded, so an
        // edit that keeps its project is not a conflict with itself. The
        // procedure checks again under a lock, for two saves racing.
        if (await _timesheetProjectRepository.WeekendSetupExistsForProjectAsync(
                request.ProjectId,
                timeSheetWeekendSetupId ?? 0,
                cancellationToken))
        {
            throw new ConflictException(
                "This project already has a weekend setup. Please edit the existing one instead.");
        }

        // Only an edit can come back empty: the setup it names does not
        // exist, is deleted, or belongs to another organisation.
        var saved = await _timesheetProjectRepository.SaveWeekendSetupAsync(
                timeSheetWeekendSetupId,
                request.OrganizationId,
                request.ClientId,
                request.ProjectId,
                request.IsMondayWeekend,
                request.IsTuesdayWeekend,
                request.IsWednesdayWeekend,
                request.IsThursdayWeekend,
                request.IsFridayWeekend,
                request.IsSaturdayWeekend,
                request.IsSundayWeekend,
                request.UserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("Weekend setup", timeSheetWeekendSetupId ?? 0);

        _logger.LogInformation(
            "Weekend setup {TimeSheetWeekendSetupId} {Action} for project {ProjectId} of organization {OrganizationId} by user {UserId}.",
            saved.TimeSheetWeekendSetupId,
            timeSheetWeekendSetupId is null ? "added" : "updated",
            request.ProjectId,
            request.OrganizationId,
            request.UserId);

        return saved.ToResponse();
    }

    public async Task DeleteWeekendSetupAsync(
        TimesheetWeekendSetupDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.TimeSheetWeekendSetupId <= 0)
        {
            failures[nameof(TimesheetWeekendSetupDeleteRequest.TimeSheetWeekendSetupId)] = new[]
            {
                "TimeSheetWeekendSetupId is required and must be greater than 0."
            };
        }

        if (request.DeletedBy <= 0)
        {
            failures[nameof(TimesheetWeekendSetupDeleteRequest.DeletedBy)] = new[]
            {
                "DeletedBy is required: a soft delete records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository hides deleted setups, so one deleted already is a
        // 404 - never re-stamped over the first DeletedDate.
        var setup = await _timesheetProjectRepository.GetWeekendSetupForUpdateAsync(
                request.TimeSheetWeekendSetupId,
                cancellationToken)
            ?? throw NotFoundException.For("Weekend setup", request.TimeSheetWeekendSetupId);

        // A soft delete, never a DELETE statement: the row stays, and the
        // entity's query filter and both weekend procedures stop returning it.
        setup.IsDelete = true;
        setup.DeletedDate = _dateTimeProvider.UtcNow;
        setup.DeletedBy = request.DeletedBy;

        await _timesheetProjectRepository.UpdateWeekendSetupAsync(setup, cancellationToken);

        _logger.LogInformation(
            "Weekend setup {TimeSheetWeekendSetupId} of project {ProjectId} soft-deleted by user {DeletedBy}.",
            setup.TimeSheetWeekendSetupId,
            setup.ProjectId,
            request.DeletedBy);
    }

    public async Task<IReadOnlyList<TimesheetRoleAssignmentResponse>> GetRoleAssignmentListAsync(
        int? organizationId,
        int? userId,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (organizationId < 0)
        {
            failures["orgID"] = new[] { "orgID must be greater than 0, or left out." };
        }

        if (userId < 0)
        {
            failures["userID"] = new[] { "userID must be greater than 0, or left out." };
        }

        // Null and 0 both mean "not filtered". With neither filter the whole
        // table would come back, across every organisation - refused.
        var organizationFilter = organizationId is > 0 ? organizationId : null;
        var userFilter = userId is > 0 ? userId : null;

        if (failures.Count == 0 && organizationFilter is null && userFilter is null)
        {
            failures["orgID"] = new[] { "orgID or userID is required." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var assignments = await _timesheetProjectRepository.GetRoleAssignmentListAsync(
            organizationFilter,
            userFilter,
            cancellationToken);

        return assignments.Select(assignment => assignment.ToResponse()).ToList();
    }

    public async Task<TimesheetRoleAssignmentResponse> SaveRoleAssignmentAsync(
        TimesheetRoleAssignmentSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in one
        // 400, keyed on the field names it sent.
        var failures = new Dictionary<string, string[]>();

        if (request.AssignmentId < 0)
        {
            failures[nameof(TimesheetRoleAssignmentSaveRequest.AssignmentId)] = new[]
            {
                "AssignmentId must be 0 (or left out) to add an assignment, or the id of the assignment to edit."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetRoleAssignmentSaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetRoleAssignmentSaveRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (request.LoginUserId <= 0)
        {
            failures[nameof(TimesheetRoleAssignmentSaveRequest.LoginUserId)] = new[]
            {
                "LoginUserId is required: the row records who created or last updated it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database. No foreign key protects UserID, and the procedure
        // does not check it, so a wrong id would be saved as is.
        if (!await _timesheetProjectRepository.UserExistsAsync(request.UserId, request.OrganizationId, cancellationToken))
        {
            throw new ValidationException(
                nameof(TimesheetRoleAssignmentSaveRequest.UserId),
                "The selected user is not an active user of your organization.");
        }

        // Null and 0 both mean "add" - a negative id was refused above.
        var assignmentId = request.AssignmentId is > 0 ? request.AssignmentId : null;

        // One assignment per user. The assignment being edited is excluded,
        // so an edit that keeps its user is not a conflict with itself. The
        // procedure checks again under a lock, for two saves racing.
        if (await _timesheetProjectRepository.RoleAssignmentExistsForUserAsync(
                request.UserId,
                assignmentId ?? 0,
                cancellationToken))
        {
            throw new ConflictException(
                "This user already has a user access setup. Please edit the existing one instead.");
        }

        // Only an edit can come back empty: the assignment it names does not
        // exist.
        var saved = await _timesheetProjectRepository.SaveRoleAssignmentAsync(
                assignmentId,
                request.UserId,
                request.IsClientSetup,
                request.IsProject,
                request.IsProjectBudget,
                request.IsProjectCategory,
                request.IsStatusSetup,
                request.IsRoleSetup,
                request.IsUserSetup,
                request.IsTimeLog,
                request.IsViewTimesheet,
                request.IsUserLeaveApply,
                request.IsLeaveSetup,
                request.IsLeaveAssignmentUser,
                request.IsLeaveApproveReject,
                request.IsReportView,
                request.IsWeekendSetup,
                request.IsHolidaySetup,
                request.LoginUserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("User access setup", assignmentId ?? 0);

        _logger.LogInformation(
            "User access setup {AssignmentId} {Action} for user {UserId} by user {LoginUserId}.",
            saved.AssignmentId,
            assignmentId is null ? "added" : "updated",
            request.UserId,
            request.LoginUserId);

        return saved.ToResponse();
    }

    public async Task DeleteRoleAssignmentAsync(
        TimesheetRoleAssignmentDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.AssignmentId <= 0)
        {
            throw new ValidationException(
                nameof(TimesheetRoleAssignmentDeleteRequest.AssignmentId),
                "AssignmentId is required and must be greater than 0.");
        }

        var assignment = await _timesheetProjectRepository.GetRoleAssignmentForUpdateAsync(
                request.AssignmentId,
                cancellationToken)
            ?? throw NotFoundException.For("User access setup", request.AssignmentId);

        // A hard delete: the table has no soft-delete column.
        await _timesheetProjectRepository.DeleteRoleAssignmentAsync(assignment, cancellationToken);

        _logger.LogInformation(
            "User access setup {AssignmentId} of user {UserId} deleted.",
            assignment.AssignmentId,
            assignment.UserId);
    }

    #region Project Time Log

    /// <summary>The prefix of every generated project sheet code.</summary>
    private const string ProjectSheetCodePrefix = "PSHT";

    /// <summary>The digits the first code uses, which makes it <c>PSHT0001</c> rather than <c>PSHT1</c>.</summary>
    private const int ProjectSheetCodeMinimumDigits = 4;

    /// <summary><c>dbo.TimesheetProjectSubmission.SheetSubmissionCode</c> is <c>nvarchar(20)</c>.</summary>
    private const int ProjectSheetCodeMaximumLength = 20;

    public async Task<IReadOnlyList<TimesheetProjectTimeLogResponse>> GetProjectTimeLogListAsync(
        int userId,
        int? projectId,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (userId <= 0)
        {
            failures["userID"] = new[] { "userID is required and must be greater than 0." };
        }

        if (projectId < 0)
        {
            failures["projectID"] = new[] { "projectID must be greater than 0, or left out." };
        }

        if (fromDate is not null && toDate is not null && toDate.Value.Date < fromDate.Value.Date)
        {
            failures["toDate"] = new[] { "toDate must not be before fromDate." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Null and 0 both mean "every project".
        var timeLogs = await _timesheetProjectRepository.GetProjectTimeLogListAsync(
            userId,
            projectId is > 0 ? projectId : null,
            fromDate?.Date,
            toDate?.Date,
            cancellationToken);

        // Each day's submission period, from its project's start date and
        // frequency. A project since stripped of either has no period to give.
        var projects = (await _timesheetProjectRepository.GetListByIdsAsync(
                timeLogs.Select(timeLog => timeLog.ProjectId).Distinct().ToList(),
                cancellationToken))
            .ToDictionary(project => project.ProjectId);

        // Each day's sheet status. A period with no sheet has not been
        // submitted, so it is Pending.
        var sheetCodes = timeLogs
            .Select(timeLog => timeLog.SheetSubmissionCode)
            .Where(code => !string.IsNullOrEmpty(code))
            .Distinct()
            .ToList();

        var sheetStatuses = sheetCodes.Count == 0
            ? new Dictionary<(int ProjectId, string Code), int>()
            : (await _timesheetProjectRepository.GetProjectSubmissionListByCodesAsync(
                    userId,
                    sheetCodes,
                    cancellationToken))
                // Oldest first, should duplicates ever exist, as the submit reads them.
                .OrderBy(submission => submission.TimesheetProjectSubmissionId)
                .GroupBy(submission => (submission.ProjectId, Code: submission.SheetSubmissionCode))
                .ToDictionary(group => group.Key, group => group.First().StatusId);

        // One working calendar per project, read in two queries for all of them
        // together rather than one pair per row. Holidays are the user's, as on
        // the save: this read is about one user.
        var calendars = await ProjectCalendarsAsync(
            projects.Values,
            userId,
            timeLogs.Count == 0 ? null : timeLogs.Min(timeLog => timeLog.LogDate.Date),
            timeLogs.Count == 0 ? null : timeLogs.Max(timeLog => timeLog.LogDate.Date),
            cancellationToken);

        return timeLogs
            .Select(timeLog =>
            {
                var statusId = sheetStatuses.TryGetValue(
                    (timeLog.ProjectId, timeLog.SheetSubmissionCode),
                    out var sheetStatusId)
                    ? sheetStatusId
                    : Constants.TimesheetProjectSubmission.Status.Pending;
                var statusName = ProjectSheetStatus.NameOf(statusId);

                if (projects.TryGetValue(timeLog.ProjectId, out var project)
                    && project.StartDate is { } projectStartDate
                    && project.SubmissionFrequency is { } submissionFrequency
                    && ProjectSubmissionPeriod.Frequencies.Contains(submissionFrequency)
                    && timeLog.LogDate.Date >= projectStartDate.Date
                    && ProjectSubmissionPeriod.Of(
                        timeLog.LogDate.Date,
                        projectStartDate.Date,
                        project.EndDate,
                        submissionFrequency,
                        calendars.TryGetValue(project.ProjectId, out var calendar)
                            ? calendar
                            : ProjectWorkingCalendar.EveryDay) is { } period)
                {
                    return timeLog.ToResponse(period.Start, period.End, statusId, statusName);
                }

                // No period to show: the project has no start date or frequency,
                // the entry predates the project, or - for an entry written
                // before a day became a weekend day or a holiday - the block it
                // falls in no longer has a working day in it.
                return timeLog.ToResponse(null, null, statusId, statusName);
            })
            .ToList();
    }

    /// <summary>
    /// The working calendar of each of these projects, keyed by project id,
    /// covering <paramref name="fromDate"/> to <paramref name="toDate"/>.
    /// <para>
    /// Two queries for every project together: the weekend setups of the
    /// organisations involved, and their holidays in that span. Which row
    /// applies to which project is then decided in memory, so a list of a
    /// hundred entries does not become a hundred pairs of queries.
    /// </para>
    /// </summary>
    /// <param name="userId">
    /// Whose holidays to apply - a holiday may name a country, and the user's
    /// is what decides whether it covers them.
    /// </param>
    private async Task<IReadOnlyDictionary<int, ProjectWorkingCalendar>> ProjectCalendarsAsync(
        IReadOnlyCollection<TimesheetProject> projects,
        int userId,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken)
    {
        var organizationIds = projects
            .Where(project => project.OrganizationId is not null)
            .Select(project => project.OrganizationId!.Value)
            .Distinct()
            .ToList();

        if (organizationIds.Count == 0 || fromDate is not { } from || toDate is not { } to)
        {
            return new Dictionary<int, ProjectWorkingCalendar>();
        }

        var user = await _timesheetProjectRepository.GetUserByIdAsync(userId, cancellationToken);

        var weekendSetups = await _timesheetProjectRepository.GetWeekendSetupsForOrganizationsAsync(
            organizationIds,
            cancellationToken);

        // Widened to whole calendar blocks at both ends, because a period is
        // trimmed from days that may lie outside the entries' own span.
        var holidays = await _timesheetProjectRepository.GetHolidaysForOrganizationsAsync(
            organizationIds,
            from.AddDays(-DaysAroundForHolidays),
            to.AddDays(DaysAroundForHolidays),
            cancellationToken);

        return projects
            .Where(project => project.OrganizationId is not null)
            .ToDictionary(
                project => project.ProjectId,
                project => ProjectWorkingCalendar.For(
                    project.OrganizationId!.Value,
                    project.ProjectId,
                    project.ClientId,
                    user?.CountryId,
                    weekendSetups,
                    holidays));
    }

    /// <summary>
    /// How far either side of the days in hand holidays are read for, so that a
    /// period trimmed outwards from its entries still sees them. A month is the
    /// longest block there is, so 31 days covers every case.
    /// </summary>
    private const int DaysAroundForHolidays = 31;

    public async Task<TimesheetProjectTimeLogResponse> SaveProjectTimeLogAsync(
        TimesheetProjectTimeLogSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule on the payload itself is checked before anything is read,
        // and every failure is reported together.
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetProjectTimeLogId < 0)
        {
            failures[nameof(TimesheetProjectTimeLogSaveRequest.TimesheetProjectTimeLogId)] = new[]
            {
                "TimesheetProjectTimeLogId must be 0 to add a new entry, or the id of the entry to edit."
            };
        }

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetProjectTimeLogSaveRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (request.ProjectId <= 0)
        {
            failures[nameof(TimesheetProjectTimeLogSaveRequest.ProjectId)] = new[]
            {
                "ProjectId is required and must be greater than 0."
            };
        }

        if (request.LogDate == default)
        {
            failures[nameof(TimesheetProjectTimeLogSaveRequest.LogDate)] = new[]
            {
                "LogDate is required."
            };
        }

        if (request.HoursLogged <= 0)
        {
            failures[nameof(TimesheetProjectTimeLogSaveRequest.HoursLogged)] = new[]
            {
                "HoursLogged is required and must be greater than 0."
            };
        }
        if (request.AddedBy <= 0)
        {
            failures[nameof(TimesheetProjectTimeLogSaveRequest.AddedBy)] = new[]
            {
                "AddedBy is required: the entry records who created or last updated it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var logDate = request.LogDate.Date;
        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        var project = await _timesheetProjectRepository.GetByIdAsync(request.ProjectId, cancellationToken)
            ?? throw new ValidationException(
                nameof(TimesheetProjectTimeLogSaveRequest.ProjectId),
                "The selected project does not exist.");

        // The start date and frequency give the submission period the day is
        // in, and so its sheet code; OrganizationID is NOT NULL on the time log.
        var (projectStartDate, submissionFrequency, organizationId) = RequireSubmissionSetup(project);

        if (logDate < projectStartDate)
        {
            throw new ValidationException(
                nameof(TimesheetProjectTimeLogSaveRequest.LogDate),
                $"LogDate must not be before the project's start date, {projectStartDate:yyyy-MM-dd}.");
        }

        if (project.EndDate is { } projectEndDate && logDate > projectEndDate.Date)
        {
            throw new ValidationException(
                nameof(TimesheetProjectTimeLogSaveRequest.LogDate),
                $"LogDate must not be after the project's end date, {projectEndDate:yyyy-MM-dd}.");
        }

        // One read of the assignment, which answers two questions: is the user
        // on this project at all, and has an administrator blocked their time
        // logging on it.
        var assignment = await _timesheetProjectRepository.GetUserProjectSetupAsync(
                request.UserId,
                request.ProjectId,
                cancellationToken)
            ?? throw new ValidationException(
                nameof(TimesheetProjectTimeLogSaveRequest.ProjectId),
                "This user is not assigned to the selected project.");

        RequireTimeLogIsEnabled(assignment, request.UserId, request.ProjectId);

        // No time on a day off - whenever it is logged, before or after.
        await RequireNotOnLeaveAsync(request.UserId, logDate, cancellationToken);

        // The calendar of the block this day falls in - its weekend days and
        // the holidays covering this user - which is what trims the period.
        var user = await _timesheetProjectRepository.GetUserByIdAsync(request.UserId, cancellationToken);
        var (blockStart, blockEnd) = ProjectSubmissionPeriod.BlockOf(logDate, submissionFrequency);

        var calendar = await ProjectCalendarAsync(
            project,
            organizationId,
            user?.CountryId,
            blockStart,
            blockEnd,
            cancellationToken);

        // A weekend day or a holiday belongs to no period, so time logged there
        // would sit on no sheet.
        RequireWorkingDay(calendar, logDate);

        var (periodStartDate, periodEndDate) = RequirePeriod(
            logDate,
            projectStartDate,
            project.EndDate,
            submissionFrequency,
            calendar);

        // A submitted or approved period is closed; a rejected one is open
        // again, and changing it leaves its sheet as it is until resubmitted.
        var submission = await _timesheetProjectRepository.GetProjectSubmissionForDateAsync(
            request.UserId,
            request.ProjectId,
            logDate,
            cancellationToken);

        RequireProjectSheetIsOpen(submission);

        var now = _dateTimeProvider.UtcNow;
        var isNewEntry = request.TimesheetProjectTimeLogId == 0;

        // The code is shared across the whole calendar block, not just the
        // trimmed period: an entry written before a day became a weekend day
        // still belongs to that week's sheet and already carries its code.
        var (blockStartDate, blockEndDate) = ProjectSubmissionPeriod.ClippedBlockOf(
            logDate,
            projectStartDate,
            project.EndDate,
            submissionFrequency);

        TimesheetProjectTimeLog timeLog;

        if (isNewEntry)
        {
            // An id of 0 always adds: a day may hold more than one entry.
            timeLog = new TimesheetProjectTimeLog
            {
                UserId = request.UserId,
                ProjectId = request.ProjectId,
                OrganizationId = organizationId,
                SheetSubmissionCode = await ProjectTimeLogSheetCodeAsync(
                    submission,
                    request.UserId,
                    request.ProjectId,
                    blockStartDate,
                    blockEndDate,
                    cancellationToken),
                LogDate = logDate,
                HoursLogged = request.HoursLogged,
                IsRemoteLog = request.IsRemoteLog,
                Description = description,
                IsDelete = 0,
                CreateDate = now,
                CreatedBy = request.AddedBy,
            };
        }
        else
        {
            // The repository hides deleted entries, so one already removed is
            // a 404 rather than a silent resurrection.
            timeLog = await _timesheetProjectRepository.GetProjectTimeLogForUpdateAsync(
                    request.TimesheetProjectTimeLogId,
                    cancellationToken)
                ?? throw NotFoundException.For("Time log", request.TimesheetProjectTimeLogId);

            if (timeLog.UserId != request.UserId)
            {
                throw new BusinessException(
                    "This time entry belongs to another user, so it cannot be changed.");
            }

            if (timeLog.ProjectId != request.ProjectId)
            {
                throw new BusinessException(
                    "This time entry is on a different project, and a time entry cannot be moved from one project " +
                    "to another.");
            }

            // Moving an entry to another day: the period it leaves must be
            // open too, and the day it joins takes that period's sheet code.
            if (timeLog.LogDate.Date != logDate)
            {
                RequireProjectSheetIsOpen(await _timesheetProjectRepository.GetProjectSubmissionForDateAsync(
                    timeLog.UserId,
                    timeLog.ProjectId,
                    timeLog.LogDate,
                    cancellationToken));

                timeLog.LogDate = logDate;
                timeLog.SheetSubmissionCode = await ProjectTimeLogSheetCodeAsync(
                    submission,
                    request.UserId,
                    request.ProjectId,
                    blockStartDate,
                    blockEndDate,
                    cancellationToken);
            }

            // An edit states the entry's hours; it does not add to them.
            timeLog.HoursLogged = request.HoursLogged;

            // A value sent replaces the entry's; one left out leaves it.
            if (request.IsRemoteLog is not null)
            {
                timeLog.IsRemoteLog = request.IsRemoteLog;
            }

            if (description is not null)
            {
                timeLog.Description = description;
            }

            timeLog.UpdateDate = now;
            timeLog.UpdatedBy = request.AddedBy;
        }

        var saved = await _timesheetProjectRepository.SaveProjectTimeLogAsync(timeLog, cancellationToken);

        _logger.LogInformation(
            "Project time log {TimesheetProjectTimeLogId} {Action} for user {UserId} on project {ProjectId}: " +
            "{HoursLogged} hours on {LogDate:yyyy-MM-dd}, sheet {SheetSubmissionCode}, by user {AddedBy}.",
            saved.TimesheetProjectTimeLogId,
            isNewEntry ? "added" : "updated",
            request.UserId,
            request.ProjectId,
            saved.HoursLogged,
            logDate,
            saved.SheetSubmissionCode,
            request.AddedBy);

        // The period was checked open above: no sheet yet (Pending) or Rejected.
        var savedStatusId = submission?.StatusId ?? Constants.TimesheetProjectSubmission.Status.Pending;

        return saved.ToResponse(
            periodStartDate,
            periodEndDate,
            savedStatusId,
            ProjectSheetStatus.NameOf(savedStatusId));
    }

    /// <summary>
    /// Everything about one user's day on one project that decides whether
    /// time may be logged there, and where it goes: the project's
    /// organisation, the submission period the day is in, that period's sheet
    /// if it has one, and the calendar block whose sheet code it shares.
    /// </summary>
    private sealed record ProjectTimeLogDay(
        int OrganizationId,
        DateTime PeriodStartDate,
        DateTime PeriodEndDate,
        TimesheetProjectSubmission? Submission,
        DateTime BlockStartDate,
        DateTime BlockEndDate);

    /// <summary>
    /// The rules that decide whether <paramref name="userId"/> may log time on
    /// <paramref name="projectId"/> on <paramref name="logDate"/>, for the
    /// selfie check-in and check-out: the same checks, in the same order, as
    /// <see cref="SaveProjectTimeLogAsync"/> makes inline, so time logged by
    /// selfie is held to the same rules as time logged on the web.
    /// </summary>
    /// <param name="logDateField">The request field a date failure is reported against.</param>
    /// <exception cref="ValidationException">
    /// No such project, the user is not on it, or the day is outside its dates.
    /// </exception>
    /// <exception cref="BusinessException">
    /// The project has no submission setup, time logging is disabled, the day
    /// is leave, a weekend day or a holiday, or its period is submitted or
    /// approved.
    /// </exception>
    private async Task<ProjectTimeLogDay> RequireProjectTimeLogDayAsync(
        int userId,
        int projectId,
        DateTime logDate,
        string logDateField,
        CancellationToken cancellationToken)
    {
        var project = await _timesheetProjectRepository.GetByIdAsync(projectId, cancellationToken)
            ?? throw new ValidationException(
                nameof(TimesheetProjectTimeLogSaveRequest.ProjectId),
                "The selected project does not exist.");

        // The start date and frequency give the submission period the day is
        // in, and so its sheet code; OrganizationID is NOT NULL on the time log.
        var (projectStartDate, submissionFrequency, organizationId) = RequireSubmissionSetup(project);

        if (logDate < projectStartDate)
        {
            throw new ValidationException(
                logDateField,
                $"LogDate must not be before the project's start date, {projectStartDate:yyyy-MM-dd}.");
        }

        if (project.EndDate is { } projectEndDate && logDate > projectEndDate.Date)
        {
            throw new ValidationException(
                logDateField,
                $"LogDate must not be after the project's end date, {projectEndDate:yyyy-MM-dd}.");
        }

        // One read of the assignment, which answers two questions: is the user
        // on this project at all, and has an administrator blocked their time
        // logging on it.
        var assignment = await _timesheetProjectRepository.GetUserProjectSetupAsync(
                userId,
                projectId,
                cancellationToken)
            ?? throw new ValidationException(
                nameof(TimesheetProjectTimeLogSaveRequest.ProjectId),
                "This user is not assigned to the selected project.");

        RequireTimeLogIsEnabled(assignment, userId, projectId);

        // No time on a day off - whenever it is logged, before or after.
        await RequireNotOnLeaveAsync(userId, logDate, cancellationToken);

        // The calendar of the block this day falls in - its weekend days and
        // the holidays covering this user - which is what trims the period.
        var user = await _timesheetProjectRepository.GetUserByIdAsync(userId, cancellationToken);
        var (blockStart, blockEnd) = ProjectSubmissionPeriod.BlockOf(logDate, submissionFrequency);

        var calendar = await ProjectCalendarAsync(
            project,
            organizationId,
            user?.CountryId,
            blockStart,
            blockEnd,
            cancellationToken);

        // A weekend day or a holiday belongs to no period, so time logged there
        // would sit on no sheet.
        RequireWorkingDay(calendar, logDate);

        var (periodStartDate, periodEndDate) = RequirePeriod(
            logDate,
            projectStartDate,
            project.EndDate,
            submissionFrequency,
            calendar);

        // A submitted or approved period is closed; a rejected one is open
        // again, and changing it leaves its sheet as it is until resubmitted.
        var submission = await _timesheetProjectRepository.GetProjectSubmissionForDateAsync(
            userId,
            projectId,
            logDate,
            cancellationToken);

        RequireProjectSheetIsOpen(submission);

        // The code is shared across the whole calendar block, not just the
        // trimmed period: an entry written before a day became a weekend day
        // still belongs to that week's sheet and already carries its code.
        var (blockStartDate, blockEndDate) = ProjectSubmissionPeriod.ClippedBlockOf(
            logDate,
            projectStartDate,
            project.EndDate,
            submissionFrequency);

        return new ProjectTimeLogDay(
            organizationId,
            periodStartDate,
            periodEndDate,
            submission,
            blockStartDate,
            blockEndDate);
    }

    public async Task DeleteProjectTimeLogAsync(
        TimesheetProjectTimeLogDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetProjectTimeLogId <= 0)
        {
            failures[nameof(TimesheetProjectTimeLogDeleteRequest.TimesheetProjectTimeLogId)] = new[]
            {
                "TimesheetProjectTimeLogId is required and must be greater than 0."
            };
        }

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetProjectTimeLogDeleteRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (request.AddedBy <= 0)
        {
            failures[nameof(TimesheetProjectTimeLogDeleteRequest.AddedBy)] = new[]
            {
                "AddedBy is required: a soft delete records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository hides deleted entries, so one deleted already is a
        // 404 - never re-stamped over the first DeletedDate.
        var timeLog = await _timesheetProjectRepository.GetProjectTimeLogForUpdateAsync(
                request.TimesheetProjectTimeLogId,
                cancellationToken)
            ?? throw NotFoundException.For("Time log", request.TimesheetProjectTimeLogId);

        if (timeLog.UserId != request.UserId)
        {
            throw new BusinessException(
                "This time entry belongs to another user, so it cannot be removed.");
        }

        RequireProjectSheetIsOpen(await _timesheetProjectRepository.GetProjectSubmissionForDateAsync(
            timeLog.UserId,
            timeLog.ProjectId,
            timeLog.LogDate,
            cancellationToken));

        // A soft delete: the row stays, and the query filter stops returning it.
        timeLog.IsDelete = 1;
        timeLog.DeletedDate = _dateTimeProvider.UtcNow;
        timeLog.DeletedBy = request.AddedBy;

        await _timesheetProjectRepository.SaveProjectTimeLogAsync(timeLog, cancellationToken);

        _logger.LogInformation(
            "Project time log {TimesheetProjectTimeLogId} of user {UserId} on project {ProjectId} for " +
            "{LogDate:yyyy-MM-dd} soft-deleted by user {AddedBy}.",
            timeLog.TimesheetProjectTimeLogId,
            timeLog.UserId,
            timeLog.ProjectId,
            timeLog.LogDate,
            request.AddedBy);
    }

    /// <summary>
    /// The sheet code of a user's time on a project in one submission period:
    /// the submitted sheet's code when the period has one; else the code
    /// already on any of their days in the period - a deleted day included,
    /// since its code is spent; else, for the period's first day or a blank
    /// sheet, the next code in the sequence. Every day of one user, project and
    /// period so shares one code with its sheet, whichever came first.
    /// </summary>
    private async Task<string> ProjectTimeLogSheetCodeAsync(
        TimesheetProjectSubmission? submission,
        int userId,
        int projectId,
        DateTime periodStartDate,
        DateTime periodEndDate,
        CancellationToken cancellationToken) =>
        submission?.SheetSubmissionCode
        ?? await _timesheetProjectRepository.GetProjectTimeLogSheetCodeForPeriodAsync(
            userId,
            projectId,
            periodStartDate,
            periodEndDate,
            cancellationToken)
        ?? NextProjectSheetCode(
            await _timesheetProjectRepository.GetLatestProjectSheetCodeAsync(cancellationToken));

    /// <summary>
    /// Refuses time on a day of the user's <b>approved</b> leave. Submitted and
    /// rejected leave do not count. The day is refused however early or late it
    /// is logged - on the day itself, or days after.
    /// <para>
    /// Leave is personal, so it is checked per user and is not part of the
    /// project's calendar: one person's leave does not shorten anybody else's
    /// submission period. Weekends and holidays, which do, are
    /// <see cref="RequireWorkingDay"/>'s job.
    /// </para>
    /// </summary>
    /// <exception cref="BusinessException">The day is approved leave.</exception>
    private async Task RequireNotOnLeaveAsync(
        int userId,
        DateTime logDate,
        CancellationToken cancellationToken)
    {
        // Approved is the lookup's row of that name; a lookup without one has
        // no approved leave to find.
        var approvedStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(
            LeaveStatusApprovedText,
            cancellationToken);

        if (approvedStatus is null)
        {
            return;
        }

        var leave = (await _timesheetProjectRepository.GetLeaveApplyOverlappingAsync(
                null,
                userId,
                approvedStatus.Value,
                logDate,
                logDate,
                cancellationToken))
            .FirstOrDefault(application => application.StartDate?.Date <= logDate
                                           && application.EndDate?.Date >= logDate);

        if (leave is not null)
        {
            throw new BusinessException(
                $"You are on approved leave on {logDate:yyyy-MM-dd} (leave from {leave.StartDate:yyyy-MM-dd} to " +
                $"{leave.EndDate:yyyy-MM-dd}), so no time can be logged that day.");
        }
    }

    /// <summary>
    /// Refuses anything on an assignment whose time logging an administrator
    /// has turned off - <c>IsTimeLogDisabled</c> = 1.
    /// <para>
    /// It stops the sheet being submitted as well as the time being logged: a
    /// switch that let the user hand in a period they are no longer allowed to
    /// record would put the sheet in front of an approver as a finished
    /// statement while the user could not finish it.
    /// </para>
    /// <para>
    /// <b>Only 1 disables.</b> 0 is the column's default and null is read
    /// exactly as 0, so an assignment written before the column existed is
    /// left working.
    /// </para>
    /// </summary>
    /// <exception cref="BusinessException">Time logging is turned off on the assignment.</exception>
    private static void RequireTimeLogIsEnabled(
        TimesheetUserProjectSetup assignment,
        int userId,
        int projectId)
    {
        // A business rule rather than a validation failure: the payload is
        // perfectly well formed, and it is the assignment that says no.
        if (assignment.IsTimeLogDisabled == TimeLogDisabled)
        {
            throw new BusinessException(
                "Time logging has been disabled by an administrator for this user on this project, so time " +
                "cannot be logged or changed and timesheets cannot be submitted.");
        }
    }

    /// <summary>
    /// Refuses time on a day the project is not worked on - one of its weekend
    /// days, or a holiday covering it for this user.
    /// <para>
    /// This is not merely a rule about tidiness: a submission period is trimmed
    /// to working days, so a weekend day belongs to no period and time logged
    /// there would sit on no sheet and never be submitted.
    /// </para>
    /// </summary>
    /// <exception cref="BusinessException">The day is a weekend day or a holiday.</exception>
    private static void RequireWorkingDay(ProjectWorkingCalendar calendar, DateTime logDate)
    {
        if (calendar.DescribeHoliday(logDate) is { } holiday)
        {
            throw new BusinessException(
                $"{logDate:yyyy-MM-dd} is {holiday}, so no time can be logged that day.");
        }

        if (calendar.IsWeekend(logDate))
        {
            throw new BusinessException(
                $"{logDate:yyyy-MM-dd} is a {logDate.DayOfWeek}, which is a weekend day on this project, " +
                "so no time can be logged that day.");
        }
    }

    /// <summary>
    /// Rejects a change to time in a period whose sheet is submitted or
    /// approved. No sheet, or a rejected one, is open.
    /// </summary>
    private static void RequireProjectSheetIsOpen(TimesheetProjectSubmission? submission)
    {
        if (submission?.StatusId is Constants.TimesheetProjectSubmission.Status.Submitted
            or Constants.TimesheetProjectSubmission.Status.Approved)
        {
            throw new BusinessException(
                $"The timesheet for {submission.PeriodStartDate:yyyy-MM-dd} to " +
                $"{submission.PeriodEndDate:yyyy-MM-dd} is " +
                $"{ProjectSheetStatus.NameOf(submission.StatusId).ToLowerInvariant()}, so its time can no longer " +
                "be added, changed or removed.");
        }
    }

    /// <summary>
    /// The user's clock, in the time zone of their timesheet setup. No setup,
    /// or a zone this system does not recognise, falls back to UTC - logged in
    /// the second case, as <c>TimeLogService</c> does, so the zone gets fixed.
    /// </summary>
    private async Task<EmployeeClock> ClockForUserAsync(int userId, CancellationToken cancellationToken)
    {
        var timeZone = await _timesheetProjectRepository.GetUserTimeZoneAsync(userId, cancellationToken);
        var zone = EmployeeClock.FindZone(timeZone);

        if (zone is null && !string.IsNullOrWhiteSpace(timeZone))
        {
            _logger.LogWarning(
                "Timesheet setup of user {UserId} names time zone {TimeZone}, which this system does not " +
                "recognise. Project timesheet periods are judged on UTC.",
                userId,
                timeZone);
        }

        return EmployeeClock.At(_dateTimeProvider.UtcNow, zone);
    }

    /// <summary>
    /// The time zone of the user's timesheet setup, or <see langword="null"/>
    /// for UTC - the zone <see cref="ClockForUserAsync"/> reads, for the
    /// selfie flow, which needs it for a past instant as well as for now.
    /// </summary>
    private async Task<TimeZoneInfo?> TimeZoneForUserAsync(int userId, CancellationToken cancellationToken)
    {
        var timeZone = await _timesheetProjectRepository.GetUserTimeZoneAsync(userId, cancellationToken);
        var zone = EmployeeClock.FindZone(timeZone);

        if (zone is null && !string.IsNullOrWhiteSpace(timeZone))
        {
            _logger.LogWarning(
                "Timesheet setup of user {UserId} names time zone {TimeZone}, which this system does not " +
                "recognise. Project timesheet periods are judged on UTC.",
                userId,
                timeZone);
        }

        return zone;
    }

    /// <summary>
    /// The project's start date, submission frequency and organisation.
    /// Without the first two there is no period to put a sheet in, and without
    /// the third no organisation to file it under.
    /// </summary>
    /// <exception cref="BusinessException">Any of the three is missing.</exception>
    private static (DateTime StartDate, int SubmissionFrequency, int OrganizationId) RequireSubmissionSetup(
        TimesheetProject project)
    {
        // Called out separately from the message below, because a project set
        // to submit every 15 days is configured - just not in a way periods can
        // express any more - and "needs a submission frequency" would send an
        // administrator looking for a value that is already there.
        if (project.SubmissionFrequency == Constants.TimesheetProject.SubmissionFrequency.FifteenDays)
        {
            throw new BusinessException(
                "This project is set to submit timesheets every 15 days, which is no longer supported. Please " +
                "ask an administrator to change it to weekly or monthly before time can be logged or submitted.");
        }

        if (project.StartDate is not { } startDate
            || project.SubmissionFrequency is not { } submissionFrequency
            || !ProjectSubmissionPeriod.Frequencies.Contains(submissionFrequency)
            || project.OrganizationId is not { } organizationId)
        {
            throw new BusinessException(
                "This project is missing a start date, a submission frequency or an organization. Please ask an " +
                "administrator to complete the project setup before time can be logged or submitted.");
        }

        return (startDate.Date, submissionFrequency, organizationId);
    }

    /// <summary>
    /// The project's working calendar for one user, covering
    /// <paramref name="fromDate"/> to <paramref name="toDate"/> - the weekend
    /// days configured for it and the holidays that fall in that span.
    /// <para>
    /// Built for a span rather than a day because every caller needs more than
    /// one day of it: a period is trimmed from both ends, and the ordering rule
    /// walks back over earlier periods.
    /// </para>
    /// </summary>
    /// <param name="countryId">
    /// The user's country, which decides which holidays apply to them. Null on
    /// a calendar that is about the project rather than a person.
    /// </param>
    private async Task<ProjectWorkingCalendar> ProjectCalendarAsync(
        TimesheetProject project,
        int organizationId,
        int? countryId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken cancellationToken)
    {
        var organizationIds = new[] { organizationId };

        var weekendSetups = await _timesheetProjectRepository.GetWeekendSetupsForOrganizationsAsync(
            organizationIds,
            cancellationToken);

        var holidays = await _timesheetProjectRepository.GetHolidaysForOrganizationsAsync(
            organizationIds,
            fromDate,
            toDate,
            cancellationToken);

        return ProjectWorkingCalendar.For(
            organizationId,
            project.ProjectId,
            project.ClientId,
            countryId,
            weekendSetups,
            holidays);
    }

    /// <summary>
    /// The period containing <paramref name="date"/>, or a refusal when there
    /// is none - every day of the block is a weekend day or a holiday, so there
    /// is no sheet for it.
    /// </summary>
    /// <exception cref="BusinessException">The block holds no working day.</exception>
    private static (DateTime StartDate, DateTime EndDate) RequirePeriod(
        DateTime date,
        DateTime projectStartDate,
        DateTime? projectEndDate,
        int submissionFrequency,
        ProjectWorkingCalendar calendar)
    {
        if (ProjectSubmissionPeriod.Of(date, projectStartDate, projectEndDate, submissionFrequency, calendar)
            is not { } period)
        {
            var (blockStart, blockEnd) = ProjectSubmissionPeriod.BlockOf(date, submissionFrequency);

            throw new BusinessException(
                $"{blockStart:yyyy-MM-dd} to {blockEnd:yyyy-MM-dd} has no working day on this project - every " +
                "day of it is a weekend day or a holiday - so it has no timesheet.");
        }

        return period;
    }

    /// <summary>
    /// Refuses to touch a period while an earlier one of the same user on the
    /// same project has never been submitted.
    /// <para>
    /// <b>Periods are accounted for in order.</b> A period counts as accounted
    /// for once a submission row overlaps it, whatever that row's status: the
    /// rule waits for the <i>submission</i>, not for the approver's decision,
    /// so a rejected sheet being corrected does not hold up the week after it.
    /// A period with no time at all still has to be submitted - as a blank
    /// sheet - because "nothing to report" is itself a statement the approver
    /// is waiting for.
    /// </para>
    /// <para>
    /// The chain starts at the user's <b>first entry</b> on the project, not at
    /// the project's start date, so someone added to a year-old project does
    /// not owe a year of blank sheets for time that was never theirs to log.
    /// Periods with no working day are skipped - they are not periods.
    /// </para>
    /// </summary>
    /// <param name="periodStartDate">The period being logged into or submitted.</param>
    /// <param name="action">What is being refused, for the message.</param>
    /// <exception cref="BusinessException">An earlier period has not been submitted.</exception>
    private static void RequireEarlierPeriodsSubmitted(
        TimesheetProject project,
        DateTime projectStartDate,
        int submissionFrequency,
        ProjectWorkingCalendar calendar,
        DateTime periodStartDate,
        IReadOnlyList<ProjectSubmittedPeriod> submittedPeriods,
        DateTime? firstLoggedDate,
        string action)
    {
        // Nothing logged and nothing submitted: this is the user's first period
        // on the project, so there is nothing before it to account for.
        if (firstLoggedDate is null && submittedPeriods.Count == 0)
        {
            return;
        }

        var cursor = ProjectSubmissionPeriod.BlockOf(
            ChainStartOf(projectStartDate, firstLoggedDate, submittedPeriods, periodStartDate),
            submissionFrequency).Start;

        // Bounded so malformed dates can never spin: a weekly project would
        // have to run for more than a century to reach this.
        for (var step = 0; step < MaximumPeriodsWalked && cursor < periodStartDate; step++)
        {
            if (ProjectSubmissionPeriod.Of(
                    cursor,
                    projectStartDate,
                    project.EndDate,
                    submissionFrequency,
                    calendar) is { } earlier
                && earlier.Start < periodStartDate
                && !submittedPeriods.Any(submitted => submitted.PeriodStartDate.Date <= earlier.End
                                                      && submitted.PeriodEndDate.Date >= earlier.Start))
            {
                throw new BusinessException(
                    $"The timesheet for {earlier.Start:yyyy-MM-dd} to {earlier.End:yyyy-MM-dd} has not been " +
                    $"submitted yet, so {action}. Submit that timesheet first - a period with no time on it is " +
                    "submitted as a blank timesheet.");
            }

            cursor = ProjectSubmissionPeriod.NextBlockStart(cursor, submissionFrequency);
        }
    }

    /// <summary>
    /// How many periods the ordering rule will walk before giving up. A weekly
    /// project reaches this after more than a century, so it is a guard against
    /// a nonsensical date rather than a real limit.
    /// </summary>
    private const int MaximumPeriodsWalked = 6000;

    /// <summary>
    /// The first day a user has to account for on a project: their earliest
    /// entry, or the earliest period they already have a sheet for, whichever
    /// comes first. Never before the project started, and never after
    /// <paramref name="date"/> itself.
    /// </summary>
    private static DateTime ChainStartOf(
        DateTime projectStartDate,
        DateTime? firstLoggedDate,
        IReadOnlyList<ProjectSubmittedPeriod> submittedPeriods,
        DateTime date)
    {
        var chainStart = firstLoggedDate?.Date ?? date.Date;

        foreach (var submitted in submittedPeriods)
        {
            if (submitted.PeriodStartDate.Date < chainStart)
            {
                chainStart = submitted.PeriodStartDate.Date;
            }
        }

        if (chainStart < projectStartDate)
        {
            chainStart = projectStartDate;
        }

        return chainStart > date.Date ? date.Date : chainStart;
    }

    /// <summary>
    /// The first day the working calendar has to cover for one save or submit:
    /// the start of the block the user's chain of periods begins in, because
    /// the ordering rule walks every period from there to the one in hand.
    /// </summary>
    private static DateTime CalendarStartFor(
        DateTime projectStartDate,
        DateTime? firstLoggedDate,
        IReadOnlyList<ProjectSubmittedPeriod> submittedPeriods,
        DateTime date,
        int submissionFrequency) =>
        ProjectSubmissionPeriod.BlockOf(
            ChainStartOf(projectStartDate, firstLoggedDate, submittedPeriods, date),
            submissionFrequency).Start;

    /// <summary>
    /// The code after <paramref name="latest"/>: <c>PSHT0001</c> when there is
    /// none, then <c>PSHT0002</c> and so on. Past <c>PSHT9999</c> the number
    /// simply grows a digit - <c>PSHT10000</c>.
    /// </summary>
    /// <exception cref="BusinessException">The code would not fit the column.</exception>
    private static string NextProjectSheetCode(string? latest)
    {
        // The repository only returns codes of exactly this shape. TryParse
        // all the same: starting over is better than throwing on data nobody
        // can correct.
        var number = latest is not null
                     && long.TryParse(
                         latest.Trim()[ProjectSheetCodePrefix.Length..],
                         NumberStyles.None,
                         CultureInfo.InvariantCulture,
                         out var parsed)
            ? parsed + 1
            : 1;

        var code = ProjectSheetCodePrefix
            + number.ToString(new string('0', ProjectSheetCodeMinimumDigits), CultureInfo.InvariantCulture);

        if (code.Length > ProjectSheetCodeMaximumLength)
        {
            throw new BusinessException(
                "A new timesheet number could not be generated. Please contact support.");
        }

        return code;
    }

    #endregion

    #region Project Time Sheet

    public async Task<IReadOnlyList<TimesheetProjectSheetResponse>> GetProjectSheetListAsync(
        int? userId,
        int? projectId,
        int? organizationId,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (userId < 0)
        {
            failures["userID"] = new[] { "userID must be greater than 0, or left out." };
        }

        if (projectId < 0)
        {
            failures["projectID"] = new[] { "projectID must be greater than 0, or left out." };
        }

        if (organizationId < 0)
        {
            failures["orgID"] = new[] { "orgID must be greater than 0, or left out." };
        }

        // Null and 0 both mean "not filtered". With no filter at all, every
        // sheet of every organisation would come back - refused.
        var userFilter = userId is > 0 ? userId : null;
        var projectFilter = projectId is > 0 ? projectId : null;
        var organizationFilter = organizationId is > 0 ? organizationId : null;

        if (failures.Count == 0 && userFilter is null && projectFilter is null && organizationFilter is null)
        {
            failures["userID"] = new[] { "userID, projectID or orgID is required." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // A sheet exists only once its period is submitted, so the stored rows
        // are the whole list: nothing is worked out for periods without one.
        var stored = await _timesheetProjectRepository.GetProjectSheetListAsync(
            userFilter,
            projectFilter,
            organizationFilter,
            cancellationToken);

        var projects = (await _timesheetProjectRepository.GetListByIdsAsync(
                stored.Select(sheet => sheet.ProjectId).Distinct().ToList(),
                cancellationToken))
            .ToDictionary(project => project.ProjectId);

        return stored
            .Select(sheet => sheet.ToResponse(
                projects.GetValueOrDefault(sheet.ProjectId),
                ProjectSheetStatus.NameOf(sheet.StatusId)))
            .OrderBy(sheet => sheet.PeriodStartDate)
            .ThenBy(sheet => sheet.ProjectName)
            .ThenBy(sheet => sheet.ProjectId)
            .ThenBy(sheet => sheet.UserId)
            .ToList();
    }

    public async Task<TimesheetProjectSheetResponse> SubmitProjectSheetAsync(
        TimesheetProjectSheetSubmitRequest request,
        CancellationToken cancellationToken = default)
    {
        var sheetSubmissionCode = string.IsNullOrWhiteSpace(request.SheetSubmissionCode)
            ? null
            : request.SheetSubmissionCode.Trim();
        var failures = new Dictionary<string, string[]>();

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetProjectSheetSubmitRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (request.ProjectId <= 0)
        {
            failures[nameof(TimesheetProjectSheetSubmitRequest.ProjectId)] = new[]
            {
                "ProjectId is required and must be greater than 0."
            };
        }

        if (sheetSubmissionCode is null && request.PeriodDate is null)
        {
            failures[nameof(TimesheetProjectSheetSubmitRequest.PeriodDate)] = new[]
            {
                "SheetSubmissionCode or PeriodDate is required: either names the period to submit."
            };
        }

        if (request.AddedBy <= 0)
        {
            failures[nameof(TimesheetProjectSheetSubmitRequest.AddedBy)] = new[]
            {
                "AddedBy is required: the submit records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var project = await _timesheetProjectRepository.GetByIdAsync(request.ProjectId, cancellationToken)
            ?? throw new ValidationException(
                nameof(TimesheetProjectSheetSubmitRequest.ProjectId),
                "The selected project does not exist.");

        var (projectStartDate, submissionFrequency, organizationId) = RequireSubmissionSetup(project);

        // Read once, and used twice below: an administrator may have turned
        // this assignment's time logging off, and the first submit of a period
        // needs the user to be on the project at all.
        var assignment = await _timesheetProjectRepository.GetUserProjectSetupAsync(
            request.UserId,
            request.ProjectId,
            cancellationToken);

        // Checked on EVERY submit, not only the first: a resubmit after a
        // rejection is a submit too, and an assignment turned off between the
        // two must not slip one through.
        if (assignment is not null)
        {
            RequireTimeLogIsEnabled(assignment, request.UserId, request.ProjectId);
        }

        // The period is never sent: it is the one the code belongs to - a
        // submitted sheet's, for a resubmit, or the time log's - or the one
        // containing PeriodDate. When both are sent they must agree.
        TimesheetProjectSubmission? submission = null;
        DateTime dayInPeriod;

        if (sheetSubmissionCode is not null)
        {
            submission = await _timesheetProjectRepository.GetProjectSubmissionByCodeForUpdateAsync(
                sheetSubmissionCode,
                cancellationToken);

            if (submission is not null
                && (submission.UserId != request.UserId || submission.ProjectId != request.ProjectId))
            {
                throw new BusinessException(
                    "This timesheet belongs to another user or project, so it cannot be submitted.");
            }

            dayInPeriod = submission?.PeriodStartDate.Date
                ?? await _timesheetProjectRepository.GetProjectTimeLogDateForCodeAsync(
                    request.UserId,
                    request.ProjectId,
                    sheetSubmissionCode,
                    cancellationToken)
                ?? throw new ValidationException(
                    nameof(TimesheetProjectSheetSubmitRequest.SheetSubmissionCode),
                    "The selected timesheet was not found for this user and project.");

            // Compared on the calendar block the two days fall in, not on the
            // trimmed period: trimming moves a period's ends but never moves a
            // day into another week or month, so the blocks answer "same
            // period?" without needing the project's working calendar.
            if (request.PeriodDate is { } periodDate
                && (periodDate.Date < projectStartDate
                    || ProjectSubmissionPeriod.BlockOf(periodDate.Date, submissionFrequency).Start
                    != ProjectSubmissionPeriod.BlockOf(dayInPeriod, submissionFrequency).Start))
            {
                throw new ValidationException(
                    nameof(TimesheetProjectSheetSubmitRequest.PeriodDate),
                    $"{periodDate:yyyy-MM-dd} is not within the period of the selected timesheet.");
            }
        }
        else
        {
            dayInPeriod = request.PeriodDate!.Value.Date;
        }

        if (dayInPeriod < projectStartDate)
        {
            throw new ValidationException(
                nameof(TimesheetProjectSheetSubmitRequest.PeriodDate),
                $"PeriodDate must not be before the project's start date, {projectStartDate:yyyy-MM-dd}.");
        }

        if (project.EndDate is { } projectEndDate
            && ProjectSubmissionPeriod.BlockOf(dayInPeriod, submissionFrequency).Start > projectEndDate.Date)
        {
            throw new ValidationException(
                nameof(TimesheetProjectSheetSubmitRequest.PeriodDate),
                $"PeriodDate must not be after the project's end date, {projectEndDate:yyyy-MM-dd}.");
        }

        // What the user has done on this project so far, and the calendar that
        // spans every period the rules below look at - this one and each
        // earlier one the ordering rule walks.
        var firstLoggedDate = await _timesheetProjectRepository.GetProjectTimeLogEarliestDateAsync(
            request.UserId,
            request.ProjectId,
            cancellationToken);

        var submittedPeriods = await _timesheetProjectRepository.GetProjectSubmissionPeriodsAsync(
            request.UserId,
            request.ProjectId,
            cancellationToken);

        var user = await _timesheetProjectRepository.GetUserByIdAsync(request.UserId, cancellationToken);

        var calendar = await ProjectCalendarAsync(
            project,
            organizationId,
            user?.CountryId,
            CalendarStartFor(projectStartDate, firstLoggedDate, submittedPeriods, dayInPeriod, submissionFrequency),
            ProjectSubmissionPeriod.BlockOf(dayInPeriod, submissionFrequency).End,
            cancellationToken);

        var (periodStartDate, periodEndDate) = RequirePeriod(
            dayInPeriod,
            projectStartDate,
            project.EndDate,
            submissionFrequency,
            calendar);

        // A period can be submitted on its last WORKING day or any day after -
        // judged on the user's own clock, so a user ahead of UTC is not held
        // back. There is no late deadline: once the period has ended it can be
        // submitted whenever the user gets to it.
        var clock = await ClockForUserAsync(request.UserId, cancellationToken);

        if (clock.Today < periodEndDate)
        {
            throw new BusinessException(
                $"The timesheet for {periodStartDate:yyyy-MM-dd} to {periodEndDate:yyyy-MM-dd} can be submitted " +
                $"from {periodEndDate:yyyy-MM-dd}, the period's last working day. Today is " +
                $"{clock.Today:yyyy-MM-dd} ({clock.ZoneName}).");
        }

        // Periods are handed in order: an earlier one still unsubmitted has to
        // go first, blank if there is nothing on it.
        RequireEarlierPeriodsSubmitted(
            project,
            projectStartDate,
            submissionFrequency,
            calendar,
            periodStartDate,
            submittedPeriods,
            firstLoggedDate,
            $"the timesheet for {periodStartDate:yyyy-MM-dd} to {periodEndDate:yyyy-MM-dd} cannot be submitted yet");

        // One row per user, project and period.
        submission ??= await _timesheetProjectRepository.GetProjectSubmissionForPeriodForUpdateAsync(
            request.UserId,
            request.ProjectId,
            periodStartDate,
            cancellationToken);

        // Pending is a row from before submission created its own rows;
        // Rejected is a resubmit after changes.
        if (submission is not null
            && submission.StatusId is not (Constants.TimesheetProjectSubmission.Status.Pending
                or Constants.TimesheetProjectSubmission.Status.Rejected))
        {
            throw new ConflictException(
                $"This timesheet is already {ProjectSheetStatus.NameOf(submission.StatusId).ToLowerInvariant()}.");
        }

        var now = _dateTimeProvider.UtcNow;

        // Totalled over the whole calendar block the period sits in, not just
        // its working days: an entry written before a day became a weekend day
        // or a holiday is still that week's time, and summing only the trimmed
        // days would leave it off the sheet for good. For time logged under
        // these rules the two spans hold exactly the same entries, because a
        // non-working day cannot be logged at all.
        var (blockStartDate, blockEndDate) = ProjectSubmissionPeriod.ClippedBlockOf(
            dayInPeriod,
            projectStartDate,
            project.EndDate,
            submissionFrequency);

        // The totals as they stand in the time log, now. No time is a blank
        // sheet - allowed.
        var minutes = await _timesheetProjectRepository.GetProjectLoggedMinutesForPeriodAsync(
            request.UserId,
            request.ProjectId,
            blockStartDate,
            blockEndDate,
            cancellationToken);

        if (submission is null)
        {
            // Only the FIRST submit needs the assignment to still exist: a
            // sheet already handed in stays the user's to resubmit even after
            // they have been taken off the project.
            if (assignment is null)
            {
                throw new BusinessException(
                    "This user is not assigned to the selected project, so there is no timesheet to submit.");
            }

            // The first submit of the period is what creates its row - already
            // Submitted, with its audit row, in one save. The code is the one
            // the period's time log carries, or the next one for a blank sheet.
            submission = await _timesheetProjectRepository.AddProjectSubmissionAsync(
                new TimesheetProjectSubmission
                {
                    SheetSubmissionCode = await ProjectTimeLogSheetCodeAsync(
                        null,
                        request.UserId,
                        request.ProjectId,
                        blockStartDate,
                        blockEndDate,
                        cancellationToken),
                    StatusId = Constants.TimesheetProjectSubmission.Status.Submitted,
                    UserId = request.UserId,
                    ProjectId = request.ProjectId,
                    OrganizationId = organizationId,
                    PeriodStartDate = periodStartDate,
                    PeriodEndDate = periodEndDate,
                    TotalMinutesLogged = minutes,
                    TotalHoursLogged = TimesheetProjectMappings.ToHours(minutes),
                    SubmittedBy = request.AddedBy,
                    SubmittedDate = now,
                    IsDelete = 0,
                    DateAdded = now,

                    // Nothing has approved it yet; only the auto-approve job
                    // ever makes this true.
                    IsAutoApprove = Constants.TimesheetProjectSubmission.AutoApprove.No,
                },
                new TimesheetProjectSubmissionAuditLog
                {
                    StatusId = Constants.TimesheetProjectSubmission.Status.Submitted,
                    CreatedBy = request.AddedBy,
                    CreateDate = now,
                },
                cancellationToken);
        }
        else
        {
            submission.TotalMinutesLogged = minutes;
            submission.TotalHoursLogged = TimesheetProjectMappings.ToHours(minutes);
            submission.StatusId = Constants.TimesheetProjectSubmission.Status.Submitted;
            submission.SubmittedBy = request.AddedBy;
            submission.SubmittedDate = now;

            // Back to awaiting a decision, so no approval of any kind stands.
            submission.IsAutoApprove = Constants.TimesheetProjectSubmission.AutoApprove.No;

            await SaveProjectSheetStatusAsync(submission, request.AddedBy, now, cancellationToken);
        }

        _logger.LogInformation(
            "Timesheet {SheetSubmissionCode} of user {UserId} on project {ProjectId}, {PeriodStart:yyyy-MM-dd} to " +
            "{PeriodEnd:yyyy-MM-dd}, submitted by user {AddedBy} with {Minutes} minutes.",
            submission.SheetSubmissionCode,
            request.UserId,
            request.ProjectId,
            periodStartDate,
            periodEndDate,
            request.AddedBy,
            minutes);

        await SendProjectSheetSubmittedEmailAsync(submission);

        return await ProjectSheetResponseAsync(submission, cancellationToken);
    }

    public async Task<TimesheetProjectSheetResponse> UpdateProjectSheetStatusAsync(
        TimesheetProjectSheetStatusUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var rejectionReason = string.IsNullOrWhiteSpace(request.RejectionReason) ? null : request.RejectionReason.Trim();
        var isRejection = request.StatusId == Constants.TimesheetProjectSubmission.Status.Rejected;
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetProjectSubmissionId <= 0)
        {
            failures[nameof(TimesheetProjectSheetStatusUpdateRequest.TimesheetProjectSubmissionId)] = new[]
            {
                "TimesheetProjectSubmissionId is required and must be greater than 0."
            };
        }

        if (request.StatusId is not (Constants.TimesheetProjectSubmission.Status.Approved
            or Constants.TimesheetProjectSubmission.Status.Rejected))
        {
            failures[nameof(TimesheetProjectSheetStatusUpdateRequest.StatusId)] = new[]
            {
                "StatusId must be 2 (Approved) or 3 (Rejected)."
            };
        }

        if (isRejection && rejectionReason is null)
        {
            failures[nameof(TimesheetProjectSheetStatusUpdateRequest.RejectionReason)] = new[]
            {
                "RejectionReason is required when rejecting a timesheet."
            };
        }
        else if (isRejection && rejectionReason!.Length > RejectionReasonMaximumLength)
        {
            failures[nameof(TimesheetProjectSheetStatusUpdateRequest.RejectionReason)] = new[]
            {
                $"RejectionReason must be {RejectionReasonMaximumLength} characters or fewer."
            };
        }

        if (request.AddedBy <= 0)
        {
            failures[nameof(TimesheetProjectSheetStatusUpdateRequest.AddedBy)] = new[]
            {
                "AddedBy is required: the change records who made it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var submission = await _timesheetProjectRepository.GetProjectSubmissionForUpdateAsync(
                request.TimesheetProjectSubmissionId,
                cancellationToken)
            ?? throw NotFoundException.For("Timesheet", request.TimesheetProjectSubmissionId);

        // Only the project's approver reviews its sheets: a live row in
        // dbo.Timesheet_Approver_setup for this project and user, with
        // IsTimesheetApprover = 1. Anyone else is refused, whatever the status.
        if (!await _timesheetProjectRepository.IsProjectTimesheetApproverAsync(
                submission.ProjectId,
                request.AddedBy,
                cancellationToken))
        {
            throw new ForbiddenException(
                "You are not the timesheet approver for this project, so you cannot approve or reject its " +
                "timesheets.");
        }

        // Only a submitted sheet is waiting for a decision. An approved one is
        // final, and a pending or rejected one is the user's to (re)submit.
        if (submission.StatusId != Constants.TimesheetProjectSubmission.Status.Submitted)
        {
            throw new ConflictException(
                $"This timesheet is {ProjectSheetStatus.NameOf(submission.StatusId).ToLowerInvariant()}, so it " +
                "cannot be approved or rejected. Only a submitted timesheet can be.");
        }

        var now = _dateTimeProvider.UtcNow;

        submission.StatusId = request.StatusId;

        if (isRejection)
        {
            submission.RejectedBy = request.AddedBy;
            submission.RejectedDate = now;
            submission.RejectionReason = rejectionReason;
        }
        else
        {
            submission.ApprovedBy = request.AddedBy;
            submission.ApprovedDate = now;

            // A person is approving it, so it is not an automatic approval -
            // written rather than assumed, because a resubmitted sheet carries
            // whatever its last decision left behind.
            submission.IsAutoApprove = Constants.TimesheetProjectSubmission.AutoApprove.No;
        }

        await SaveProjectSheetStatusAsync(submission, request.AddedBy, now, cancellationToken);

        _logger.LogInformation(
            "Timesheet {SheetSubmissionCode} {Action} by user {AddedBy}.",
            submission.SheetSubmissionCode,
            isRejection ? "rejected" : "approved",
            request.AddedBy);

        return await ProjectSheetResponseAsync(submission, cancellationToken);
    }

    /// <summary>
    /// Emails the project's approver - the live setup in
    /// <c>dbo.Timesheet_Approver_setup</c> with <c>IsTimesheetApprover</c> = 1 -
    /// that a sheet was submitted, directly through the email service. Never
    /// throws: the sheet is submitted by now, and failing the request would
    /// tell the user it was not. A project with no approver, an approver with
    /// no email, or a failed send is logged and skipped.
    /// </summary>
    private async Task SendProjectSheetSubmittedEmailAsync(TimesheetProjectSubmission submission)
    {
        try
        {
            // CancellationToken.None throughout: the sheet is already
            // submitted, so a caller that disconnects now must not cost the
            // approver their email. The email service's own timeout still
            // bounds the wait.
            var approver = (await _timesheetProjectRepository.GetApproverSetupListAsync(
                    null,
                    submission.ProjectId,
                    CancellationToken.None))
                .FirstOrDefault(setup => setup.IsTimesheetApprover == true);

            if (approver is null || string.IsNullOrWhiteSpace(approver.ApproverEmail))
            {
                _logger.LogWarning(
                    "Timesheet {SheetSubmissionCode} submitted, but project {ProjectId} has no timesheet approver with an email; no email sent.",
                    submission.SheetSubmissionCode,
                    submission.ProjectId);
                return;
            }

            var employee = await _timesheetProjectRepository.GetUserByIdAsync(submission.UserId, CancellationToken.None);
            var employeeName = employee?.Name ?? string.Empty;

            var body = await _emailTemplateStore.GetAsync(ProjectSheetSubmittedEmailTemplateName, CancellationToken.None);

            // Every value is HTML-encoded: a name with a '<' in it is text, not markup.
            var values = new Dictionary<string, string>
            {
                ["ApproverName"] = approver.ApproverName ?? string.Empty,
                ["EmployeeName"] = employeeName,
                ["Period"] =
                    $"{submission.PeriodStartDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} - " +
                    $"{submission.PeriodEndDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}",
            };

            foreach (var (placeholder, value) in values)
            {
                body = body.Replace($"[{placeholder}]", WebUtility.HtmlEncode(value), StringComparison.Ordinal);
            }

            var result = await _emailSender.SendAsync(
                new EmailMessage(approver.ApproverEmail, ProjectSheetSubmittedEmailSubject, body),
                CancellationToken.None);

            if (!result.Succeeded)
            {
                _logger.LogWarning(
                    "Submission email for timesheet {SheetSubmissionCode} to approver {ApproverId} was not sent: {Error}",
                    submission.SheetSubmissionCode,
                    approver.ApproverId,
                    result.Error);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Submission email for timesheet {SheetSubmissionCode} could not be built or sent.",
                submission.SheetSubmissionCode);
        }
    }

    /// <summary><c>dbo.TimesheetProjectSubmission.RejectionReason</c> is <c>nvarchar(500)</c>.</summary>
    private const int RejectionReasonMaximumLength = 500;

    /// <summary>
    /// Saves a status change made to a tracked sheet, with its row in
    /// <c>dbo.TimesheetProjectSubmissionAuditLog</c> - every submit, approve
    /// and reject is recorded.
    /// </summary>
    private async Task SaveProjectSheetStatusAsync(
        TimesheetProjectSubmission submission,
        int addedBy,
        DateTime now,
        CancellationToken cancellationToken) =>
        await _timesheetProjectRepository.SaveProjectSubmissionStatusAsync(
            submission,
            new TimesheetProjectSubmissionAuditLog
            {
                TimesheetProjectSubmissionId = submission.TimesheetProjectSubmissionId,
                StatusId = submission.StatusId,
                CreatedBy = addedBy,
                CreateDate = now,
            },
            cancellationToken);

    /// <summary>A stored sheet as the get lists it, read back after a change.</summary>
    private async Task<TimesheetProjectSheetResponse> ProjectSheetResponseAsync(
        TimesheetProjectSubmission submission,
        CancellationToken cancellationToken)
    {
        var sheet = (await _timesheetProjectRepository.GetProjectSheetListAsync(
                submission.UserId,
                submission.ProjectId,
                null,
                cancellationToken))
            .First(detail => detail.TimesheetProjectSubmissionId == submission.TimesheetProjectSubmissionId);

        var project = await _timesheetProjectRepository.GetByIdAsync(submission.ProjectId, cancellationToken);

        return sheet.ToResponse(project, ProjectSheetStatus.NameOf(sheet.StatusId));
    }

    #endregion

    public async Task<IReadOnlyList<TimesheetApproverSetupResponse>> GetApproverSetupListAsync(
        int? organizationId,
        int? projectId,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (organizationId < 0)
        {
            failures["orgID"] = new[] { "orgID must be greater than 0, or left out." };
        }

        if (projectId < 0)
        {
            failures["projectID"] = new[] { "projectID must be greater than 0, or left out." };
        }

        // Null and 0 both mean "not filtered". With neither filter the whole
        // table would come back, across every organisation - refused.
        var organizationFilter = organizationId is > 0 ? organizationId : null;
        var projectFilter = projectId is > 0 ? projectId : null;

        if (failures.Count == 0 && organizationFilter is null && projectFilter is null)
        {
            failures["orgID"] = new[] { "orgID or projectID is required." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var setups = await _timesheetProjectRepository.GetApproverSetupListAsync(
            organizationFilter,
            projectFilter,
            cancellationToken);

        return setups.Select(setup => setup.ToResponse()).ToList();
    }

    public async Task<TimesheetApproverSetupResponse> SaveApproverSetupAsync(
        TimesheetApproverSetupSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in one
        // 400, keyed on the field names it sent.
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetApproverSetupId < 0)
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.TimesheetApproverSetupId)] = new[]
            {
                "TimesheetApproverSetupId must be 0 (or left out) to add a setup, or the id of the setup to edit."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        // Null and 0 both mean "no project" - allowed for a leave-only setup:
        // leave is approved for the whole organisation. Timesheets are approved
        // per project, so a timesheet approver needs one.
        var projectId = request.ProjectId is > 0 ? request.ProjectId : null;

        if (request.ProjectId < 0)
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.ProjectId)] = new[]
            {
                "ProjectId must be greater than 0, or left out for a leave-only setup."
            };
        }
        else if (projectId is null && request.IsTimesheetApprover)
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.ProjectId)] = new[]
            {
                "ProjectId is required for a timesheet approver: timesheets are approved per project."
            };
        }

        if (request.ApproverId <= 0)
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.ApproverId)] = new[]
            {
                "ApproverId is required and must be greater than 0."
            };
        }

        if (request.LoginUserId <= 0)
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.LoginUserId)] = new[]
            {
                "LoginUserId is required: the row records who created it."
            };
        }

        // A setup approves at least one area. One that approves neither would
        // hold nothing, so it is refused rather than saved.
        if (!request.IsTimesheetApprover && !request.IsLeaveApprover)
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.IsTimesheetApprover)] = new[]
            {
                "At least one of IsTimesheetApprover and IsLeaveApprover must be true."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database. No foreign key protects any of these columns, and
        // the procedure checks none of them, so a wrong id would be saved as is.
        if (projectId is not null)
        {
            var project = await _timesheetProjectRepository.GetByIdAsync(projectId.Value, cancellationToken);

            if (project is null || project.OrganizationId != request.OrganizationId)
            {
                failures[nameof(TimesheetApproverSetupSaveRequest.ProjectId)] = new[]
                {
                    "The selected project does not exist in your organization."
                };
            }
        }

        if (!await _timesheetProjectRepository.UserExistsAsync(request.ApproverId, request.OrganizationId, cancellationToken))
        {
            failures[nameof(TimesheetApproverSetupSaveRequest.ApproverId)] = new[]
            {
                "The selected approver is not an active user of your organization."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Null and 0 both mean "add" - a negative id was refused above.
        var timesheetApproverSetupId = request.TimesheetApproverSetupId is > 0 ? request.TimesheetApproverSetupId : null;

        // One timesheet approver per project, and one leave approver per
        // organisation - who may be different users. Only the areas this setup
        // claims are checked, so a free area can still be taken. The setup
        // being edited is excluded, so an edit is not a conflict with itself.
        // The procedure checks again under a lock, for two saves racing.
        var takenAreas = new List<string>();

        // projectId is set whenever IsTimesheetApprover is - refused above
        // otherwise.
        if (request.IsTimesheetApprover
            && await _timesheetProjectRepository.TimesheetApproverExistsForProjectAsync(
                projectId!.Value,
                timesheetApproverSetupId ?? 0,
                cancellationToken))
        {
            takenAreas.Add("The selected project already has a timesheet approver.");
        }

        if (request.IsLeaveApprover
            && await _timesheetProjectRepository.LeaveApproverExistsForOrganizationAsync(
                request.OrganizationId,
                timesheetApproverSetupId ?? 0,
                cancellationToken))
        {
            takenAreas.Add("Your organization already has a leave approver.");
        }

        if (takenAreas.Count > 0)
        {
            throw new ConflictException($"{string.Join(" ", takenAreas)} Edit that setup instead.");
        }

        // Only an edit can come back empty: the setup it names does not
        // exist, is deleted, or belongs to another organisation.
        var saved = await _timesheetProjectRepository.SaveApproverSetupAsync(
                timesheetApproverSetupId,
                request.OrganizationId,
                projectId,
                request.ApproverId,
                request.IsTimesheetApprover,
                request.IsLeaveApprover,
                request.LoginUserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("Approver setup", timesheetApproverSetupId ?? 0);

        _logger.LogInformation(
            "Approver setup {TimesheetApproverSetupId} {Action} for project {ProjectId} of organization {OrganizationId} by user {LoginUserId}.",
            saved.TimesheetApproverSetupId,
            timesheetApproverSetupId is null ? "added" : "updated",
            projectId,
            request.OrganizationId,
            request.LoginUserId);

        return saved.ToResponse();
    }

    public async Task DeleteApproverSetupAsync(
        TimesheetApproverSetupDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetApproverSetupId <= 0)
        {
            failures[nameof(TimesheetApproverSetupDeleteRequest.TimesheetApproverSetupId)] = new[]
            {
                "TimesheetApproverSetupId is required and must be greater than 0."
            };
        }

        if (request.DeletedBy <= 0)
        {
            failures[nameof(TimesheetApproverSetupDeleteRequest.DeletedBy)] = new[]
            {
                "DeletedBy is required: a soft delete records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository hides deleted setups, so one deleted already is a
        // 404 - never re-stamped over the first DeletedDate.
        var setup = await _timesheetProjectRepository.GetApproverSetupForUpdateAsync(
                request.TimesheetApproverSetupId,
                cancellationToken)
            ?? throw NotFoundException.For("Approver setup", request.TimesheetApproverSetupId);

        // A soft delete, never a DELETE statement: the row stays, and the
        // entity's query filter and both approver procedures stop returning it.
        setup.IsDelete = true;
        setup.DeletedDate = _dateTimeProvider.UtcNow;
        setup.DeletedBy = request.DeletedBy;

        await _timesheetProjectRepository.UpdateApproverSetupAsync(setup, cancellationToken);

        _logger.LogInformation(
            "Approver setup {TimesheetApproverSetupId} of project {ProjectId} soft-deleted by user {DeletedBy}.",
            setup.TimesheetApproverSetupId,
            setup.ProjectId,
            request.DeletedBy);
    }

    #region Leave Setup

    public async Task<IReadOnlyList<TimesheetLeaveSetupResponse>> GetLeaveSetupListAsync(
        int? organizationId,
        CancellationToken cancellationToken = default)
    {
        // Required: without it the whole table would come back, across every
        // organisation.
        if (organizationId is null or <= 0)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["orgID"] = new[] { "orgID is required and must be greater than 0." }
            });
        }

        var leaveTypes = await _timesheetProjectRepository.GetLeaveSetupListAsync(
            organizationId.Value,
            cancellationToken);

        return leaveTypes.Select(leaveType => leaveType.ToResponse()).ToList();
    }

    public async Task<TimesheetLeaveSetupResponse> SaveLeaveSetupAsync(
        TimesheetLeaveSetupSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in one
        // 400, keyed on the field names it sent.
        var leaveTypeName = request.LeaveType?.Trim();
        var failures = new Dictionary<string, string[]>();

        if (request.LeaveTypeId < 0)
        {
            failures[nameof(TimesheetLeaveSetupSaveRequest.LeaveTypeId)] = new[]
            {
                "LeaveTypeId must be 0 (or left out) to add a leave type, or the id of the leave type to edit."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetLeaveSetupSaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (string.IsNullOrEmpty(leaveTypeName))
        {
            failures[nameof(TimesheetLeaveSetupSaveRequest.LeaveType)] = new[] { "LeaveType is required." };
        }
        else if (leaveTypeName.Length > LeaveTypeMaximumLength)
        {
            failures[nameof(TimesheetLeaveSetupSaveRequest.LeaveType)] = new[]
            {
                $"LeaveType must be {LeaveTypeMaximumLength} characters or fewer."
            };
        }

        // decimal(4,2): anything past two places would be rounded silently by
        // the column, so it is refused instead.
        if (request.NoOfLeaveAllocated is null)
        {
            failures[nameof(TimesheetLeaveSetupSaveRequest.NoOfLeaveAllocated)] = new[] { "NoOfLeaveAllocated is required." };
        }
        else if (request.NoOfLeaveAllocated < 0
                 || request.NoOfLeaveAllocated > NoOfLeaveAllocatedMaximum
                 || decimal.Round(request.NoOfLeaveAllocated.Value, 2) != request.NoOfLeaveAllocated.Value)
        {
            failures[nameof(TimesheetLeaveSetupSaveRequest.NoOfLeaveAllocated)] = new[]
            {
                $"NoOfLeaveAllocated must be from 0 to {NoOfLeaveAllocatedMaximum}, with at most two decimal places."
            };
        }

        if (request.LoginUserId <= 0)
        {
            failures[nameof(TimesheetLeaveSetupSaveRequest.LoginUserId)] = new[]
            {
                "LoginUserId is required: the row records who created or last updated it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Null and 0 both mean "add" - a negative id was refused above.
        var leaveTypeId = request.LeaveTypeId is > 0 ? request.LeaveTypeId : null;

        // Only an edit can come back empty: the leave type it names does not
        // exist, is deleted, or belongs to another organisation.
        var saved = await _timesheetProjectRepository.SaveLeaveSetupAsync(
                leaveTypeId,
                request.OrganizationId,
                leaveTypeName!,
                request.NoOfLeaveAllocated!.Value,
                request.LoginUserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("Leave type", leaveTypeId ?? 0);

        _logger.LogInformation(
            "Leave type {LeaveTypeId} {Action} for organization {OrganizationId} by user {LoginUserId}.",
            saved.LeaveTypeId,
            leaveTypeId is null ? "added" : "updated",
            request.OrganizationId,
            request.LoginUserId);

        return saved.ToResponse();
    }

    public async Task DeleteLeaveSetupAsync(
        TimesheetLeaveSetupDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.LeaveTypeId <= 0)
        {
            failures[nameof(TimesheetLeaveSetupDeleteRequest.LeaveTypeId)] = new[]
            {
                "LeaveTypeId is required and must be greater than 0."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetLeaveSetupDeleteRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.DeletedBy <= 0)
        {
            failures[nameof(TimesheetLeaveSetupDeleteRequest.DeletedBy)] = new[]
            {
                "DeletedBy is required: a soft delete records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository hides deleted leave types, so one deleted already is
        // a 404 - never re-stamped over the first DeletedDate.
        var leaveType = await _timesheetProjectRepository.GetLeaveSetupForUpdateAsync(
                request.LeaveTypeId,
                request.OrganizationId,
                cancellationToken)
            ?? throw NotFoundException.For("Leave type", request.LeaveTypeId);

        // A soft delete, never a DELETE statement: the row stays, and the
        // entity's query filter and both leave setup procedures stop
        // returning it.
        leaveType.IsDelete = true;
        leaveType.DeletedDate = _dateTimeProvider.UtcNow;
        leaveType.DeletedBy = request.DeletedBy;

        await _timesheetProjectRepository.UpdateLeaveSetupAsync(leaveType, cancellationToken);

        _logger.LogInformation(
            "Leave type {LeaveTypeId} of organization {OrganizationId} soft-deleted by user {DeletedBy}.",
            leaveType.LeaveTypeId,
            request.OrganizationId,
            request.DeletedBy);
    }

    #endregion

    #region User Leave Assignment

    public async Task<IReadOnlyList<TimesheetUserLeaveAssignmentResponse>> GetUserLeaveAssignmentListAsync(
        int? organizationId,
        int? userId,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (organizationId < 0)
        {
            failures["orgID"] = new[] { "orgID must be greater than 0, or left out." };
        }

        if (userId < 0)
        {
            failures["userID"] = new[] { "userID must be greater than 0, or left out." };
        }

        // Null and 0 both mean "not filtered". With neither filter the whole
        // table would come back, across every organisation - refused.
        var organizationFilter = organizationId is > 0 ? organizationId : null;
        var userFilter = userId is > 0 ? userId : null;

        if (failures.Count == 0 && organizationFilter is null && userFilter is null)
        {
            failures["orgID"] = new[] { "orgID or userID is required." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var assignments = await _timesheetProjectRepository.GetUserLeaveAssignmentListAsync(
            organizationFilter,
            userFilter,
            cancellationToken);

        return assignments.Select(assignment => assignment.ToResponse()).ToList();
    }

    public async Task<TimesheetUserLeaveAssignmentResponse> AddUserLeaveAssignmentAsync(
        TimesheetUserLeaveAssignmentAddRequest request,
        CancellationToken cancellationToken = default)
    {
        await RequireValidUserLeaveAssignmentAsync(
            null,
            request.OrganizationId,
            request.UserId,
            request.LeaveTypeId,
            request.LoginUserId,
            new Dictionary<string, string[]>(),
            cancellationToken);

        // No balance: the procedure starts it at the leave type's allocation.
        // The row was just written, so it can only fail to come back if the
        // user left the organisation in between.
        var saved = await _timesheetProjectRepository.AddUserLeaveAssignmentAsync(
                request.OrganizationId,
                request.UserId,
                request.LeaveTypeId,
                request.LoginUserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw new ConflictException(
                "The leave assignment was saved, but this user is no longer part of your organization.");

        _logger.LogInformation(
            "Leave assignment {TimesheetLeaveAssignmentUserId} added: leave type {LeaveTypeId} for user {UserId} by user {LoginUserId}.",
            saved.TimesheetLeaveAssignmentUserId,
            request.LeaveTypeId,
            request.UserId,
            request.LoginUserId);

        return saved.ToResponse();
    }

    public async Task<TimesheetUserLeaveAssignmentResponse> EditUserLeaveAssignmentAsync(
        TimesheetUserLeaveAssignmentEditRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetLeaveAssignmentUserId <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentEditRequest.TimesheetLeaveAssignmentUserId)] = new[]
            {
                "TimesheetLeaveAssignmentUserId is required and must be greater than 0."
            };
        }

        // decimal(4,2), as NoofLeaveAllocated: anything past two places would
        // be rounded silently by the column, so it is refused instead. Null
        // keeps the balance.
        if (request.BalanceLeave is { } balanceLeave
            && (balanceLeave < 0
                || balanceLeave > NoOfLeaveAllocatedMaximum
                || decimal.Round(balanceLeave, 2) != balanceLeave))
        {
            failures[nameof(TimesheetUserLeaveAssignmentEditRequest.BalanceLeave)] = new[]
            {
                $"BalanceLeave must be from 0 to {NoOfLeaveAllocatedMaximum}, with at most two decimal places, or left out."
            };
        }

        await RequireValidUserLeaveAssignmentAsync(
            request.TimesheetLeaveAssignmentUserId,
            request.OrganizationId,
            request.UserId,
            request.LeaveTypeId,
            request.LoginUserId,
            failures,
            cancellationToken);

        // Empty when the assignment does not exist, is deleted, or belongs to
        // another organisation.
        var saved = await _timesheetProjectRepository.EditUserLeaveAssignmentAsync(
                request.TimesheetLeaveAssignmentUserId,
                request.OrganizationId,
                request.UserId,
                request.LeaveTypeId,
                request.BalanceLeave,
                request.LoginUserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("Leave assignment", request.TimesheetLeaveAssignmentUserId);

        _logger.LogInformation(
            "Leave assignment {TimesheetLeaveAssignmentUserId} updated: leave type {LeaveTypeId} for user {UserId} by user {LoginUserId}.",
            saved.TimesheetLeaveAssignmentUserId,
            request.LeaveTypeId,
            request.UserId,
            request.LoginUserId);

        return saved.ToResponse();
    }

    /// <summary>
    /// The rules add and edit share. <paramref name="assignmentId"/> is the
    /// assignment being edited, or null for an add; <paramref name="failures"/>
    /// carries what the caller has already found, so every failure is still
    /// reported in one 400.
    /// </summary>
    private async Task RequireValidUserLeaveAssignmentAsync(
        int? assignmentId,
        int organizationId,
        int userId,
        int leaveTypeId,
        int loginUserId,
        Dictionary<string, string[]> failures,
        CancellationToken cancellationToken)
    {
        // The request types share these names, so the keys match either body.
        if (organizationId <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentAddRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (userId <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentAddRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (leaveTypeId <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentAddRequest.LeaveTypeId)] = new[]
            {
                "LeaveTypeId is required and must be greater than 0."
            };
        }

        if (loginUserId <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentAddRequest.LoginUserId)] = new[]
            {
                "LoginUserId is required: the row records who created or last updated it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database. No foreign key protects either column, and the
        // procedures check neither, so a wrong id would be saved as is.
        if (!await _timesheetProjectRepository.UserExistsAsync(userId, organizationId, cancellationToken))
        {
            failures[nameof(TimesheetUserLeaveAssignmentAddRequest.UserId)] = new[]
            {
                "The selected user is not an active user of your organization."
            };
        }

        if (!await _timesheetProjectRepository.LeaveTypeExistsAsync(leaveTypeId, organizationId, cancellationToken))
        {
            failures[nameof(TimesheetUserLeaveAssignmentAddRequest.LeaveTypeId)] = new[]
            {
                "The selected leave type is not active in your organization."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // One assignment per user and leave type. The assignment being edited
        // is excluded, so an edit that keeps both is not a conflict with
        // itself. The procedures check again under a lock, for two saves
        // racing.
        if (await _timesheetProjectRepository.UserLeaveAssignmentExistsAsync(
                userId,
                leaveTypeId,
                assignmentId ?? 0,
                cancellationToken))
        {
            throw new ConflictException(
                "This user already has the selected leave type assigned. Please edit the existing assignment " +
                "instead.");
        }
    }

    public async Task DeleteUserLeaveAssignmentAsync(
        TimesheetUserLeaveAssignmentDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetLeaveAssignmentUserId <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentDeleteRequest.TimesheetLeaveAssignmentUserId)] = new[]
            {
                "TimesheetLeaveAssignmentUserId is required and must be greater than 0."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentDeleteRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.DeletedBy <= 0)
        {
            failures[nameof(TimesheetUserLeaveAssignmentDeleteRequest.DeletedBy)] = new[]
            {
                "DeletedBy is required: a soft delete records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // The repository hides deleted assignments, so one deleted already is
        // a 404 - never re-stamped over the first DeletedDate.
        var assignment = await _timesheetProjectRepository.GetUserLeaveAssignmentForUpdateAsync(
                request.TimesheetLeaveAssignmentUserId,
                request.OrganizationId,
                cancellationToken)
            ?? throw NotFoundException.For("Leave assignment", request.TimesheetLeaveAssignmentUserId);

        // A soft delete, never a DELETE statement: the row stays, and the
        // entity's query filter and both assignment procedures stop returning
        // it.
        assignment.IsDelete = true;
        assignment.DeletedDate = _dateTimeProvider.UtcNow;
        assignment.DeletedBy = request.DeletedBy;

        await _timesheetProjectRepository.UpdateUserLeaveAssignmentAsync(assignment, cancellationToken);

        _logger.LogInformation(
            "Leave assignment {TimesheetLeaveAssignmentUserId} of user {UserId} soft-deleted by user {DeletedBy}.",
            assignment.TimesheetLeaveAssignmentUserId,
            assignment.UserId,
            request.DeletedBy);
    }

    #endregion

    #region User Leave Apply

    public async Task<IReadOnlyList<TimesheetUserLeaveApplyResponse>> GetUserLeaveApplyListAsync(
        int? organizationId,
        int? userId,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (organizationId < 0)
        {
            failures["orgID"] = new[] { "orgID must be greater than 0, or left out." };
        }

        if (userId < 0)
        {
            failures["userID"] = new[] { "userID must be greater than 0, or left out." };
        }

        // Null and 0 both mean "not filtered". With neither filter the whole
        // table would come back, across every organisation - refused.
        var organizationFilter = organizationId is > 0 ? organizationId : null;
        var userFilter = userId is > 0 ? userId : null;

        if (failures.Count == 0 && organizationFilter is null && userFilter is null)
        {
            failures["orgID"] = new[] { "orgID or userID is required." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var applications = await _timesheetProjectRepository.GetUserLeaveApplyListAsync(
            organizationFilter,
            userFilter,
            cancellationToken);

        return applications.Select(application => application.ToResponse()).ToList();
    }

    public async Task<TimesheetUserLeaveApplyResponse> SaveUserLeaveApplyAsync(
        TimesheetUserLeaveApplySaveRequest request,
        CancellationToken cancellationToken = default)
    {
        // Every rule is checked here, before anything is written, and every
        // failure is collected - the caller is told about all of them in one
        // 400, keyed on the field names it sent.
        var userComments = string.IsNullOrWhiteSpace(request.UserComments) ? null : request.UserComments.Trim();
        var startDate = request.StartDate?.Date;
        var endDate = request.EndDate?.Date;
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetLeaveUserApplyId < 0)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.TimesheetLeaveUserApplyId)] = new[]
            {
                "TimesheetLeaveUserApplyId must be 0 (or left out) to apply, or the id of the application to edit."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.UserId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (request.LeaveTypeId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.LeaveTypeId)] = new[]
            {
                "LeaveTypeId is required and must be greater than 0."
            };
        }

        if (startDate is null)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.StartDate)] = new[] { "StartDate is required." };
        }

        if (endDate is null)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.EndDate)] = new[] { "EndDate is required." };
        }
        else if (endDate < startDate)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.EndDate)] = new[] { "EndDate must not be before StartDate." };
        }
        // NoofDays is decimal(4,2), so the dates may span at most 99 days.
        else if (startDate is not null && (endDate.Value - startDate.Value).Days + 1 > NoOfLeaveAllocatedMaximum)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.EndDate)] = new[]
            {
                $"The leave may span at most {(int)NoOfLeaveAllocatedMaximum} days; StartDate to EndDate is {(endDate.Value - startDate.Value).Days + 1}."
            };
        }

        if (request.LoginUserId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.LoginUserId)] = new[]
            {
                "LoginUserId is required: the row records who created it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Then the database. No foreign key protects these columns, and the
        // procedure checks none of them, so a wrong id would be saved as is.
        if (!await _timesheetProjectRepository.UserExistsAsync(request.UserId, request.OrganizationId, cancellationToken))
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.UserId)] = new[]
            {
                "The selected user is not an active user of your organization."
            };
        }

        if (!await _timesheetProjectRepository.LeaveTypeExistsAsync(request.LeaveTypeId, request.OrganizationId, cancellationToken))
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.LeaveTypeId)] = new[]
            {
                "The selected leave type is not active in your organization."
            };
        }
        // Leave is taken from a balance, so the user must hold the leave type.
        else if (!await _timesheetProjectRepository.UserLeaveAssignmentExistsAsync(
                     request.UserId,
                     request.LeaveTypeId,
                     0,
                     cancellationToken))
        {
            failures[nameof(TimesheetUserLeaveApplySaveRequest.LeaveTypeId)] = new[]
            {
                "The selected leave type is not assigned to this user."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Null and 0 both mean "add" - a negative id was refused above.
        var applicationId = request.TimesheetLeaveUserApplyId is > 0 ? request.TimesheetLeaveUserApplyId : null;

        if (applicationId is not null)
        {
            // An edit is of the user's own application, in this organisation.
            var existing = await _timesheetProjectRepository.GetUserLeaveApplyForUpdateAsync(
                applicationId.Value,
                request.OrganizationId,
                cancellationToken);

            if (existing is null || existing.UserId != request.UserId)
            {
                throw NotFoundException.For("Leave application", applicationId.Value);
            }

            // Approved leave is final. The procedure refuses it too, but would
            // only return no row - this says why.
            var approvedStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(
                LeaveStatusApprovedText,
                cancellationToken);

            if (approvedStatus is not null && existing.LeaveStatus == approvedStatus)
            {
                throw new BusinessException(
                    "This leave application has already been approved, so it can no longer be changed.");
            }
        }

        // The days are not sent: they are the calendar days from the start to
        // the end date, both counted - 2 to 3 November is 2.
        var noOfDays = (decimal)((endDate!.Value - startDate!.Value).Days + 1);

        var saved = await _timesheetProjectRepository.SaveUserLeaveApplyAsync(
                applicationId,
                request.OrganizationId,
                request.UserId,
                request.LeaveTypeId,
                startDate.Value,
                endDate.Value,
                noOfDays,
                userComments,
                request.LoginUserId,
                _dateTimeProvider.UtcNow,
                cancellationToken)
            ?? throw NotFoundException.For("Leave application", applicationId ?? 0);

        _logger.LogInformation(
            "Leave application {TimesheetLeaveUserApplyId} (leave {LeaveId}) {Action} for user {UserId} by user {LoginUserId}.",
            saved.TimesheetLeaveUserApplyId,
            saved.LeaveId,
            applicationId is null ? "added" : "updated",
            request.UserId,
            request.LoginUserId);

        // A new application only: an edit is the same leave, already announced.
        if (applicationId is null)
        {
            await SendLeaveAppliedEmailAsync(request.OrganizationId, saved);
        }

        return saved.ToResponse();
    }

    /// <summary>
    /// Emails the organisation's leave approver - the approver of its live
    /// <c>dbo.Timesheet_Approver_setup</c> row with <c>IsLeaveApprover</c> = 1;
    /// one per organisation, though every distinct one found is emailed, so a
    /// row written around the API still hears - that leave was applied for, directly through
    /// the email service. Never throws: the application is saved by now, and
    /// failing the request would tell the user it was not. An organisation with
    /// no leave approver, an approver with no email, or a failed send is logged
    /// and skipped.
    /// </summary>
    private async Task SendLeaveAppliedEmailAsync(int organizationId, TimesheetUserLeaveApplySaveDetail application)
    {
        try
        {
            // CancellationToken.None throughout: the application is already
            // saved, so a caller that disconnects now must not cost the
            // approvers their email. The email service's own timeout still
            // bounds the wait.
            //
            // Leave approvers are set per project; the same user may approve
            // the leave of several projects, and is emailed once.
            var approvers = (await _timesheetProjectRepository.GetApproverSetupListAsync(
                    organizationId,
                    null,
                    CancellationToken.None))
                .Where(setup => setup.IsLeaveApprover == true && !string.IsNullOrWhiteSpace(setup.ApproverEmail))
                .GroupBy(setup => setup.ApproverEmail!.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();

            if (approvers.Count == 0)
            {
                _logger.LogWarning(
                    "Leave {LeaveId} applied for by user {UserId}, but organization {OrganizationId} has no leave approver with an email; no email sent.",
                    application.LeaveId,
                    application.UserId,
                    organizationId);
                return;
            }

            var template = await _emailTemplateStore.GetAsync(LeaveAppliedEmailTemplateName, CancellationToken.None);

            foreach (var approver in approvers)
            {
                // Every value is HTML-encoded: a name with a '<' in it is text, not markup.
                var values = new Dictionary<string, string>
                {
                    ["ApproverName"] = approver.ApproverName ?? string.Empty,
                    ["EmployeeName"] = application.UserName ?? string.Empty,
                    ["LeaveType"] = application.LeaveType ?? "leave",
                    ["StartDate"] = application.StartDate?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? string.Empty,
                    ["EndDate"] = application.EndDate?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? string.Empty,
                    ["NoOfDays"] = application.NoOfDays?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty,
                    ["UserComments"] = string.IsNullOrWhiteSpace(application.UserComments) ? "None" : application.UserComments,
                };

                var body = template;

                foreach (var (placeholder, value) in values)
                {
                    body = body.Replace($"[{placeholder}]", WebUtility.HtmlEncode(value), StringComparison.Ordinal);
                }

                var result = await _emailSender.SendAsync(
                    new EmailMessage(approver.ApproverEmail!, LeaveAppliedEmailSubject, body),
                    CancellationToken.None);

                if (!result.Succeeded)
                {
                    _logger.LogWarning(
                        "Leave applied email for leave {LeaveId} to approver {ApproverId} was not sent: {Error}",
                        application.LeaveId,
                        approver.ApproverId,
                        result.Error);
                }
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Leave applied email for leave {LeaveId} could not be built or sent.",
                application.LeaveId);
        }
    }

    public async Task DeleteUserLeaveApplyAsync(
        TimesheetUserLeaveApplyDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetLeaveUserApplyId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplyDeleteRequest.TimesheetLeaveUserApplyId)] = new[]
            {
                "TimesheetLeaveUserApplyId is required and must be greater than 0."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplyDeleteRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.DeletedBy <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplyDeleteRequest.DeletedBy)] = new[]
            {
                "DeletedBy is required: the remove records who performed it."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var application = await _timesheetProjectRepository.GetUserLeaveApplyForUpdateAsync(
                request.TimesheetLeaveUserApplyId,
                request.OrganizationId,
                cancellationToken)
            ?? throw NotFoundException.For("Leave application", request.TimesheetLeaveUserApplyId);

        var approvedStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(
            LeaveStatusApprovedText,
            cancellationToken);

        var wasApproved = approvedStatus is not null && application.LeaveStatus == approvedStatus;
        var daysGivenBack = 0m;

        // Approved leave was taken from the balance, so removing it gives the
        // days back. Leave that was never approved took nothing, and the
        // balance is not touched.
        if (wasApproved && application.UserId is { } userId && application.LeaveTypeId is { } leaveTypeId
            && application.NoOfDays is > 0)
        {
            var assignment = await _timesheetProjectRepository.GetUserLeaveAssignmentForBalanceAsync(
                userId,
                leaveTypeId,
                cancellationToken);

            if (assignment is null)
            {
                // The assignment was removed after the leave was approved:
                // there is no balance left to give the days back to.
                _logger.LogWarning(
                    "Approved leave application {TimesheetLeaveUserApplyId} of user {UserId} removed, but the user no longer holds leave type {LeaveTypeId}; {NoOfDays} day(s) were not given back.",
                    application.TimesheetLeaveUserApplyId,
                    userId,
                    leaveTypeId,
                    application.NoOfDays);
            }
            else
            {
                var restoredBalance = (assignment.BalanceLeave ?? 0m) + application.NoOfDays.Value;

                if (restoredBalance > NoOfLeaveAllocatedMaximum)
                {
                    throw new BusinessException(
                        $"Removing this leave would give back {application.NoOfDays.Value} day(s) and take the leave " +
                        $"balance to {restoredBalance}, which is more than the maximum of {NoOfLeaveAllocatedMaximum}.");
                }

                // Written by the same SaveChanges as the delete: both or neither.
                assignment.BalanceLeave = restoredBalance;
                assignment.UpdatedDate = _dateTimeProvider.UtcNow;
                assignment.UpdatedBy = request.DeletedBy;
                daysGivenBack = application.NoOfDays.Value;
            }
        }

        await _timesheetProjectRepository.RemoveUserLeaveApplyAsync(application, cancellationToken);

        _logger.LogInformation(
            "Leave application {TimesheetLeaveUserApplyId} (leave {LeaveId}) of user {UserId} deleted by user {DeletedBy}; {DaysGivenBack} day(s) given back to the balance.",
            application.TimesheetLeaveUserApplyId,
            application.LeaveId,
            application.UserId,
            request.DeletedBy,
            daysGivenBack);
    }


    public async Task<TimesheetUserLeaveApplyResponse> UpdateUserLeaveApplyStatusAsync(
        TimesheetUserLeaveApplyStatusUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var approverComments = string.IsNullOrWhiteSpace(request.ApproverComments) ? null : request.ApproverComments.Trim();
        var failures = new Dictionary<string, string[]>();

        if (request.TimesheetLeaveUserApplyId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplyStatusUpdateRequest.TimesheetLeaveUserApplyId)] = new[]
            {
                "TimesheetLeaveUserApplyId is required and must be greater than 0."
            };
        }

        if (request.OrganizationId <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplyStatusUpdateRequest.OrganizationId)] = new[]
            {
                "OrganizationId is required and must be greater than 0."
            };
        }

        if (request.AddedBy <= 0)
        {
            failures[nameof(TimesheetUserLeaveApplyStatusUpdateRequest.AddedBy)] = new[]
            {
                "AddedBy is required: the row records who approved or rejected it."
            };
        }

        // The statuses come from the lookup, by name: only its Approved and
        // Rejected rows are decisions an approver can make.
        var approvedStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(LeaveStatusApprovedText, cancellationToken);
        var rejectedStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(LeaveStatusRejectedText, cancellationToken);
        var isApproval = approvedStatus is not null && request.LeaveStatus == approvedStatus;
        var isRejection = rejectedStatus is not null && request.LeaveStatus == rejectedStatus;

        if (!isApproval && !isRejection)
        {
            failures[nameof(TimesheetUserLeaveApplyStatusUpdateRequest.LeaveStatus)] = new[]
            {
                $"LeaveStatus must be {approvedStatus} ({LeaveStatusApprovedText}) or {rejectedStatus} ({LeaveStatusRejectedText})."
            };
        }
        else if (isRejection && approverComments is null)
        {
            failures[nameof(TimesheetUserLeaveApplyStatusUpdateRequest.ApproverComments)] = new[]
            {
                "ApproverComments is required when rejecting: the user is told why."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Only a leave approver of the organisation decides its leave - and
        // only its leave: the application is looked up in that organisation.
        if (!await _timesheetProjectRepository.UserExistsAsync(request.AddedBy, request.OrganizationId, cancellationToken)
            || !await _timesheetProjectRepository.IsOrganizationLeaveApproverAsync(
                request.OrganizationId,
                request.AddedBy,
                cancellationToken))
        {
            throw new ForbiddenException(
                "You are not a leave approver of your organization, so you cannot approve or reject leave.");
        }

        var application = await _timesheetProjectRepository.GetUserLeaveApplyForUpdateAsync(
                request.TimesheetLeaveUserApplyId,
                request.OrganizationId,
                cancellationToken)
            ?? throw NotFoundException.For("Leave application", request.TimesheetLeaveUserApplyId);

        // A decision is made once, on a submitted application. Approved is
        // final; a rejected one goes back to the user, who edits it to
        // resubmit.
        var submittedStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(LeaveStatusSubmittedText, cancellationToken);

        if (submittedStatus is null || application.LeaveStatus != submittedStatus)
        {
            throw new ConflictException(
                "This leave application is not in submitted status, so it cannot be approved or rejected.");
        }

        var now = _dateTimeProvider.UtcNow;

        if (isApproval)
        {
            // Approved leave is taken from the balance - the days the remove
            // gives back. Written by the same SaveChanges as the status: both
            // or neither.
            var noOfDays = application.NoOfDays ?? 0m;
            var assignment = application.UserId is { } userId && application.LeaveTypeId is { } leaveTypeId
                ? await _timesheetProjectRepository.GetUserLeaveAssignmentForBalanceAsync(userId, leaveTypeId, cancellationToken)
                : null;

            if (assignment is null)
            {
                throw new BusinessException(
                    "This leave application cannot be approved because the user is no longer assigned this leave " +
                    "type.");
            }

            var balance = assignment.BalanceLeave ?? 0m;

            if (noOfDays > balance)
            {
                throw new BusinessException(
                    $"This leave application is for {noOfDays} day(s), but the user's leave balance is only " +
                    $"{balance}.");
            }

            assignment.BalanceLeave = balance - noOfDays;
            assignment.UpdatedDate = now;
            assignment.UpdatedBy = request.AddedBy;

            application.LeaveStatus = approvedStatus;
            application.ApprovedDate = now;
            application.ApprovedBy = request.AddedBy;
        }
        else
        {
            application.LeaveStatus = rejectedStatus;
            application.RejectedDate = now;
            application.RejectedBy = request.AddedBy;
        }

        // A note left out on approval keeps whatever was there.
        if (approverComments is not null)
        {
            application.ApproverComments = approverComments;
        }

        await _timesheetProjectRepository.UpdateUserLeaveApplyAsync(application, cancellationToken);

        _logger.LogInformation(
            "Leave application {TimesheetLeaveUserApplyId} (leave {LeaveId}) of user {UserId} {Action} by user {AddedBy}.",
            application.TimesheetLeaveUserApplyId,
            application.LeaveId,
            application.UserId,
            isApproval ? "approved" : "rejected",
            request.AddedBy);

        // Read back through the list procedure, for the names it joins.
        var saved = (await _timesheetProjectRepository.GetUserLeaveApplyListAsync(
                request.OrganizationId,
                application.UserId,
                cancellationToken))
            .FirstOrDefault(row => row.TimesheetLeaveUserApplyId == application.TimesheetLeaveUserApplyId)
            ?? throw NotFoundException.For("Leave application", application.TimesheetLeaveUserApplyId);

        return saved.ToResponse();
    }

    #endregion

    public async Task<TimesheetProjectTimeBySelfieResponse> CheckInProjectTimeBySelfieAsync(
        TimesheetProjectSelfieCheckInRequest request,
        CancellationToken cancellationToken = default)
    {
        var (latitude, longitude) = RequireValidSelfiePayload(
            request.UserId,
            request.ProjectId,
            request.Selfie,
            request.Latitude,
            request.Longitude);

        var now = _dateTimeProvider.UtcNow;
        var zone = await TimeZoneForUserAsync(request.UserId, cancellationToken);
        var today = EmployeeClock.At(now, zone).Today;

        // One open session a day: a second check-in before checking out would
        // leave two sessions racing for the same check-out. A session left open
        // on an earlier day does not block today's check-in - it can no
        // longer be checked out, since check-out is same-day only.
        var openSession = await _timesheetProjectRepository.GetOpenSelfieAttendanceForUpdateAsync(
            request.UserId,
            cancellationToken);

        if (openSession is not null && EmployeeClock.At(openSession.CheckInDateTimeUtc, zone).Today == today)
        {
            throw new BusinessException(
                $"You checked in today at {EmployeeClock.At(openSession.CheckInDateTimeUtc, zone).Now:HH:mm} and " +
                "have not checked out yet. Please check out before checking in again.");
        }

        // One check-in, and so one check-out, per user, project and day: a
        // session already taken today - open or closed - refuses another.
        if (await _timesheetProjectRepository.SelfieAttendanceExistsForDayAsync(
                request.UserId,
                request.ProjectId,
                LocalMidnightToUtc(today, zone),
                LocalMidnightToUtc(today.AddDays(1), zone),
                cancellationToken))
        {
            throw new BusinessException(
                "You have already checked in on this project today. You can check in only once a day per project.");
        }

        // One time log row per user, project and day: a day that already has
        // an entry on this project cannot take a selfie session's time too.
        if (await _timesheetProjectRepository.ProjectTimeLogExistsForDateAsync(
                request.UserId,
                request.ProjectId,
                today,
                cancellationToken))
        {
            throw new BusinessException(
                $"Time is already logged on this project for today ({today:yyyy-MM-dd}). " +
                "Please edit the existing time entry instead of checking in.");
        }

        // The day is held to the time log's rules now, so the user learns at
        // check-in - not after a day's work - that the time could not be
        // logged. Checked before the upload, so a refused check-in leaves no
        // file behind. Nothing is written to the time log here.
        var day = await RequireProjectTimeLogDayAsync(
            request.UserId,
            request.ProjectId,
            today,
            nameof(TimesheetProjectTimeLogSaveRequest.LogDate),
            cancellationToken);

        var selfiePath = await UploadSelfieAsync(request.Selfie!, request.UserId, request.ProjectId, cancellationToken);

        var attendance = new TimesheetUserSelfieAttendance
        {
            UserId = request.UserId,
            ProjectId = request.ProjectId,
            OrganizationId = day.OrganizationId,
            CheckInDateTimeUtc = now,
            CheckInSelfiePath = selfiePath,
            CheckInLatitude = latitude,
            CheckInLongitude = longitude,
            CreateDate = now,
            CreatedBy = request.UserId,
        };

        var saved = await _timesheetProjectRepository.SaveSelfieAttendanceAsync(attendance, null, cancellationToken);

        _logger.LogInformation(
            "Selfie attendance {AttendanceId} checked in for user {UserId} on project {ProjectId}.",
            saved.AttendanceId,
            saved.UserId,
            saved.ProjectId);

        return saved.ToTimeBySelfieResponse(SelfieCheckIn, null);
    }

    public async Task<TimesheetProjectTimeBySelfieResponse> CheckOutProjectTimeBySelfieAsync(
        TimesheetProjectSelfieCheckOutRequest request,
        CancellationToken cancellationToken = default)
    {
        var (latitude, longitude) = RequireValidSelfiePayload(
            request.UserId,
            request.ProjectId,
            request.Selfie,
            request.Latitude,
            request.Longitude);

        var now = _dateTimeProvider.UtcNow;
        var zone = await TimeZoneForUserAsync(request.UserId, cancellationToken);
        var today = EmployeeClock.At(now, zone).Today;

        // Only a session checked in today, in the user's time zone, can be
        // checked out - so the time always lands on the day it was worked.
        var attendance = await _timesheetProjectRepository.GetOpenSelfieAttendanceForUpdateAsync(
            request.UserId,
            cancellationToken);

        if (attendance is null || EmployeeClock.At(attendance.CheckInDateTimeUtc, zone).Today != today)
        {
            throw new BusinessException(
                $"You have not checked in today ({today:yyyy-MM-dd}), so you cannot check out. Check in first.");
        }

        if (attendance.ProjectId != request.ProjectId)
        {
            throw new BusinessException(
                "You checked in on a different project. Please check out on the same project you checked in on.");
        }

        // Whole minutes; a clock that went backwards is never a negative session.
        var loggedMinutes = Math.Max(0, (int)Math.Floor((now - attendance.CheckInDateTimeUtc).TotalMinutes));
        var hoursLogged = (int)Math.Round(loggedMinutes / 60m, MidpointRounding.AwayFromZero);
        var logDate = today;

        TimesheetProjectTimeLog? timeLog = null;
        ProjectTimeLogDay? day = null;

        // Less than half an hour rounds to no hours: the session closes, and
        // nothing is logged, since the time log holds whole hours above 0.
        if (hoursLogged > 0)
        {
            // dbo.TimesheetProjectTimeLog.AttendanceID is int, the session id bigint.
            if (attendance.AttendanceId > int.MaxValue)
            {
                throw new BusinessException(
                    "Your time could not be logged because of a system limit. Please contact support.");
            }

            // The web's rules, re-checked now: the period may have been
            // submitted, or time logging disabled, since check-in. Checked
            // before the upload, so a refused check-out leaves no file behind.
            day = await RequireProjectTimeLogDayAsync(
                attendance.UserId,
                attendance.ProjectId,
                logDate,
                nameof(TimesheetProjectTimeLogSaveRequest.LogDate),
                cancellationToken);

            // One time log row per user, project and day: an entry added for
            // today since check-in (from the web, say) is not doubled up.
            if (await _timesheetProjectRepository.ProjectTimeLogExistsForDateAsync(
                    attendance.UserId,
                    attendance.ProjectId,
                    logDate,
                    cancellationToken))
            {
                throw new BusinessException(
                    $"Time is already logged on this project for today ({logDate:yyyy-MM-dd}). " +
                    "Please edit the existing time entry instead.");
            }

            // A new entry, built as add-edit-timesheet-project-time-log builds
            // one with an id of 0, and with the same sheet code.
            timeLog = new TimesheetProjectTimeLog
            {
                UserId = attendance.UserId,
                ProjectId = attendance.ProjectId,
                OrganizationId = day.OrganizationId,
                SheetSubmissionCode = await ProjectTimeLogSheetCodeAsync(
                    day.Submission,
                    attendance.UserId,
                    attendance.ProjectId,
                    day.BlockStartDate,
                    day.BlockEndDate,
                    cancellationToken),
                LogDate = logDate,
                HoursLogged = hoursLogged,
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                IsDelete = 0,
                CreateDate = now,
                CreatedBy = request.UserId,
                IsLoggedFromMobile = LoggedFromMobile,
                AttendanceId = (int)attendance.AttendanceId,
            };
        }

        var selfiePath = await UploadSelfieAsync(request.Selfie!, request.UserId, request.ProjectId, cancellationToken);

        attendance.CheckOutDateTimeUtc = now;
        attendance.CheckOutSelfiePath = selfiePath;
        attendance.CheckOutLatitude = latitude;
        attendance.CheckOutLongitude = longitude;
        attendance.LoggedMinutes = loggedMinutes;
        attendance.UpdateDate = now;
        attendance.UpdatedBy = request.UserId;

        // The session and its time log are saved together: both or neither.
        var saved = await _timesheetProjectRepository.SaveSelfieAttendanceAsync(attendance, timeLog, cancellationToken);

        _logger.LogInformation(
            "Selfie attendance {AttendanceId} checked out for user {UserId} on project {ProjectId}: " +
            "{LoggedMinutes} minutes, {HoursLogged} hours logged on {LogDate:yyyy-MM-dd} as time log " +
            "{TimesheetProjectTimeLogId}.",
            saved.AttendanceId,
            saved.UserId,
            saved.ProjectId,
            loggedMinutes,
            hoursLogged,
            logDate,
            timeLog?.TimesheetProjectTimeLogId);

        TimesheetProjectTimeLogResponse? timeLogResponse = null;

        if (timeLog is not null && day is not null)
        {
            // The period was checked open: no sheet yet (Pending) or Rejected.
            var statusId = day.Submission?.StatusId ?? Constants.TimesheetProjectSubmission.Status.Pending;

            timeLogResponse = timeLog.ToResponse(
                day.PeriodStartDate,
                day.PeriodEndDate,
                statusId,
                ProjectSheetStatus.NameOf(statusId));
        }

        return saved.ToTimeBySelfieResponse(SelfieCheckOut, timeLogResponse);
    }

    /// <summary>
    /// The payload rules shared by the selfie check-in and check-out, every
    /// failure reported together. Returns the coordinates trimmed, blank as
    /// <see langword="null"/>.
    /// </summary>
    /// <exception cref="ValidationException">Any field fails its rule.</exception>
    private static (string? Latitude, string? Longitude) RequireValidSelfiePayload(
        int userId,
        int projectId,
        IFormFile? selfie,
        string? latitude,
        string? longitude)
    {
        var failures = new Dictionary<string, string[]>();

        if (userId <= 0)
        {
            failures[nameof(TimesheetProjectSelfieCheckInRequest.UserId)] = new[]
            {
                "UserId is required and must be greater than 0."
            };
        }

        if (projectId <= 0)
        {
            failures[nameof(TimesheetProjectSelfieCheckInRequest.ProjectId)] = new[]
            {
                "ProjectId is required and must be greater than 0."
            };
        }

        if (selfie is null || selfie.Length == 0)
        {
            failures[nameof(TimesheetProjectSelfieCheckInRequest.Selfie)] = new[]
            {
                "Selfie is required and must not be an empty file."
            };
        }
        else if (selfie.ContentType is not { } contentType
                 || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            failures[nameof(TimesheetProjectSelfieCheckInRequest.Selfie)] = new[]
            {
                "Selfie must be an image."
            };
        }

        latitude = string.IsNullOrWhiteSpace(latitude) ? null : latitude.Trim();
        longitude = string.IsNullOrWhiteSpace(longitude) ? null : longitude.Trim();

        if (latitude?.Length > SelfieAttendanceTextMaximumLength)
        {
            failures[nameof(TimesheetProjectSelfieCheckInRequest.Latitude)] = new[]
            {
                $"Latitude must be at most {SelfieAttendanceTextMaximumLength} characters."
            };
        }

        if (longitude?.Length > SelfieAttendanceTextMaximumLength)
        {
            failures[nameof(TimesheetProjectSelfieCheckInRequest.Longitude)] = new[]
            {
                $"Longitude must be at most {SelfieAttendanceTextMaximumLength} characters."
            };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return (latitude, longitude);
    }

    /// <summary>
    /// Uploads a selfie to the document service's <c>Uploaduserpic</c>
    /// endpoint, filed under <paramref name="projectId"/>, and returns the
    /// <c>path</c> it answers with - a pre-signed URL - to store.
    /// </summary>
    /// <exception cref="ExternalServiceException">
    /// The upload failed, or the path it returned does not fit the column.
    /// </exception>
    private async Task<string> UploadSelfieAsync(
        IFormFile selfie,
        int userId,
        int projectId,
        CancellationToken cancellationToken)
    {
        await using var content = selfie.OpenReadStream();

        var path = await _documentUploader.UploadUserPictureAsync(
            projectId,
            content,
            selfie.FileName,
            selfie.ContentType,
            cancellationToken);

        // Truncating it would store a reference to a file that does not exist.
        if (path.Length > SelfieAttendanceTextMaximumLength)
        {
            throw new ExternalServiceException(
                $"The selfie was uploaded, but its path is {path.Length} characters long and the attendance " +
                $"columns hold at most {SelfieAttendanceTextMaximumLength}. Nothing was saved.");
        }

        // The path itself is not logged: it is a pre-signed URL, and anyone
        // holding it can open the photo until it expires.
        _logger.LogInformation(
            "Selfie {FileName} ({Length} bytes) of user {UserId} on project {ProjectId} uploaded.",
            selfie.FileName,
            selfie.Length,
            userId,
            projectId);

        return path;
    }

    public async Task<TimesheetUserProjectDetailsMobileResponse> GetTimesheetUserProjectDetailsMobileAsync(
        int userId,
        int organizationId,
        int? projectId,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default)
    {
        var failures = new Dictionary<string, string[]>();

        if (userId <= 0)
        {
            failures["userID"] = new[] { "userID is required and must be greater than 0." };
        }

        if (organizationId <= 0)
        {
            failures["orgID"] = new[] { "orgID is required and must be greater than 0." };
        }

        if (projectId < 0)
        {
            failures["projectID"] = new[] { "projectID must be greater than 0, or left out." };
        }

        if (fromDate is not null && toDate is not null && toDate.Value.Date < fromDate.Value.Date)
        {
            failures["toDate"] = new[] { "toDate must not be before fromDate." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        // Days are the user's own, as the selfie check-in and check-out judge
        // them. The attendance columns are UTC, so the date range becomes a
        // UTC window and the procedure needs no time zone of its own.
        var zone = await TimeZoneForUserAsync(userId, cancellationToken);
        DateTime? fromUtc = fromDate is { } from ? LocalMidnightToUtc(from.Date, zone) : null;
        DateTime? toUtc = toDate is { } to ? LocalMidnightToUtc(to.Date.AddDays(1), zone) : null;

        // Null and 0 both mean "every project".
        var rows = await _timesheetProjectRepository.GetTimesheetUserProjectDetailsMobileAsync(
            userId,
            organizationId,
            projectId is > 0 ? projectId : null,
            fromDate?.Date,
            toDate?.Date,
            fromUtc,
            toUtc,
            cancellationToken);

        // Every live assignment has its Assignment row, so no rows means no
        // live assignment on a project of the organisation - or no such user.
        if (rows.Count == 0)
        {
            throw NotFoundException.For("Timesheet user", userId);
        }

        var projects = new List<TimesheetUserProjectMobileResponse>();

        // The procedure orders by project name; the assignments keep that order.
        foreach (var assignment in rows.Where(row => row.RowType == UserProjectMobileRowType.Assignment))
        {
            var setupId = assignment.TimesheetUserProjectSetupId;

            // Each session on the user's own date of its check-in; the latest
            // of each date is the one shown.
            var sessionsByDay = rows
                .Where(row => row.RowType == UserProjectMobileRowType.Attendance
                              && row.TimesheetUserProjectSetupId == setupId
                              && row.CheckInDateTimeUtc is not null)
                .GroupBy(row => EmployeeClock.At(row.CheckInDateTimeUtc!.Value, zone).Today)
                .ToDictionary(
                    day => day.Key,
                    day => day
                        .OrderByDescending(row => row.CheckInDateTimeUtc)
                        .ThenByDescending(row => row.AttendanceId)
                        .First());

            var hoursByDay = rows
                .Where(row => row.RowType == UserProjectMobileRowType.TimeLog
                              && row.TimesheetUserProjectSetupId == setupId
                              && row.TimeLogDate is not null)
                .GroupBy(row => row.TimeLogDate!.Value.Date)
                .ToDictionary(day => day.Key, day => day.Sum(row => row.TimeLogHours ?? 0));

            var days = sessionsByDay.Keys
                .Union(hoursByDay.Keys)
                .OrderByDescending(day => day)
                .ToList();

            // A project with no activity in the range is still listed, once.
            if (days.Count == 0)
            {
                projects.Add(assignment.ToUserProjectMobileResponse(null, null, 0, zone));
                continue;
            }

            foreach (var day in days)
            {
                projects.Add(assignment.ToUserProjectMobileResponse(
                    day,
                    sessionsByDay.GetValueOrDefault(day),
                    hoursByDay.GetValueOrDefault(day),
                    zone));
            }
        }

        return rows[0].ToUserProjectDetailsMobileResponse(projects);
    }

    /// <summary>
    /// The <c>RowType</c> values of <c>dbo.spc_GetTimesheetUserProjectDetailsMobile</c>.
    /// </summary>
    private static class UserProjectMobileRowType
    {
        internal const string Assignment = "Assignment";
        internal const string Attendance = "Attendance";
        internal const string TimeLog = "TimeLog";
    }

    /// <summary>
    /// The UTC instant of <paramref name="localDate"/>'s midnight in
    /// <paramref name="zone"/> (UTC when null). In a zone whose clocks skip
    /// midnight, the day starts at the first hour that exists.
    /// </summary>
    private static DateTime LocalMidnightToUtc(DateTime localDate, TimeZoneInfo? zone)
    {
        var midnight = DateTime.SpecifyKind(localDate.Date, DateTimeKind.Unspecified);

        if (zone is null)
        {
            return midnight;
        }

        if (zone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddHours(1);
        }

        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(midnight, zone), DateTimeKind.Unspecified);
    }

    // ===================================================== Logged Time Report ==

    public async Task<TimesheetReportFile> GetLoggedTimeReportAsync(TimesheetReportRequest request, CancellationToken cancellationToken = default)
    {
        var scope = await ReportScopeAsync(request, cancellationToken);
        var projectIds = scope.Projects.Select(project => project.ProjectId).ToList();
        var projectsById = scope.Projects.ToDictionary(project => project.ProjectId);

        var logs = await _timesheetProjectRepository.GetReportTimeLogsAsync(
            request.OrgId, projectIds, request.UserId, scope.FromDate, scope.ToDate, cancellationToken);

        if (logs.Count == 0)
        {
            throw new NotFoundException(ReportNothingLoggedMessage(scope));
        }

        var submissions = await _timesheetProjectRepository.GetReportSubmissionsAsync(
            request.OrgId, projectIds, request.UserId, scope.FromDate, scope.ToDate, cancellationToken);

        // One submission per user + project + sheet code; the lowest id wins if
        // the database ever holds two.
        var submissionByKey = submissions
            .GroupBy(submission => (submission.UserId, submission.ProjectId, submission.SheetSubmissionCode))
            .ToDictionary(group => group.Key, group => group.OrderBy(submission => submission.TimesheetProjectSubmissionId).First());

        var userIds = logs.Select(log => log.UserId)
            .Concat(submissions.Select(submission => submission.ApprovedBy ?? 0))
            .Concat(submissions.Select(submission => submission.RejectedBy ?? 0))
            .Where(id => id > 0)
            .Distinct()
            .ToList();

        var users = (await _timesheetProjectRepository.GetReportUsersAsync(userIds, cancellationToken))
            .ToDictionary(user => user.UserId);

        var employees = logs
            .GroupBy(log => log.UserId)
            .Select(byUser =>
            {
                var projects = byUser
                    .GroupBy(log => log.ProjectId)
                    .Select(byProject =>
                    {
                        var project = projectsById[byProject.Key];

                        var sheets = byProject
                            .GroupBy(log => log.SheetSubmissionCode)
                            .Select(bySheet => BuildReportSheet(
                                project,
                                bySheet.ToList(),
                                submissionByKey.TryGetValue((byUser.Key, byProject.Key, bySheet.Key), out var submission) ? submission : null,
                                users))
                            .OrderBy(sheet => sheet.PeriodStart)
                            .ThenBy(sheet => sheet.SheetCode, StringComparer.Ordinal)
                            .ToList();

                        return new LoggedTimeProject
                        {
                            Code = project.Code,
                            Name = ReportProjectName(project),
                            ClientName = project.ClientName,
                            SubmissionFrequencyName = ReportFrequencyName(project.SubmissionFrequency),
                            Sheets = sheets,
                            TotalHours = sheets.Sum(sheet => sheet.TotalHours),
                            DaysLogged = byProject.Select(log => log.LogDate.Date).Distinct().Count(),
                        };
                    })
                    .OrderBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var user = users.TryGetValue(byUser.Key, out var found) ? found : null;

                return new LoggedTimeEmployee
                {
                    UserId = byUser.Key,
                    Name = user?.Name ?? $"User {byUser.Key}",
                    Email = user?.Email ?? string.Empty,
                    Projects = projects,
                    TotalHours = projects.Sum(project => project.TotalHours),
                    DaysLogged = byUser.Select(log => log.LogDate.Date).Distinct().Count(),
                    SheetCount = projects.Sum(project => project.Sheets.Count),
                    EntryCount = byUser.Count(),
                };
            })
            .OrderBy(employee => employee.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var allSheets = employees.SelectMany(employee => employee.Projects).SelectMany(project => project.Sheets).ToList();

        var statusOrder = new List<string>
        {
            ProjectSheetStatus.NameOf(Constants.TimesheetProjectSubmission.Status.Approved),
            ProjectSheetStatus.NameOf(Constants.TimesheetProjectSubmission.Status.Submitted),
            ProjectSheetStatus.NameOf(Constants.TimesheetProjectSubmission.Status.Rejected),
            ReportNotSubmitted,
        };

        // Any other status the data holds (Pending, say) is shown too, after
        // the four every report carries.
        statusOrder.AddRange(allSheets.Select(sheet => sheet.Status).Distinct().Where(status => !statusOrder.Contains(status)));

        var report = new LoggedTimeReport
        {
            Header = await ReportHeaderAsync(scope, request, cancellationToken),
            Employees = employees,
            TotalHours = employees.Sum(employee => employee.TotalHours),
            ProjectCount = logs.Select(log => log.ProjectId).Distinct().Count(),
            SheetCount = allSheets.Count,
            EntryCount = logs.Count,
            StatusTotals = statusOrder
                .Select(status => new LoggedTimeStatusTotal
                {
                    Status = status,
                    Hours = allSheets.Where(sheet => sheet.Status == status).Sum(sheet => sheet.TotalHours),
                    SheetCount = allSheets.Count(sheet => sheet.Status == status),
                })
                .ToList(),
        };

        var document = LoggedTimeReportHtml.Build(report);

        return await PrintReportAsync("logged-time-report", scope, document, cancellationToken);
    }

    private static LoggedTimeSheet BuildReportSheet(
        ReportProjectRow project,
        IReadOnlyList<ReportTimeLogRow> logs,
        ReportSubmissionRow? submission,
        IReadOnlyDictionary<int, ReportUserRow> users)
    {
        var firstLog = logs.Min(log => log.LogDate).Date;
        var lastLog = logs.Max(log => log.LogDate).Date;

        // The submission row holds the period. Without one, the period is worked
        // out from the project's start date and frequency, as the time log
        // itself does; a project missing either shows the logged days' range.
        DateTime periodStart, periodEnd;

        if (submission is not null)
        {
            (periodStart, periodEnd) = (submission.PeriodStartDate.Date, submission.PeriodEndDate.Date);
        }
        else if (project.StartDate is { } projectStart
                 && project.SubmissionFrequency is { } frequency
                 && ProjectSubmissionPeriod.Frequencies.Contains(frequency))
        {
            (periodStart, periodEnd) = ProjectSubmissionPeriod.ClippedBlockOf(firstLog, projectStart, project.EndDate, frequency);
        }
        else
        {
            (periodStart, periodEnd) = (firstLog, lastLog);
        }

        var status = submission is null ? ReportNotSubmitted : ProjectSheetStatus.NameOf(submission.StatusId);

        var entries = logs
            .OrderBy(log => log.LogDate)
            .ThenBy(log => log.TimesheetProjectTimeLogId)
            .Select(log => new LoggedTimeEntry
            {
                LogDate = log.LogDate.Date,
                Mode = log.IsLoggedFromMobile == 1 ? "Mobile"
                    : log.IsRemoteLog == true ? "Remote"
                    : log.IsRemoteLog == false ? "Office"
                    : null,
                Description = log.Description,
                Hours = log.HoursLogged,
            })
            .ToList();

        return new LoggedTimeSheet
        {
            SheetCode = logs[0].SheetSubmissionCode,
            SheetId = submission?.TimesheetProjectSubmissionId,
            Status = status,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            ActionText = ReportSheetActionText(submission, users),
            RejectionReason = submission?.StatusId == Constants.TimesheetProjectSubmission.Status.Rejected
                ? submission.RejectionReason
                : null,
            Entries = entries,
            TotalHours = entries.Sum(entry => entry.Hours),
        };
    }

    private static string ReportSheetActionText(ReportSubmissionRow? submission, IReadOnlyDictionary<int, ReportUserRow> users)
    {
        if (submission is null)
        {
            return "Not yet submitted";
        }

        string NameOf(int? userId) =>
            userId is { } id && users.TryGetValue(id, out var user) ? user.Name : "—";

        return submission.StatusId switch
        {
            Constants.TimesheetProjectSubmission.Status.Approved when submission.IsAutoApprove == Constants.TimesheetProjectSubmission.AutoApprove.Yes =>
                $"Auto-approved by system · {ReportFormat.Date(submission.ApprovedDate)}",
            Constants.TimesheetProjectSubmission.Status.Approved =>
                $"Approved by {NameOf(submission.ApprovedBy)} · {ReportFormat.Date(submission.ApprovedDate)}",
            Constants.TimesheetProjectSubmission.Status.Rejected =>
                $"Rejected by {NameOf(submission.RejectedBy)} · {ReportFormat.Date(submission.RejectedDate)}",
            Constants.TimesheetProjectSubmission.Status.Submitted =>
                $"Submitted {ReportFormat.Date(submission.SubmittedDate)} · awaiting approval",
            _ => ProjectSheetStatus.NameOf(submission.StatusId),
        };
    }

    // ======================================================== Overtime Report ==

    public async Task<TimesheetReportFile> GetOvertimeReportAsync(TimesheetReportRequest request, CancellationToken cancellationToken = default)
    {
        var scope = await ReportScopeAsync(request, cancellationToken);
        var projectIds = scope.Projects.Select(project => project.ProjectId).ToList();

        // The filters choose WHO is reported: anyone who logged time on a
        // project they select. Expected hours belong to the person, not to a
        // project, so each person's logged hours then count every project of
        // the organisation - otherwise filtering by one project would make
        // everyone look under their hours.
        var filteredLogs = await _timesheetProjectRepository.GetReportTimeLogsAsync(
            request.OrgId, projectIds, request.UserId, scope.FromDate, scope.ToDate, cancellationToken);

        if (filteredLogs.Count == 0)
        {
            throw new NotFoundException(ReportNothingLoggedMessage(scope));
        }

        var userIds = filteredLogs.Select(log => log.UserId).Distinct().ToList();

        var dayLogs = await _timesheetProjectRepository.GetReportUserDailyHoursAsync(
            request.OrgId, userIds, scope.FromDate, scope.ToDate, cancellationToken);

        var schedules = (await _timesheetProjectRepository.GetReportWorkSchedulesAsync(request.OrgId, userIds, cancellationToken))
            .GroupBy(schedule => schedule.UserId)
            .ToDictionary(group => group.Key, group => group.First());

        var approvedLeaveStatus = await _timesheetProjectRepository.GetLeaveStatusValueAsync(LeaveStatusApprovedText, cancellationToken);

        if (approvedLeaveStatus is null)
        {
            _logger.LogWarning(
                "dbo.TimesheetLeaveStatus_Lookup has no '{Status}' row; the overtime report counts no leave.",
                LeaveStatusApprovedText);
        }

        var leaves = approvedLeaveStatus is { } approved
            ? await _timesheetProjectRepository.GetReportLeavesAsync(request.OrgId, userIds, approved, scope.FromDate, scope.ToDate, cancellationToken)
            : Array.Empty<ReportLeaveRow>();

        // Only organisation-wide holidays count against a person: a holiday set
        // for one client or project does not take a day off the whole week.
        var holidays = (await _timesheetProjectRepository.GetHolidaysForOrganizationsAsync(new[] { request.OrgId }, scope.FromDate, scope.ToDate, cancellationToken))
            .Where(holiday => holiday.ProjectId is null && holiday.ClientId is null && holiday.HolidayDate is not null)
            .ToList();

        var users = (await _timesheetProjectRepository.GetReportUsersAsync(userIds, cancellationToken)).ToDictionary(user => user.UserId);
        var projectNames = scope.AllProjects.ToDictionary(project => project.ProjectId);
        var logsByUser = dayLogs.ToLookup(log => log.UserId);
        var leavesByUser = leaves.ToLookup(leave => leave.UserId);

        var employees = new List<OvertimeEmployee>();
        var withoutSetup = 0;

        foreach (var userId in userIds)
        {
            if (!schedules.TryGetValue(userId, out var schedule)
                || schedule.MaxTimeInHrs is not { } dailyTime
                || dailyTime <= TimeSpan.Zero
                || schedule.StartDay is not { } startDay
                || schedule.EndDay is not { } endDay
                || startDay is < 1 or > 7
                || endDay is < 1 or > 7)
            {
                withoutSetup++;
                continue;
            }

            var user = users.TryGetValue(userId, out var found) ? found : null;

            employees.Add(BuildReportOvertimeEmployee(
                userId,
                user,
                schedule,
                (decimal)dailyTime.TotalHours,
                startDay,
                endDay,
                scope,
                holidays
                    .Where(holiday => holiday.CountryId is null || holiday.CountryId == schedule.CountryId)
                    .Select(holiday => holiday.HolidayDate!.Value.Date)
                    .ToHashSet(),
                leavesByUser[userId].ToList(),
                logsByUser[userId].ToList(),
                projectNames));
        }

        if (employees.Count == 0)
        {
            throw new NotFoundException(
                $"None of the employees who logged time between {ReportFormat.Date(scope.FromDate)} and {ReportFormat.Date(scope.ToDate)} " +
                "has a timesheet setup (daily hours and working week), so their expected hours cannot be worked out.");
        }

        if (employees.All(employee => employee.ExtraHours <= 0))
        {
            throw new NotFoundException(
                $"No employee logged more than their expected hours between {ReportFormat.Date(scope.FromDate)} and {ReportFormat.Date(scope.ToDate)} " +
                "for the selected filters.");
        }

        var report = new OvertimeReport
        {
            Header = await ReportHeaderAsync(scope, request, cancellationToken),
            Employees = employees
                .Where(employee => employee.ExtraHours > 0)
                .OrderByDescending(employee => employee.ExtraHours)
                .ThenBy(employee => employee.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            EmployeesInScope = employees.Count,
            EmployeesWithoutSetup = withoutSetup,
            Holidays = holidays
                .GroupBy(holiday => holiday.HolidayDate!.Value.Date)
                .OrderBy(group => group.Key)
                .Select(group => new OvertimeHoliday { Date = group.Key, Description = group.First().Description })
                .ToList(),
        };

        var document = OvertimeReportHtml.Build(report);

        return await PrintReportAsync("overtime-report", scope, document, cancellationToken);
    }

    private static OvertimeEmployee BuildReportOvertimeEmployee(
        int userId,
        ReportUserRow? user,
        ReportWorkScheduleRow schedule,
        decimal dailyHours,
        int startDay,
        int endDay,
        ReportScope scope,
        IReadOnlySet<DateTime> holidayDates,
        IReadOnlyList<ReportLeaveRow> leaves,
        IReadOnlyList<ReportTimeLogRow> logs,
        IReadOnlyDictionary<int, ReportProjectRow> projects)
    {
        var workingDayIds = ReportWorkingDayIds(startDay, endDay);
        var loggedByDay = logs.ToLookup(log => log.LogDate.Date);
        var days = new List<OvertimeDay>();
        var extraByProject = new Dictionary<int, decimal>();

        for (var date = scope.FromDate; date <= scope.ToDate; date = date.AddDays(1))
        {
            var leaveShare = ReportLeaveShareOn(date, leaves);
            var isWorkingWeekday = workingDayIds.Contains(ReportIsoDayId(date));

            var dayType = holidayDates.Contains(date) ? "holiday"
                : !isWorkingWeekday ? "weekend"
                : leaveShare > 0 ? "leave"
                : "work";

            // Half a day of leave leaves half a day expected.
            var expected = dayType == "work" ? dailyHours
                : dayType == "leave" ? dailyHours * (1 - leaveShare)
                : 0;

            var dayLogs = loggedByDay[date].ToList();
            var logged = (decimal)dayLogs.Sum(log => log.HoursLogged);

            days.Add(new OvertimeDay
            {
                Date = date,
                DayType = dayType,
                ExpectedHours = expected,
                LoggedHours = logged,
            });

            // A day's extra hours are shared across that day's projects in
            // proportion to the hours logged on each.
            if (logged > expected && logged > 0)
            {
                foreach (var log in dayLogs)
                {
                    extraByProject[log.ProjectId] = extraByProject.GetValueOrDefault(log.ProjectId)
                                                    + (logged - expected) * log.HoursLogged / logged;
                }
            }
        }

        var expectedHours = days.Sum(day => day.ExpectedHours);
        var loggedHours = days.Sum(day => day.LoggedHours);
        var extraHours = loggedHours - expectedHours;

        return new OvertimeEmployee
        {
            UserId = userId,
            Name = user?.Name ?? $"User {userId}",
            Email = user?.Email ?? string.Empty,
            ContractType = schedule.ContractType switch
            {
                Constants.TimesheetMasterSetup.ContractType.FullTime => "Full time",
                Constants.TimesheetMasterSetup.ContractType.PartTime => "Part time",
                _ => null,
            },
            DailyExpectedHours = dailyHours,
            WorkingWeek = $"{ReportShortDayName(startDay)}–{ReportShortDayName(endDay)}",
            Days = days,
            ExtraByProject = extraByProject
                .Where(pair => pair.Value > 0)
                .OrderByDescending(pair => pair.Value)
                .Select(pair => new OvertimeProjectShare
                {
                    Code = projects.TryGetValue(pair.Key, out var project) ? project.Code : pair.Key.ToString(CultureInfo.InvariantCulture),
                    Name = projects.TryGetValue(pair.Key, out var named) ? ReportProjectName(named) : $"Project {pair.Key}",
                    ExtraHours = pair.Value,
                })
                .ToList(),
            ExpectedHours = expectedHours,
            LoggedHours = loggedHours,
            ExtraHours = extraHours,
            ExtraPercent = expectedHours > 0 ? extraHours / expectedHours * 100 : 0,
            WorkingDays = days.Count(day => day.DayType == "work"),
        };
    }

    /// <summary>
    /// The <c>dbo.DayMaster_Lookup</c> day ids from StartDay to EndDay,
    /// wrapping past Sunday for a week such as Sunday to Thursday.
    /// </summary>
    private static IReadOnlySet<int> ReportWorkingDayIds(int startDay, int endDay)
    {
        var ids = new HashSet<int>();

        for (var day = startDay; ; day = day % 7 + 1)
        {
            ids.Add(day);

            if (day == endDay || ids.Count == 7)
            {
                return ids;
            }
        }
    }

    /// <summary>1 = Monday ... 7 = Sunday, as <c>dbo.DayMaster_Lookup</c> numbers them.</summary>
    private static int ReportIsoDayId(DateTime date) => ((int)date.DayOfWeek + 6) % 7 + 1;

    private static string ReportShortDayName(int dayId) =>
        new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }[dayId - 1];

    /// <summary>
    /// How much of the day is on approved leave: 1 for a full day, the
    /// application's <c>NoofDays</c> for a single day shorter than one.
    /// </summary>
    private static decimal ReportLeaveShareOn(DateTime date, IReadOnlyList<ReportLeaveRow> leaves)
    {
        decimal share = 0;

        foreach (var leave in leaves)
        {
            if (date < leave.StartDate.Date || date > leave.EndDate.Date)
            {
                continue;
            }

            var dayShare = leave.StartDate.Date == leave.EndDate.Date && leave.NoOfDays is > 0 and < 1
                ? leave.NoOfDays.Value
                : 1;

            share = Math.Max(share, dayShare);
        }

        return share;
    }

    // ========================================================== Budget Report ==

    public async Task<TimesheetReportFile> GetBudgetReportAsync(TimesheetReportRequest request, CancellationToken cancellationToken = default)
    {
        var scope = await ReportScopeAsync(request, cancellationToken);
        var projectIds = scope.Projects.Select(project => project.ProjectId).ToList();

        var lines = (await _timesheetProjectRepository.GetReportBudgetLinesAsync(projectIds, cancellationToken)).ToLookup(line => line.ProjectId);

        var members = (await _timesheetProjectRepository.GetReportProjectMembersAsync(projectIds, cancellationToken))
            .GroupBy(member => (member.ProjectId, member.UserId))
            .ToDictionary(group => group.Key, group => group.First());

        var monthlyHours = await _timesheetProjectRepository.GetReportMonthlyHoursAsync(request.OrgId, projectIds, scope.ToDate, cancellationToken);
        var periodHours = await _timesheetProjectRepository.GetReportHoursAsync(request.OrgId, projectIds, scope.FromDate, scope.ToDate, cancellationToken);

        var weekendSetups = await _timesheetProjectRepository.GetWeekendSetupsForOrganizationsAsync(new[] { request.OrgId }, cancellationToken);
        var holidays = await _timesheetProjectRepository.GetHolidaysForOrganizationsAsync(new[] { request.OrgId }, scope.FromDate, scope.ToDate, cancellationToken);

        var userIds = members.Keys.Select(key => key.UserId)
            .Concat(monthlyHours.Select(row => row.UserId))
            .Distinct()
            .ToList();

        var users = (await _timesheetProjectRepository.GetReportUsersAsync(userIds, cancellationToken)).ToDictionary(user => user.UserId);

        var monthlyByProject = monthlyHours.ToLookup(row => row.ProjectId);
        var periodByProject = periodHours.ToLookup(row => row.ProjectId);

        var projects = scope.Projects
            .Select(project => BuildReportBudgetProject(
                project,
                request,
                scope,
                lines[project.ProjectId].ToList(),
                members.Where(pair => pair.Key.ProjectId == project.ProjectId).Select(pair => pair.Value).ToList(),
                monthlyByProject[project.ProjectId].ToList(),
                periodByProject[project.ProjectId].ToList(),
                ProjectWorkingCalendar.For(request.OrgId, project.ProjectId, project.ClientId, null, weekendSetups, holidays),
                users))
            .OrderByDescending(project => project.Budget)
            .ThenBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (projects.Count == 0)
        {
            throw new NotFoundException("No project matches the selected filters.");
        }

        if (projects.All(project => project.Budget <= 0 && project.HoursToDate == 0))
        {
            throw new NotFoundException(
                $"No budget or logged time was found for the selected projects up to {ReportFormat.Date(scope.ToDate)}.");
        }

        var symbols = projects.Select(project => project.CurrencySymbol).Distinct().ToList();

        var report = new BudgetReport
        {
            Header = await ReportHeaderAsync(scope, request, cancellationToken),
            Projects = projects,
            CommonCurrencySymbol = symbols.Count == 1 ? symbols[0] : null,
        };

        var document = BudgetReportHtml.Build(report);

        return await PrintReportAsync("budget-report", scope, document, cancellationToken);
    }

    private static BudgetProject BuildReportBudgetProject(
        ReportProjectRow project,
        TimesheetReportRequest request,
        ReportScope scope,
        IReadOnlyList<ReportBudgetLineRow> lines,
        IReadOnlyList<ReportProjectMemberRow> members,
        IReadOnlyList<ReportHoursRow> monthlyHours,
        IReadOnlyList<ReportHoursRow> periodHours,
        ProjectWorkingCalendar calendar,
        IReadOnlyDictionary<int, ReportUserRow> users)
    {
        var rateByUser = members.ToDictionary(member => member.UserId);

        decimal CostRateOf(int userId) =>
            rateByUser.TryGetValue(userId, out var member) ? member.CostRate ?? 0 : 0;

        // Working days of the report period that fall inside the project's own
        // dates, on the project's calendar (weekends and holidays excluded).
        var periodStart = project.StartDate is { } start && start.Date > scope.FromDate ? start.Date : scope.FromDate;
        var periodEnd = project.EndDate is { } end && end.Date < scope.ToDate ? end.Date : scope.ToDate;
        var workingDays = 0;

        for (var date = periodStart; date <= periodEnd; date = date.AddDays(1))
        {
            if (calendar.IsWorkingDay(date))
            {
                workingDays++;
            }
        }

        // The whole project's spend, month by month, from its first logged
        // month (or its start, if earlier) to the report's last month.
        var spendByMonth = monthlyHours
            .GroupBy(row => new DateTime(row.Year, row.Month, 1))
            .ToDictionary(group => group.Key, group => group.Sum(row => row.Hours * CostRateOf(row.UserId)));

        var lastMonth = new DateTime(scope.ToDate.Year, scope.ToDate.Month, 1);
        var firstMonth = spendByMonth.Keys.DefaultIfEmpty(lastMonth).Min();

        if (project.StartDate is { } projectStart && new DateTime(projectStart.Year, projectStart.Month, 1) < firstMonth)
        {
            firstMonth = new DateTime(projectStart.Year, projectStart.Month, 1);
        }

        var months = new List<BudgetMonth>();

        for (var month = firstMonth; month <= lastMonth; month = month.AddMonths(1))
        {
            months.Add(new BudgetMonth { Month = month, Spend = spendByMonth.GetValueOrDefault(month) });
        }

        var usedToDate = spendByMonth.Values.Sum();
        var hoursToDate = (decimal)monthlyHours.Sum(row => row.Hours);

        var toDateByUser = monthlyHours
            .GroupBy(row => row.UserId)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.Hours));

        var periodByUser = periodHours.ToDictionary(row => row.UserId, row => row.Hours);

        // Everyone assigned to the project, plus anyone who logged on it
        // without an assignment (they have no cost rate, and the report says so).
        var memberRows = rateByUser.Keys
            .Union(toDateByUser.Keys)
            .Where(userId => request.UserId is null || userId == request.UserId)
            .Select(userId =>
            {
                rateByUser.TryGetValue(userId, out var member);
                var costRate = member?.CostRate ?? 0;
                var planned = (decimal)((member?.MaxLogHoursPerDay ?? 0) * workingDays);
                var logged = (decimal)periodByUser.GetValueOrDefault(userId);
                var user = users.TryGetValue(userId, out var found) ? found : null;

                return new BudgetMember
                {
                    UserId = userId,
                    Name = user?.Name ?? $"User {userId}",
                    Email = user?.Email ?? string.Empty,
                    CostRate = costRate,
                    HasCostRate = member?.CostRate is not null,
                    MaxHoursPerDay = member?.MaxLogHoursPerDay,
                    PlannedHours = planned,
                    Expected = planned * costRate,
                    LoggedHours = logged,
                    Used = logged * costRate,
                    Billable = logged * (member?.BillRate ?? 0),
                    UsedToDate = toDateByUser.GetValueOrDefault(userId) * costRate,
                };
            })
            .OrderByDescending(member => member.Used)
            .ThenBy(member => member.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // The budget is the sum of the project's budget lines; a project with no
        // lines falls back to dbo.TimesheetProject.TotalBudget.
        var budget = lines.Count > 0 ? lines.Sum(line => line.AllocatedAmount) : project.TotalBudget ?? 0;

        decimal? elapsedPercent = null;
        decimal? forecast = null;

        if (project.StartDate is { } timelineStart && project.EndDate is { } timelineEnd && timelineEnd.Date >= timelineStart.Date)
        {
            var totalDays = (decimal)((timelineEnd.Date - timelineStart.Date).TotalDays + 1);
            var elapsedDays = (decimal)((scope.ToDate - timelineStart.Date).TotalDays + 1);

            elapsedPercent = Math.Clamp(elapsedDays / totalDays * 100, 0, 100);
            forecast = elapsedPercent > 0 ? usedToDate / (elapsedPercent.Value / 100) : null;
        }

        var usedPercent = budget > 0 ? usedToDate / budget * 100 : 0;

        var health = budget <= 0 ? "no-budget"
            : usedToDate > budget ? "over-budget"
            : forecast is { } projected && projected > budget * 1.03m ? "at-risk"
            : elapsedPercent is > 0 && usedPercent / elapsedPercent.Value < 0.6m ? "under-utilised"
            : "on-track";

        return new BudgetProject
        {
            Code = project.Code,
            Name = ReportProjectName(project),
            ClientName = project.ClientName,
            StatusName = project.StatusName,
            StartDate = project.StartDate,
            EndDate = project.EndDate,
            CurrencySymbol = project.CurrencySymbol ?? string.Empty,
            Lines = lines
                .Select(line => new BudgetLine
                {
                    Category = string.IsNullOrWhiteSpace(line.CategoryName) ? "Uncategorised" : line.CategoryName,
                    Hours = line.AllocatedHours,
                    Rate = line.HourlyRate,
                    Amount = line.AllocatedAmount,
                })
                .ToList(),
            Members = memberRows,
            Months = months,
            Budget = budget,
            BudgetHours = lines.Sum(line => line.AllocatedHours),
            UsedToDate = usedToDate,
            HoursToDate = hoursToDate,
            PeriodExpected = memberRows.Sum(member => member.Expected),
            PeriodUsed = memberRows.Sum(member => member.Used),
            PeriodBillable = memberRows.Sum(member => member.Billable),
            PeriodHours = memberRows.Sum(member => member.LoggedHours),
            PeriodPlannedHours = memberRows.Sum(member => member.PlannedHours),
            PeriodWorkingDays = workingDays,
            ElapsedPercent = elapsedPercent,
            Forecast = forecast,
            Health = health,
        };
    }

    // ================================================================ shared ==

    /// <summary>
    /// Checks the request against the database - the organisation, project and
    /// user exist and belong together - and reads the organisation's projects.
    /// </summary>
    private async Task<ReportScope> ReportScopeAsync(TimesheetReportRequest request, CancellationToken cancellationToken)
    {
        ValidateReportRequest(request);

        var organizationName = await _timesheetProjectRepository.GetReportOrganizationNameAsync(request.OrgId, cancellationToken)
            ?? throw new NotFoundException($"Organisation '{request.OrgId}' was not found.");

        var allProjects = await _timesheetProjectRepository.GetReportProjectsAsync(request.OrgId, null, null, cancellationToken);

        if (request.ProjectId is { } projectId && allProjects.All(project => project.ProjectId != projectId))
        {
            throw new NotFoundException($"Project '{projectId}' was not found in organisation '{request.OrgId}'.");
        }

        if (request.UserId is { } userId
            && !await _timesheetProjectRepository.ReportUserBelongsToOrganizationAsync(userId, request.OrgId, cancellationToken))
        {
            throw new NotFoundException($"User '{userId}' was not found in organisation '{request.OrgId}'.");
        }

        var projects = allProjects
            .Where(project => (request.ProjectId is null || project.ProjectId == request.ProjectId)
                              && (request.SubmissionType is null || project.SubmissionFrequency == request.SubmissionType))
            .ToList();

        return new ReportScope(
            organizationName,
            request.FromDate!.Value.Date,
            request.ToDate!.Value.Date,
            allProjects,
            projects);
    }

    private async Task<ReportHeader> ReportHeaderAsync(ReportScope scope, TimesheetReportRequest request, CancellationToken cancellationToken)
    {
        var filters = new List<string>();

        filters.Add(request.ProjectId is { } projectId
            ? $"Project: {ReportProjectName(scope.AllProjects.First(project => project.ProjectId == projectId))}"
            : "All projects");

        if (request.UserId is { } userId)
        {
            var user = (await _timesheetProjectRepository.GetReportUsersAsync(new[] { userId }, cancellationToken)).FirstOrDefault();
            filters.Add($"Employee: {user?.Name ?? $"User {userId}"}");
        }
        else
        {
            filters.Add("All employees");
        }

        filters.Add(request.SubmissionType is { } type
            ? $"Submission: {ReportFrequencyName(type)}"
            : "All submission types");

        return new ReportHeader
        {
            OrganizationId = request.OrgId,
            OrganizationName = scope.OrganizationName,
            FromDate = scope.FromDate,
            ToDate = scope.ToDate,
            GeneratedAtUtc = _dateTimeProvider.UtcNow,
            Filters = filters,
        };
    }

    private async Task<TimesheetReportFile> PrintReportAsync(
        string reportName,
        ReportScope scope,
        ReportDocument document,
        CancellationToken cancellationToken)
    {
        var content = await _pdfRenderer.RenderAsync(document.Html, document.HeaderTemplate, document.FooterTemplate, cancellationToken);

        return new TimesheetReportFile
        {
            FileName = string.Create(
                CultureInfo.InvariantCulture,
                $"{reportName}_{scope.FromDate:yyyyMMdd}-{scope.ToDate:yyyyMMdd}.pdf"),
            Content = content,
        };
    }

    private static string ReportProjectName(ReportProjectRow project) =>
        string.IsNullOrWhiteSpace(project.ProjectName) ? project.Code : project.ProjectName;

    private static string? ReportFrequencyName(int? frequency) => frequency switch
    {
        Constants.TimesheetProject.SubmissionFrequency.Weekly => "Weekly",
        Constants.TimesheetProject.SubmissionFrequency.FifteenDays => "Every 15 days",
        Constants.TimesheetProject.SubmissionFrequency.Monthly => "Monthly",
        _ => null,
    };

    /// <summary>What a request resolved to: the organisation, its dates and the projects it selects.</summary>
    private sealed record ReportScope(
        string OrganizationName,
        DateTime FromDate,
        DateTime ToDate,
        IReadOnlyList<ReportProjectRow> AllProjects,
        IReadOnlyList<ReportProjectRow> Projects);

    /// <summary>What a report answers when the filters select no time log at all.</summary>
    private static string ReportNothingLoggedMessage(ReportScope scope) =>
        $"No time was logged between {ReportFormat.Date(scope.FromDate)} and {ReportFormat.Date(scope.ToDate)} for the selected filters.";

    /// <summary>The status a report shows for a sheet with no submission row.</summary>
    private const string ReportNotSubmitted = "Not submitted";

    /// <summary>The longest range one report may cover; past a year the PDF stops being readable.</summary>
    private const int ReportMaximumRangeInDays = 366;

    /// <summary>
    /// Shape of a report request, checked before anything is read: an
    /// organisation, a date range that runs forwards and is not too long, and
    /// well-formed optional filters.
    /// </summary>
    private static void ValidateReportRequest(TimesheetReportRequest request)
    {
        var failures = new Dictionary<string, string[]>();

        if (request.OrgId <= 0)
        {
            failures[nameof(TimesheetReportRequest.OrgId)] = new[] { "OrgId is required and must be greater than 0." };
        }

        if (request.FromDate is null)
        {
            failures[nameof(TimesheetReportRequest.FromDate)] = new[] { "FromDate is required." };
        }

        if (request.ToDate is null)
        {
            failures[nameof(TimesheetReportRequest.ToDate)] = new[] { "ToDate is required." };
        }
        else if (request.FromDate is { } fromDate)
        {
            if (request.ToDate.Value.Date < fromDate.Date)
            {
                failures[nameof(TimesheetReportRequest.ToDate)] = new[] { "ToDate must not be earlier than FromDate." };
            }
            else if (request.ToDate.Value.Date > fromDate.Date.AddDays(ReportMaximumRangeInDays - 1))
            {
                failures[nameof(TimesheetReportRequest.ToDate)] = new[] { $"A report can cover at most {ReportMaximumRangeInDays} days." };
            }
        }

        if (request.ProjectId is <= 0)
        {
            failures[nameof(TimesheetReportRequest.ProjectId)] = new[] { "ProjectId must be greater than 0 when given." };
        }

        if (request.UserId is <= 0)
        {
            failures[nameof(TimesheetReportRequest.UserId)] = new[] { "UserId must be greater than 0 when given." };
        }

        if (request.SubmissionType is { } submissionType
            && submissionType != Constants.TimesheetProject.SubmissionFrequency.Weekly
            && submissionType != Constants.TimesheetProject.SubmissionFrequency.Monthly)
        {
            failures[nameof(TimesheetReportRequest.SubmissionType)] = new[] { "SubmissionType must be 1 (Weekly) or 3 (Monthly) when given." };
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }
    }
}
