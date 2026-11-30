using FluentValidation;
using Microsoft.EntityFrameworkCore;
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
                .MustAsync(BeSlugUnique).WithMessage("Slug must be unique.");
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

        private async Task<bool> BeSlugUnique(string slug, CancellationToken cancellationToken)
        {
            
            return !await _dbContext.Tenants.AnyAsync(t => t.Slug == slug, cancellationToken);
        }
    }
}
