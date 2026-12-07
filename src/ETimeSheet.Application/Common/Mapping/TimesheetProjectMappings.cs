using System.Globalization;
using System.Net;
using System.Text;
using ETimeSheet.Application.Models;
using ETimeSheet.Application.Models.Entities;
using ETimeSheet.Shared.Utilities;

namespace ETimeSheet.Application.Common.Mapping;

/// <summary>
/// Hand-written projections from the TimesheetProject procedure rows to the
/// TimesheetProject response, explicit for the same reason as
/// <see cref="AdminMappings"/>.
/// </summary>
internal static class TimesheetProjectMappings
{
    /// <summary>Projects a project row from <c>spc_GetTimesheetProject</c> to the project response.</summary>
    internal static TimesheetProjectResponse ToResponse(this TimesheetProjectDetail project) => new()
    {
        ProjectId = project.ProjectId,
        Code = project.Code,
        ProjectName = project.ProjectName,
        TotalBudget = project.TotalBudget,
        TotalHours = project.TotalHours,
        StartDate = project.StartDate,
        EndDate = project.EndDate,
        CurrencyCode = project.CurrencyCode,
        CurrencySymbol = project.CurrencySymbol,
        Status = project.Status,
        StatusName = project.StatusName,
        ClientId = project.ClientId,
        ClientName = project.ClientName,
        SubmissionFrequency = project.SubmissionFrequency,
        SubmissionFrequencyName = project.SubmissionFrequencyName,
        AutoApproveInDays = project.AutoApproveInDays,
    };

    /// <summary>Projects the project <c>spc_AddEditTimesheetProject</c> saved to the project response.</summary>
    internal static TimesheetProjectResponse ToResponse(this TimesheetProjectSaveDetail project) => new()
    {
        ProjectId = project.ProjectId,
        Code = project.Code,
        ProjectName = project.ProjectName,
        TotalBudget = project.TotalBudget,
        TotalHours = project.TotalHours,
        StartDate = project.StartDate,
        EndDate = project.EndDate,
        CurrencyCode = project.CurrencyCode,
        CurrencySymbol = project.CurrencySymbol,
        Status = project.Status,
        StatusName = project.StatusName,
        ClientId = project.ClientId,
        ClientName = project.ClientName,
        SubmissionFrequency = project.SubmissionFrequency,
        SubmissionFrequencyName = project.SubmissionFrequencyName,
        AutoApproveInDays = project.AutoApproveInDays,
    };

    /// <summary>Projects a status row from <c>spc_GetTimesheetProjectStatus</c> to the status response.</summary>
    internal static TimesheetProjectStatusResponse ToResponse(this TimesheetProjectStatusDetail status) => new()
    {
        StatusId = status.StatusId,
        Status = status.Status,
        ColorCode = status.ColorCode,
    };

    /// <summary>Projects the row <c>spc_AddEditTimesheetProjectStatus</c> returns to the status response.</summary>
    internal static TimesheetProjectStatusResponse ToResponse(this TimesheetProjectStatusSaveDetail status) => new()
    {
        StatusId = status.StatusId,
        Status = status.Status,
        ColorCode = status.ColorCode,
    };

    /// <summary>Projects a budget row from <c>spc_GetTimesheetProjectBudget</c> to the budget response.</summary>
    internal static TimesheetProjectBudgetResponse ToResponse(this TimesheetProjectBudgetDetail budget) => new()
    {
        BudgetId = budget.BudgetId,
        ProjectCode = budget.ProjectCode,
        ProjectCategoryId = budget.ProjectCategoryId,
        CategoryName = budget.CategoryName,
        AllocatedHours = budget.AllocatedHours,
        HourlyRate = budget.HourlyRate,
        AllocatedAmount = budget.AllocatedAmount,
        PeriodStart = budget.PeriodStart,
        PeriodEnd = budget.PeriodEnd,
    };

    /// <summary>Projects the budget line <c>spc_AddEditTimesheetProjectBudget</c> saved to the budget response.</summary>
    internal static TimesheetProjectBudgetResponse ToResponse(this TimesheetProjectBudgetSaveDetail budget) => new()
    {
        BudgetId = budget.BudgetId,
        ProjectCode = budget.ProjectCode,
        ProjectCategoryId = budget.ProjectCategoryId,
        CategoryName = budget.CategoryName,
        AllocatedHours = budget.AllocatedHours,
        HourlyRate = budget.HourlyRate,
        AllocatedAmount = budget.AllocatedAmount,
        PeriodStart = budget.PeriodStart,
        PeriodEnd = budget.PeriodEnd,
    };

    /// <summary>Projects a budget row from <c>spc_GetTimesheetProjectBudgetByOrgID</c> to the budget-by-organisation response.</summary>
    internal static TimesheetProjectBudgetByOrgResponse ToResponse(this TimesheetProjectBudgetByOrgDetail budget) => new()
    {
        ProjectId = budget.ProjectId,
        ProjectCode = budget.ProjectCode,
        ProjectName = budget.ProjectName,
        BudgetId = budget.BudgetId,
        ProjectCategoryId = budget.ProjectCategoryId,
        CategoryName = budget.CategoryName,
        AllocatedHours = budget.AllocatedHours,
        HourlyRate = budget.HourlyRate,
        AllocatedAmount = budget.AllocatedAmount,
        PeriodStart = budget.PeriodStart,
        PeriodEnd = budget.PeriodEnd,
    };

    /// <summary>
    /// Projects the user's columns of a <c>spc_GetTimesheetUserListByOrgID</c>
    /// row to the list response. The procedure repeats them on every
    /// assignment row of the user, so any one row of the group will do.
    /// <para>
    /// The job type, rates, range, coordinates and daily cap are the
    /// assignment's, not the user's, so they are not here: each one is
    /// reported on its own project, by
    /// <see cref="ToUserListProjectResponse"/>.
    /// </para>
    /// </summary>
    internal static TimesheetUserListResponse ToUserListResponse(
        this TimesheetUserListDetail user,
        List<TimesheetUserListProjectResponse> projects) => new()
    {
        UserId = user.UserId,
        Name = user.Name,
        Email = user.Email,
        OrganizationId = user.OrganizationId,
        CountryId = user.CountryId,
        CountryName = user.CountryName,
        Address = user.Address,
        CurrencyId = user.CurrencyId,
        CurrencyName = user.CurrencyName,
        CurrencySymbol = user.CurrencySymbol,
        ProjectDetails = projects,
    };

    /// <summary>
    /// Projects the assignment's columns of a
    /// <c>spc_GetTimesheetUserListByOrgID</c> row to one entry of that
    /// response's project list.
    /// </summary>
    internal static TimesheetUserListProjectResponse ToUserListProjectResponse(
        this TimesheetUserListDetail user) => new()
    {
        TimesheetUserProjectSetupId = user.TimesheetUserProjectSetupId,
        ProjectId = user.ProjectId,
        ProjectCode = user.ProjectCode,
        ProjectName = user.ProjectName,
        ProjectRoleId = user.ProjectRoleId,
        ProjectRoleName = user.ProjectRoleName,
        JobType = user.JobType,
        CostRate = user.CostRate,
        BillRate = user.BillRate,
        WorkLocationRange = user.WorkLocationRange,
        ProjectLocationLatitude = user.ProjectLocationLatitude,
        ProjectLocationLongitude = user.ProjectLocationLongitude,
        MaxLogHoursPerDay = user.MaxLogHoursPerDay,
        IsTimeLogDisabled = user.IsTimeLogDisabled,
    };

    /// <summary>
    /// Projects the user's columns of a <c>spc_GetTimesheetUserDetailsByUserID</c>
    /// row to the user details response, with its projects.
    /// </summary>
    internal static TimesheetUserDetailsResponse ToUserDetailsResponse(
        this TimesheetUserDetailsDetail user,
        List<TimesheetUserProjectResponse> projects) => new()
    {
        UserId = user.UserId,
        Name = user.Name,
        Email = user.Email,
        Address = user.Address,
        ProfilePicture = user.ProfilePicture,
        OrganizationId = user.OrganizationId,
        OrganizationName = user.OrganizationName,
        CountryId = user.CountryId,
        CountryName = user.CountryName,
        CurrencyId = user.CurrencyId,
        CurrencyName = user.CurrencyName,
        CurrencySymbol = user.CurrencySymbol,
        TimeZone = user.TimeZone,
        Projects = projects,
    };

    /// <summary>
    /// Projects the assignment columns of a <c>spc_GetTimesheetUserDetailsByUserID</c>
    /// row - one that has an assignment - to a project of the user details
    /// response.
    /// </summary>
    internal static TimesheetUserProjectResponse ToUserProjectResponse(
        this TimesheetUserDetailsDetail row,
        string? currentSheetStatusName) => new()
    {
        TimesheetUserProjectSetupId = row.TimesheetUserProjectSetupId!.Value,
        ProjectId = row.ProjectId,
        ProjectCode = row.ProjectCode,
        ProjectName = row.ProjectName,
        ProjectStatus = row.ProjectStatus,
        ProjectStartDate = row.ProjectStartDate,
        ProjectEndDate = row.ProjectEndDate,
        SubmissionFrequency = row.SubmissionFrequency,
        ProjectCurrencyId = row.ProjectCurrencyId,
        ProjectCurrencyName = row.ProjectCurrencyName,
        ProjectCurrencySymbol = row.ProjectCurrencySymbol,
        ProjectCountryId = row.ProjectCountryId,
        ProjectCountryName = row.ProjectCountryName,
        ProjectRoleId = row.ProjectRoleId,
        ProjectRoleName = row.ProjectRoleName,
        JobType = row.JobType,
        CostRate = row.CostRate,
        BillRate = row.BillRate,
        MaxLogHoursPerDay = row.MaxLogHoursPerDay,
        IsTimeLogDisabled = row.IsTimeLogDisabled,
        TotalExpectedHours = row.TotalExpectedHours,
        TotalLoggedHours = row.TotalLoggedHours ?? 0,
        CurrentPeriodStartDate = row.CurrentPeriodStartDate,
        CurrentPeriodEndDate = row.CurrentPeriodEndDate,
        CurrentPeriodLoggedHours = row.CurrentPeriodLoggedHours,
        CurrentSheetSubmissionCode = row.CurrentSheetSubmissionCode,
        CurrentSheetStatusId = row.CurrentSheetStatusId,
        CurrentSheetStatusName = currentSheetStatusName,
        ClientId = row.ClientId,
        ClientCode = row.ClientCode,
        ClientName = row.ClientName,
        ClientBillingEmail = row.ClientBillingEmail,
        ClientPhoneNumber = row.ClientPhoneNumber,
        ClientBillingAddress = row.ClientBillingAddress,
        ProjectLocationLatitude = row.ProjectLocationLatitude,
        ProjectLocationLongitude = row.ProjectLocationLongitude,
    };

    /// <summary>Projects a holiday row from <c>spc_GetTimesheetHolidaySetup</c> to the holiday response.</summary>
    internal static TimesheetHolidaySetupResponse ToResponse(this TimesheetHolidaySetupDetail holiday) => new()
    {
        TimesheetHolidaySetupId = holiday.TimesheetHolidaySetupId,
        HolidayDate = holiday.HolidayDate,
        Description = holiday.Description,
        OrganizationId = holiday.OrganizationId,
        CountryId = holiday.CountryId,
        CountryName = holiday.CountryName,
        ClientId = holiday.ClientId,
        ClientName = holiday.ClientName,
        ProjectId = holiday.ProjectId,
        ProjectCode = holiday.ProjectCode,
        ProjectName = holiday.ProjectName,
        CreateDate = holiday.CreateDate,
        CreatedBy = holiday.CreatedBy,
    };

    /// <summary>Projects the row <c>spc_AddEditTimesheetHolidaySetup</c> returns to the holiday response.</summary>
    internal static TimesheetHolidaySetupResponse ToResponse(this TimesheetHolidaySetupSaveDetail holiday) => new()
    {
        TimesheetHolidaySetupId = holiday.TimesheetHolidaySetupId,
        HolidayDate = holiday.HolidayDate,
        Description = holiday.Description,
        OrganizationId = holiday.OrganizationId,
        CountryId = holiday.CountryId,
        CountryName = holiday.CountryName,
        ClientId = holiday.ClientId,
        ClientName = holiday.ClientName,
        ProjectId = holiday.ProjectId,
        ProjectCode = holiday.ProjectCode,
        ProjectName = holiday.ProjectName,
        CreateDate = holiday.CreateDate,
        CreatedBy = holiday.CreatedBy,
    };

    /// <summary>Projects a setup row from <c>spc_GetTimesheetWeekendSetup</c> to the weekend setup response.</summary>
    internal static TimesheetWeekendSetupResponse ToResponse(this TimesheetWeekendSetupDetail setup) => new()
    {
        TimeSheetWeekendSetupId = setup.TimeSheetWeekendSetupId,
        OrganizationId = setup.OrganizationId,
        ClientId = setup.ClientId,
        ClientName = setup.ClientName,
        ProjectId = setup.ProjectId,
        ProjectCode = setup.ProjectCode,
        ProjectName = setup.ProjectName,
        IsMondayWeekend = setup.IsMondayWeekend,
        IsTuesdayWeekend = setup.IsTuesdayWeekend,
        IsWednesdayWeekend = setup.IsWednesdayWeekend,
        IsThursdayWeekend = setup.IsThursdayWeekend,
        IsFridayWeekend = setup.IsFridayWeekend,
        IsSaturdayWeekend = setup.IsSaturdayWeekend,
        IsSundayWeekend = setup.IsSundayWeekend,
        CreateDate = setup.CreateDate,
        CreatedBy = setup.CreatedBy,
        UpdatedDate = setup.UpdatedDate,
        UpdatedBy = setup.UpdatedBy,
    };

    /// <summary>Projects the row <c>spc_AddEditTimesheetWeekendSetup</c> returns to the weekend setup response.</summary>
    internal static TimesheetWeekendSetupResponse ToResponse(this TimesheetWeekendSetupSaveDetail setup) => new()
    {
        TimeSheetWeekendSetupId = setup.TimeSheetWeekendSetupId,
        OrganizationId = setup.OrganizationId,
        ClientId = setup.ClientId,
        ClientName = setup.ClientName,
        ProjectId = setup.ProjectId,
        ProjectCode = setup.ProjectCode,
        ProjectName = setup.ProjectName,
        IsMondayWeekend = setup.IsMondayWeekend,
        IsTuesdayWeekend = setup.IsTuesdayWeekend,
        IsWednesdayWeekend = setup.IsWednesdayWeekend,
        IsThursdayWeekend = setup.IsThursdayWeekend,
        IsFridayWeekend = setup.IsFridayWeekend,
        IsSaturdayWeekend = setup.IsSaturdayWeekend,
        IsSundayWeekend = setup.IsSundayWeekend,
        CreateDate = setup.CreateDate,
        CreatedBy = setup.CreatedBy,
        UpdatedDate = setup.UpdatedDate,
        UpdatedBy = setup.UpdatedBy,
    };

    /// <summary>Projects an assignment row from <c>spc_GetUserAccessSetup</c> to the role assignment response.</summary>
    internal static TimesheetRoleAssignmentResponse ToResponse(this TimesheetRoleAssignmentDetail assignment) => new()
    {
        AssignmentId = assignment.AssignmentId,
        UserId = assignment.UserId,
        UserName = assignment.UserName,
        Email = assignment.Email,
        OrganizationId = assignment.OrganizationId,
        IsClientSetup = assignment.IsClientSetup,
        IsProject = assignment.IsProject,
        IsProjectBudget = assignment.IsProjectBudget,
        IsProjectCategory = assignment.IsProjectCategory,
        IsStatusSetup = assignment.IsStatusSetup,
        IsRoleSetup = assignment.IsRoleSetup,
        IsUserSetup = assignment.IsUserSetup,
        IsTimeLog = assignment.IsTimeLog,
        IsViewTimesheet = assignment.IsViewTimesheet,
        IsUserLeaveApply = assignment.IsUserLeaveApply,
        IsLeaveSetup = assignment.IsLeaveSetup,
        IsLeaveAssignmentUser = assignment.IsLeaveAssignmentUser,
        IsLeaveApproveReject = assignment.IsLeaveApproveReject,
        IsReportView = assignment.IsReportView,
        IsWeekendSetup = assignment.IsWeekendSetup,
        IsHolidaySetup = assignment.IsHolidaySetup,
        CreateDate = assignment.CreateDate,
        CreatedBy = assignment.CreatedBy,
        UpdatedDate = assignment.UpdatedDate,
        UpdatedBy = assignment.UpdatedBy,
    };

    /// <summary>Projects the row <c>spc_AddEditUserAccessSetup</c> returns to the role assignment response.</summary>
    internal static TimesheetRoleAssignmentResponse ToResponse(this TimesheetRoleAssignmentSaveDetail assignment) => new()
    {
        AssignmentId = assignment.AssignmentId,
        UserId = assignment.UserId,
        UserName = assignment.UserName,
        Email = assignment.Email,
        OrganizationId = assignment.OrganizationId,
        IsClientSetup = assignment.IsClientSetup,
        IsProject = assignment.IsProject,
        IsProjectBudget = assignment.IsProjectBudget,
        IsProjectCategory = assignment.IsProjectCategory,
        IsStatusSetup = assignment.IsStatusSetup,
        IsRoleSetup = assignment.IsRoleSetup,
        IsUserSetup = assignment.IsUserSetup,
        IsTimeLog = assignment.IsTimeLog,
        IsViewTimesheet = assignment.IsViewTimesheet,
        IsUserLeaveApply = assignment.IsUserLeaveApply,
        IsLeaveSetup = assignment.IsLeaveSetup,
        IsLeaveAssignmentUser = assignment.IsLeaveAssignmentUser,
        IsLeaveApproveReject = assignment.IsLeaveApproveReject,
        IsReportView = assignment.IsReportView,
        IsWeekendSetup = assignment.IsWeekendSetup,
        IsHolidaySetup = assignment.IsHolidaySetup,
        CreateDate = assignment.CreateDate,
        CreatedBy = assignment.CreatedBy,
        UpdatedDate = assignment.UpdatedDate,
        UpdatedBy = assignment.UpdatedBy,
    };

