using FluentValidation;
using Healthy.Compliance.Domain;

namespace Healthy.Compliance.Application.Commands.UploadVerificationDocument;

/// <summary>Valide la forme de la commande ; la taille et le type du fichier sont contrôlés par le handler (codes d'erreur dédiés).</summary>
public sealed class UploadVerificationDocumentCommandValidator : AbstractValidator<UploadVerificationDocumentCommand>
{
    /// <summary>Initialise les règles.</summary>
    public UploadVerificationDocumentCommandValidator()
    {
        RuleFor(c => c.Kind).Must(DocumentKinds.IsKnown).WithMessage("The document kind is not supported.");
        RuleFor(c => c.SubjectId).NotEmpty();
        RuleFor(c => c.FileName).NotEmpty();
        RuleFor(c => c.Content).NotNull();
    }
}
