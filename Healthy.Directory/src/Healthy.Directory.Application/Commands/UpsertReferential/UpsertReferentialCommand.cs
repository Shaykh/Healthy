using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.UpsertReferential;

/// <summary>Création ou modification d'une entrée de référentiel, activation et désactivation comprises (<c>upsertReferential</c>, US-015, POL-192).</summary>
public sealed record UpsertReferentialCommand(
    string Kind,
    string Code,
    string Label,
    string? ParentCode,
    bool Active,
    bool? RequiresOrderRegistration) : ICommand<Result<ReferentialItemResponse>>;
