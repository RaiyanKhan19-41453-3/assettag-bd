namespace AssetTagBD.Application.DTOs.Dashboard;

/// <summary>One calendar month of dashboard activity, oldest month first.</summary>
public sealed record DashboardTrendDto(
    string Month,
    int AssetsCreated,
    int Assignments,
    int MaintenanceTickets);
