using System.ComponentModel.DataAnnotations;
using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.ScheduledReports;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.ScheduledReports;

/// <summary>Shared shape of the create and update payloads.</summary>
public interface IScheduledReportInput
{
    string Name { get; }
    string ReportType { get; }
    Guid? CampaignId { get; }
    string Format { get; }
    string RecipientsCsv { get; }
    int IntervalDays { get; }
    DateTime NextRunAt { get; }
    bool IsActive { get; }
}

public sealed record GetScheduledReportsQuery() : IRequest<Result<IReadOnlyList<ScheduledReportDto>>>;

public sealed record CreateScheduledReportCommand(
    string Name,
    string ReportType,
    Guid? CampaignId,
    string Format,
    string RecipientsCsv,
    int IntervalDays,
    DateTime NextRunAt,
    bool IsActive = true) : IRequest<Result<ScheduledReportDto>>, IScheduledReportInput;

public sealed record UpdateScheduledReportCommand(
    Guid Id,
    string Name,
    string ReportType,
    Guid? CampaignId,
    string Format,
    string RecipientsCsv,
    int IntervalDays,
    DateTime NextRunAt,
    bool IsActive) : IRequest<Result<ScheduledReportDto>>, IScheduledReportInput;

public sealed record DeleteScheduledReportCommand(Guid Id) : IRequest<Result<bool>>;

internal static class ScheduledReportRules
{
    internal static readonly string[] ReportTypes = ["assets", "audit", "campaign"];
    internal static readonly string[] Formats = ["xlsx", "csv"];

    internal static bool IsKnownReportType(string? value) =>
        value is not null && ReportTypes.Contains(value.Trim().ToLowerInvariant());

    internal static bool IsKnownFormat(string? value) =>
        value is not null && Formats.Contains(value.Trim().ToLowerInvariant());

    internal static bool RequiresCampaign(string? reportType) =>
        string.Equals(reportType?.Trim(), "campaign", StringComparison.OrdinalIgnoreCase);

    internal static bool HasValidRecipients(string? recipients)
    {
        if (string.IsNullOrWhiteSpace(recipients)) return false;
        var addresses = recipients.Split(',', StringSplitOptions.TrimEntries |
                                                StringSplitOptions.RemoveEmptyEntries);
        if (addresses.Length is 0 or > 50) return false;
        var attribute = new EmailAddressAttribute();
        return addresses.All(address => attribute.IsValid(address));
    }

    /// <summary>One rule set shared by create and update validators.</summary>
    internal static void Apply<T>(AbstractValidator<T> validator) where T : IScheduledReportInput
    {
        validator.RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        validator.RuleFor(x => x.ReportType)
            .Must(IsKnownReportType)
            .WithMessage("reportType must be assets, audit or campaign.");
        validator.RuleFor(x => x.Format)
            .Must(IsKnownFormat)
            .WithMessage("format must be xlsx or csv.");
        validator.RuleFor(x => x.RecipientsCsv)
            .Must(HasValidRecipients)
            .WithMessage("recipientsCsv must contain one or more comma-separated email addresses.");
        validator.RuleFor(x => x.IntervalDays).InclusiveBetween(1, 365);
        validator.RuleFor(x => x.CampaignId)
            .Must((input, campaignId) => !RequiresCampaign(input.ReportType) || campaignId.HasValue)
            .WithMessage("campaignId is required when reportType is campaign.");
        validator.RuleFor(x => x.CampaignId)
            .Must(campaignId => !campaignId.HasValue || campaignId.Value != Guid.Empty)
            .WithMessage("campaignId must be a non-empty GUID.");
    }
}

public sealed class CreateScheduledReportCommandValidator : AbstractValidator<CreateScheduledReportCommand>
{
    public CreateScheduledReportCommandValidator() => ScheduledReportRules.Apply(this);
}

public sealed class UpdateScheduledReportCommandValidator : AbstractValidator<UpdateScheduledReportCommand>
{
    public UpdateScheduledReportCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        ScheduledReportRules.Apply(this);
    }
}

