using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.CustomFields;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.CustomFields;

public sealed record CreateCustomFieldCommand(
    string Name,
    string Key,
    CustomFieldType FieldType,
    string? OptionsJson,
    bool IsRequired,
    bool IsActive = true,
    AssetCategory? Category = null) : IRequest<Result<CustomFieldDefinitionDto>>;

public sealed record UpdateCustomFieldCommand(
    Guid Id,
    string Name,
    string Key,
    CustomFieldType FieldType,
    string? OptionsJson,
    bool IsRequired,
    bool IsActive,
    AssetCategory? Category) : IRequest<Result<CustomFieldDefinitionDto>>;

public sealed record DeleteCustomFieldCommand(Guid Id) : IRequest<Result<bool>>;

public sealed record GetCustomFieldsQuery(
    AssetCategory? Category = null,
    bool? IsActive = true,
    int PageNumber = 1,
    int PageSize = 100) : IRequest<Result<PagedResult<CustomFieldDefinitionDto>>>;

public sealed record GetCustomFieldByIdQuery(Guid Id) : IRequest<Result<CustomFieldDefinitionDto>>;

public sealed class CreateCustomFieldCommandValidator : AbstractValidator<CreateCustomFieldCommand>
{
    public CreateCustomFieldCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Key).NotEmpty().MaximumLength(100)
            .Matches(@"^[a-zA-Z][a-zA-Z0-9_]*$").WithMessage("Key must be alphanumeric with underscores.");
        RuleFor(x => x.FieldType).IsInEnum();
        RuleFor(x => x.OptionsJson).MaximumLength(4000);
        RuleFor(x => x.Category).IsInEnum().When(x => x.Category.HasValue);
    }
}

public sealed class UpdateCustomFieldCommandValidator : AbstractValidator<UpdateCustomFieldCommand>
{
    public UpdateCustomFieldCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Key).NotEmpty().MaximumLength(100)
            .Matches(@"^[a-zA-Z][a-zA-Z0-9_]*$").WithMessage("Key must be alphanumeric with underscores.");
        RuleFor(x => x.FieldType).IsInEnum();
        RuleFor(x => x.OptionsJson).MaximumLength(4000);
        RuleFor(x => x.Category).IsInEnum().When(x => x.Category.HasValue);
    }
}

public sealed class DeleteCustomFieldCommandValidator : AbstractValidator<DeleteCustomFieldCommand>
{
    public DeleteCustomFieldCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetCustomFieldsQueryValidator : AbstractValidator<GetCustomFieldsQuery>
{
    public GetCustomFieldsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Category).IsInEnum().When(x => x.Category.HasValue);
    }
}

public sealed class GetCustomFieldByIdQueryValidator : AbstractValidator<GetCustomFieldByIdQuery>
{
    public GetCustomFieldByIdQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class CreateCustomFieldCommandHandler
    : IRequestHandler<CreateCustomFieldCommand, Result<CustomFieldDefinitionDto>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateCustomFieldCommandHandler(
        ICustomFieldRepository repository, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<CustomFieldDefinitionDto>> Handle(
        CreateCustomFieldCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<CustomFieldDefinitionDto>(
                AppErrors.Unauthorized("An active tenant is required."));
        }

        var key = request.Key.Trim().ToLowerInvariant();
        if (await _repository.KeyExistsAsync(key, null, cancellationToken))
        {
            return Result.Failure<CustomFieldDefinitionDto>(AppErrors.Conflict("This field key is already in use."));
        }

        var entity = new CustomFieldDefinition
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            Key = key,
            FieldType = request.FieldType,
            OptionsJson = string.IsNullOrWhiteSpace(request.OptionsJson) ? null : request.OptionsJson.Trim(),
            IsRequired = request.IsRequired,
            IsActive = request.IsActive,
            Category = request.Category
        };

        await _repository.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(CustomFieldDefinitionDto.FromEntity(entity));
    }
}

public sealed class UpdateCustomFieldCommandHandler
    : IRequestHandler<UpdateCustomFieldCommand, Result<CustomFieldDefinitionDto>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateCustomFieldCommandHandler(ICustomFieldRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CustomFieldDefinitionDto>> Handle(
        UpdateCustomFieldCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<CustomFieldDefinitionDto>(
                AppErrors.NotFound("Custom field", request.Id));
        }

        var key = request.Key.Trim().ToLowerInvariant();
        if (await _repository.KeyExistsAsync(key, request.Id, cancellationToken))
        {
            return Result.Failure<CustomFieldDefinitionDto>(AppErrors.Conflict("This field key is already in use."));
        }

        entity.Name = request.Name.Trim();
        entity.Key = key;
        entity.FieldType = request.FieldType;
        entity.OptionsJson = string.IsNullOrWhiteSpace(request.OptionsJson) ? null : request.OptionsJson.Trim();
        entity.IsRequired = request.IsRequired;
        entity.IsActive = request.IsActive;
        entity.Category = request.Category;

        _repository.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(CustomFieldDefinitionDto.FromEntity(entity));
    }
}

public sealed class DeleteCustomFieldCommandHandler
    : IRequestHandler<DeleteCustomFieldCommand, Result<bool>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteCustomFieldCommandHandler(ICustomFieldRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteCustomFieldCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Custom field", request.Id));
        }

        _repository.Remove(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

public sealed class GetCustomFieldsQueryHandler
    : IRequestHandler<GetCustomFieldsQuery, Result<PagedResult<CustomFieldDefinitionDto>>>
{
    private readonly ICustomFieldRepository _repository;

    public GetCustomFieldsQueryHandler(ICustomFieldRepository repository) => _repository = repository;

    public async Task<Result<PagedResult<CustomFieldDefinitionDto>>> Handle(
        GetCustomFieldsQuery request, CancellationToken cancellationToken)
    {
        var all = (await _repository.GetAllAsync(cancellationToken))
            .Where(x => (!request.IsActive.HasValue || x.IsActive == request.IsActive.Value) &&
                        (!request.Category.HasValue || x.Category == request.Category.Value))
            .OrderBy(x => x.Name)
            .ToList();
        var items = all.Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(CustomFieldDefinitionDto.FromEntity)
            .ToList();
        return Result.Success(PagedResult<CustomFieldDefinitionDto>.Create(
            items, request.PageNumber, request.PageSize, all.Count));
    }
}

public sealed class GetCustomFieldByIdQueryHandler
    : IRequestHandler<GetCustomFieldByIdQuery, Result<CustomFieldDefinitionDto>>
{
    private readonly ICustomFieldRepository _repository;

    public GetCustomFieldByIdQueryHandler(ICustomFieldRepository repository) => _repository = repository;

    public async Task<Result<CustomFieldDefinitionDto>> Handle(
        GetCustomFieldByIdQuery request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        return entity is null
            ? Result.Failure<CustomFieldDefinitionDto>(AppErrors.NotFound("Custom field", request.Id))
            : Result.Success(CustomFieldDefinitionDto.FromEntity(entity));
    }
}
