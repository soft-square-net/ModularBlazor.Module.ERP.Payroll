using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using soft.square.net.WebApi.Contracts.Messaging;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Employees;

/// <summary>What this module reads of <c>erp-hr.employee-changed.v1</c>.</summary>
public sealed record EmployeeChanged(string CompanyCode, string Number, string NameEn, string NameAr, string Status, DateOnly HireDate, DateOnly? LeftOn, int Version,
    Guid? DepartmentUnitId = null, string? DepartmentPath = null);

/// <summary>What this module reads of <c>erp-hr.contract-changed.v1</c>.</summary>
public sealed record ContractChanged(
    string CompanyCode, string EmployeeNumber, int Sequence, string Type, DateOnly StartDate, DateOnly? EffectiveEnd, string JobTitleEn, string JobTitleAr,
    int WorkingDaysPerWeek, bool IsTerminated, int Version);

/// <summary>Keeps the employee copy. The platform saves with the inbox row, so the handler never saves; an older version than the copy's is ignored.</summary>
public sealed class EmployeeChangedHandler(IRepository<EmployeeCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<EmployeeChanged>();
        var company = e.CompanyCode.Trim().ToUpperInvariant();
        var number = e.Number.Trim().ToUpperInvariant();
        if (await copies.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, number), ct) is { } copy)
            copy.Apply(e.NameEn, e.NameAr, e.Status, e.HireDate, e.LeftOn, e.Version, e.DepartmentUnitId, e.DepartmentPath);
        else
            await copies.AddAsync(EmployeeCopy.Create(company, number, e.NameEn, e.NameAr, e.Status, e.HireDate, e.LeftOn, e.Version, e.DepartmentUnitId, e.DepartmentPath), ct);
    }
}

public sealed class ContractChangedHandler(IRepository<ContractCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var c = envelope.DataAs<ContractChanged>();
        var company = c.CompanyCode.Trim().ToUpperInvariant();
        var employee = c.EmployeeNumber.Trim().ToUpperInvariant();
        if (await copies.FirstOrDefaultAsync(new ContractCopyBySequenceSpec(company, employee, c.Sequence), ct) is { } copy)
            copy.Apply(c.Type, c.StartDate, c.EffectiveEnd, c.JobTitleEn, c.JobTitleAr, c.WorkingDaysPerWeek, c.IsTerminated, c.Version);
        else
            await copies.AddAsync(ContractCopy.Create(company, employee, c.Sequence, c.Type, c.StartDate, c.EffectiveEnd, c.JobTitleEn, c.JobTitleAr,
                c.WorkingDaysPerWeek, c.IsTerminated, c.Version), ct);
    }
}

/// <summary>An employee as payroll knows them: no national id, no department.</summary>
public sealed record PayrollEmployeeDto(string CompanyCode, string Number, string NameEn, string NameAr, string Status, DateOnly HireDate, DateOnly? LeftOn)
{
    public static PayrollEmployeeDto Of(EmployeeCopy e) => new(e.CompanyCode, e.Number, e.NameEn, e.NameAr, e.Status, e.HireDate, e.LeftOn);
}

public sealed record ListPayrollEmployeesQuery(string Company, string? Search) : IQuery<IReadOnlyList<PayrollEmployeeDto>>;

public sealed class ListPayrollEmployeesHandler(IReadRepository<EmployeeCopy> copies) : IQueryHandler<ListPayrollEmployeesQuery, IReadOnlyList<PayrollEmployeeDto>>
{
    public const int Take = 100;

    public async ValueTask<IReadOnlyList<PayrollEmployeeDto>> Handle(ListPayrollEmployeesQuery query, CancellationToken ct) =>
        [.. (await copies.ListAsync(new EmployeeCopiesSpec(query.Company.Trim().ToUpperInvariant(), query.Search, Take), ct)).Select(PayrollEmployeeDto.Of)];
}
