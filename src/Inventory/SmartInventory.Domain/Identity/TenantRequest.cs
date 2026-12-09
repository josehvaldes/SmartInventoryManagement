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

        // Empty until the request is accepted (Requested -> Invited).
        public string InvitationCode { get; private set; } = string.Empty;

        public DateTime CreatedAt { get; private set; }

        // Decision audit: set when an administrator accepts or rejects the request.
        public string? DecidedById { get; private set; }
        public string? DecidedBy { get; private set; }
        public DateTime? DecidedAt { get; private set; }
        public string? DecisionReason { get; private set; }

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
            tenantRequest._domainEvents.Add(new TenantRequestCreatedEvent(tenantRequest.Clone()));
            return tenantRequest;
        }

        public static bool CanTransition(TenantRequestStatus from, TenantRequestStatus to) =>
            AllowedTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

        /// <summary>
        /// Moves the request to <paramref name="newStatus"/>.
        /// Accepting (<see cref="TenantRequestStatus.Invited"/>) and rejecting (<see cref="TenantRequestStatus.Rejected"/>)
        /// require a <paramref name="decider"/>; rejecting also requires a <paramref name="reason"/>.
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
                default:
                    // Behavior for the remaining transitions comes with the features that use them.
                    Status = newStatus;
                    break;
            }
        }

        private void Accept(TenantRequestDecider? decider, string? reason)
        {
            RecordDecision(decider, reason);
            InvitationCode = GenerateInvitationCode();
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
                InvitationCode = this.InvitationCode,
                CreatedAt = this.CreatedAt,
                DecidedById = this.DecidedById,
                DecidedBy = this.DecidedBy,
                DecidedAt = this.DecidedAt,
                DecisionReason = this.DecisionReason
            };
        }

        private static string GenerateInvitationCode()
        {
            return Guid.NewGuid().ToString("N").ToUpper();
        }
    }
}
