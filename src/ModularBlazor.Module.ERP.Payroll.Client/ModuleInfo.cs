using soft.square.net.ModularBlazor.Abstractions;

// The Payroll API client as a hidden client module (catalog id "ModularBlazor.Module.ERP.Payroll.Client"): no pages, no menu
// entry; it is loaded when a module that lists it in Dependencies is, and those modules resolve its types from it.
[assembly: ClientModule(Name = "Payroll API client", Hidden = true)]
