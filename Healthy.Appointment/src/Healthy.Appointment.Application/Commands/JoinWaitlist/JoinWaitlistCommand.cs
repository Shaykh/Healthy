using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.JoinWaitlist;

/// <summary>S'inscrit à la liste d'attente d'un praticien (<c>joinWaitlist</c>, D12) ; <paramref name="PatientId"/> vise une personne à charge.</summary>
public sealed record JoinWaitlistCommand(Guid ProfessionalId, Guid? PatientId, DateTime? WantedFrom, DateTime? WantedTo) : ICommand<Result<WaitlistEntryResponse>>;