    /// <summary>
    /// Projects a user's day on a project, and the submission period it is in,
    /// to the time log response.
    /// </summary>
    internal static TimesheetProjectTimeLogResponse ToResponse(
        this TimesheetProjectTimeLog timeLog,
        DateTime? periodStartDate,
        DateTime? periodEndDate,
        int statusId,
        string statusName) => new()
    {
        TimesheetProjectTimeLogId = timeLog.TimesheetProjectTimeLogId,
        UserId = timeLog.UserId,
        ProjectId = timeLog.ProjectId,
        OrganizationId = timeLog.OrganizationId,
        SheetSubmissionCode = timeLog.SheetSubmissionCode,
        PeriodStartDate = periodStartDate,
        PeriodEndDate = periodEndDate,
        StatusId = statusId,
        StatusName = statusName,
        LogDate = timeLog.LogDate,
        HoursLogged = timeLog.HoursLogged,
        IsRemoteLog = timeLog.IsRemoteLog,
        Description = timeLog.Description,
        CreateDate = timeLog.CreateDate,
        CreatedBy = timeLog.CreatedBy,
        UpdateDate = timeLog.UpdateDate,
        UpdatedBy = timeLog.UpdatedBy,
    };

    /// <summary>
    /// Projects a stored sheet to the sheet response. <paramref name="project"/>
    /// is null only for a sheet whose project no longer exists.
    /// </summary>
    internal static TimesheetProjectSheetResponse ToResponse(
        this TimesheetProjectSheetDetail sheet,
        TimesheetProject? project,
        string statusName) => new()
    {
        TimesheetProjectSubmissionId = sheet.TimesheetProjectSubmissionId,
        SheetSubmissionCode = sheet.SheetSubmissionCode,
        StatusId = sheet.StatusId,
        StatusName = statusName,
        UserId = sheet.UserId,
        ProjectId = sheet.ProjectId,
        ProjectCode = project?.Code,
        ProjectName = project?.ProjectName,
        PeriodStartDate = sheet.PeriodStartDate,
        PeriodEndDate = sheet.PeriodEndDate,
        TimeLogCount = sheet.TimeLogCount,
        TotalMinutesLogged = sheet.TotalMinutesLogged,
        TotalHoursLogged = ToHours(sheet.TotalMinutesLogged),
        SubmittedBy = sheet.SubmittedBy,
        SubmittedDate = sheet.SubmittedDate,
        ApprovedBy = sheet.ApprovedBy,
        ApprovedDate = sheet.ApprovedDate,
        RejectedBy = sheet.RejectedBy,
        RejectedDate = sheet.RejectedDate,
        RejectionReason = sheet.RejectionReason,
        // A null column - a sheet that predates it - is read as 0: the
        // response promises 0 or 1, so the third state stops at this line.
        IsAutoApprove = sheet.IsAutoApprove ?? Constants.TimesheetProjectSubmission.AutoApprove.No,
    };

    /// <summary>Minutes as hours, rounded to 2 places: 90 is 1.5.</summary>
    internal static decimal ToHours(int minutes) => decimal.Round(minutes / 60m, 2);

    /// <summary>Projects an approver setup row from <c>spc_GetTimesheetApproverSetup</c> to the approver setup response.</summary>
    internal static TimesheetApproverSetupResponse ToResponse(this TimesheetApproverSetupDetail setup) => new()
    {
        TimesheetApproverSetupId = setup.TimesheetApproverSetupId,
        OrganizationId = setup.OrganizationId,
        ProjectId = setup.ProjectId,
        ProjectCode = setup.ProjectCode,
        ProjectName = setup.ProjectName,
        ApproverId = setup.ApproverId,
        ApproverName = setup.ApproverName,
        ApproverEmail = setup.ApproverEmail,
        IsTimesheetApprover = setup.IsTimesheetApprover,
        IsLeaveApprover = setup.IsLeaveApprover,
        CreateDate = setup.CreateDate,
        CreatedBy = setup.CreatedBy,
    };

    /// <summary>Projects the row <c>spc_AddEditTimesheetApproverSetup</c> returns to the approver setup response.</summary>
    internal static TimesheetApproverSetupResponse ToResponse(this TimesheetApproverSetupSaveDetail setup) => new()
    {
        TimesheetApproverSetupId = setup.TimesheetApproverSetupId,
        OrganizationId = setup.OrganizationId,
        ProjectId = setup.ProjectId,
        ProjectCode = setup.ProjectCode,
        ProjectName = setup.ProjectName,
        ApproverId = setup.ApproverId,
        ApproverName = setup.ApproverName,
        ApproverEmail = setup.ApproverEmail,
        IsTimesheetApprover = setup.IsTimesheetApprover,
        IsLeaveApprover = setup.IsLeaveApprover,
        CreateDate = setup.CreateDate,
        CreatedBy = setup.CreatedBy,
    };

    /// <summary>Projects a leave type row from <c>spc_GetTimesheetLeaveSetup</c> to the leave setup response.</summary>
    internal static TimesheetLeaveSetupResponse ToResponse(this TimesheetLeaveSetupDetail leaveType) => new()
    {
        LeaveTypeId = leaveType.LeaveTypeId,
        OrganizationId = leaveType.OrganizationId,
        LeaveType = leaveType.LeaveType,
        NoOfLeaveAllocated = leaveType.NoOfLeaveAllocated,
    };

    /// <summary>Projects the row <c>spc_AddEditTimesheetLeaveSetup</c> returns to the leave setup response.</summary>
    internal static TimesheetLeaveSetupResponse ToResponse(this TimesheetLeaveSetupSaveDetail leaveType) => new()
    {
        LeaveTypeId = leaveType.LeaveTypeId,
        OrganizationId = leaveType.OrganizationId,
        LeaveType = leaveType.LeaveType,
        NoOfLeaveAllocated = leaveType.NoOfLeaveAllocated,
    };

    /// <summary>Projects an assignment row from <c>spc_GetTimesheetUserLeaveAssignment</c> to the leave assignment response.</summary>
    internal static TimesheetUserLeaveAssignmentResponse ToResponse(this TimesheetUserLeaveAssignmentDetail assignment) => new()
    {
        TimesheetLeaveAssignmentUserId = assignment.TimesheetLeaveAssignmentUserId,
        UserId = assignment.UserId,
        UserName = assignment.UserName,
        Email = assignment.Email,
        OrganizationId = assignment.OrganizationId,
        LeaveTypeId = assignment.LeaveTypeId,
        LeaveType = assignment.LeaveType,
        NoOfLeaveAllocated = assignment.NoOfLeaveAllocated,
        BalanceLeave = assignment.BalanceLeave,
    };

    /// <summary>Projects the row <c>spc_AddTimesheetUserLeaveAssignment</c> returns to the leave assignment response.</summary>
    internal static TimesheetUserLeaveAssignmentResponse ToResponse(this TimesheetUserLeaveAssignmentAddDetail assignment) => new()
    {
        TimesheetLeaveAssignmentUserId = assignment.TimesheetLeaveAssignmentUserId,
        UserId = assignment.UserId,
        UserName = assignment.UserName,
        Email = assignment.Email,
        OrganizationId = assignment.OrganizationId,
        LeaveTypeId = assignment.LeaveTypeId,
        LeaveType = assignment.LeaveType,
        NoOfLeaveAllocated = assignment.NoOfLeaveAllocated,
        BalanceLeave = assignment.BalanceLeave,
    };

    /// <summary>Projects the row <c>spc_EditTimesheetUserLeaveAssignment</c> returns to the leave assignment response.</summary>
    internal static TimesheetUserLeaveAssignmentResponse ToResponse(this TimesheetUserLeaveAssignmentEditDetail assignment) => new()
    {
        TimesheetLeaveAssignmentUserId = assignment.TimesheetLeaveAssignmentUserId,
        UserId = assignment.UserId,
        UserName = assignment.UserName,
        Email = assignment.Email,
        OrganizationId = assignment.OrganizationId,
        LeaveTypeId = assignment.LeaveTypeId,
        LeaveType = assignment.LeaveType,
        NoOfLeaveAllocated = assignment.NoOfLeaveAllocated,
        BalanceLeave = assignment.BalanceLeave,
    };

    /// <summary>Projects an application row from <c>spc_GetTimesheetUserLeaveApply</c> to the leave apply response.</summary>
    internal static TimesheetUserLeaveApplyResponse ToResponse(this TimesheetUserLeaveApplyDetail application) => new()
    {
        TimesheetLeaveUserApplyId = application.TimesheetLeaveUserApplyId,
        LeaveId = application.LeaveId,
        UserId = application.UserId,
        UserName = application.UserName,
        Email = application.Email,
        OrganizationId = application.OrganizationId,
        LeaveTypeId = application.LeaveTypeId,
        LeaveType = application.LeaveType,
        StartDate = application.StartDate,
        EndDate = application.EndDate,
        NoOfDays = application.NoOfDays,
        UserComments = application.UserComments,
        ApproverComments = application.ApproverComments,
        LeaveStatus = application.LeaveStatus,
        LeaveStatusName = application.LeaveStatusName,
        ApprovedDate = application.ApprovedDate,
        ApprovedBy = application.ApprovedBy,
        RejectedDate = application.RejectedDate,
        RejectedBy = application.RejectedBy,
    };

    /// <summary>Projects the row <c>spc_AddEditTimesheetUserLeaveApply</c> returns to the leave apply response.</summary>
    internal static TimesheetUserLeaveApplyResponse ToResponse(this TimesheetUserLeaveApplySaveDetail application) => new()
    {
        TimesheetLeaveUserApplyId = application.TimesheetLeaveUserApplyId,
        LeaveId = application.LeaveId,
        UserId = application.UserId,
        UserName = application.UserName,
        Email = application.Email,
        OrganizationId = application.OrganizationId,
        LeaveTypeId = application.LeaveTypeId,
        LeaveType = application.LeaveType,
        StartDate = application.StartDate,
        EndDate = application.EndDate,
        NoOfDays = application.NoOfDays,
        UserComments = application.UserComments,
        ApproverComments = application.ApproverComments,
        LeaveStatus = application.LeaveStatus,
        LeaveStatusName = application.LeaveStatusName,
        ApprovedDate = application.ApprovedDate,
        ApprovedBy = application.ApprovedBy,
        RejectedDate = application.RejectedDate,
        RejectedBy = application.RejectedBy,
    };

    /// <summary>
    /// Projects a selfie attendance session, and the time log its check-out
    /// wrote if any, to the selfie response.
    /// </summary>
    internal static TimesheetProjectTimeBySelfieResponse ToTimeBySelfieResponse(
        this TimesheetUserSelfieAttendance attendance,
        string action,
        TimesheetProjectTimeLogResponse? timeLog) => new()
    {
        AttendanceId = attendance.AttendanceId,
        Action = action,
        UserId = attendance.UserId,
        ProjectId = attendance.ProjectId,
        OrganizationId = attendance.OrganizationId,
        CheckInDateTimeUtc = attendance.CheckInDateTimeUtc,
        CheckInSelfiePath = attendance.CheckInSelfiePath,
        CheckInLatitude = attendance.CheckInLatitude,
        CheckInLongitude = attendance.CheckInLongitude,
        CheckOutDateTimeUtc = attendance.CheckOutDateTimeUtc,
        CheckOutSelfiePath = attendance.CheckOutSelfiePath,
        CheckOutLatitude = attendance.CheckOutLatitude,
        CheckOutLongitude = attendance.CheckOutLongitude,
        LoggedMinutes = attendance.LoggedMinutes,
        TimeLog = timeLog,
    };

    /// <summary>
    /// Projects the user's columns of a <c>spc_GetTimesheetUserProjectDetailsMobile</c>
    /// row to the mobile user details response, with its projects.
    /// </summary>
    internal static TimesheetUserProjectDetailsMobileResponse ToUserProjectDetailsMobileResponse(
        this TimesheetUserProjectDetailsMobileDetail user,
        List<TimesheetUserProjectMobileResponse> projects) => new()
    {
        UserId = user.UserId,
        Name = user.Name,
        Email = user.Email,
        OrganizationId = user.OrganizationId,
        OrganizationName = user.OrganizationName,
        Projects = projects,
    };

    /// <summary>
    /// Projects an <c>Assignment</c> row of <c>spc_GetTimesheetUserProjectDetailsMobile</c>,
    /// with one day's latest <c>Attendance</c> row and logged hours, to a
    /// project-day of the mobile user details response.
    /// </summary>
    internal static TimesheetUserProjectMobileResponse ToUserProjectMobileResponse(
        this TimesheetUserProjectDetailsMobileDetail assignment,
        DateTime? day,
        TimesheetUserProjectDetailsMobileDetail? session,
        int hours,
        TimeZoneInfo? zone) => new()
    {
        ProjectId = assignment.ProjectId,
        ProjectName = assignment.ProjectName,
        CheckInDateTimeUtc = session?.CheckInDateTimeUtc,
        CheckInDateTime = session?.CheckInDateTimeUtc is { } checkIn ? EmployeeClock.At(checkIn, zone).Now : null,
        CheckInSelfiePath = session?.CheckInSelfiePath,
        CheckOutDateTimeUtc = session?.CheckOutDateTimeUtc,
        CheckOutDateTime = session?.CheckOutDateTimeUtc is { } checkOut ? EmployeeClock.At(checkOut, zone).Now : null,
        CheckOutSelfiePath = session?.CheckOutSelfiePath,
        TimeLogDate = day,
        TimeLogHours = hours,
    };
}

// =============================================================================
// Report PDFs - the HTML each timesheet-download-*-report endpoint prints.
// =============================================================================

/// <summary>A report ready to print: the page and the strip repeated at the top and bottom of every page.</summary>
internal sealed record ReportDocument(string Html, string HeaderTemplate, string FooterTemplate);

/// <summary>
/// How the reports write numbers, dates and money - in one place, so the three
/// PDFs never disagree about how "8 hours" or "₹1,20,000" looks.
/// </summary>
internal static class ReportFormat
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");

    internal static string Encode(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);

    /// <summary><c>05 Dec 2026</c>; an em dash when there is no date.</summary>
    internal static string Date(DateTime? date) =>
        date is { } value ? value.ToString("dd MMM yyyy", Invariant) : "—";

    /// <summary><c>05 Dec</c>.</summary>
    internal static string ShortDate(DateTime date) => date.ToString("dd MMM", Invariant);

    internal static string DayName(DateTime date) => date.ToString("ddd", Invariant);

    internal static string MonthName(DateTime date) => date.ToString("MMM", Invariant);

    /// <summary>A number with at most one decimal, and none when it is whole: <c>8</c>, <c>8.5</c>.</summary>
    internal static string Number(decimal value)
    {
        var rounded = Math.Round(value, 1, MidpointRounding.AwayFromZero);

        return rounded == Math.Truncate(rounded)
            ? rounded.ToString("#,0", Invariant)
            : rounded.ToString("#,0.0", Invariant);
    }

    internal static string Percent(decimal value) =>
        Math.Round(value, 0, MidpointRounding.AwayFromZero).ToString("0", Invariant) + "%";

    /// <summary><c>8&lt;span class="u"&gt;h&lt;/span&gt;</c> - hours with a quiet unit.</summary>
    internal static string Hours(decimal value) => $"{Number(value)}<span class=\"u\">h</span>";

    /// <summary>Hours with a sign: <c>+3h</c>, <c>−2h</c>, <c>0h</c>.</summary>
    internal static string SignedHours(decimal value) =>
        $"{(value > 0 ? "+" : value < 0 ? "−" : string.Empty)}{Number(Math.Abs(value))}<span class=\"u\">h</span>";

    /// <summary>
    /// Money in full: Indian digit grouping for the rupee (₹1,20,000), western
    /// grouping for every other currency.
    /// </summary>
    internal static string Money(decimal value, string symbol)
    {
        var culture = symbol == "₹" ? India : Invariant;
        var digits = Math.Round(Math.Abs(value), 0, MidpointRounding.AwayFromZero).ToString("#,0", culture);

        return $"{(value < 0 ? "−" : string.Empty)}{Encode(symbol)}{digits}";
    }

    /// <summary>
    /// Money in short: lakh and crore for the rupee (₹27.5L, ₹1.20Cr), K and M
    /// for every other currency. <paramref name="html"/> wraps the unit in a quiet span.
    /// </summary>
    internal static string ShortMoney(decimal value, string symbol, bool html = true, bool withSymbol = true)
    {
        var amount = Math.Abs(value);
        string number, unit;

        if (symbol == "₹")
        {
            (number, unit) = amount >= 10_000_000m ? ((amount / 10_000_000m).ToString("0.00", Invariant), "Cr")
                : amount >= 100_000m ? ((amount / 100_000m).ToString("0.0", Invariant), "L")
                : ((amount / 1_000m).ToString("0", Invariant), "K");
        }
        else
        {
            (number, unit) = amount >= 1_000_000m ? ((amount / 1_000_000m).ToString("0.0", Invariant), "M")
                : ((amount / 1_000m).ToString("0.0", Invariant), "K");
        }

        var unitText = html ? $"<span class=\"u\">{unit}</span>" : unit;

        return $"{(value < 0 ? "−" : string.Empty)}{(withSymbol ? Encode(symbol) : string.Empty)}{number}{unitText}";
    }

    internal static string Initials(string name)
    {
        var letters = name
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]))
            .Take(2)
            .ToArray();

        return letters.Length == 0 ? "?" : new string(letters);
    }

    internal static string Plural(int count, string singular, string plural) => count == 1 ? singular : plural;

    internal static string Css(decimal value) => value.ToString("0.###", Invariant);
}

