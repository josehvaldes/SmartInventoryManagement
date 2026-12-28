using SmartInventory.Domain.Entities;
using SmartInventory.Domain.Enums;
using SmartInventory.Domain.Events;
using SmartInventory.Domain.Exceptions;

namespace SmartInventory.Domain.Identity
{
    public class TenantRequest: BaseEntity
    {
        // Allowed status transitions (ADR 0006, tenant request state machine).
        // A transition to the same status is not listed, so it is rejected.
        private static readonly IReadOnlyDictionary<TenantRequestStatus, TenantRequestStatus[]> AllowedTransitions =
            new Dictionary<TenantRequestStatus, TenantRequestStatus[]>
            {
                [TenantRequestStatus.Requested] = [TenantRequestStatus.Invited, TenantRequestStatus.Rejected],
                [TenantRequestStatus.Invited] = [TenantRequestStatus.Provisioning, TenantRequestStatus.Expired],
                [TenantRequestStatus.Provisioning] = [TenantRequestStatus.Completed],
                [TenantRequestStatus.Completed] = [],
                [TenantRequestStatus.Rejected] = [],
                [TenantRequestStatus.Expired] = [],
            };

        public Guid Id { get; private set; }
        public string OwnerName { get; private set; } = string.Empty;
        public string OwnerEmail { get; private set; } = string.Empty;

        public string TenantName { get; private set; } = string.Empty;
        public string Slug { get; private set; } = string.Empty;
        public string PhoneNumber { get; private set; } = string.Empty;
        public TenantRequestStatus Status { get; private set; } = TenantRequestStatus.Requested;

        public string ErrorMessage { get; private set; } = string.Empty;

        public DateTime CreatedAt { get; private set; }

        public DateTime? CompletedAt { get; private set; }

        // Null until the invitation job creates it, after the request is accepted (Feature 0002).
        public TenantInvitation? Invitation { get; private set; }

        // Decision audit: set when an administrator accepts or rejects the request.
        public string? DecidedById { get; private set; }
        public string? DecidedBy { get; private set; }
        public DateTime? DecidedAt { get; private set; }
        public string? DecisionReason { get; private set; }

        public Guid? TenantId { get; private set; }  // Set by Complete, when the owner finishes the setup.

        private TenantRequest()
        {
        }

        public static TenantRequest Create(string name, string slug, string ownerName, string ownerEmail, string phoneNumber)
        {
            var tenantRequest = new TenantRequest
            {
                Id = Guid.NewGuid(),
                TenantName = name,
                Slug = slug,
                OwnerName = ownerName,
                OwnerEmail = ownerEmail,
                PhoneNumber = phoneNumber,
                Status = TenantRequestStatus.Requested,
                CreatedAt = DateTime.UtcNow
            };
            return tenantRequest;
        }

        public static bool CanTransition(TenantRequestStatus from, TenantRequestStatus to) =>
            AllowedTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

        /// <summary>
        /// Moves the request to <paramref name="newStatus"/>.
        /// Accepting (<see cref="TenantRequestStatus.Invited"/>) and rejecting (<see cref="TenantRequestStatus.Rejected"/>)
        /// require a <paramref name="decider"/>; rejecting also requires a <paramref name="reason"/>.
        /// Completing needs the created tenant: call <see cref="Complete"/> instead.
        /// </summary>
        /// <exception cref="InvalidStatusTransitionException">The transition is not allowed from the current status.</exception>
        public void UpdateStatus(TenantRequestStatus newStatus, TenantRequestDecider? decider = null, string? reason = null)
        {
            if (!CanTransition(Status, newStatus))
            {
                throw new InvalidStatusTransitionException(Id, Status, newStatus);
            }

            switch (newStatus)
            {
                case TenantRequestStatus.Invited:
                    Accept(decider, reason);
                    break;
                case TenantRequestStatus.Rejected:
                    Reject(decider, reason);
                    break;
                case TenantRequestStatus.Completed:
                    throw new InvalidOperationException($"Call {nameof(Complete)} to complete a tenant request: it records the created tenant.");
                default:
                    // Behavior for the remaining transitions comes with the features that use them.
                    Status = newStatus;
                    break;
            }
        }

        /// <summary>Completes the setup and records the tenant created from this request.</summary>
        /// <exception cref="InvalidStatusTransitionException">The request is not <see cref="TenantRequestStatus.Provisioning"/>.</exception>
        public void Complete(Guid tenantId)
        {
            var newStatus = TenantRequestStatus.Completed;
            if (!CanTransition(Status, newStatus))
            {
                throw new InvalidStatusTransitionException(Id, Status, newStatus);
            }

            TenantId = tenantId;
            Status = TenantRequestStatus.Completed;
            CompletedAt = DateTime.UtcNow;
            // No domain event is raised here: the tenant and user are created in the command handler, not in this aggregate.
        }