public sealed class DeleteScheduledReportCommandValidator : AbstractValidator<DeleteScheduledReportCommand>
{
    public DeleteScheduledReportCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetScheduledReportsQueryHandler
    : IRequestHandler<GetScheduledReportsQuery, Result<IReadOnlyList<ScheduledReportDto>>>
{
    private readonly IScheduledReportRepository _reports;

    public GetScheduledReportsQueryHandler(IScheduledReportRepository reports) => _reports = reports;

    public async Task<Result<IReadOnlyList<ScheduledReportDto>>> Handle(
        GetScheduledReportsQuery request, CancellationToken cancellationToken)
    {
        var reports = await _reports.GetAllAsync(cancellationToken);
        return Result.Success<IReadOnlyList<ScheduledReportDto>>(reports
            .OrderBy(x => x.NextRunAt).ThenBy(x => x.Id)
            .Select(ScheduledReportDto.FromEntity)
            .ToList());
    }
}

public sealed class CreateScheduledReportCommandHandler
    : IRequestHandler<CreateScheduledReportCommand, Result<ScheduledReportDto>>
{
    private readonly IScheduledReportRepository _reports;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public CreateScheduledReportCommandHandler(
        IScheduledReportRepository reports, ICurrentUserService currentUser, IUnitOfWork unitOfWork)
    {
        _reports = reports;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ScheduledReportDto>> Handle(
        CreateScheduledReportCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<ScheduledReportDto>(
                AppErrors.Unauthorized("Authentication is required."));
        }

        var reportType = request.ReportType.Trim().ToLowerInvariant();
        var report = new ScheduledReport
        {
            TenantId = _currentUser.TenantId ?? Guid.Empty,
            Name = request.Name.Trim(),
            ReportType = reportType,
            CampaignId = reportType == "campaign" ? request.CampaignId : null,
            Format = request.Format.Trim().ToLowerInvariant(),
            RecipientsCsv = NormalizeRecipients(request.RecipientsCsv),
            IntervalDays = request.IntervalDays,
            NextRunAt = request.NextRunAt.AsUtc(),
            IsActive = request.IsActive,
            CreatedByUserId = _currentUser.UserId.Value
        };

        await _reports.AddAsync(report, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(ScheduledReportDto.FromEntity(report));
    }

    internal static string NormalizeRecipients(string recipients) =>
        string.Join(",", recipients.Split(',', StringSplitOptions.TrimEntries |
                                              StringSplitOptions.RemoveEmptyEntries));
}

public sealed class UpdateScheduledReportCommandHandler
    : IRequestHandler<UpdateScheduledReportCommand, Result<ScheduledReportDto>>
{
    private readonly IScheduledReportRepository _reports;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateScheduledReportCommandHandler(
        IScheduledReportRepository reports, IUnitOfWork unitOfWork)
    {
        _reports = reports;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ScheduledReportDto>> Handle(
        UpdateScheduledReportCommand request, CancellationToken cancellationToken)
    {
        var report = await _reports.GetByIdAsync(request.Id, cancellationToken);
        if (report is null)
        {
            return Result.Failure<ScheduledReportDto>(
                AppErrors.NotFound("Scheduled report", request.Id));
        }

        var reportType = request.ReportType.Trim().ToLowerInvariant();
        report.Name = request.Name.Trim();
        report.ReportType = reportType;
        report.CampaignId = reportType == "campaign" ? request.CampaignId : null;
        report.Format = request.Format.Trim().ToLowerInvariant();
        report.RecipientsCsv = CreateScheduledReportCommandHandler.NormalizeRecipients(
            request.RecipientsCsv);
        report.IntervalDays = request.IntervalDays;
        report.NextRunAt = request.NextRunAt.AsUtc();
        report.IsActive = request.IsActive;

        _reports.Update(report);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(ScheduledReportDto.FromEntity(report));
    }
}

public sealed class DeleteScheduledReportCommandHandler
    : IRequestHandler<DeleteScheduledReportCommand, Result<bool>>
{
    private readonly IScheduledReportRepository _reports;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteScheduledReportCommandHandler(
        IScheduledReportRepository reports, IUnitOfWork unitOfWork)
    {
        _reports = reports;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteScheduledReportCommand request, CancellationToken cancellationToken)
    {
        var report = await _reports.GetByIdAsync(request.Id, cancellationToken);
        if (report is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Scheduled report", request.Id));
        }

        _reports.Remove(report);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
