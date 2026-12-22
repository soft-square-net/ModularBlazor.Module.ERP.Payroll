using ModularBlazor.Module.ERP.Payroll.Core.AttendanceAggregate;
using soft.square.net.WebApi.Contracts.Messaging;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Attendance;

/// <summary>What this module reads of <c>erp-hr.attendance-closed.v1</c>.</summary>
public sealed record AttendanceClosed(
    string CompanyCode, string EmployeeNumber, int Year, int Month, decimal DaysWorked, decimal AbsenceDays, int LateMinutes, decimal OvertimeHours, decimal UnpaidLeaveDays, int Revision);

/// <summary>Keeps the attendance copy. The platform saves with the inbox row, so the handler never saves; an older revision than the copy's is ignored.</summary>
public sealed class AttendanceClosedHandler(IRepository<AttendanceCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var a = envelope.DataAs<AttendanceClosed>();
        var company = a.CompanyCode.Trim().ToUpperInvariant();
        var employee = a.EmployeeNumber.Trim().ToUpperInvariant();
        if (await copies.FirstOrDefaultAsync(new AttendanceCopyOfEmployeeSpec(company, employee, a.Year, a.Month), ct) is { } copy)
            copy.Apply(a.DaysWorked, a.AbsenceDays, a.LateMinutes, a.OvertimeHours, a.UnpaidLeaveDays, a.Revision);
        else
            await copies.AddAsync(AttendanceCopy.Create(company, employee, a.Year, a.Month, a.DaysWorked, a.AbsenceDays, a.LateMinutes, a.OvertimeHours, a.UnpaidLeaveDays, a.Revision), ct);
    }
}
