using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Commands.UploadVerificationDocument;

/// <summary>Commande de dépôt d'un justificatif (<c>uploadVerificationDocument</c>).</summary>
/// <param name="Kind">Type de justificatif ; il déduit la nature du dossier.</param>
/// <param name="SubjectId">Professionnel connecté ou établissement actif administré.</param>
/// <param name="FileName">Nom fourni par le client (assaini avant conservation).</param>
/// <param name="Length">Taille annoncée du contenu, en octets.</param>
/// <param name="Content">Contenu lisible et positionnable (la signature est lue en tête, puis le flux est rembobiné).</param>
public sealed record UploadVerificationDocumentCommand(string Kind, Guid SubjectId, string FileName, long Length, Stream Content)
    : ICommand<Result<DocumentResponse>>;
