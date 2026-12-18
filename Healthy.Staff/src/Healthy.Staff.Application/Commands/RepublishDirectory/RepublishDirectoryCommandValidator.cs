using FluentValidation;

namespace Healthy.Staff.Application.Commands.RepublishDirectory;

/// <summary>Validateur de <see cref="RepublishDirectoryCommand"/> (exigé par la convention) : la commande n'a aucun paramètre.</summary>
public sealed class RepublishDirectoryCommandValidator : AbstractValidator<RepublishDirectoryCommand>;
