using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Domain.Enums;
using SmartInventory.Identity.Abstractions.Persistence;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Provisioning.Application.Features.TenantRequests.Commands.CreateTenantRequest
{
    public class CreateTenantRequestCommandValidator : AbstractValidator<CreateTenantRequestCommand>
    {
        private readonly IAuthDbContext _dbContext;
        public CreateTenantRequestCommandValidator(IAuthDbContext dbContext)
        {
            _dbContext = dbContext; 
            RuleFor(x => x.Slug)
                .MaximumLength(50).WithMessage("Slug cannot exceed 50 characters.")
                .NotEmpty().WithMessage("Slug is required.")
                .MustAsync(BeSlugUniqueInTenants).WithMessage("There is a tenant with the same slug.")
                .MustAsync(BeSlugUniqueInTenantRequests).WithMessage("There is a tenant request with the same slug.");
                
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Tenant name is required.")
                .MaximumLength(100).WithMessage("Tenant name cannot exceed 100 characters.");
            RuleFor(x => x.OwnerEmail)
                .NotEmpty().WithMessage("Owner email is required.")
                .EmailAddress().WithMessage("Invalid email format.");
            RuleFor(x => x.OwnerName)
                .NotEmpty().WithMessage("Owner name is required.")
                .MaximumLength(100).WithMessage("Owner name cannot exceed 100 characters.");
        }

        private async Task<bool> BeSlugUniqueInTenants(string slug, CancellationToken cancellationToken)
        {
            bool isUniqueTenant = !await _dbContext.Tenants.AnyAsync(t => t.Slug == slug, cancellationToken);

            return isUniqueTenant;
        }
        private async Task<bool> BeSlugUniqueInTenantRequests(string slug, CancellationToken cancellationToken) 
        {
            bool isUniqueTenantRequest = !await _dbContext.TenantRequests.AnyAsync(
            tr => tr.Slug == slug &&
            (tr.Status != TenantRequestStatus.Expired && tr.Status != TenantRequestStatus.Rejected), cancellationToken);

            return isUniqueTenantRequest;
        }
    }
}
