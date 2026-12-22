using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-payroll.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "Payroll", Layout = "default", RoutePrefixes = new[] { "erp-payroll" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.Payroll.Client" }, Styles = new[] { "erp-payroll.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("payroll", "Payroll", Icon = "wallet", Order = 57)]
[assembly: MenuLink("erp-payroll-pay", "Employee pay", "erp-payroll", Parent = "payroll", Order = 0)]
[assembly: MenuLink("erp-payroll-setup", "Salary setup", "erp-payroll/setup", Parent = "payroll", Order = 1)]
[assembly: MenuLink("erp-payroll-runs", "Payroll runs", "erp-payroll/runs", Parent = "payroll", Order = 3)]
[assembly: MenuLink("erp-payroll-rules", "Insurance and tax", "erp-payroll/rules", Parent = "payroll", Order = 2)]
