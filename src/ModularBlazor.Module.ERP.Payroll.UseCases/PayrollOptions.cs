namespace ModularBlazor.Module.ERP.Payroll.UseCases;

/// <summary>Module settings (section <c>Payroll</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class PayrollOptions
{
    /// <summary>The gateway's address, to ask MasterData about a company and Organization about a department.</summary>
    public string ApiBaseUrl { get; set; } = "";

    /// <summary>The most rows a list returns.</summary>
    public int MaxPageSize { get; set; } = 100;
}
