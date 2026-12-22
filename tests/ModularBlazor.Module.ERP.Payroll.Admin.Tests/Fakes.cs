using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.Payroll.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class PayrollTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected PayrollTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The last request body sent (the secrets are checked here, never on screen).</summary>
    public string? LastBody { get; private set; }

    /// <summary>The body sent to a path (the page may call again afterwards, which clears <see cref="LastBody"/>).</summary>
    public Dictionary<string, string> BodyOf { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل" } ]
            """,
        ["/api/erp-payroll/setup/HQ/components"] = """
            [ { "companyCode": "HQ", "code": "BASIC", "nameEn": "Basic salary", "nameAr": "الأجر الأساسي", "kind": "earning", "calculation": "fixed", "percent": 0, "isTaxable": true, "isInsurable": true, "isActive": true, "version": 2 },
              { "companyCode": "HQ", "code": "HOUSING", "nameEn": "Housing", "nameAr": "بدل سكن", "kind": "earning", "calculation": "percent", "baseComponent": "BASIC", "percent": 20, "isTaxable": true, "isInsurable": false, "isActive": true, "version": 0 },
              { "companyCode": "HQ", "code": "TRANSPORT", "nameEn": "Transport", "nameAr": "انتقالات", "kind": "earning", "calculation": "formula", "percent": 0, "formula": "MIN(BASIC * 0.05, 300)", "isTaxable": true, "isInsurable": false, "isActive": true, "version": 1 },
              { "companyCode": "HQ", "code": "LOAN", "nameEn": "Loan", "nameAr": "قرض", "kind": "deduction", "calculation": "fixed", "percent": 0, "isTaxable": false, "isInsurable": false, "isActive": false, "version": 3 } ]
            """,
        ["/api/erp-payroll/setup/HQ/components/BASIC"] = """{ "companyCode": "HQ", "code": "BASIC", "nameEn": "Basic pay", "nameAr": "الأجر الأساسي", "kind": "earning", "calculation": "fixed", "percent": 0, "isTaxable": true, "isInsurable": true, "isActive": true, "version": 3 }""",
        ["/api/erp-payroll/setup/HQ/structures"] = """
            [ { "companyCode": "HQ", "code": "STAFF", "nameEn": "Staff", "nameAr": "الموظفون", "lines": [ { "componentCode": "BASIC", "defaultAmount": 4000 }, { "componentCode": "HOUSING" }, { "componentCode": "LOAN" } ], "isActive": true, "version": 1 } ]
            """,
        ["/api/erp-payroll/setup/HQ/structures/STAFF"] = """{ "companyCode": "HQ", "code": "STAFF", "nameEn": "Staff", "nameAr": "الموظفون", "lines": [], "isActive": true, "version": 2 }""",
        ["/api/erp-payroll/pay/HQ/employees"] = """
            [ { "companyCode": "HQ", "number": "E-001", "nameEn": "Mona Adel", "nameAr": "منى عادل", "status": "active", "hireDate": "2020-01-01" },
              { "companyCode": "HQ", "number": "E-002", "nameEn": "Omar Said", "nameAr": "عمر سعيد", "status": "on-leave", "hireDate": "2021-01-01" } ]
            """,
        ["/api/erp-payroll/pay/HQ/E-001"] = """
            [ { "companyCode": "HQ", "employeeNumber": "E-001", "effectiveFrom": "2099-01-01", "structureCode": "STAFF", "amounts": [ { "componentCode": "BASIC", "amount": 9000 } ], "version": 0 },
              { "companyCode": "HQ", "employeeNumber": "E-001", "effectiveFrom": "2020-01-01", "structureCode": "STAFF", "amounts": [ { "componentCode": "BASIC", "amount": 5000 }, { "componentCode": "LOAN", "amount": 400 } ], "version": 2 } ]
            """,
        ["/api/erp-payroll/pay/HQ/E-001/breakdown"] = """
            { "companyCode": "HQ", "employeeNumber": "E-001", "currency": "EGP", "effectiveFrom": "2020-01-01", "structureCode": "STAFF",
              "lines": [ { "code": "BASIC", "nameEn": "Basic salary", "nameAr": "الأجر الأساسي", "kind": "earning", "amount": 5000, "isTaxable": true, "isInsurable": true },
                         { "code": "HOUSING", "nameEn": "Housing", "nameAr": "بدل سكن", "kind": "earning", "amount": 1000, "isTaxable": true, "isInsurable": false },
                         { "code": "LOAN", "nameEn": "Loan", "nameAr": "قرض", "kind": "deduction", "amount": 400, "isTaxable": false, "isInsurable": false } ],
              "gross": 6000, "taxable": 6000, "insurable": 5000, "deductions": 400, "net": 5600,
              "isInsured": true, "insuranceWage": 5000, "employeeInsurance": 550, "employerInsurance": 937.5, "incomeTax": 55, "netPay": 4995,
              "insuranceRuleFrom": "2020-01-01", "taxRuleFrom": "2020-01-01" }
            """,
        ["/api/erp-payroll/runs/HQ"] = """
            [ { "companyCode": "HQ", "year": 2027, "month": 6, "status": "calculated", "currency": "EGP", "daysInMonth": 30, "hoursPerDay": 8, "overtimeMultiplier": 1.35, "deductAbsence": true, "requireAttendance": true, "requireSecondApprover": true, "calculatedAt": "2027-07-03T10:00:00+00:00", "calculatedBy": "ann", "payslipCount": 2, "hasWarnings": true, "gross": 10200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 9071.5, "version": 1, "payslips": [ ] } ]
            """,
        ["/api/erp-payroll/runs/HQ/2027/6"] = """{ "companyCode": "HQ", "year": 2027, "month": 6, "status": "calculated", "currency": "EGP", "daysInMonth": 30, "hoursPerDay": 8, "overtimeMultiplier": 1.35, "deductAbsence": true, "requireAttendance": true, "requireSecondApprover": true, "calculatedAt": "2027-07-03T10:00:00+00:00", "calculatedBy": "ann", "payslipCount": 2, "hasWarnings": true, "gross": 10200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 9071.5, "version": 1, "payslips": [ { "employeeNumber": "E-001", "employeeNameEn": "Mona Adel", "employeeNameAr": "منى عادل", "structureCode": "STAFF", "gross": 7200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 6071.5, "unpaidDays": 0, "overtimeHours": 0 }, { "employeeNumber": "E-004", "employeeNameEn": "Ali Hany", "employeeNameAr": "علي هاني", "structureCode": "", "gross": 0, "deductions": 0, "employeeInsurance": 0, "employerInsurance": 0, "incomeTax": 0, "netPay": 0, "unpaidDays": 0, "overtimeHours": 0, "warning": "No pay is set on 2027-06-30." } ] }""",
        ["/api/erp-payroll/runs/HQ/2027/7"] = """{ "companyCode": "HQ", "year": 2027, "month": 7, "status": "draft", "currency": "EGP", "daysInMonth": 30, "hoursPerDay": 8, "overtimeMultiplier": 1.35, "deductAbsence": true, "requireAttendance": true, "requireSecondApprover": true, "payslipCount": 0, "hasWarnings": false, "gross": 10200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 9071.5, "version": 0, "payslips": [ ] }""",
        ["/api/erp-payroll/runs/HQ/2027/6/calculate"] = """{ "companyCode": "HQ", "year": 2027, "month": 6, "status": "calculated", "currency": "EGP", "daysInMonth": 30, "hoursPerDay": 8, "overtimeMultiplier": 1.35, "deductAbsence": true, "requireAttendance": true, "requireSecondApprover": true, "calculatedAt": "2027-07-03T10:00:00+00:00", "calculatedBy": "ann", "payslipCount": 2, "hasWarnings": true, "gross": 10200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 9071.5, "version": 1, "payslips": [ { "employeeNumber": "E-001", "employeeNameEn": "Mona Adel", "employeeNameAr": "منى عادل", "structureCode": "STAFF", "gross": 7200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 6071.5, "unpaidDays": 0, "overtimeHours": 0 }, { "employeeNumber": "E-004", "employeeNameEn": "Ali Hany", "employeeNameAr": "علي هاني", "structureCode": "", "gross": 0, "deductions": 0, "employeeInsurance": 0, "employerInsurance": 0, "incomeTax": 0, "netPay": 0, "unpaidDays": 0, "overtimeHours": 0, "warning": "No pay is set on 2027-06-30." } ] }""",
        ["/api/erp-payroll/runs/HQ/2027/6/approve"] = """{ "companyCode": "HQ", "year": 2027, "month": 6, "status": "approved", "currency": "EGP", "daysInMonth": 30, "hoursPerDay": 8, "overtimeMultiplier": 1.35, "deductAbsence": true, "requireAttendance": true, "requireSecondApprover": true, "calculatedAt": "2027-07-03T10:00:00+00:00", "calculatedBy": "ann", "approvedAt": "2027-07-04T10:00:00+00:00", "approvedBy": "bob", "payslipCount": 1, "hasWarnings": false, "gross": 10200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 9071.5, "version": 2, "payslips": [ { "employeeNumber": "E-001", "employeeNameEn": "Mona Adel", "employeeNameAr": "منى عادل", "structureCode": "STAFF", "gross": 7200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 6071.5, "unpaidDays": 0, "overtimeHours": 0 } ] }""",
        ["/api/erp-payroll/runs/HQ/2027/6/post"] = """{ "companyCode": "HQ", "year": 2027, "month": 6, "status": "approved", "currency": "EGP", "daysInMonth": 30, "hoursPerDay": 8, "overtimeMultiplier": 1.35, "deductAbsence": true, "requireAttendance": true, "requireSecondApprover": true, "approvedAt": "2027-07-04T10:00:00+00:00", "approvedBy": "bob", "payslipCount": 1, "hasWarnings": false, "gross": 7200, "deductions": 300, "employeeInsurance": 660, "employerInsurance": 1125, "incomeTax": 168.5, "netPay": 6071.5, "version": 3, "payslips": [], "ledgerStatus": "pending" }""",
        ["/api/erp-payroll/runs/HQ/2027/6/export"] = """{ "fileName": "payroll-HQ-2027-06.xlsx", "content": "UEsDBA==" }""",
        ["/api/erp-payroll/runs/HQ/2027/6/payslips/E-001"] = """
            { "companyCode": "HQ", "year": 2027, "month": 6, "currency": "EGP", "employeeNumber": "E-001", "employeeNameEn": "Mona Adel", "employeeNameAr": "منى عادل", "structureCode": "STAFF",
              "payFrom": "2027-01-01", "daysEmployed": 30, "payableDays": 27, "unpaidDays": 3, "overtimeHours": 10, "attendanceRevision": 1,
              "lines": [ { "code": "BASIC", "nameEn": "Basic salary", "nameAr": "الأجر الأساسي", "kind": "earning", "amount": 5400, "isTaxable": true, "isInsurable": true },
                         { "code": "LOAN", "nameEn": "Loan", "nameAr": "قرض", "kind": "deduction", "amount": 300, "isTaxable": false, "isInsurable": false } ],
              "gross": 5400, "taxable": 5400, "insurable": 5400, "deductions": 300, "insuranceWage": 5400, "employeeInsurance": 594, "employerInsurance": 1012.5, "incomeTax": 90, "netPay": 4416, "runStatus": "calculated" }
            """,
        ["/api/erp-payroll/setup/HQ/settings"] = """{ "companyCode": "HQ", "daysInMonth": 30, "hoursPerDay": 8, "overtimeMultiplier": 1.35, "deductAbsence": true, "requireAttendance": true, "requireSecondApprover": true }""",
        ["/api/erp-payroll/rules/HQ/insurance"] = """
            [ { "companyCode": "HQ", "effectiveFrom": "2099-01-01", "minWage": 2500, "maxWage": 16000, "employeeRate": 11, "employerRate": 18.75, "version": 0 },
              { "companyCode": "HQ", "effectiveFrom": "2020-01-01", "minWage": 2300, "maxWage": 14500, "employeeRate": 11, "employerRate": 18.75, "version": 2 } ]
            """,
        ["/api/erp-payroll/rules/HQ/insurance/2020-01-01"] = """{ "companyCode": "HQ", "effectiveFrom": "2020-01-01", "minWage": 2300, "maxWage": 14500, "employeeRate": 11, "employerRate": 18.75, "version": 3 }""",
        ["/api/erp-payroll/rules/HQ/insurance/2027-07-01"] = """{ "companyCode": "HQ", "effectiveFrom": "2027-07-01", "minWage": 1, "maxWage": 2, "employeeRate": 1, "employerRate": 1, "version": 0 }""",
        ["/api/erp-payroll/rules/HQ/insurance/2099-01-01"] = """{}""",
        ["/api/erp-payroll/rules/HQ/tax"] = """
            [ { "companyCode": "HQ", "effectiveFrom": "2020-01-01", "personalExemption": 20000,
                "brackets": [ { "upTo": 40000, "rate": 0 }, { "upTo": 55000, "rate": 10 }, { "rate": 15 } ], "version": 1 } ]
            """,
        ["/api/erp-payroll/rules/HQ/tax/2020-01-01"] = """{ "companyCode": "HQ", "effectiveFrom": "2020-01-01", "personalExemption": 20000, "brackets": [], "version": 2 }""",
        ["/api/erp-payroll/rules/HQ/tax/2027-07-01"] = """{ "companyCode": "HQ", "effectiveFrom": "2027-07-01", "personalExemption": 0, "brackets": [], "version": 0 }""",
        ["/api/erp-payroll/pay/HQ/E-001/2027-07-01"] = """{ "companyCode": "HQ", "employeeNumber": "E-001", "effectiveFrom": "2027-07-01", "structureCode": "STAFF", "amounts": [], "version": 0 }""",
        ["/api/erp-payroll/pay/HQ/E-001/2020-01-01"] = """{ "companyCode": "HQ", "employeeNumber": "E-001", "effectiveFrom": "2020-01-01", "structureCode": "STAFF", "amounts": [], "version": 3 }""",
        ["/api/erp-payroll/pay/HQ/E-001/2099-01-01"] = """{}"""
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        LastBody = request.Content is null ? null : request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        if (LastBody is not null) BodyOf[path] = LastBody;
        // What the real endpoints answer: a delete has no body, a create is 201.
        if (request.Method == HttpMethod.Delete) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        var created = request.Method == HttpMethod.Post && path.EndsWith("/2027/7", StringComparison.Ordinal);
        return Task.FromResult(Answers.TryGetValue(path, out var json)
            ? new HttpResponseMessage(created ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
