using AssetTagBD.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

internal static class ReportFileHelper
{
    public static bool TryNormalize(string? format, out string normalized)
    {
        normalized = string.IsNullOrWhiteSpace(format) ? "xlsx" : format.Trim().ToLowerInvariant();
        return normalized is "xlsx" or "csv";
    }

    public static FileContentResult Build(
        IReportWriter writer, ReportTable table, string format, string fileName)
    {
        var bytes = format == "csv" ? writer.ToCsv(table) : writer.ToXlsx(table);
        var contentType = format == "csv"
            ? "text/csv"
            : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        return new FileContentResult(bytes, contentType)
        {
            FileDownloadName = $"{fileName}.{format}"
        };
    }
}