/// <summary>Pieces every report shares: the stylesheet, the header band, the page header and footer.</summary>
internal static class ReportHtmlKit
{
    internal static string GeneratedAt(ReportHeader header) =>
        header.GeneratedAtUtc.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture) + " UTC";

    /// <summary>The opening of the page, up to and including <c>&lt;body&gt;</c>.</summary>
    internal static void Open(StringBuilder html, string title, ReportHeader header, string stylesheet)
    {
        html.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>")
            .Append(ReportFormat.Encode($"{title} — {header.OrganizationName}"))
            .Append("</title><style>")
            .Append(stylesheet)
            .Append("</style></head><body>");
    }

    internal static void Close(StringBuilder html) => html.Append("</body></html>");

    /// <summary>
    /// The coloured band at the top of the first page: report name,
    /// organisation, reporting period and a row of facts.
    /// </summary>
    internal static void Hero(
        StringBuilder html,
        string title,
        string? tagline,
        ReportHeader header,
        IEnumerable<(string Label, string Value)> facts)
    {
        html.Append("<header class=\"hero\"><div class=\"hero-top\"><div>")
            .Append("<div class=\"eyebrow\">").Append(ReportFormat.Encode(title)).Append("</div>")
            .Append("<h1>").Append(ReportFormat.Encode(header.OrganizationName)).Append("</h1>");

        if (tagline is not null)
        {
            html.Append("<div class=\"tagline\">").Append(ReportFormat.Encode(tagline)).Append("</div>");
        }

        html.Append("<div class=\"org-sub\">Org ID ").Append(header.OrganizationId).Append("</div>")
            .Append("</div><div class=\"period\"><small>Reporting period</small>")
            .Append("<b>").Append(ReportFormat.Date(header.FromDate)).Append("</b><span>to</span>")
            .Append("<b>").Append(ReportFormat.Date(header.ToDate)).Append("</b></div></div>")
            .Append("<div class=\"hero-meta\">");

        foreach (var (label, value) in facts)
        {
            html.Append("<div><span>").Append(ReportFormat.Encode(label)).Append("</span><b>")
                .Append(ReportFormat.Encode(value)).Append("</b></div>");
        }

        html.Append("</div></header>");
    }

    /// <summary>The strip printed at the top and the bottom of every page.</summary>
    internal static (string Header, string Footer) PageTemplates(string title, ReportHeader header)
    {
        static string Strip(string inner) =>
            "<div style=\"width:100%;font-family:Inter,'Segoe UI',Arial,sans-serif;font-size:7px;color:#94a3b8;" +
            "padding:0 14mm;display:flex;justify-content:space-between\">" + inner + "</div>";

        var top = Strip(
            $"<span>{ReportFormat.Encode(header.OrganizationName)}</span>" +
            $"<span>{ReportFormat.Encode(title)} · {ReportFormat.Date(header.FromDate)} – {ReportFormat.Date(header.ToDate)}</span>");

        var bottom = Strip(
            $"<span>Generated {GeneratedAt(header)} · Confidential</span>" +
            "<span>Page <span class=\"pageNumber\"></span> of <span class=\"totalPages\"></span></span>");

        return (top, bottom);
    }

    /// <summary>A card saying there is nothing to show, so an empty report is still a readable PDF.</summary>
    internal static void Empty(StringBuilder html, string message) =>
        html.Append("<div class=\"card\" style=\"text-align:center;color:#64748b;padding:28px 16px\">")
            .Append(ReportFormat.Encode(message))
            .Append("</div>");
}

/// <summary>
/// Turns a <see cref="LoggedTimeReport"/> into the Logged Time Report page:
/// a summary first, then one section per employee - their projects, each
/// project's sheets, each sheet's time entries.
/// </summary>
internal static class LoggedTimeReportHtml
{
    private const string Title = "Logged Time Report";

    internal static ReportDocument Build(LoggedTimeReport report)
    {
        var header = report.Header;
        var html = new StringBuilder(64 * 1024);

        ReportHtmlKit.Open(html, Title, header, ReportStyles.LoggedTime);

        ReportHtmlKit.Hero(html, Title, null, header, new[]
        {
            ("Generated", ReportHtmlKit.GeneratedAt(header)),
            ("Days in range", ((header.ToDate - header.FromDate).Days + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)),
        });

        html.Append("<div class=\"kpis\">")
            .Append("<div class=\"kpi hl\"><span>Total logged</span><b>").Append(ReportFormat.Hours(report.TotalHours)).Append("</b></div>")
            .Append("<div class=\"kpi\"><span>Employees</span><b>").Append(report.Employees.Count).Append("</b></div>")
            .Append("<div class=\"kpi\"><span>Projects</span><b>").Append(report.ProjectCount).Append("</b></div>")
            .Append("<div class=\"kpi\"><span>Sheets</span><b>").Append(report.SheetCount).Append("</b></div>")
            .Append("<div class=\"kpi\"><span>Log entries</span><b>").Append(report.EntryCount).Append("</b></div>")
            .Append("</div>");

        if (report.Employees.Count == 0)
        {
            ReportHtmlKit.Empty(html, "No time was logged in this period for the selected filters.");
            AppendFilters(html, header);
            ReportHtmlKit.Close(html);

            return Document(html, header);
        }

        AppendStatusCard(html, report);
        AppendSummaryCard(html, report);
        AppendFilters(html, header);

        for (var index = 0; index < report.Employees.Count; index++)
        {
            AppendEmployee(html, report.Employees[index], index, report.Employees.Count);
        }

        html.Append("<div class=\"end\">End of report · ").Append(report.EntryCount).Append(" log entries · ")
            .Append(ReportFormat.Number(report.TotalHours)).Append(" hours across ").Append(report.Employees.Count).Append(' ')
            .Append(ReportFormat.Plural(report.Employees.Count, "employee", "employees")).Append("</div>");

        ReportHtmlKit.Close(html);

        return Document(html, header);
    }

    private static ReportDocument Document(StringBuilder html, ReportHeader header)
    {
        var (top, bottom) = ReportHtmlKit.PageTemplates(Title, header);

        return new ReportDocument(html.ToString(), top, bottom);
    }

    private static string StatusClass(string status) => status switch
    {
        "Approved" => "ok",
        "Submitted" => "info",
        "Rejected" => "bad",
        _ => "mute",
    };

    private static string Pill(string status) =>
        $"<span class=\"pill {StatusClass(status)}\"><i></i>{ReportFormat.Encode(status)}</span>";

    private static void AppendStatusCard(StringBuilder html, LoggedTimeReport report)
    {
        html.Append("<div class=\"card\"><h3>Hours by sheet status <small>").Append(report.SheetCount).Append(' ')
            .Append(ReportFormat.Plural(report.SheetCount, "sheet", "sheets")).Append(" in range</small></h3><div class=\"stack\">");

        foreach (var total in report.StatusTotals.Where(total => total.Hours > 0))
        {
            html.Append("<span class=\"seg ").Append(StatusClass(total.Status)).Append("\" style=\"width:")
                .Append(ReportFormat.Css((decimal)total.Hours / Math.Max(1, report.TotalHours) * 100)).Append("%\"></span>");
        }

        html.Append("</div><div class=\"legend\">");

        foreach (var total in report.StatusTotals)
        {
            html.Append("<div class=\"lg\"><span class=\"dot ").Append(StatusClass(total.Status)).Append("\"></span>")
                .Append(ReportFormat.Encode(total.Status)).Append("<b>").Append(ReportFormat.Hours(total.Hours)).Append("</b><em>")
                .Append(total.SheetCount).Append(' ').Append(ReportFormat.Plural(total.SheetCount, "sheet", "sheets")).Append("</em></div>");
        }

        html.Append("</div></div>");
    }