        /// <summary>
        /// Creates the owner's invitation. A request has at most one invitation, and only an
        /// <see cref="TenantRequestStatus.Invited"/> request can get one.
        /// </summary>
        /// <exception cref="InvalidInvitationStateException">The request is not Invited or already has an invitation.</exception>
        public TenantInvitation CreateInvitation(string invitationCodeHash, DateTime utcNow, TimeSpan timeToLive)
        {
            if (Status != TenantRequestStatus.Invited)
            {
                throw new InvalidInvitationStateException(Id, $"Tenant request {Id} is {Status}; only an Invited request can get an invitation.");
            }
            if (Invitation is not null)
            {
                throw new InvalidInvitationStateException(Id, $"Tenant request {Id} already has an invitation.");
            }

            Invitation = TenantInvitation.Create(Id, invitationCodeHash, utcNow, timeToLive);
            return Invitation;
        }

        /// <summary>
        /// Accepts the owner's invitation. Idempotent: accepting again returns <see cref="InvitationAcceptanceResult.AlreadyAccepted"/>.
        /// An expired invitation moves the request to <see cref="TenantRequestStatus.Expired"/> (lazy expiration)
        /// and returns <see cref="InvitationAcceptanceResult.Expired"/> instead of throwing, so the change is saved.
        /// </summary>
        /// <exception cref="InvalidInvitationStateException">The request has no invitation.</exception>
        /// <exception cref="InvalidStatusTransitionException">The request is in a status that cannot accept an invitation.</exception>
        public InvitationAcceptanceResult AcceptInvitation(DateTime utcNow)
        {
            if (Invitation is null)
            {
                throw new InvalidInvitationStateException(Id, $"Tenant request {Id} has no invitation.");
            }

            if (Invitation.IsAccepted &&
                Status is TenantRequestStatus.Provisioning or TenantRequestStatus.Completed)
            {
                return InvitationAcceptanceResult.AlreadyAccepted;
            }

            if (Status == TenantRequestStatus.Expired)
            {
                return InvitationAcceptanceResult.Expired;
            }

            if (Invitation.IsRevoked)
            {
                return InvitationAcceptanceResult.Revoked;
            }

            if (Invitation.IsExpired(utcNow))
            {
                UpdateStatus(TenantRequestStatus.Expired);
                return InvitationAcceptanceResult.Expired;
            }

            // Status first: it throws on an invalid transition before the invitation is touched.
            UpdateStatus(TenantRequestStatus.Provisioning);
            Invitation.Accept(utcNow);
            return InvitationAcceptanceResult.Accepted;
        }

        private void Accept(TenantRequestDecider? decider, string? reason)
        {
            RecordDecision(decider, reason);
            Status = TenantRequestStatus.Invited;
            _domainEvents.Add(new TenantRequestInvitedEvent(Clone()));
        }

        private void Reject(TenantRequestDecider? decider, string? reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException("A reason is required to reject a tenant request.", nameof(reason));
            }

            RecordDecision(decider, reason);
            Status = TenantRequestStatus.Rejected;
        }

        private void RecordDecision(TenantRequestDecider? decider, string? reason)
        {
            ArgumentNullException.ThrowIfNull(decider);
            ArgumentException.ThrowIfNullOrWhiteSpace(decider.Id, nameof(decider));
            ArgumentException.ThrowIfNullOrWhiteSpace(decider.Name, nameof(decider));

            DecidedById = decider.Id;
            DecidedBy = decider.Name;
            DecidedAt = DateTime.UtcNow;
            DecisionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        }

        private TenantRequest Clone()
        {
            return new TenantRequest
            {
                Id = this.Id,
                OwnerName = this.OwnerName,
                OwnerEmail = this.OwnerEmail,
                TenantName = this.TenantName,
                Slug = this.Slug,
                PhoneNumber = this.PhoneNumber,
                Status = this.Status,
                ErrorMessage = this.ErrorMessage,
                CreatedAt = this.CreatedAt,
                CompletedAt = this.CompletedAt,
                DecidedById = this.DecidedById,
                DecidedBy = this.DecidedBy,
                DecidedAt = this.DecidedAt,
                DecisionReason = this.DecisionReason
            };
        }
    }
}
