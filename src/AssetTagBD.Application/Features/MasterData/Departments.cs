using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.MasterData;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.MasterData;

public sealed record CreateDepartmentCommand(string Name, string? Code, bool IsActive = true)
    : IRequest<Result<DepartmentDto>>;

public sealed record UpdateDepartmentCommand(Guid Id, string Name, string? Code, bool IsActive)
    : IRequest<Result<DepartmentDto>>;

public sealed record DeleteDepartmentCommand(Guid Id) : IRequest<Result<bool>>;

public sealed record GetDepartmentsQuery(
    bool? IsActive = null,
    int PageNumber = 1,
    int PageSize = 100) : IRequest<Result<PagedResult<DepartmentDto>>>;

public sealed record GetDepartmentByIdQuery(Guid Id) : IRequest<Result<DepartmentDto>>;

public sealed class CreateDepartmentCommandValidator : AbstractValidator<CreateDepartmentCommand>
{
    public CreateDepartmentCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(50);
    }
}

public sealed class UpdateDepartmentCommandValidator : AbstractValidator<UpdateDepartmentCommand>
{
    public UpdateDepartmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(50);
    }
}

public sealed class DeleteDepartmentCommandValidator : AbstractValidator<DeleteDepartmentCommand>
{
    public DeleteDepartmentCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetDepartmentsQueryValidator : AbstractValidator<GetDepartmentsQuery>
{
    public GetDepartmentsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetDepartmentByIdQueryValidator : AbstractValidator<GetDepartmentByIdQuery>
{
    public GetDepartmentByIdQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class CreateDepartmentCommandHandler
    : IRequestHandler<CreateDepartmentCommand, Result<DepartmentDto>>
{
    private readonly IDepartmentRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateDepartmentCommandHandler(
        IDepartmentRepository repository, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<DepartmentDto>> Handle(
        CreateDepartmentCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<DepartmentDto>(AppErrors.Unauthorized("An active tenant is required."));
        }

        if (await _repository.NameExistsAsync(request.Name.Trim(), null, cancellationToken))
        {
            return Result.Failure<DepartmentDto>(AppErrors.Conflict("A department with this name already exists."));
        }

        var entity = new Department
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim(),
            IsActive = request.IsActive
        };

        await _repository.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(DepartmentDto.FromEntity(entity));
    }
}

public sealed class UpdateDepartmentCommandHandler
    : IRequestHandler<UpdateDepartmentCommand, Result<DepartmentDto>>
{
    private readonly IDepartmentRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateDepartmentCommandHandler(IDepartmentRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DepartmentDto>> Handle(
        UpdateDepartmentCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<DepartmentDto>(AppErrors.NotFound("Department", request.Id));
        }

        if (await _repository.NameExistsAsync(request.Name.Trim(), request.Id, cancellationToken))
        {
            return Result.Failure<DepartmentDto>(AppErrors.Conflict("A department with this name already exists."));
        }

        entity.Name = request.Name.Trim();
        entity.Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
        entity.IsActive = request.IsActive;

        _repository.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(DepartmentDto.FromEntity(entity));
    }
}

public sealed class DeleteDepartmentCommandHandler : IRequestHandler<DeleteDepartmentCommand, Result<bool>>
{
    private readonly IDepartmentRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteDepartmentCommandHandler(IDepartmentRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteDepartmentCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Department", request.Id));
        }

        _repository.Remove(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

public sealed class GetDepartmentsQueryHandler
    : IRequestHandler<GetDepartmentsQuery, Result<PagedResult<DepartmentDto>>>
{
    private readonly IDepartmentRepository _repository;

    public GetDepartmentsQueryHandler(IDepartmentRepository repository) => _repository = repository;

    public async Task<Result<PagedResult<DepartmentDto>>> Handle(
        GetDepartmentsQuery request, CancellationToken cancellationToken)
    {
        var all = (await _repository.GetAllAsync(cancellationToken))
            .Where(x => !request.IsActive.HasValue || x.IsActive == request.IsActive.Value)
            .OrderBy(x => x.Name)
            .ToList();
        var items = all.Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(DepartmentDto.FromEntity)
            .ToList();
        return Result.Success(PagedResult<DepartmentDto>.Create(
            items, request.PageNumber, request.PageSize, all.Count));
    }
}

public sealed class GetDepartmentByIdQueryHandler
    : IRequestHandler<GetDepartmentByIdQuery, Result<DepartmentDto>>
{
    private readonly IDepartmentRepository _repository;

    public GetDepartmentByIdQueryHandler(IDepartmentRepository repository) => _repository = repository;

    public async Task<Result<DepartmentDto>> Handle(
        GetDepartmentByIdQuery request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        return entity is null
            ? Result.Failure<DepartmentDto>(AppErrors.NotFound("Department", request.Id))
            : Result.Success(DepartmentDto.FromEntity(entity));
    }
}
