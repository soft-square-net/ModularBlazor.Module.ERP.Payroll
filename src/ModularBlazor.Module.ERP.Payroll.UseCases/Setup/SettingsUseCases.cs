using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Setup;

/// <param name="Version">Empty while the company has not saved its own: the figures are then the defaults.</param>
public sealed record PayrollSettingsDto(
    string CompanyCode, int DaysInMonth, decimal HoursPerDay, decimal OvertimeMultiplier, bool DeductAbsence, bool RequireAttendance, bool RequireSecondApprover, int? Version)
{
    public static PayrollSettingsDto Of(string company, SettingsValues v, int? version) =>
        new(company, v.DaysInMonth, v.HoursPerDay, v.OvertimeMultiplier, v.DeductAbsence, v.RequireAttendance, v.RequireSecondApprover, version);
}

public sealed record PayrollSettingsInput(int DaysInMonth, decimal HoursPerDay, decimal OvertimeMultiplier, bool DeductAbsence, bool RequireAttendance, bool RequireSecondApprover)
{
    internal SettingsValues ToValues() => new(DaysInMonth, HoursPerDay, OvertimeMultiplier, DeductAbsence, RequireAttendance, RequireSecondApprover);
}

public sealed record GetPayrollSettingsQuery(string Company) : IQuery<Result<PayrollSettingsDto>>;

public sealed class GetPayrollSettingsHandler(IReadRepository<PayrollSettings> settings, CompanyDirectory companies) : IQueryHandler<GetPayrollSettingsQuery, Result<PayrollSettingsDto>>
{
    public async ValueTask<Result<PayrollSettingsDto>> Handle(GetPayrollSettingsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PayrollSettingsDto>();
        var row = await settings.FirstOrDefaultAsync(new PayrollSettingsOfCompanySpec(company.Value.Code), ct);
        return row is null ? PayrollSettingsDto.Of(company.Value.Code, SettingsValues.Defaults, null) : PayrollSettingsDto.Of(row.CompanyCode, row.Values, row.Version);
    }
}

/// <param name="Version">Null to save the first row; the row's version to change it.</param>
public sealed record SavePayrollSettingsCommand(string Company, int? Version, PayrollSettingsInput Input) : ICommand<Result<PayrollSettingsDto>>;

public sealed class SavePayrollSettingsHandler(IRepository<PayrollSettings> settings, CompanyDirectory companies) : ICommandHandler<SavePayrollSettingsCommand, Result<PayrollSettingsDto>>
{
    public async ValueTask<Result<PayrollSettingsDto>> Handle(SavePayrollSettingsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PayrollSettingsDto>();
        var values = command.Input.ToValues();
        var candidate = PayrollSettings.Create(company.Value.Code, values); // only checks the numbers
        var row = await settings.FirstOrDefaultAsync(new PayrollSettingsOfCompanySpec(company.Value.Code), ct);
        if (row is null)
        {
            if (command.Version is not null) return Result<PayrollSettingsDto>.Conflict(Stale.NotSaved("The settings"));
            row = await settings.AddAsync(candidate, ct);
        }
        else
        {
            if (row.Version != command.Version) return Result<PayrollSettingsDto>.Conflict(Stale.Message("The settings"));
            row.Update(values);
            await settings.UpdateAsync(row, ct);
        }
        return PayrollSettingsDto.Of(row.CompanyCode, row.Values, row.Version);
    }
}
