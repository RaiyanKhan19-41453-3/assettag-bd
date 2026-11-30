using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.MasterData;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.MasterData;

public sealed record CreateVendorCommand(
    string Name,
    string? ContactEmail,
    string? Phone,
    string? Address) : IRequest<Result<VendorDto>>;

public sealed record UpdateVendorCommand(
    Guid Id,
    string Name,
    string? ContactEmail,
    string? Phone,
    string? Address) : IRequest<Result<VendorDto>>;

public sealed record DeleteVendorCommand(Guid Id) : IRequest<Result<bool>>;

public sealed record GetVendorsQuery(
    int PageNumber = 1,
    int PageSize = 100) : IRequest<Result<PagedResult<VendorDto>>>;

public sealed record GetVendorByIdQuery(Guid Id) : IRequest<Result<VendorDto>>;

public sealed class CreateVendorCommandValidator : AbstractValidator<CreateVendorCommand>
{
    public CreateVendorCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactEmail).MaximumLength(256).EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.ContactEmail));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public sealed class UpdateVendorCommandValidator : AbstractValidator<UpdateVendorCommand>
{
    public UpdateVendorCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ContactEmail).MaximumLength(256).EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.ContactEmail));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public sealed class DeleteVendorCommandValidator : AbstractValidator<DeleteVendorCommand>
{
    public DeleteVendorCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetVendorsQueryValidator : AbstractValidator<GetVendorsQuery>
{
    public GetVendorsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetVendorByIdQueryValidator : AbstractValidator<GetVendorByIdQuery>
{
    public GetVendorByIdQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class CreateVendorCommandHandler : IRequestHandler<CreateVendorCommand, Result<VendorDto>>
{
    private readonly IVendorRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateVendorCommandHandler(
        IVendorRepository repository, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<VendorDto>> Handle(
        CreateVendorCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<VendorDto>(AppErrors.Unauthorized("An active tenant is required."));
        }

        if (await _repository.NameExistsAsync(request.Name.Trim(), null, cancellationToken))
        {
            return Result.Failure<VendorDto>(AppErrors.Conflict("A vendor with this name already exists."));
        }

        var entity = new Vendor
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            ContactEmail = string.IsNullOrWhiteSpace(request.ContactEmail) ? null : request.ContactEmail.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim()
        };

        await _repository.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(VendorDto.FromEntity(entity));
    }
}

public sealed class UpdateVendorCommandHandler : IRequestHandler<UpdateVendorCommand, Result<VendorDto>>
{
    private readonly IVendorRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateVendorCommandHandler(IVendorRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<VendorDto>> Handle(
        UpdateVendorCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<VendorDto>(AppErrors.NotFound("Vendor", request.Id));
        }

        if (await _repository.NameExistsAsync(request.Name.Trim(), request.Id, cancellationToken))
        {
            return Result.Failure<VendorDto>(AppErrors.Conflict("A vendor with this name already exists."));
        }

        entity.Name = request.Name.Trim();
        entity.ContactEmail = string.IsNullOrWhiteSpace(request.ContactEmail) ? null : request.ContactEmail.Trim();
        entity.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        entity.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

        _repository.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(VendorDto.FromEntity(entity));
    }
}

public sealed class DeleteVendorCommandHandler : IRequestHandler<DeleteVendorCommand, Result<bool>>
{
    private readonly IVendorRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteVendorCommandHandler(IVendorRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteVendorCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Vendor", request.Id));
        }

        _repository.Remove(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

public sealed class GetVendorsQueryHandler
    : IRequestHandler<GetVendorsQuery, Result<PagedResult<VendorDto>>>
{
    private readonly IVendorRepository _repository;

    public GetVendorsQueryHandler(IVendorRepository repository) => _repository = repository;

    public async Task<Result<PagedResult<VendorDto>>> Handle(
        GetVendorsQuery request, CancellationToken cancellationToken)
    {
        var all = (await _repository.GetAllAsync(cancellationToken)).OrderBy(x => x.Name).ToList();
        var items = all.Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(VendorDto.FromEntity)
            .ToList();
        return Result.Success(PagedResult<VendorDto>.Create(
            items, request.PageNumber, request.PageSize, all.Count));
    }
}

public sealed class GetVendorByIdQueryHandler
    : IRequestHandler<GetVendorByIdQuery, Result<VendorDto>>
{
    private readonly IVendorRepository _repository;

    public GetVendorByIdQueryHandler(IVendorRepository repository) => _repository = repository;

    public async Task<Result<VendorDto>> Handle(
        GetVendorByIdQuery request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        return entity is null
            ? Result.Failure<VendorDto>(AppErrors.NotFound("Vendor", request.Id))
            : Result.Success(VendorDto.FromEntity(entity));
    }
}
