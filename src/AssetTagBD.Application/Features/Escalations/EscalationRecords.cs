using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Escalations;
using MediatR;

namespace AssetTagBD.Application.Features.Escalations;

public sealed record GetEscalationsQuery() : IRequest<Result<IReadOnlyList<EscalationRecordDto>>>;

public sealed class GetEscalationsQueryHandler
    : IRequestHandler<GetEscalationsQuery, Result<IReadOnlyList<EscalationRecordDto>>>
{
    private readonly IEscalationRecordRepository _records;

    public GetEscalationsQueryHandler(IEscalationRecordRepository records) => _records = records;

    public async Task<Result<IReadOnlyList<EscalationRecordDto>>> Handle(
        GetEscalationsQuery request, CancellationToken cancellationToken)
    {
        var items = (await _records.GetAllAsync(cancellationToken))
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(EscalationRecordDto.FromEntity).ToList();
        return Result.Success<IReadOnlyList<EscalationRecordDto>>(items);
    }
}
