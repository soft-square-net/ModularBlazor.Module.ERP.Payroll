namespace ModularBlazor.Module.ERP.Payroll.UseCases;

/// <summary>Separate from the <c>erp-hr.*</c> permissions: people who manage leave and attendance cannot see pay unless they are also given these.</summary>
public static class PayrollPermissions
{
    public const string SetupRead = "erp-payroll.setup.read";
    public const string SetupWrite = "erp-payroll.setup.write";
    public const string PayRead = "erp-payroll.pay.read";
    public const string PayWrite = "erp-payroll.pay.write";
    public const string RunRead = "erp-payroll.run.read";
    public const string RunCalculate = "erp-payroll.run.calculate";
    public const string RunApprove = "erp-payroll.run.approve";
    public const string RunPost = "erp-payroll.run.post";
    public const string RulesRead = "erp-payroll.rules.read";
    public const string RulesWrite = "erp-payroll.rules.write";
    public const string Replay = "erp-payroll.replay";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(SetupRead, "View salary components and salary structures (no one's pay)"),
        new(SetupWrite, "Create and change salary components and salary structures") { BlockedWhileActing = true },
        new(PayRead, "View employees' pay: their structures, amounts and monthly breakdown"),
        new(PayWrite, "Set and change employees' pay") { BlockedWhileActing = true },
        new(RunRead, "View payroll runs and payslips"),
        new(RunCalculate, "Open, calculate and discard payroll runs") { BlockedWhileActing = true },
        new(RunApprove, "Approve a payroll run (locks it)") { BlockedWhileActing = true },
        new(RunPost, "Send an approved payroll run to Finance to be booked") { BlockedWhileActing = true },
        new(RulesRead, "View the social insurance and income tax tables"),
        new(RulesWrite, "Change the social insurance and income tax tables") { BlockedWhileActing = true },
        new(Replay, "Send the booked runs' totals again to the modules that listen to them (for a module added later)") { BlockedWhileActing = true }
    ];
}