    private static void AppendSummaryCard(StringBuilder html, LoggedTimeReport report)
    {
        var maxHours = Math.Max(1, report.Employees.Max(employee => employee.TotalHours));

        html.Append("<div class=\"card\"><h3>Employee summary <small>Sorted by name</small></h3><table class=\"summary\">")
            .Append("<thead><tr><th>Employee</th><th class=\"c\">Projects</th><th class=\"c\">Sheets</th><th class=\"c\">Days</th>")
            .Append("<th>Share of hours</th><th class=\"r\">Hours</th></tr></thead><tbody>");

        foreach (var employee in report.Employees)
        {
            html.Append("<tr><td><div class=\"who\"><span class=\"av sm\">").Append(ReportFormat.Encode(ReportFormat.Initials(employee.Name)))
                .Append("</span><div><b>").Append(ReportFormat.Encode(employee.Name)).Append("</b><small>").Append(ReportFormat.Encode(employee.Email))
                .Append("</small></div></div></td>")
                .Append("<td class=\"c\">").Append(employee.Projects.Count).Append("</td>")
                .Append("<td class=\"c\">").Append(employee.SheetCount).Append("</td>")
                .Append("<td class=\"c\">").Append(employee.DaysLogged).Append("</td>")
                .Append("<td class=\"bar-cell\"><div class=\"bar\"><span style=\"width:")
                .Append(ReportFormat.Css((decimal)employee.TotalHours / maxHours * 100)).Append("%\"></span></div></td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Hours(employee.TotalHours)).Append("</td></tr>");
        }

        html.Append("</tbody><tfoot><tr><td>Total</td><td class=\"c\">").Append(report.ProjectCount)
            .Append("</td><td class=\"c\">").Append(report.SheetCount).Append("</td><td class=\"c\">—</td><td></td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Hours(report.TotalHours)).Append("</td></tr></tfoot></table></div>");
    }

    private static void AppendFilters(StringBuilder html, ReportHeader header)
    {
        html.Append("<div class=\"card\"><h3>Filters applied</h3><div class=\"filters\">");

        foreach (var filter in header.Filters)
        {
            html.Append("<span class=\"chip\">").Append(ReportFormat.Encode(filter)).Append("</span>");
        }

        html.Append("</div></div>");
    }

    private static void AppendEmployee(StringBuilder html, LoggedTimeEmployee employee, int index, int count)
    {
        html.Append("<section class=\"emp\"><div class=\"emp-head\"><span class=\"av\">").Append(ReportFormat.Encode(ReportFormat.Initials(employee.Name)))
            .Append("</span><div class=\"emp-id\"><div class=\"emp-idx\">Employee ").Append(index + 1).Append(" of ").Append(count)
            .Append("</div><h2>").Append(ReportFormat.Encode(employee.Name)).Append("</h2><div class=\"emp-sub\">").Append(ReportFormat.Encode(employee.Email))
            .Append("</div></div><div class=\"emp-stats\">")
            .Append("<div><b>").Append(employee.Projects.Count).Append("</b><span>Projects</span></div>")
            .Append("<div><b>").Append(employee.SheetCount).Append("</b><span>Sheets</span></div>")
            .Append("<div><b>").Append(employee.DaysLogged).Append("</b><span>Days</span></div>")
            .Append("<div class=\"hl\"><b>").Append(ReportFormat.Hours(employee.TotalHours)).Append("</b><span>Logged</span></div>")
            .Append("</div></div>");

        foreach (var project in employee.Projects)
        {
            var facts = new List<string>();

            if (!string.IsNullOrWhiteSpace(project.ClientName))
            {
                facts.Add($"Client: {project.ClientName}");
            }

            if (project.SubmissionFrequencyName is not null)
            {
                facts.Add($"Submission: {project.SubmissionFrequencyName}");
            }

            facts.Add($"{project.Sheets.Count} {ReportFormat.Plural(project.Sheets.Count, "sheet", "sheets")}");
            facts.Add($"{project.DaysLogged} {ReportFormat.Plural(project.DaysLogged, "day", "days")} logged");

            html.Append("<div class=\"proj\"><div class=\"proj-head\"><div><div class=\"proj-name\">").Append(ReportFormat.Encode(project.Name))
                .Append(" <span class=\"tag\">").Append(ReportFormat.Encode(project.Code)).Append("</span></div><div class=\"proj-sub\">")
                .Append(ReportFormat.Encode(string.Join(" · ", facts))).Append("</div></div><div class=\"proj-total\"><span class=\"lbl\">Project total</span>")
                .Append(ReportFormat.Hours(project.TotalHours)).Append("</div></div>");

            foreach (var sheet in project.Sheets)
            {
                AppendSheet(html, sheet);
            }

            html.Append("</div>");
        }

        html.Append("</section>");
    }

    private static void AppendSheet(StringBuilder html, LoggedTimeSheet sheet)
    {
        // Short sheets stay on one page; long ones may break, with the table
        // header repeated on the next page.
        html.Append("<div class=\"sheet").Append(sheet.Entries.Count <= 14 ? " keep" : string.Empty).Append("\">")
            .Append("<div class=\"sheet-head\"><div class=\"sheet-id\"><span class=\"code\">").Append(ReportFormat.Encode(sheet.SheetCode))
            .Append("</span><span class=\"sid\">Sheet ID ")
            .Append(sheet.SheetId is { } id ? $"#{id}" : "<em>— not created</em>")
            .Append("</span></div><div class=\"sheet-period\">").Append(ReportFormat.Date(sheet.PeriodStart)).Append(" – ").Append(ReportFormat.Date(sheet.PeriodEnd))
            .Append("</div>").Append(Pill(sheet.Status)).Append("<div class=\"sheet-total\">").Append(ReportFormat.Hours(sheet.TotalHours))
            .Append("</div></div><div class=\"sheet-meta\">").Append(ReportFormat.Encode(sheet.ActionText));

        if (!string.IsNullOrWhiteSpace(sheet.RejectionReason))
        {
            html.Append("<span class=\"reason\">“").Append(ReportFormat.Encode(sheet.RejectionReason)).Append("”</span>");
        }

        html.Append("</div><table class=\"logs\"><thead><tr><th style=\"width:16%\">Date</th><th style=\"width:8%\">Day</th>")
            .Append("<th style=\"width:12%\">Mode</th><th>Description</th><th class=\"r\" style=\"width:9%\">Hours</th></tr></thead><tbody>");

        foreach (var entry in sheet.Entries)
        {
            html.Append("<tr><td>").Append(ReportFormat.Date(entry.LogDate)).Append("</td><td class=\"dim\">").Append(ReportFormat.DayName(entry.LogDate))
                .Append("</td><td>")
                .Append(entry.Mode is null ? "<span class=\"dim\">—</span>" : $"<span class=\"mode {entry.Mode.ToLowerInvariant()}\">{ReportFormat.Encode(entry.Mode)}</span>")
                .Append("</td><td class=\"desc\">").Append(ReportFormat.Encode(entry.Description)).Append("</td><td class=\"r num\">")
                .Append(ReportFormat.Hours(entry.Hours)).Append("</td></tr>");
        }

        html.Append("</tbody><tfoot><tr><td colspan=\"4\">").Append(sheet.Entries.Count).Append(' ')
            .Append(ReportFormat.Plural(sheet.Entries.Count, "entry", "entries")).Append(" in range</td><td class=\"r num\">")
            .Append(ReportFormat.Hours(sheet.TotalHours)).Append("</td></tr></tfoot></table></div>");
    }
}

/// <summary>
/// Turns an <see cref="OvertimeReport"/> into the Overtime Report page: a
/// ranking first, then one section per employee - a calendar of the period,
/// where the extra hours went, and the days above expected.
/// </summary>
internal static class OvertimeReportHtml
{
    private const string Title = "Overtime Report";

    internal static ReportDocument Build(OvertimeReport report)
    {
        var header = report.Header;
        var listed = report.Employees;
        var html = new StringBuilder(64 * 1024);

        ReportHtmlKit.Open(html, Title, header, ReportStyles.Overtime);

        ReportHtmlKit.Hero(html, Title, "Employees who logged more than their expected hours", header, new[]
        {
            ("Generated", ReportHtmlKit.GeneratedAt(header)),
            ("Days in range", ((header.ToDate - header.FromDate).Days + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Holidays", report.Holidays.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        });

        var totalExtra = listed.Sum(employee => employee.ExtraHours);
        var overtimeDays = listed.Sum(employee => employee.Days.Count(day => day.ExtraHours > 0));
        var offDayHours = listed.Sum(OffDayHours);
        var inScope = report.EmployeesInScope;

        html.Append("<div class=\"kpis\">")
            .Append("<div class=\"kpi hl\"><span>Total extra</span><b>").Append(ReportFormat.SignedHours(totalExtra)).Append("</b><small>net, listed employees</small></div>")
            .Append("<div class=\"kpi\"><span>Employees over</span><b>").Append(listed.Count).Append("<span class=\"u\"> / ").Append(inScope)
            .Append("</span></b><small>").Append(inScope > 0 ? ReportFormat.Percent((decimal)listed.Count / inScope * 100) : "0%").Append(" of employees</small></div>")
            .Append("<div class=\"kpi\"><span>Average extra</span><b>").Append(ReportFormat.Hours(listed.Count > 0 ? totalExtra / listed.Count : 0)).Append("</b><small>per listed employee</small></div>")
            .Append("<div class=\"kpi\"><span>Overtime days</span><b>").Append(overtimeDays).Append("</b><small>days above expected</small></div>")
            .Append("<div class=\"kpi\"><span>Off-day hours</span><b>").Append(ReportFormat.Hours(offDayHours)).Append("</b><small>weekends and holidays</small></div>")
            .Append("</div>");

        if (listed.Count == 0)
        {
            ReportHtmlKit.Empty(html, "No employee logged more than their expected hours in this period.");
        }
        else
        {
            AppendChart(html, listed);
            AppendRanking(html, listed, totalExtra, overtimeDays);
        }

        AppendBasis(html, report);

        for (var index = 0; index < listed.Count; index++)
        {
            AppendEmployee(html, listed[index], index);
        }

        html.Append("<div class=\"end\">End of report · ").Append(listed.Count).Append(' ')
            .Append(ReportFormat.Plural(listed.Count, "employee", "employees")).Append(" · ").Append(ReportFormat.Number(totalExtra))
            .Append(" net extra hours · ").Append(ReportFormat.Date(header.FromDate)).Append(" – ").Append(ReportFormat.Date(header.ToDate)).Append("</div>");

        ReportHtmlKit.Close(html);

        var (top, bottom) = ReportHtmlKit.PageTemplates(Title, header);

        return new ReportDocument(html.ToString(), top, bottom);
    }

    private static decimal OffDayHours(OvertimeEmployee employee) =>
        employee.Days.Where(day => day.DayType is "weekend" or "holiday").Sum(day => day.LoggedHours);

    private static string Badge(decimal percent) =>
        $"<span class=\"badge {(percent >= 20 ? "hot" : percent >= 10 ? "warm" : "mild")}\">+{ReportFormat.Percent(percent)}</span>";

    private static string ContractOrDash(OvertimeEmployee employee) => employee.ContractType ?? "—";

    private static void AppendChart(StringBuilder html, IReadOnlyList<OvertimeEmployee> listed)
    {
        var scale = Math.Max(1, listed.Max(employee => Math.Max(employee.LoggedHours, employee.ExpectedHours)));

        html.Append("<div class=\"card\"><h3>Expected vs logged <small>Bars to the same scale · highest first</small></h3>");

        foreach (var employee in listed)
        {
            html.Append("<div class=\"cr\"><div class=\"cr-name\"><b>").Append(ReportFormat.Encode(employee.Name)).Append("</b><small>")
                .Append(ReportFormat.Encode(ContractOrDash(employee))).Append("</small></div><div class=\"cr-track\">")
                .Append("<span class=\"cr-exp\" style=\"width:").Append(ReportFormat.Css(employee.ExpectedHours / scale * 100)).Append("%\"></span>")
                .Append("<span class=\"cr-extra\" style=\"left:").Append(ReportFormat.Css(employee.ExpectedHours / scale * 100))
                .Append("%;width:").Append(ReportFormat.Css(employee.ExtraHours / scale * 100)).Append("%\"></span>")
                .Append("</div><div class=\"cr-val\">").Append(ReportFormat.SignedHours(employee.ExtraHours)).Append("</div></div>");
        }

        html.Append("<div class=\"chart-legend\"><span><span class=\"sw\" style=\"background:#cbd5e1\"></span>Expected hours</span>")
            .Append("<span><span class=\"sw\" style=\"background:linear-gradient(90deg,#f97316,#e11d48)\"></span>Extra hours beyond expected</span></div></div>");
    }

    private static void AppendRanking(StringBuilder html, IReadOnlyList<OvertimeEmployee> listed, decimal totalExtra, int overtimeDays)
    {
        html.Append("<div class=\"card\"><h3>Overtime ranking <small>Sorted by net extra hours</small></h3><table class=\"rank-t\">")
            .Append("<thead><tr><th class=\"c\">#</th><th>Employee</th><th class=\"c\">Daily</th><th class=\"c\">Work days</th>")
            .Append("<th class=\"r\">Expected</th><th class=\"r\">Logged</th><th class=\"r\">Extra</th><th class=\"c\">Over</th><th class=\"c\">OT days</th></tr></thead><tbody>");

        for (var index = 0; index < listed.Count; index++)
        {
            var employee = listed[index];

            html.Append("<tr><td class=\"c rank\">").Append(index + 1).Append("</td>")
                .Append("<td><div class=\"who\"><span class=\"av sm\">").Append(ReportFormat.Encode(ReportFormat.Initials(employee.Name))).Append("</span><div><b>")
                .Append(ReportFormat.Encode(employee.Name)).Append("</b> <small class=\"inl\">").Append(ReportFormat.Encode(ContractOrDash(employee))).Append("</small></div></div></td>")
                .Append("<td class=\"c\">").Append(ReportFormat.Hours(employee.DailyExpectedHours)).Append("</td>")
                .Append("<td class=\"c\">").Append(employee.WorkingDays).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Hours(employee.ExpectedHours)).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Hours(employee.LoggedHours)).Append("</td>")
                .Append("<td class=\"r num extra\">").Append(ReportFormat.SignedHours(employee.ExtraHours)).Append("</td>")
                .Append("<td class=\"c\">").Append(employee.ExpectedHours > 0 ? Badge(employee.ExtraPercent) : "—").Append("</td>")
                .Append("<td class=\"c\">").Append(employee.Days.Count(day => day.ExtraHours > 0)).Append("</td></tr>");
        }

        html.Append("</tbody><tfoot><tr><td></td><td>Total (").Append(listed.Count).Append(' ')
            .Append(ReportFormat.Plural(listed.Count, "employee", "employees")).Append(")</td><td></td><td></td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Hours(listed.Sum(employee => employee.ExpectedHours))).Append("</td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Hours(listed.Sum(employee => employee.LoggedHours))).Append("</td>")
            .Append("<td class=\"r num extra\">").Append(ReportFormat.SignedHours(totalExtra)).Append("</td><td></td>")
            .Append("<td class=\"c\">").Append(overtimeDays).Append("</td></tr></tfoot></table></div>");
    }

    private static void AppendBasis(StringBuilder html, OvertimeReport report)
    {
        var holidays = report.Holidays.Count == 0
            ? "none in this period"
            : string.Join(", ", report.Holidays.Select(holiday => ReportFormat.ShortDate(holiday.Date)));

        var notListed = report.EmployeesInScope - report.Employees.Count;

        html.Append("<div class=\"card\"><h3>How expected hours are calculated</h3><div class=\"basis\">")
            .Append("<div><b>Daily expected hours</b>Each employee's own timesheet setup (max hours per day), on their working days (start day – end day).</div>")
            .Append("<div><b>Not counted as working days</b>Days outside the working week, organisation holidays (")
            .Append(ReportFormat.Encode(holidays)).Append(") and approved leave. Hours logged on these days count in full as extra.</div>")
            .Append("<div><b>Net extra</b>Total logged − total expected, across every project. Days below expected reduce the total; the \"gross extra\" in each section adds up only the days above.</div>")
            .Append("</div><div class=\"excluded\" style=\"margin-top:6px\">Filters: ")
            .Append(ReportFormat.Encode(string.Join(" · ", report.Header.Filters))).Append(". ")
            .Append(notListed).Append(' ').Append(ReportFormat.Plural(notListed, "employee", "employees"))
            .Append(" logged within their expected hours and ").Append(ReportFormat.Plural(notListed, "is", "are")).Append(" not listed.");

        if (report.EmployeesWithoutSetup > 0)
        {
            html.Append(' ').Append(report.EmployeesWithoutSetup).Append(' ')
                .Append(ReportFormat.Plural(report.EmployeesWithoutSetup, "employee has", "employees have"))
                .Append(" no timesheet setup (daily hours and working week), so no expected hours, and ")
                .Append(ReportFormat.Plural(report.EmployeesWithoutSetup, "is", "are")).Append(" left out.");
        }

        html.Append("</div></div>");
    }

    private static void AppendEmployee(StringBuilder html, OvertimeEmployee employee, int index)
    {
        var overtimeDays = employee.Days.Where(day => day.ExtraHours > 0).ToList();
        var peak = employee.Days.OrderByDescending(day => day.LoggedHours).ThenBy(day => day.Date).First();
        var offDaysWorked = employee.Days.Count(day => day.DayType is "weekend" or "holiday" && day.LoggedHours > 0);

        var subtitle = new List<string>();

        if (!string.IsNullOrWhiteSpace(employee.Email))
        {
            subtitle.Add(employee.Email);
        }

        if (employee.ContractType is not null)
        {
            subtitle.Add(employee.ContractType);
        }

        subtitle.Add($"Expected {ReportFormat.Number(employee.DailyExpectedHours)}h/day, {employee.WorkingWeek}");

        html.Append("<section class=\"emp\"><div class=\"emp-head\"><span class=\"rank-chip\">#").Append(index + 1)
            .Append("</span><span class=\"av\">").Append(ReportFormat.Encode(ReportFormat.Initials(employee.Name))).Append("</span><div class=\"emp-id\"><h2>")
            .Append(ReportFormat.Encode(employee.Name)).Append("</h2><div class=\"emp-sub\">").Append(ReportFormat.Encode(string.Join(" · ", subtitle)))
            .Append("</div></div><div class=\"emp-extra\"><span>Net extra</span><b>").Append(ReportFormat.SignedHours(employee.ExtraHours)).Append("</b>")
            .Append(employee.ExpectedHours > 0 ? Badge(employee.ExtraPercent) : string.Empty).Append("</div></div>");

        html.Append("<div class=\"stats\">")
            .Append("<div><span>Expected</span><b>").Append(ReportFormat.Hours(employee.ExpectedHours)).Append("</b><small>")
            .Append(employee.WorkingDays).Append(" working days × ").Append(ReportFormat.Number(employee.DailyExpectedHours)).Append("h</small></div>")
            .Append("<div><span>Logged</span><b>").Append(ReportFormat.Hours(employee.LoggedHours)).Append("</b><small>")
            .Append(employee.Days.Count(day => day.LoggedHours > 0)).Append(" days with entries</small></div>")
            .Append("<div><span>Overtime days</span><b>").Append(overtimeDays.Count).Append("</b><small>days above expected</small></div>")
            .Append("<div><span>Weekend / holiday</span><b>").Append(ReportFormat.Hours(OffDayHours(employee))).Append("</b><small>")
            .Append(offDaysWorked).Append(" non-working ").Append(ReportFormat.Plural(offDaysWorked, "day", "days")).Append(" worked</small></div>")
            .Append("<div><span>Peak day</span><b>").Append(ReportFormat.Hours(peak.LoggedHours)).Append("</b><small>")
            .Append(ReportFormat.ShortDate(peak.Date)).Append(", ").Append(ReportFormat.DayName(peak.Date)).Append("</small></div>")
            .Append("</div>");

        html.Append("<div class=\"two\"><div class=\"panel grow\"><h4>Daily view</h4>");
        AppendCalendar(html, employee);
        html.Append("</div><div class=\"panel side\"><h4>Where the extra hours went</h4>");

        var topShare = employee.ExtraByProject.Count > 0 ? employee.ExtraByProject[0].ExtraHours : 1;

        foreach (var share in employee.ExtraByProject)
        {
            html.Append("<div class=\"pb\"><div class=\"pb-top\"><span><b>").Append(ReportFormat.Encode(share.Name)).Append("</b><small>")
                .Append(ReportFormat.Encode(share.Code)).Append("</small></span><em>").Append(ReportFormat.SignedHours(share.ExtraHours)).Append("</em></div>")
                .Append("<div class=\"pb-bar\"><span style=\"width:").Append(ReportFormat.Css(share.ExtraHours / topShare * 100)).Append("%\"></span></div></div>");
        }

        html.Append("<p class=\"note\">Each overtime day's extra hours are split across that day's projects in proportion to the hours logged on them.</p></div></div>");

        html.Append("<div class=\"panel\"><h4>Days above expected hours</h4><table class=\"ot\"><thead><tr>")
            .Append("<th style=\"width:28%\">Date</th><th style=\"width:24%\">Day type</th><th class=\"r\" style=\"width:16%\">Expected</th>")
            .Append("<th class=\"r\" style=\"width:16%\">Logged</th><th class=\"r\" style=\"width:16%\">Extra</th></tr></thead><tbody>");

        foreach (var day in overtimeDays)
        {
            var dayType = day.DayType switch
            {
                "work" => "<span class=\"dt-t work\">Working day</span>",
                "weekend" => "<span class=\"dt-t we\">Weekend</span>",
                "leave" => "<span class=\"dt-t hol\">Leave</span>",
                _ => "<span class=\"dt-t hol\">Holiday</span>",
            };

            html.Append("<tr><td><b>").Append(ReportFormat.ShortDate(day.Date)).Append("</b> <span class=\"dim\">").Append(ReportFormat.DayName(day.Date))
                .Append("</span></td><td>").Append(dayType).Append("</td>")
                .Append("<td class=\"r num dim\">").Append(ReportFormat.Hours(day.ExpectedHours)).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Hours(day.LoggedHours)).Append("</td>")
                .Append("<td class=\"r num extra\">").Append(ReportFormat.SignedHours(day.ExtraHours)).Append("</td></tr>");
        }

        var underDays = employee.Days.Count(day => day.DayType == "work" && day.ExtraHours < 0);

        html.Append("</tbody><tfoot><tr><td colspan=\"4\">").Append(overtimeDays.Count).Append(' ')
            .Append(ReportFormat.Plural(overtimeDays.Count, "day", "days")).Append(" above expected · ").Append(underDays)
            .Append(" working ").Append(ReportFormat.Plural(underDays, "day", "days")).Append(" below expected offset the total · gross extra</td>")
            .Append("<td class=\"r num extra\">").Append(ReportFormat.SignedHours(overtimeDays.Sum(day => day.ExtraHours))).Append("</td></tr></tfoot></table></div></section>");
    }

    private static string CellLevel(OvertimeDay day)
    {
        if (day.DayType is "weekend" or "holiday" && day.LoggedHours > 0)
        {
            return "off";
        }

        return day.DayType switch
        {
            "holiday" => "hol",
            "leave" when day.ExtraHours <= 0 => "lv",
            "weekend" => "we",
            _ => day.ExtraHours >= 3 ? "x3"
                : day.ExtraHours >= 2 ? "x2"
                : day.ExtraHours >= 1 ? "x1"
                : day.ExtraHours > 0 ? "x1"
                : day.ExtraHours < 0 ? "under"
                : "ok",
        };
    }

    /// <summary>
    /// A Monday-to-Sunday grid of the period, one row per week, padded at both
    /// ends so a period starting mid-week still lines up under its weekday.
    /// </summary>
    private static void AppendCalendar(StringBuilder html, OvertimeEmployee employee)
    {
        html.Append("<table class=\"cal\"><thead><tr>");

        foreach (var day in new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" })
        {
            html.Append("<th>").Append(day).Append("</th>");
        }

        html.Append("<th class=\"wk\">Week</th></tr></thead><tbody>");

        var days = employee.Days;
        var leading = ((int)days[0].Date.DayOfWeek + 6) % 7;
        var index = 0;

        while (index < days.Count)
        {
            var week = new List<OvertimeDay>();

            html.Append("<tr>");

            for (var column = 0; column < 7; column++)
            {
                if ((index == 0 && column < leading) || index >= days.Count)
                {
                    html.Append("<td></td>");
                    continue;
                }

                var day = days[index++];
                week.Add(day);

                var label = day.LoggedHours > 0 ? ReportFormat.Hours(day.LoggedHours)
                    : day.DayType == "leave" ? "Leave"
                    : day.DayType == "holiday" ? "Holiday"
                    : "—";

                html.Append("<td><div class=\"cell ").Append(CellLevel(day)).Append("\"><span class=\"dt\">").Append(day.Date.Day)
                    .Append("</span><b>").Append(label).Append("</b>")
                    .Append(day.ExtraHours > 0 ? $"<em>+{ReportFormat.Number(day.ExtraHours)}</em>" : string.Empty)
                    .Append("</div></td>");
            }

            var logged = week.Sum(day => day.LoggedHours);
            var expected = week.Sum(day => day.ExpectedHours);

            html.Append("<td class=\"wk\"><div class=\"wkc\"><span>").Append(ReportFormat.ShortDate(week[0].Date)).Append(" – ").Append(ReportFormat.ShortDate(week[^1].Date))
                .Append("</span><b>").Append(ReportFormat.Hours(logged)).Append(" <i>/ ").Append(ReportFormat.Number(expected)).Append("h</i></b><em class=\"")
                .Append(logged - expected > 0 ? "pos" : "neg").Append("\">").Append(ReportFormat.SignedHours(logged - expected)).Append("</em></div></td></tr>");
        }

        html.Append("</tbody></table><div class=\"cal-legend\">")
            .Append("<span><span class=\"sw\" style=\"background:#e2e8f0\"></span>At expected</span>")
            .Append("<span><span class=\"sw\" style=\"background:#f1f5f9;border:1px solid #e2e8f0\"></span>Below</span>")
            .Append("<span><span class=\"sw\" style=\"background:#fed7aa\"></span>+1h</span>")
            .Append("<span><span class=\"sw\" style=\"background:#fb923c\"></span>+2h</span>")
            .Append("<span><span class=\"sw\" style=\"background:#e11d48\"></span>+3h or more</span>")
            .Append("<span><span class=\"sw\" style=\"background:#8b5cf6\"></span>Worked on weekend / holiday</span>")
            .Append("<span><span class=\"sw\" style=\"background:#f0f9ff;border:1px solid #bae6fd\"></span>Holiday / leave</span>")
            .Append("</div>");
    }
}

/// <summary>
/// Turns a <see cref="BudgetReport"/> into the Project Budget Report page: the
/// portfolio first, then one section per project - its burn chart, budget
/// lines and the cost of each employee.
/// </summary>
internal static class BudgetReportHtml
{
    private const string Title = "Project Budget Report";

    private static readonly string[] Palette = { "#0d9488", "#0284c7", "#7c3aed", "#f59e0b", "#e11d48", "#64748b", "#16a34a", "#db2777" };

    private static string Colour(int index) => Palette[index % Palette.Length];

    internal static ReportDocument Build(BudgetReport report)
    {
        var header = report.Header;
        var projects = report.Projects;
        var symbol = report.CommonCurrencySymbol ?? string.Empty;
        var html = new StringBuilder(64 * 1024);

        ReportHtmlKit.Open(html, Title, header, ReportStyles.Budget);

        var currencies = projects
            .Select(project => project.CurrencySymbol)
            .Where(currency => currency.Length > 0)
            .Distinct()
            .ToList();

        ReportHtmlKit.Hero(html, Title, "Budget vs actual cost, by project and by employee", header, new[]
        {
            ("Generated", ReportHtmlKit.GeneratedAt(header)),
            ("Currency", currencies.Count == 0 ? "—" : string.Join(", ", currencies)),
            ("Days in range", ((header.ToDate - header.FromDate).Days + 1).ToString(CultureInfo.InvariantCulture)),
        });

        var totalBudget = projects.Sum(project => project.Budget);
        var totalUsed = projects.Sum(project => project.UsedToDate);
        var totalRemaining = totalBudget - totalUsed;
        var periodUsed = projects.Sum(project => project.PeriodUsed);
        var periodExpected = projects.Sum(project => project.PeriodExpected);
        var atRisk = projects.Count(project => project.Health is "at-risk" or "over-budget");

        html.Append("<div class=\"kpis\">")
            .Append("<div class=\"kpi hl\"><span>Total budget</span><b>").Append(ReportFormat.ShortMoney(totalBudget, symbol)).Append("</b><small>")
            .Append(projects.Count).Append(' ').Append(ReportFormat.Plural(projects.Count, "project", "projects")).Append("</small></div>")
            .Append("<div class=\"kpi\"><span>Used to date</span><b>").Append(ReportFormat.ShortMoney(totalUsed, symbol)).Append("</b><small>")
            .Append(totalBudget > 0 ? ReportFormat.Percent(totalUsed / totalBudget * 100) : "—").Append(" of total budget</small></div>")
            .Append("<div class=\"kpi\"><span>Remaining</span><b>").Append(ReportFormat.ShortMoney(totalRemaining, symbol)).Append("</b><small>")
            .Append(totalBudget > 0 ? ReportFormat.Percent(totalRemaining / totalBudget * 100) : "—").Append(" still available</small></div>")
            .Append("<div class=\"kpi\"><span>Used this period</span><b>").Append(ReportFormat.ShortMoney(periodUsed, symbol)).Append("</b><small>vs plan ")
            .Append(ReportFormat.ShortMoney(periodExpected, symbol, html: false)).Append("</small></div>")
            .Append("<div class=\"kpi").Append(atRisk > 0 ? " warn" : string.Empty).Append("\"><span>Projects at risk</span><b>").Append(atRisk)
            .Append("<span class=\"u\"> / ").Append(projects.Count).Append("</span></b><small>forecast above budget</small></div>")
            .Append("</div>");

        if (report.CommonCurrencySymbol is null && projects.Count > 0)
        {
            html.Append("<div class=\"billnote\" style=\"margin-bottom:12px\">These projects use different currencies, so the totals above add the amounts as they are stored, without conversion.</div>");
        }

        if (projects.Count == 0)
        {
            ReportHtmlKit.Empty(html, "No project matches the selected filters.");
        }
        else
        {
            AppendPortfolio(html, projects, symbol, totalBudget, totalUsed, totalRemaining);
            AppendEmployees(html, projects, symbol);
        }

        AppendBasis(html, header);

        for (var index = 0; index < projects.Count; index++)
        {
            AppendProject(html, projects[index], index, projects.Count);
        }

        html.Append("<div class=\"end\">End of report · ").Append(projects.Count).Append(' ')
            .Append(ReportFormat.Plural(projects.Count, "project", "projects")).Append(" · budget ").Append(ReportFormat.Money(totalBudget, symbol))
            .Append(" · used to date ").Append(ReportFormat.Money(totalUsed, symbol)).Append(" · ").Append(ReportFormat.Date(header.FromDate))
            .Append(" – ").Append(ReportFormat.Date(header.ToDate)).Append("</div>");

        ReportHtmlKit.Close(html);

        var (top, bottom) = ReportHtmlKit.PageTemplates(Title, header);

        return new ReportDocument(html.ToString(), top, bottom);
    }

    private static (string Label, string Class) HealthOf(string health) => health switch
    {
        "on-track" => ("On track", "ok"),
        "at-risk" => ("At risk", "risk"),
        "over-budget" => ("Over budget", "over"),
        "under-utilised" => ("Under-utilised", "slow"),
        _ => ("No budget", "none"),
    };

    private static string HealthPill(string health)
    {
        var (label, cssClass) = HealthOf(health);

        return $"<span class=\"pill {cssClass}\"><i></i>{label}</span>";
    }

    private static string Variance(decimal value, string symbol) =>
        $"<span class=\"{(value >= 0 ? "pos" : "neg")}\">{ReportFormat.Money(value, symbol)}</span>";

    private static string ProjectSubtitle(BudgetProject project)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(project.ClientName))
        {
            parts.Add($"Client: {project.ClientName}");
        }

        if (project.StartDate is not null || project.EndDate is not null)
        {
            parts.Add($"{ReportFormat.Date(project.StartDate)} – {ReportFormat.Date(project.EndDate)}");
        }

        if (!string.IsNullOrWhiteSpace(project.StatusName))
        {
            parts.Add(project.StatusName);
        }

        return string.Join(" · ", parts);
    }

    private static void AppendPortfolio(
        StringBuilder html,
        IReadOnlyList<BudgetProject> projects,
        string symbol,
        decimal totalBudget,
        decimal totalUsed,
        decimal totalRemaining)
    {
        var totalForecast = projects.Sum(project => project.Forecast ?? project.UsedToDate);
        var scale = Math.Max(totalBudget, totalUsed);

        html.Append("<div class=\"card\"><h3>Portfolio budget <small>Used to date ").Append(ReportFormat.ShortMoney(totalUsed, symbol, html: false))
            .Append(" · Remaining ").Append(ReportFormat.ShortMoney(totalRemaining, symbol, html: false))
            .Append(" · Forecast at end ").Append(ReportFormat.ShortMoney(totalForecast, symbol, html: false)).Append("</small></h3><div class=\"ob-track\">");

        for (var index = 0; index < projects.Count; index++)
        {
            if (scale > 0)
            {
                html.Append("<span style=\"width:").Append(ReportFormat.Css(projects[index].UsedToDate / scale * 100))
                    .Append("%;background:").Append(Colour(index)).Append("\"></span>");
            }
        }

        html.Append("</div><div class=\"ob-legend\">");

        for (var index = 0; index < projects.Count; index++)
        {
            html.Append("<span><i style=\"background:").Append(Colour(index)).Append("\"></i>").Append(ReportFormat.Encode(projects[index].Name))
                .Append(' ').Append(ReportFormat.ShortMoney(projects[index].UsedToDate, projects[index].CurrencySymbol)).Append("</span>");
        }

        html.Append("<span><i style=\"background:#f1f5f9;border:1px solid #e2e8f0\"></i>Remaining ")
            .Append(ReportFormat.ShortMoney(totalRemaining, symbol)).Append("</span></div></div>");

        html.Append("<div class=\"card\"><h3>Projects <small>Bar = budget used · black tick = share of timeline elapsed</small></h3><table class=\"port\">")
            .Append("<thead><tr><th>Project</th><th class=\"r\">Budget</th><th class=\"r\">Used to date</th><th class=\"r\">Remaining</th>")
            .Append("<th>Burn vs time</th><th class=\"r\">Forecast at end</th><th class=\"c\">Health</th></tr></thead><tbody>");

        foreach (var project in projects)
        {
            var currency = project.CurrencySymbol;
            var forecastOver = project.Forecast is { } forecast && project.Budget > 0 && forecast > project.Budget;

            html.Append("<tr><td><b>").Append(ReportFormat.Encode(project.Name)).Append("</b><small>").Append(ReportFormat.Encode(project.Code));

            if (!string.IsNullOrWhiteSpace(project.ClientName))
            {
                html.Append(" · ").Append(ReportFormat.Encode(project.ClientName));
            }

            html.Append("</small></td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Money(project.Budget, currency)).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Money(project.UsedToDate, currency)).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Money(project.Remaining, currency)).Append("</td>")
                .Append("<td class=\"bcell\"><div class=\"burn\"><div class=\"burn-track\"><span class=\"burn-fill ")
                .Append(HealthOf(project.Health).Class).Append("\" style=\"width:").Append(ReportFormat.Css(Math.Min(100, project.UsedPercent))).Append("%\"></span>");

            if (project.ElapsedPercent is { } elapsed)
            {
                html.Append("<span class=\"burn-time\" style=\"left:").Append(ReportFormat.Css(elapsed)).Append("%\"></span>");
            }

            html.Append("</div></div><div class=\"bmeta\"><span>").Append(project.Budget > 0 ? ReportFormat.Percent(project.UsedPercent) : "—").Append(" used</span><span>")
                .Append(project.ElapsedPercent is { } time ? ReportFormat.Percent(time) : "—").Append(" time</span></div></td>")
                .Append("<td class=\"r num").Append(forecastOver ? " neg" : string.Empty).Append("\">")
                .Append(project.Forecast is { } projected ? ReportFormat.Money(projected, currency) : "—").Append("</td>")
                .Append("<td class=\"c\">").Append(HealthPill(project.Health)).Append("</td></tr>");
        }

        html.Append("</tbody><tfoot><tr><td>Total</td><td class=\"r num\">").Append(ReportFormat.Money(totalBudget, symbol))
            .Append("</td><td class=\"r num\">").Append(ReportFormat.Money(totalUsed, symbol))
            .Append("</td><td class=\"r num\">").Append(ReportFormat.Money(totalRemaining, symbol))
            .Append("</td><td class=\"dim\">").Append(totalBudget > 0 ? ReportFormat.Percent(totalUsed / totalBudget * 100) : "—").Append(" used</td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Money(totalForecast, symbol)).Append("</td><td></td></tr></tfoot></table></div>");
    }

    private static void AppendEmployees(StringBuilder html, IReadOnlyList<BudgetProject> projects, string symbol)
    {
        // One row per employee across every project, with their cost split by project.
        var employees = projects
            .SelectMany((project, index) => project.Members.Select(member => (Member: member, ProjectIndex: index)))
            .GroupBy(entry => entry.Member.UserId)
            .Select(group => new
            {
                group.First().Member.Name,
                group.First().Member.Email,
                Planned = group.Sum(entry => entry.Member.PlannedHours),
                Logged = group.Sum(entry => entry.Member.LoggedHours),
                Expected = group.Sum(entry => entry.Member.Expected),
                Used = group.Sum(entry => entry.Member.Used),
                Split = group.Where(entry => entry.Member.Used > 0).Select(entry => (entry.ProjectIndex, entry.Member.Used)).ToList(),
                ProjectCount = group.Count(),
            })
            .Where(employee => employee.Planned > 0 || employee.Logged > 0)
            .OrderByDescending(employee => employee.Used)
            .ThenBy(employee => employee.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (employees.Count == 0)
        {
            return;
        }

        var maxUsed = Math.Max(1, employees.Max(employee => employee.Used));

        html.Append("<div class=\"card\"><h3>Employee cost this period <small>All projects · expected = planned hours × cost rate</small></h3><table class=\"emp\">")
            .Append("<thead><tr><th>Employee</th><th class=\"r\">Planned</th><th class=\"r\">Logged</th><th class=\"r\">Expected</th>")
            .Append("<th class=\"r\">Used</th><th class=\"r\">Variance</th><th>Split by project</th></tr></thead><tbody>");

        foreach (var employee in employees)
        {
            html.Append("<tr><td><div class=\"who\"><span class=\"av sm\">").Append(ReportFormat.Encode(ReportFormat.Initials(employee.Name))).Append("</span><div><b>")
                .Append(ReportFormat.Encode(employee.Name)).Append("</b><small>").Append(ReportFormat.Encode(employee.Email)).Append(" · ").Append(employee.ProjectCount)
                .Append(' ').Append(ReportFormat.Plural(employee.ProjectCount, "project", "projects")).Append("</small></div></div></td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Hours(employee.Planned)).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Hours(employee.Logged)).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Money(employee.Expected, symbol)).Append("</td>")
                .Append("<td class=\"r num\">").Append(ReportFormat.Money(employee.Used, symbol)).Append("</td>")
                .Append("<td class=\"r num\">").Append(Variance(employee.Expected - employee.Used, symbol)).Append("</td>")
                .Append("<td class=\"sbar\"><div class=\"stackbar\">");

            foreach (var (projectIndex, used) in employee.Split)
            {
                html.Append("<span style=\"width:").Append(ReportFormat.Css(used / maxUsed * 100)).Append("%;background:").Append(Colour(projectIndex)).Append("\"></span>");
            }

            html.Append("</div></td></tr>");
        }

        var totalExpected = employees.Sum(employee => employee.Expected);
        var totalUsed = employees.Sum(employee => employee.Used);

        html.Append("</tbody><tfoot><tr><td>Total · ").Append(employees.Count).Append(' ').Append(ReportFormat.Plural(employees.Count, "employee", "employees"))
            .Append("</td><td class=\"r num\">").Append(ReportFormat.Hours(employees.Sum(employee => employee.Planned)))
            .Append("</td><td class=\"r num\">").Append(ReportFormat.Hours(employees.Sum(employee => employee.Logged)))
            .Append("</td><td class=\"r num\">").Append(ReportFormat.Money(totalExpected, symbol))
            .Append("</td><td class=\"r num\">").Append(ReportFormat.Money(totalUsed, symbol))
            .Append("</td><td class=\"r num\">").Append(Variance(totalExpected - totalUsed, symbol)).Append("</td><td></td></tr></tfoot></table><div class=\"plegend\">");

        for (var index = 0; index < projects.Count; index++)
        {
            html.Append("<span><i style=\"background:").Append(Colour(index)).Append("\"></i>").Append(ReportFormat.Encode(projects[index].Code))
                .Append(' ').Append(ReportFormat.Encode(projects[index].Name)).Append("</span>");
        }

        html.Append("</div></div>");
    }

    private static void AppendBasis(StringBuilder html, ReportHeader header) =>
        html.Append("<div class=\"card\"><h3>How the figures are calculated</h3><div class=\"basis\">")
            .Append("<div><b>Total budget</b>Sum of the project's budget lines (allocated hours × hourly rate per category). A project without lines uses its total budget.</div>")
            .Append("<div><b>Used budget</b>Hours logged × the employee's cost rate on that project. \"To date\" counts every log up to the report's last day.</div>")
            .Append("<div><b>Expected budget</b>Employee's maximum hours per day on the project × the project's working days in the period × cost rate.</div>")
            .Append("<div><b>Forecast &amp; health</b>Used to date ÷ share of the project's timeline elapsed. At risk when the forecast exceeds the budget by more than 3%.</div>")
            .Append("</div><div class=\"plegend\" style=\"margin-top:8px\">Filters: ").Append(ReportFormat.Encode(string.Join(" · ", header.Filters)))
            .Append("</div></div>");

    private static void AppendProject(StringBuilder html, BudgetProject project, int index, int count)
    {
        var currency = project.CurrencySymbol;
        var burnIndex = project.ElapsedPercent is > 0 && project.Budget > 0
            ? (project.UsedPercent / project.ElapsedPercent.Value).ToString("0.00", CultureInfo.InvariantCulture)
            : "—";

        html.Append("<section class=\"proj\"><div class=\"proj-head\"><div class=\"ph-l\"><div class=\"ph-idx\">Project ").Append(index + 1)
            .Append(" of ").Append(count).Append("</div><h2>").Append(ReportFormat.Encode(project.Name)).Append(" <span class=\"tag\">").Append(ReportFormat.Encode(project.Code))
            .Append("</span></h2><div class=\"ph-sub\">").Append(ReportFormat.Encode(ProjectSubtitle(project))).Append("</div></div><div class=\"ph-r\">")
            .Append(HealthPill(project.Health)).Append("<div class=\"ph-bi\">Burn index <b>").Append(burnIndex).Append("</b></div></div></div>");

        var forecastOver = project.Forecast is { } forecast && project.Budget > 0 && forecast > project.Budget;
        var forecastGap = project.Forecast is { } projected ? project.Budget - projected : 0;

        html.Append("<div class=\"stats\">")
            .Append("<div class=\"hl\"><span>Total budget</span><b>").Append(ReportFormat.ShortMoney(project.Budget, currency)).Append("</b><small>")
            .Append(project.Lines.Count > 0 ? $"{ReportFormat.Hours(project.BudgetHours)} allocated" : "project's total budget").Append("</small></div>")
            .Append("<div><span>Used to date</span><b>").Append(ReportFormat.ShortMoney(project.UsedToDate, currency)).Append("</b><small>")
            .Append(project.Budget > 0 ? ReportFormat.Percent(project.UsedPercent) : "—").Append(" · ").Append(ReportFormat.Hours(project.HoursToDate)).Append(" logged</small></div>")
            .Append("<div><span>Remaining</span><b>").Append(ReportFormat.ShortMoney(project.Remaining, currency)).Append("</b><small>")
            .Append(project.Budget > 0 ? ReportFormat.Percent(100 - project.UsedPercent) : "—").Append(" of budget</small></div>")
            .Append("<div><span>Used this period</span><b>").Append(ReportFormat.ShortMoney(project.PeriodUsed, currency)).Append("</b><small>plan ")
            .Append(ReportFormat.ShortMoney(project.PeriodExpected, currency, html: false)).Append("</small></div>")
            .Append("<div").Append(forecastOver ? " class=\"bad\"" : string.Empty).Append("><span>Forecast at end</span><b>")
            .Append(project.Forecast is { } atEnd ? ReportFormat.ShortMoney(atEnd, currency) : "—").Append("</b><small>")
            .Append(project.Forecast is null ? "needs start and end dates"
                : project.Budget <= 0 ? "no budget set"
                : (forecastGap < 0 ? "over by " : "under by ") + ReportFormat.ShortMoney(Math.Abs(forecastGap), currency, html: false))
            .Append("</small></div></div>");

        html.Append("<div class=\"two\"><div class=\"panel grow\"><h4>Budget burn <small>")
            .Append(project.ElapsedPercent is { } elapsed ? $"{ReportFormat.Percent(elapsed)} of the timeline elapsed · " : string.Empty)
            .Append(project.Budget > 0 ? $"{ReportFormat.Percent(project.UsedPercent)} of budget used" : "no budget set")
            .Append("</small></h4>");
        AppendBurnChart(html, project);
        html.Append("</div><div class=\"panel side\"><h4>Budget allocation</h4>");

        if (project.Lines.Count == 0)
        {
            html.Append("<p class=\"dim\" style=\"font-size:7.5pt\">No budget lines are set for this project.</p>");
        }
        else
        {
            var linesTotal = Math.Max(1, project.Lines.Sum(line => line.Amount));

            html.Append("<div class=\"alloc-bar\">");

            for (var line = 0; line < project.Lines.Count; line++)
            {
                html.Append("<span style=\"width:").Append(ReportFormat.Css(project.Lines[line].Amount / linesTotal * 100))
                    .Append("%;background:").Append(Colour(line)).Append("\"></span>");
            }

            html.Append("</div><table class=\"alloc\"><tbody>");

            for (var line = 0; line < project.Lines.Count; line++)
            {
                var budgetLine = project.Lines[line];

                html.Append("<tr><td><i style=\"background:").Append(Colour(line)).Append("\"></i>").Append(ReportFormat.Encode(budgetLine.Category))
                    .Append("<small>").Append(ReportFormat.Hours(budgetLine.Hours)).Append(" × ").Append(ReportFormat.Money(budgetLine.Rate, currency)).Append("</small></td>")
                    .Append("<td class=\"r num\">").Append(ReportFormat.ShortMoney(budgetLine.Amount, currency)).Append("</td>")
                    .Append("<td class=\"r dim\">").Append(ReportFormat.Percent(budgetLine.Amount / linesTotal * 100)).Append("</td></tr>");
            }

            html.Append("</tbody><tfoot><tr><td>Total</td><td class=\"r num\">").Append(ReportFormat.ShortMoney(project.Lines.Sum(line => line.Amount), currency))
                .Append("</td><td class=\"r dim\">100%</td></tr></tfoot></table>");
        }

        html.Append("</div></div>");

        AppendTeam(html, project);

        html.Append("</section>");
    }

    private static void AppendTeam(StringBuilder html, BudgetProject project)
    {
        var currency = project.CurrencySymbol;

        html.Append("<div class=\"panel\"><h4>Employee budget breakdown <small>Report period · ").Append(project.PeriodWorkingDays)
            .Append(" working ").Append(ReportFormat.Plural(project.PeriodWorkingDays, "day", "days")).Append(" · rates from the project assignment</small></h4>");

        if (project.Members.Count == 0)
        {
            html.Append("<p class=\"dim\" style=\"font-size:7.5pt\">No employee is assigned to this project or logged time on it.</p></div>");
            return;
        }

        html.Append("<table class=\"team\"><thead><tr><th>Employee</th><th class=\"r\">Cost rate</th><th class=\"r\">Planned</th>")
            .Append("<th class=\"r\">Expected budget</th><th class=\"r\">Logged</th><th class=\"r\">Used budget</th><th class=\"r\">Variance</th>")
            .Append("<th class=\"c\" style=\"width:14%\">Used vs expected</th><th class=\"r\">To date</th></tr></thead><tbody>");

        foreach (var member in project.Members)
        {
            var detail = new List<string>();

            if (!string.IsNullOrWhiteSpace(member.Email))
            {
                detail.Add(member.Email);
            }

            detail.Add(member.MaxHoursPerDay is { } max ? $"max {max}h/day" : "no daily max set");

            html.Append("<tr><td><div class=\"who\"><span class=\"av sm\">").Append(ReportFormat.Encode(ReportFormat.Initials(member.Name))).Append("</span><div><b>")
                .Append(ReportFormat.Encode(member.Name)).Append("</b><small>").Append(ReportFormat.Encode(string.Join(" · ", detail))).Append("</small></div></div></td>")
                .Append("<td class=\"r num\">")
                .Append(member.HasCostRate ? $"{ReportFormat.Money(member.CostRate, currency)}<span class=\"u\">/h</span>" : "<span class=\"dim\">not set</span>")
                .Append("</td><td class=\"r num\">").Append(ReportFormat.Hours(member.PlannedHours))
                .Append("</td><td class=\"r num\">").Append(ReportFormat.Money(member.Expected, currency))
                .Append("</td><td class=\"r num\">").Append(ReportFormat.Hours(member.LoggedHours))
                .Append("</td><td class=\"r num\">").Append(ReportFormat.Money(member.Used, currency))
                .Append("</td><td class=\"r num\">").Append(Variance(member.Variance, currency)).Append("</td><td>");

            if (member.Expected > 0)
            {
                var ratio = member.Used / member.Expected * 100;

                html.Append("<div class=\"uve\"><span class=\"").Append(member.Used > member.Expected ? "neg" : "pos")
                    .Append("\" style=\"width:").Append(ReportFormat.Css(Math.Min(100, ratio))).Append("%\"></span></div><div class=\"uve-l\">")
                    .Append(ReportFormat.Percent(ratio)).Append("</div>");
            }
            else
            {
                html.Append("<div class=\"uve-l\">—</div>");
            }

            html.Append("</td><td class=\"r num dim\">").Append(ReportFormat.Money(member.UsedToDate, currency)).Append("</td></tr>");
        }

        html.Append("</tbody><tfoot><tr><td>Total · ").Append(project.Members.Count).Append(' ')
            .Append(ReportFormat.Plural(project.Members.Count, "employee", "employees")).Append("</td><td></td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Hours(project.PeriodPlannedHours)).Append("</td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Money(project.PeriodExpected, currency)).Append("</td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Hours(project.PeriodHours)).Append("</td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Money(project.PeriodUsed, currency)).Append("</td>")
            .Append("<td class=\"r num\">").Append(Variance(project.PeriodExpected - project.PeriodUsed, currency)).Append("</td>")
            .Append("<td class=\"c dim\">").Append(project.PeriodExpected > 0 ? ReportFormat.Percent(project.PeriodUsed / project.PeriodExpected * 100) : "—").Append("</td>")
            .Append("<td class=\"r num\">").Append(ReportFormat.Money(project.Members.Sum(member => member.UsedToDate), currency)).Append("</td></tr></tfoot></table>");

        if (project.PeriodBillable > 0)
        {
            var margin = project.PeriodBillable - project.PeriodUsed;

            html.Append("<div class=\"billnote\">Billable value of the period's hours: <b>").Append(ReportFormat.Money(project.PeriodBillable, currency))
                .Append("</b> · margin over cost <b>").Append(ReportFormat.Money(margin, currency)).Append("</b> (")
                .Append(ReportFormat.Percent(margin / project.PeriodBillable * 100)).Append(")</div>");
        }
        else
        {
            html.Append("<div class=\"billnote\">No billable rate is set for this project's employees.</div>");
        }

        html.Append("</div>");
    }

    /// <summary>
    /// Cumulative spend against an even-spend line, as an inline SVG. The x axis
    /// runs over the project's months - to its end date when it has one, so the
    /// forecast and the plan can be drawn; otherwise only to the report's month.
    /// </summary>
    private static void AppendBurnChart(StringBuilder html, BudgetProject project)
    {
        if (project.Months.Count == 0 || project.Months.All(month => month.Spend == 0) && project.Budget <= 0)
        {
            html.Append("<p class=\"dim\" style=\"font-size:7.5pt;padding:20px 0;text-align:center\">No time has been logged on this project yet.</p>");
            return;
        }

        const double W = 470, H = 190, L = 46, R = 12, Tp = 14, B = 26;

        var months = project.Months;
        var axisMonths = months.Select(month => month.Month).ToList();

        // With an end date, the axis runs on to the project's last month.
        if (project.EndDate is { } end)
        {
            var endMonth = new DateTime(end.Year, end.Month, 1);

            for (var month = axisMonths[^1].AddMonths(1); month <= endMonth; month = month.AddMonths(1))
            {
                axisMonths.Add(month);
            }
        }

        var n = axisMonths.Count;
        var hasPlan = project.EndDate is not null && project.Budget > 0;
        var budget = (double)project.Budget;
        var forecast = (double)(project.Forecast ?? 0);
        var used = (double)project.UsedToDate;
        var yMax = Math.Max(Math.Max(budget, project.Forecast is null ? 0 : forecast), used) * 1.08;

        if (yMax <= 0)
        {
            yMax = 1;
        }

        double X(int boundary) => L + (W - L - R) * boundary / n;
        double Y(double value) => Tp + (H - Tp - B) * (1 - value / yMax);
        string F(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        var points = new List<(double X, double Y)> { (X(0), Y(0)) };
        double cumulative = 0;

        for (var month = 0; month < months.Count; month++)
        {
            cumulative += (double)months[month].Spend;
            points.Add((X(month + 1), Y(cumulative)));
        }

        var last = points[^1];
        var current = months.Count - 1;
        var polyline = string.Join(" ", points.Select(point => $"{F(point.X)},{F(point.Y)}"));

        html.Append("<svg viewBox=\"0 0 ").Append(F(W)).Append(' ').Append(F(H)).Append("\" class=\"chart\">");

        foreach (var fraction in new[] { 0, 0.25, 0.5, 0.75, 1 })
        {
            var value = yMax * fraction;

            html.Append("<line x1=\"").Append(F(L)).Append("\" x2=\"").Append(F(W - R)).Append("\" y1=\"").Append(F(Y(value)))
                .Append("\" y2=\"").Append(F(Y(value))).Append("\" class=\"g\"/><text x=\"").Append(F(L - 6)).Append("\" y=\"")
                .Append(F(Y(value) + 3)).Append("\" class=\"ax\" text-anchor=\"end\">")
                .Append(ReportFormat.ShortMoney((decimal)value, project.CurrencySymbol, html: false, withSymbol: false)).Append("</text>");
        }

        html.Append("<rect x=\"").Append(F(X(current))).Append("\" y=\"").Append(F(Tp)).Append("\" width=\"").Append(F(X(current + 1) - X(current)))
            .Append("\" height=\"").Append(F(H - Tp - B)).Append("\" class=\"period\"/>");

        if (project.Budget > 0)
        {
            html.Append("<line x1=\"").Append(F(L)).Append("\" x2=\"").Append(F(W - R)).Append("\" y1=\"").Append(F(Y(budget)))
                .Append("\" y2=\"").Append(F(Y(budget))).Append("\" class=\"budget\"/><text x=\"").Append(F(L + 4)).Append("\" y=\"")
                .Append(F(Y(budget) - 4)).Append("\" class=\"lbl\" text-anchor=\"start\">Budget ")
                .Append(ReportFormat.ShortMoney(project.Budget, project.CurrencySymbol, html: false)).Append("</text>");
        }

        if (hasPlan)
        {
            // The plan line runs from the project's first month on the axis to its last.
            html.Append("<line x1=\"").Append(F(X(0))).Append("\" y1=\"").Append(F(Y(0))).Append("\" x2=\"").Append(F(X(n)))
                .Append("\" y2=\"").Append(F(Y(budget))).Append("\" class=\"ideal\"/>");
        }

        html.Append("<path d=\"M").Append(string.Join(" L", points.Select(point => $"{F(point.X)},{F(point.Y)}")))
            .Append(" L").Append(F(last.X)).Append(',').Append(F(Y(0))).Append(" L").Append(F(X(0))).Append(',').Append(F(Y(0)))
            .Append(" Z\" class=\"area\"/><polyline points=\"").Append(polyline).Append("\" class=\"actual\"/>");

        if (project.Forecast is not null && n > months.Count)
        {
            var bad = project.Budget > 0 && forecast > budget ? " bad" : string.Empty;

            html.Append("<line x1=\"").Append(F(last.X)).Append("\" y1=\"").Append(F(last.Y)).Append("\" x2=\"").Append(F(X(n)))
                .Append("\" y2=\"").Append(F(Y(forecast))).Append("\" class=\"fc").Append(bad).Append("\"/>")
                .Append("<circle cx=\"").Append(F(X(n))).Append("\" cy=\"").Append(F(Y(forecast))).Append("\" r=\"3\" class=\"fcdot").Append(bad).Append("\"/>");
        }

        html.Append("<circle cx=\"").Append(F(last.X)).Append("\" cy=\"").Append(F(last.Y)).Append("\" r=\"3.5\" class=\"dot\"/>");

        for (var month = 0; month < n; month++)
        {
            if (n <= 8 || month % Math.Max(2, n / 8) == 0 || month == n - 1)
            {
                html.Append("<text x=\"").Append(F((X(month) + X(month + 1)) / 2)).Append("\" y=\"").Append(F(H - 8))
                    .Append("\" class=\"ax\" text-anchor=\"middle\">").Append(ReportFormat.MonthName(axisMonths[month]))
                    .Append(n > 12 ? axisMonths[month].ToString(" yy", CultureInfo.InvariantCulture) : string.Empty).Append("</text>");
            }
        }

        html.Append("</svg><div class=\"chart-legend\"><span><i class=\"lg-actual\"></i>Used to date</span>");

        if (hasPlan)
        {
            html.Append("<span><i class=\"lg-ideal\"></i>Even spend plan</span>");
        }

        if (project.Forecast is not null && n > months.Count)
        {
            html.Append("<span><i class=\"lg-fc\"></i>Forecast at current pace</span>");
        }

        html.Append("<span><i class=\"lg-period\"></i>Report month</span></div>");
    }
}

/// <summary>The report PDFs' stylesheets, one per report, inlined so a report never depends on a file on disk.</summary>
internal static class ReportStyles
{
    internal const string LoggedTime = @"
  :root{
    --ink:#0f172a; --ink2:#334155; --mute:#64748b; --line:#e2e8f0; --soft:#f8fafc;
    --brand:#4f46e5; --brand2:#7c3aed; --brandsoft:#eef2ff;
    --ok:#059669; --oksoft:#ecfdf5; --info:#2563eb; --infosoft:#eff6ff;
    --bad:#dc2626; --badsoft:#fef2f2; --gray:#94a3b8; --graysoft:#f1f5f9;
  }
  *{box-sizing:border-box;margin:0;padding:0}
  html{-webkit-print-color-adjust:exact;print-color-adjust:exact}
  body{font-family:Inter,""Segoe UI"",Roboto,""Helvetica Neue"",Arial,sans-serif;color:var(--ink);font-size:9pt;line-height:1.45}
  .num{font-variant-numeric:tabular-nums;font-weight:600}
  .u{font-weight:500;color:var(--mute);margin-left:1px;font-size:.85em;text-transform:none;letter-spacing:0}
  .mono{font-family:""SF Mono"",Menlo,Consolas,monospace;font-size:8pt}
  .kpi .u,.emp-stats .u{text-transform:none;letter-spacing:0;font-size:.6em;display:inline}
  .dim{color:var(--mute)} .r{text-align:right} .c{text-align:center}

  /* ---------- cover / header ---------- */
  .hero{background:linear-gradient(120deg,var(--brand) 0%,var(--brand2) 100%);color:#fff;border-radius:14px;padding:22px 24px 20px;position:relative;overflow:hidden}
  .hero:after{content:"""";position:absolute;right:-60px;top:-60px;width:220px;height:220px;border-radius:50%;background:rgba(255,255,255,.08)}
  .hero:before{content:"""";position:absolute;right:60px;bottom:-90px;width:180px;height:180px;border-radius:50%;background:rgba(255,255,255,.06)}
  .hero-top{display:flex;justify-content:space-between;align-items:flex-start;position:relative;z-index:1}
  .eyebrow{font-size:7.5pt;letter-spacing:.14em;text-transform:uppercase;opacity:.8;font-weight:600}
  .hero h1{font-size:22pt;line-height:1.1;margin:6px 0 4px;font-weight:700;letter-spacing:-.01em}
  .hero .org{font-size:11pt;font-weight:600;opacity:.95}
  .hero .org-sub{font-size:8pt;opacity:.75;margin-top:2px}
  .period{background:rgba(255,255,255,.14);border:1px solid rgba(255,255,255,.25);border-radius:10px;padding:10px 14px;text-align:right;min-width:170px}
  .period small{display:block;font-size:7pt;letter-spacing:.12em;text-transform:uppercase;opacity:.8}
  .period b{display:block;font-size:11pt;margin-top:2px}
  .period span{font-size:7.5pt;opacity:.8}
  .hero-meta{display:flex;gap:22px;margin-top:16px;padding-top:12px;border-top:1px solid rgba(255,255,255,.2);font-size:7.5pt;position:relative;z-index:1}
  .hero-meta div span{display:block;opacity:.7;text-transform:uppercase;letter-spacing:.1em;font-size:6.5pt}
  .hero-meta div b{font-weight:600}

  /* ---------- KPIs ---------- */
  .kpis{display:grid;grid-template-columns:repeat(5,1fr);gap:10px;margin:16px 0 14px}
  .kpi{border:1px solid var(--line);border-radius:10px;padding:10px 12px;background:#fff}
  .kpi span{font-size:7pt;text-transform:uppercase;letter-spacing:.1em;color:var(--mute);font-weight:600}
  .kpi b{display:block;font-size:17pt;font-weight:700;margin-top:2px;letter-spacing:-.01em}
  .kpi.hl{background:var(--brandsoft);border-color:#c7d2fe} .kpi.hl b{color:var(--brand)}

  .card{border:1px solid var(--line);border-radius:12px;padding:14px 16px;margin-bottom:14px;break-inside:avoid}
  .card h3{font-size:10pt;font-weight:700;margin-bottom:10px;display:flex;justify-content:space-between;align-items:baseline}
  .card h3 small{font-weight:500;color:var(--mute);font-size:7.5pt}
  .stack{display:flex;height:10px;border-radius:6px;overflow:hidden;background:var(--graysoft)}
  .seg.ok{background:var(--ok)} .seg.info{background:var(--info)} .seg.bad{background:var(--bad)} .seg.mute{background:var(--gray)}
  .legend{display:grid;grid-template-columns:repeat(4,1fr);gap:8px;margin-top:10px}
  .lg{font-size:8pt;color:var(--ink2)} .lg b{display:block;font-size:11pt;color:var(--ink);margin-top:1px} .lg em{font-style:normal;color:var(--mute);font-size:7.5pt}
  .dot{display:inline-block;width:8px;height:8px;border-radius:2px;margin-right:5px;vertical-align:0}
  .dot.ok{background:var(--ok)} .dot.info{background:var(--info)} .dot.bad{background:var(--bad)} .dot.mute{background:var(--gray)}

  table{width:100%;border-collapse:collapse}
  .summary th{font-size:7pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute);text-align:left;font-weight:600;padding:6px 8px;border-bottom:1px solid var(--line)}
  .summary td{padding:7px 8px;border-bottom:1px solid var(--line);vertical-align:middle}
  .summary tr:last-child td{border-bottom:0}
  .summary tfoot td{border-top:2px solid var(--ink);font-weight:700;padding-top:8px}
  .who{display:flex;align-items:center;gap:8px} .who small{display:block;color:var(--mute);font-size:7.5pt}
  .bar-cell{width:28%} .bar{height:6px;border-radius:4px;background:var(--graysoft);overflow:hidden}
  .bar span{display:block;height:100%;background:linear-gradient(90deg,var(--brand),var(--brand2));border-radius:4px}
  .filters{display:flex;flex-wrap:wrap;gap:6px;margin-top:2px}
  .chip{font-size:7.5pt;border:1px solid var(--line);background:var(--soft);border-radius:20px;padding:2px 9px;color:var(--ink2)}

  .av{flex:none;width:38px;height:38px;border-radius:10px;background:linear-gradient(135deg,var(--brand),var(--brand2));color:#fff;font-weight:700;display:flex;align-items:center;justify-content:center;font-size:11pt}
  .av.sm{width:26px;height:26px;border-radius:7px;font-size:8pt}

  /* ---------- employee detail ---------- */
  .emp{break-before:page}
  .emp-head{display:flex;align-items:center;gap:12px;padding:12px 14px;background:var(--soft);border:1px solid var(--line);border-radius:12px;margin-bottom:12px}
  .emp-id{flex:1}
  .emp-idx{font-size:6.5pt;text-transform:uppercase;letter-spacing:.14em;color:var(--brand);font-weight:700}
  .emp-head h2{font-size:14pt;font-weight:700;letter-spacing:-.01em;line-height:1.2}
  .emp-sub{font-size:7.5pt;color:var(--mute)}
  .emp-stats{display:flex;gap:6px}
  .emp-stats div{text-align:center;padding:5px 10px;border-radius:8px;background:#fff;border:1px solid var(--line);min-width:52px}
  .emp-stats b{display:block;font-size:12pt;font-weight:700}
  .emp-stats span{font-size:6.5pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute)}
  .emp-stats .hl{background:var(--brand);border-color:var(--brand);color:#fff} .emp-stats .hl span,.emp-stats .hl .u{color:rgba(255,255,255,.8)}

  .proj{border-left:3px solid var(--brand);padding:2px 0 2px 12px;margin:0 0 14px 2px}
  .proj-head{display:flex;justify-content:space-between;align-items:flex-end;margin-bottom:8px;break-after:avoid}
  .proj-name{font-size:11pt;font-weight:700}
  .tag{font-size:7pt;font-weight:600;color:var(--brand);background:var(--brandsoft);border-radius:4px;padding:1px 6px;margin-left:4px;vertical-align:2px}
  .proj-sub{font-size:7.5pt;color:var(--mute)}
  .proj-total{text-align:right;font-size:13pt;font-weight:700;font-variant-numeric:tabular-nums}
  .proj-total .lbl{display:block;font-size:6.5pt;text-transform:uppercase;letter-spacing:.1em;color:var(--mute);font-weight:600}

  .sheet{border:1px solid var(--line);border-radius:10px;margin-bottom:10px;overflow:hidden}
  .sheet.keep{break-inside:avoid}
  .sheet-head,.sheet-meta{break-after:avoid;break-inside:avoid}
  .logs tfoot{display:table-row-group}
  .sheet-head{display:flex;align-items:center;gap:12px;padding:8px 12px;background:var(--soft);border-bottom:1px solid var(--line)}
  .sheet-id{display:flex;flex-direction:column;min-width:96px}
  .sheet-id .code{font-family:""SF Mono"",Menlo,Consolas,monospace;font-weight:700;font-size:9.5pt;color:var(--ink)}
  .sheet-id .sid{font-size:7pt;color:var(--mute)} .sheet-id .sid em{font-style:normal}
  .sheet-period{flex:1;font-size:8.5pt;font-weight:600;color:var(--ink2)}
  .sheet-total{font-size:12pt;font-weight:700;font-variant-numeric:tabular-nums;min-width:48px;text-align:right}
  .sheet-meta{padding:5px 12px;font-size:7.5pt;color:var(--mute);border-bottom:1px solid var(--line)}
  .reason{display:block;color:var(--bad);font-style:italic;margin-top:1px}

  .pill{display:inline-flex;align-items:center;gap:5px;font-size:7.5pt;font-weight:600;padding:2px 9px;border-radius:20px}
  .pill i{width:6px;height:6px;border-radius:50%;background:currentColor}
  .pill.ok{color:var(--ok);background:var(--oksoft)} .pill.info{color:var(--info);background:var(--infosoft)}
  .pill.bad{color:var(--bad);background:var(--badsoft)} .pill.mute{color:var(--mute);background:var(--graysoft)}

  .logs th{font-size:6.5pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute);text-align:left;font-weight:600;padding:5px 12px;background:#fff;border-bottom:1px solid var(--line)}
  .logs th.r{text-align:right}
  .logs td{padding:5px 12px;border-bottom:1px solid #f1f5f9;vertical-align:top;font-size:8pt}
  .logs tbody tr:nth-child(even) td{background:#fcfcfd}
  .logs tr{break-inside:avoid}
  .logs .desc{color:var(--ink2)}
  .logs tfoot td{background:var(--soft);font-size:7.5pt;color:var(--mute);border-top:1px solid var(--line);border-bottom:0}
  .logs tfoot td.num{color:var(--ink);font-size:9pt}
  .mode{font-size:7pt;font-weight:600;padding:1px 6px;border-radius:4px}
  .mode.office{background:#f1f5f9;color:#475569} .mode.remote{background:#fef3c7;color:#92400e} .mode.mobile{background:#e0f2fe;color:#075985}

  .end{margin-top:18px;text-align:center;font-size:7.5pt;color:var(--mute);border-top:1px dashed var(--line);padding-top:10px}
";

    internal const string Overtime = @"
  :root{
    --ink:#0f172a; --ink2:#334155; --mute:#64748b; --line:#e2e8f0; --soft:#f8fafc;
    --brand:#ea580c; --brand2:#e11d48; --brandsoft:#fff7ed; --brandline:#fed7aa;
    --ok:#059669; --oksoft:#ecfdf5; --gray:#94a3b8; --graysoft:#f1f5f9;
  }
  *{box-sizing:border-box;margin:0;padding:0}
  html{-webkit-print-color-adjust:exact;print-color-adjust:exact}
  body{font-family:Inter,""Segoe UI"",Roboto,""Helvetica Neue"",Arial,sans-serif;color:var(--ink);font-size:9pt;line-height:1.45}
  .num{font-variant-numeric:tabular-nums;font-weight:600}
  .u{font-weight:500;color:var(--mute);margin-left:1px;font-size:.85em;text-transform:none;letter-spacing:0}
  .dim{color:var(--mute)} .r{text-align:right} .c{text-align:center}
  .extra{color:var(--brand)} .extra .u{color:#fb923c}
  table{width:100%;border-collapse:collapse}

  /* hero */
  .hero{background:linear-gradient(120deg,#f97316 0%,#e11d48 100%);color:#fff;border-radius:14px;padding:18px 24px 16px;position:relative;overflow:hidden}
  .hero:after{content:"""";position:absolute;right:-60px;top:-60px;width:220px;height:220px;border-radius:50%;background:rgba(255,255,255,.09)}
  .hero:before{content:"""";position:absolute;right:70px;bottom:-90px;width:180px;height:180px;border-radius:50%;background:rgba(255,255,255,.07)}
  .hero-top{display:flex;justify-content:space-between;align-items:flex-start;position:relative;z-index:1}
  .eyebrow{font-size:7.5pt;letter-spacing:.14em;text-transform:uppercase;opacity:.85;font-weight:600}
  .hero h1{font-size:22pt;line-height:1.1;margin:6px 0 2px;font-weight:700;letter-spacing:-.01em}
  .hero .tagline{font-size:10pt;opacity:.92;margin-bottom:6px}
  .hero .org-sub{font-size:8pt;opacity:.8;margin-top:1px}
  .period{background:rgba(255,255,255,.15);border:1px solid rgba(255,255,255,.3);border-radius:10px;padding:10px 14px;text-align:right;min-width:170px}
  .period small{display:block;font-size:7pt;letter-spacing:.12em;text-transform:uppercase;opacity:.85}
  .period b{display:block;font-size:11pt;margin-top:2px}
  .period span{font-size:7.5pt;opacity:.85}
  .hero-meta{display:flex;gap:22px;margin-top:12px;padding-top:10px;border-top:1px solid rgba(255,255,255,.25);font-size:7.5pt;position:relative;z-index:1}
  .hero-meta div span{display:block;opacity:.75;text-transform:uppercase;letter-spacing:.1em;font-size:6.5pt}
  .hero-meta div b{font-weight:600}

  /* kpis */
  .kpis{display:grid;grid-template-columns:repeat(5,1fr);gap:10px;margin:12px 0 12px}
  .kpi{border:1px solid var(--line);border-radius:10px;padding:10px 12px}
  .kpi span{font-size:7pt;text-transform:uppercase;letter-spacing:.1em;color:var(--mute);font-weight:600}
  .kpi b{display:block;font-size:17pt;font-weight:700;margin-top:2px;letter-spacing:-.01em}
  .kpi b .u{font-size:.6em;text-transform:none;letter-spacing:0;font-weight:500}
  .kpi small{display:block;font-size:7pt;color:var(--mute)}
  .kpi.hl{background:var(--brandsoft);border-color:var(--brandline)} .kpi.hl b{color:var(--brand)}

  .card{border:1px solid var(--line);border-radius:12px;padding:12px 16px;margin-bottom:12px;break-inside:avoid}
  .card h3{font-size:10pt;font-weight:700;margin-bottom:10px;display:flex;justify-content:space-between;align-items:baseline}
  .card h3 small{font-weight:500;color:var(--mute);font-size:7.5pt}

  /* chart */
  .cr{display:grid;grid-template-columns:170px 1fr 54px;align-items:center;gap:10px;padding:2px 0}
  .cr-name b{font-size:8.5pt} .cr-name small{color:var(--mute);font-size:7pt;margin-left:4px}
  .cr-track{position:relative;height:12px;background:var(--graysoft);border-radius:4px}
  .cr-exp{position:absolute;left:0;top:0;bottom:0;background:#cbd5e1;border-radius:4px 0 0 4px}
  .cr-extra{position:absolute;top:0;bottom:0;background:linear-gradient(90deg,#f97316,#e11d48);border-radius:0 4px 4px 0}
  .cr-val{text-align:right;font-weight:700;color:var(--brand);font-variant-numeric:tabular-nums}
  .chart-legend{display:flex;gap:16px;margin-top:8px;font-size:7.5pt;color:var(--mute)}
  .sw{display:inline-block;width:10px;height:8px;border-radius:2px;margin-right:5px;vertical-align:0}

  /* ranking */
  .rank-t th{font-size:6.5pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute);text-align:left;font-weight:600;padding:6px 6px;border-bottom:1px solid var(--line)}
  .rank-t th.r{text-align:right} .rank-t th.c{text-align:center}
  .rank-t td{padding:4px 6px;border-bottom:1px solid var(--line);vertical-align:middle}
  .rank-t tbody tr:last-child td{border-bottom:0}
  .rank-t tfoot td{border-top:2px solid var(--ink);font-weight:700;padding-top:8px}
  .rank{font-weight:700;color:var(--mute)}
  .who{display:flex;align-items:center;gap:8px} .who small{display:block;color:var(--mute);font-size:7pt} .who small.inl{display:inline;margin-left:4px}
  .av{flex:none;width:38px;height:38px;border-radius:10px;background:linear-gradient(135deg,#f97316,#e11d48);color:#fff;font-weight:700;display:flex;align-items:center;justify-content:center;font-size:11pt}
  .av.sm{width:26px;height:26px;border-radius:7px;font-size:8pt}
  .badge{display:inline-block;font-size:7.5pt;font-weight:700;padding:1px 7px;border-radius:20px}
  .badge.hot{background:#ffe4e6;color:#be123c} .badge.warm{background:#ffedd5;color:#c2410c} .badge.mild{background:#fef9c3;color:#a16207}

  .basis{display:grid;grid-template-columns:repeat(3,1fr);gap:10px}
  .basis div{background:var(--soft);border-radius:8px;padding:6px 10px;font-size:7pt;color:var(--ink2);line-height:1.35}
  .basis b{display:block;font-size:8pt;color:var(--ink);margin-bottom:1px}
  .filters{display:flex;flex-wrap:wrap;gap:6px;margin-top:10px}
  .chip{font-size:7.5pt;border:1px solid var(--line);background:var(--soft);border-radius:20px;padding:2px 9px;color:var(--ink2)}
  .excluded{margin-top:10px;font-size:7.5pt;color:var(--mute)}

  /* employee */
  .emp{break-before:page}
  .emp-head{display:flex;align-items:center;gap:12px;padding:12px 14px;background:var(--soft);border:1px solid var(--line);border-radius:12px;margin-bottom:10px}
  .rank-chip{font-size:9pt;font-weight:800;color:var(--brand)}
  .emp-id{flex:1}
  .emp-head h2{font-size:14pt;font-weight:700;letter-spacing:-.01em;line-height:1.2}
  .emp-sub{font-size:7.5pt;color:var(--mute)}
  .emp-extra{text-align:right}
  .emp-extra span{display:block;font-size:6.5pt;text-transform:uppercase;letter-spacing:.1em;color:var(--mute);font-weight:600}
  .emp-extra b{display:block;font-size:18pt;font-weight:800;color:var(--brand);line-height:1.1}
  .emp-extra b .u{color:#fb923c;font-size:.6em;display:inline;text-transform:none;letter-spacing:0}

  .stats{display:grid;grid-template-columns:repeat(5,1fr);gap:8px;margin-bottom:10px}
  .stats div{border:1px solid var(--line);border-radius:9px;padding:8px 10px}
  .stats span{font-size:6.5pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute);font-weight:600}
  .stats b{display:block;font-size:13pt;font-weight:700}
  .stats b .u{font-size:.65em;text-transform:none;letter-spacing:0;font-weight:500}
  .stats small{font-size:6.8pt;color:var(--mute)}

  .two{display:flex;gap:10px;margin-bottom:10px;break-inside:avoid}
  .panel{border:1px solid var(--line);border-radius:10px;padding:10px 12px;margin-bottom:10px}
  .two .panel{margin-bottom:0}
  .panel h4{font-size:8.5pt;font-weight:700;margin-bottom:8px}
  .grow{flex:1} .side{width:34%}

  /* calendar heatmap */
  .cal{table-layout:fixed;border-collapse:separate;border-spacing:3px}
  .cal th{font-size:6.5pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute);font-weight:600;text-align:center}
  .cal th.wk{width:24%}
  .cell{height:36px;border-radius:6px;padding:3px 4px;position:relative;font-size:7pt;background:var(--graysoft);color:var(--ink2)}
  .cell .dt{font-size:6pt;color:var(--mute)}
  .cell b{display:block;text-align:center;font-size:8.5pt;margin-top:-1px}
  .cell b .u{font-size:.75em}
  .cell em{position:absolute;right:3px;top:2px;font-style:normal;font-size:6pt;font-weight:700}
  .cell.ok{background:#e2e8f0}
  .cell.under{background:#f1f5f9;color:var(--mute)}
  .cell.x1{background:#fed7aa;color:#9a3412} .cell.x1 em{color:#9a3412}
  .cell.x2{background:#fb923c;color:#fff} .cell.x2 .dt,.cell.x2 .u,.cell.x2 em{color:#fff}
  .cell.x3{background:#e11d48;color:#fff} .cell.x3 .dt,.cell.x3 .u,.cell.x3 em{color:#fff}
  .cell.off{background:repeating-linear-gradient(135deg,#7c3aed 0 4px,#8b5cf6 4px 8px);color:#fff} .cell.off .dt,.cell.off .u,.cell.off em{color:#fff}
  .cell.we{background:#fff;border:1px dashed #e2e8f0;color:#cbd5e1}
  .cell.hol,.cell.lv{background:#f0f9ff;color:#0369a1} .cell.hol b,.cell.lv b{font-size:6.5pt;margin-top:3px}
  .wkc{height:36px;padding:2px 6px;border-left:2px solid var(--line);font-size:6.5pt;color:var(--mute);line-height:1.25}
  .wkc > span{display:block}
  .wkc b{display:block;font-size:8pt;color:var(--ink)} .wkc b i{font-style:normal;color:var(--mute);font-weight:500}
  .wkc em{font-style:normal;font-weight:700} .wkc em.pos{color:var(--brand)} .wkc em.neg{color:var(--mute)}
  .cal-legend{display:flex;flex-wrap:wrap;gap:10px;margin-top:6px;font-size:6.8pt;color:var(--mute)}

  .pb{margin-bottom:8px}
  .pb-top{display:flex;justify-content:space-between;align-items:baseline}
  .pb-top b{display:block;font-size:8pt} .pb-top small{color:var(--mute);font-size:6.8pt}
  .pb-top em{font-style:normal;font-weight:700;color:var(--brand)}
  .pb-bar{height:6px;background:var(--graysoft);border-radius:4px;margin-top:3px}
  .pb-bar span{display:block;height:100%;border-radius:4px;background:linear-gradient(90deg,#f97316,#e11d48)}
  .note{font-size:6.8pt;color:var(--mute);margin-top:8px;line-height:1.35}

  .ot th{font-size:6.5pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute);text-align:left;font-weight:600;padding:5px 8px;border-bottom:1px solid var(--line)}
  .ot th.r{text-align:right}
  .ot td{padding:5px 8px;border-bottom:1px solid #f1f5f9;font-size:8pt;vertical-align:middle}
  .ot tr{break-inside:avoid}
  .ot tfoot{display:table-row-group}
  .ot tfoot td{background:var(--soft);font-size:7.5pt;color:var(--mute);border-bottom:0}
  .dt-t{font-size:7pt;font-weight:600;padding:1px 6px;border-radius:4px}
  .dt-t.work{background:#f1f5f9;color:#475569} .dt-t.we{background:#ede9fe;color:#6d28d9} .dt-t.hol{background:#e0f2fe;color:#075985}
  .pj{display:inline-block;font-size:7pt;background:var(--brandsoft);color:#9a3412;border:1px solid var(--brandline);border-radius:4px;padding:0 5px;margin:1px 3px 1px 0}

  .end{margin-top:18px;text-align:center;font-size:7.5pt;color:var(--mute);border-top:1px dashed var(--line);padding-top:10px}
";

    internal const string Budget = @"
  :root{
    --ink:#0f172a; --ink2:#334155; --mute:#64748b; --line:#e2e8f0; --soft:#f8fafc;
    --brand:#0d9488; --brand2:#0369a1; --brandsoft:#f0fdfa; --brandline:#99f6e4;
    --ok:#059669; --oksoft:#ecfdf5; --risk:#d97706; --risksoft:#fffbeb; --bad:#dc2626; --badsoft:#fef2f2; --slow:#0284c7; --slowsoft:#f0f9ff;
    --graysoft:#f1f5f9;
  }
  *{box-sizing:border-box;margin:0;padding:0}
  html{-webkit-print-color-adjust:exact;print-color-adjust:exact}
  body{font-family:Inter,""Segoe UI"",Roboto,""Helvetica Neue"",Arial,sans-serif;color:var(--ink);font-size:9pt;line-height:1.45}
  .num{font-variant-numeric:tabular-nums;font-weight:600}
  .u{font-weight:500;color:var(--mute);margin-left:1px;font-size:.8em;text-transform:none;letter-spacing:0}
  .dim{color:var(--mute)} .r{text-align:right} .c{text-align:center}
  .pos{color:var(--ok)} .neg{color:var(--bad)}
  table{width:100%;border-collapse:collapse}

  .hero{background:linear-gradient(120deg,var(--brand) 0%,var(--brand2) 100%);color:#fff;border-radius:14px;padding:18px 24px 16px;position:relative;overflow:hidden}
  .hero:after{content:"""";position:absolute;right:-60px;top:-60px;width:220px;height:220px;border-radius:50%;background:rgba(255,255,255,.08)}
  .hero:before{content:"""";position:absolute;right:70px;bottom:-90px;width:180px;height:180px;border-radius:50%;background:rgba(255,255,255,.06)}
  .hero-top{display:flex;justify-content:space-between;align-items:flex-start;position:relative;z-index:1}
  .eyebrow{font-size:7.5pt;letter-spacing:.14em;text-transform:uppercase;opacity:.85;font-weight:600}
  .hero h1{font-size:22pt;line-height:1.1;margin:6px 0 2px;font-weight:700;letter-spacing:-.01em}
  .hero .tagline{font-size:10pt;opacity:.92;margin-bottom:6px}
  .hero .org-sub{font-size:8pt;opacity:.8;margin-top:1px}
  .period{background:rgba(255,255,255,.15);border:1px solid rgba(255,255,255,.3);border-radius:10px;padding:10px 14px;text-align:right;min-width:170px}
  .period small{display:block;font-size:7pt;letter-spacing:.12em;text-transform:uppercase;opacity:.85}
  .period b{display:block;font-size:11pt;margin-top:2px}
  .period span{font-size:7.5pt;opacity:.85}
  .hero-meta{display:flex;gap:22px;margin-top:12px;padding-top:10px;border-top:1px solid rgba(255,255,255,.25);font-size:7.5pt;position:relative;z-index:1}
  .hero-meta div span{display:block;opacity:.75;text-transform:uppercase;letter-spacing:.1em;font-size:6.5pt}
  .hero-meta div b{font-weight:600}

  .kpis{display:grid;grid-template-columns:repeat(5,1fr);gap:10px;margin:12px 0}
  .kpi{border:1px solid var(--line);border-radius:10px;padding:10px 12px}
  .kpi > span{font-size:7pt;text-transform:uppercase;letter-spacing:.1em;color:var(--mute);font-weight:600}
  .kpi b{display:block;font-size:16pt;font-weight:700;margin-top:2px;letter-spacing:-.01em}
  .kpi small{display:block;font-size:7pt;color:var(--mute)}
  .kpi.hl{background:var(--brandsoft);border-color:var(--brandline)} .kpi.hl b{color:var(--brand)}
  .kpi.warn b{color:var(--risk)}

  .card{border:1px solid var(--line);border-radius:12px;padding:12px 16px;margin-bottom:12px;break-inside:avoid}
  .card h3{font-size:10pt;font-weight:700;margin-bottom:8px;display:flex;justify-content:space-between;align-items:baseline}
  .card h3 small{font-weight:500;color:var(--mute);font-size:7.5pt}

  .overall{display:flex;align-items:center;gap:16px}
  .overall .big{flex:1}
  .ob-track{position:relative;height:16px;background:var(--graysoft);border-radius:8px;overflow:hidden;display:flex}
  .ob-track span{display:block;height:100%}
  .ob-legend{display:flex;gap:16px;margin-top:6px;font-size:7.5pt;color:var(--ink2)}
  .ob-legend i{display:inline-block;width:9px;height:9px;border-radius:2px;margin-right:5px;vertical-align:-1px}

  .port th,.emp th,.team th{font-size:6.5pt;text-transform:uppercase;letter-spacing:.07em;color:var(--mute);text-align:left;font-weight:600;padding:5px 6px;border-bottom:1px solid var(--line)}
  .port th.r,.emp th.r,.team th.r{text-align:right} .port th.c,.team th.c{text-align:center}
  .port td,.emp td{padding:6px 6px;border-bottom:1px solid var(--line);vertical-align:middle;font-size:8pt}
  .port tbody tr:last-child td,.emp tbody tr:last-child td{border-bottom:0}
  .port tfoot td,.emp tfoot td{border-top:2px solid var(--ink);font-weight:700;padding-top:7px;font-size:8pt}
  .port td small{display:block;color:var(--mute);font-size:7pt}
  .bcell{width:20%}
  .burn-track{position:relative;height:8px;background:var(--graysoft);border-radius:4px}
  .burn-fill{position:absolute;left:0;top:0;bottom:0;border-radius:4px}
  .burn-fill.ok{background:var(--ok)} .burn-fill.risk{background:var(--risk)} .burn-fill.over{background:var(--bad)} .burn-fill.slow{background:var(--slow)}
  .burn-time{position:absolute;top:-3px;bottom:-3px;width:2px;background:var(--ink);border-radius:1px}
  .bmeta{display:flex;justify-content:space-between;font-size:6.5pt;color:var(--mute);margin-top:2px}

  .pill{display:inline-flex;align-items:center;gap:5px;font-size:7pt;font-weight:600;padding:2px 8px;border-radius:20px;white-space:nowrap}
  .pill i{width:6px;height:6px;border-radius:50%;background:currentColor}
  .pill.ok{color:var(--ok);background:var(--oksoft)} .pill.risk{color:var(--risk);background:var(--risksoft)}
  .pill.over{color:var(--bad);background:var(--badsoft)} .pill.slow{color:var(--slow);background:var(--slowsoft)}
  .pill.none{color:var(--mute);background:var(--graysoft)}
  .burn-fill.none{background:var(--mute)}

  .who{display:flex;align-items:center;gap:8px} .who small{display:block;color:var(--mute);font-size:7pt}
  .av{flex:none;width:38px;height:38px;border-radius:10px;background:linear-gradient(135deg,var(--brand),var(--brand2));color:#fff;font-weight:700;display:flex;align-items:center;justify-content:center;font-size:11pt}
  .av.sm{width:24px;height:24px;border-radius:7px;font-size:7.5pt}
  .sbar{width:22%}
  .stackbar{display:flex;height:8px;border-radius:4px;overflow:hidden;background:var(--graysoft)}
  .stackbar span{display:block;height:100%}
  .plegend{display:flex;flex-wrap:wrap;gap:12px;margin-top:8px;font-size:7pt;color:var(--ink2)}
  .plegend i{display:inline-block;width:9px;height:9px;border-radius:2px;margin-right:4px;vertical-align:-1px}

  .basis{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}
  .basis div{background:var(--soft);border-radius:8px;padding:6px 9px;font-size:7pt;color:var(--ink2);line-height:1.35}
  .basis b{display:block;font-size:7.8pt;color:var(--ink);margin-bottom:1px}

  /* project pages */
  .proj{break-before:page}
  .proj-head{display:flex;align-items:center;gap:12px;padding:12px 14px;background:var(--soft);border:1px solid var(--line);border-radius:12px;margin-bottom:10px}
  .ph-l{flex:1}
  .ph-idx{font-size:6.5pt;text-transform:uppercase;letter-spacing:.14em;color:var(--brand);font-weight:700}
  .proj-head h2{font-size:14pt;font-weight:700;letter-spacing:-.01em;line-height:1.25}
  .tag{font-size:7pt;font-weight:600;color:var(--brand);background:var(--brandsoft);border:1px solid var(--brandline);border-radius:4px;padding:1px 6px;vertical-align:3px}
  .ph-sub{font-size:7.5pt;color:var(--mute)}
  .ph-r{text-align:right}
  .ph-bi{font-size:7pt;color:var(--mute);margin-top:4px} .ph-bi b{color:var(--ink);font-size:9pt}

  .stats{display:grid;grid-template-columns:repeat(5,1fr);gap:8px;margin-bottom:10px}
  .stats div{border:1px solid var(--line);border-radius:9px;padding:8px 10px}
  .stats div > span{font-size:6.5pt;text-transform:uppercase;letter-spacing:.08em;color:var(--mute);font-weight:600}
  .stats b{display:block;font-size:13pt;font-weight:700}
  .stats small{font-size:6.8pt;color:var(--mute)}
  .stats .hl{background:var(--brandsoft);border-color:var(--brandline)} .stats .hl b{color:var(--brand)}
  .stats .bad{background:var(--badsoft);border-color:#fecaca} .stats .bad b{color:var(--bad)} .stats .bad small{color:var(--bad)}

  .two{display:flex;gap:10px;margin-bottom:10px;break-inside:avoid}
  .panel{border:1px solid var(--line);border-radius:10px;padding:10px 12px;margin-bottom:10px;break-inside:avoid}
  .two .panel{margin-bottom:0}
  .panel h4{font-size:8.5pt;font-weight:700;margin-bottom:6px;display:flex;justify-content:space-between;align-items:baseline;gap:8px}
  .panel h4 small{font-weight:500;color:var(--mute);font-size:7pt}
  .grow{flex:1} .side{width:36%}

  .chart{width:100%;height:auto;display:block}
  .chart .g{stroke:#eef2f7;stroke-width:1}
  .chart .ax{font-size:8px;fill:#94a3b8;font-family:inherit}
  .chart .lbl{font-size:8px;fill:#475569;font-weight:600;font-family:inherit}
  .chart .budget{stroke:#0f172a;stroke-width:1;stroke-dasharray:2 0}
  .chart .ideal{stroke:#94a3b8;stroke-width:1.2;stroke-dasharray:3 3}
  .chart .area{fill:rgba(13,148,136,.12)}
  .chart .actual{fill:none;stroke:#0d9488;stroke-width:2.2;stroke-linejoin:round}
  .chart .fc{stroke:#0d9488;stroke-width:1.6;stroke-dasharray:5 3} .chart .fc.bad{stroke:#dc2626}
  .chart .dot{fill:#0d9488;stroke:#fff;stroke-width:1.5}
  .chart .fcdot{fill:#fff;stroke:#0d9488;stroke-width:1.5} .chart .fcdot.bad{stroke:#dc2626}
  .chart .period{fill:rgba(3,105,161,.07)}
  .chart-legend{display:flex;flex-wrap:wrap;gap:12px;font-size:6.8pt;color:var(--mute);margin-top:2px}
  .chart-legend i{display:inline-block;width:14px;height:0;vertical-align:2px;margin-right:4px;border-top:2px solid}
  .lg-actual{border-color:#0d9488!important} .lg-ideal{border-top:2px dashed #94a3b8!important} .lg-fc{border-top:2px dashed #0d9488!important}
  .lg-period{height:8px!important;border:0!important;background:rgba(3,105,161,.15);vertical-align:-1px!important}

  .alloc-bar{display:flex;height:10px;border-radius:5px;overflow:hidden;margin:2px 0 8px}
  .alloc-bar span{display:block;height:100%}
  .alloc td{padding:4px 0;font-size:7.8pt;border-bottom:1px solid #f1f5f9;vertical-align:top}
  .alloc td i{display:inline-block;width:8px;height:8px;border-radius:2px;margin-right:6px;vertical-align:0}
  .alloc td small{display:block;color:var(--mute);font-size:6.8pt;margin-left:14px}
  .alloc tfoot td{border-bottom:0;border-top:1px solid var(--line);font-weight:700;padding-top:5px}

  .team td{padding:5px 6px;border-bottom:1px solid #f1f5f9;font-size:7.8pt;vertical-align:middle}
  .team tfoot td{background:var(--soft);font-weight:700;border-bottom:0;padding-top:6px;padding-bottom:6px}
  .team th{padding:5px 6px;font-size:6.2pt}
  .uve{position:relative;height:6px;background:var(--graysoft);border-radius:3px;overflow:visible}
  .uve span{display:block;height:100%;border-radius:3px}
  .uve span.pos{background:var(--ok)} .uve span.neg{background:var(--bad)}
  .uve-l{font-size:6.5pt;color:var(--mute);text-align:center;margin-top:1px}
  .billnote{margin-top:8px;font-size:7.5pt;color:var(--ink2);background:var(--brandsoft);border:1px solid var(--brandline);border-radius:8px;padding:6px 10px}

  .end{margin-top:14px;text-align:center;font-size:7.5pt;color:var(--mute);border-top:1px dashed var(--line);padding-top:10px}
";
}
