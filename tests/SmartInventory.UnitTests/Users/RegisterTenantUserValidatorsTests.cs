using FluentAssertions;
using FluentValidation.Results;
using SmartInventory.API.Validators;
using SmartInventory.Application.Features.Users.Commands.RegisterTenantUser;
using SmartInventory.Contracts.Requests.Users;
using SmartInventory.Domain.Enums;
using Xunit;

namespace SmartInventory.UnitTests.Users
{
    // The request and the command have the same rules, so every case runs against both validators.
    public class RegisterTenantUserValidatorsTests
    {
        private const string RoleMessage = "Role must be Manager or Member.";

        [Theory]
        [InlineData("Manager")]
        [InlineData("Member")]
        [InlineData("member")]
        public void Should_Pass_When_RequestIsValid(string role)
        {
            ValidateRequest(role: role).IsValid.Should().BeTrue();
            ValidateCommand(role: Enum.Parse<TenantRole>(role, ignoreCase: true)).IsValid.Should().BeTrue();
        }

        public static TheoryData<string, string> InvalidFields() => new()
        {
            { "Name", "" },
            { "Name", new string('a', 101) },
            { "Username", "" },
            { "Username", "ab" },
            { "Username", new string('a', 101) },
            { "Username", "john doe" },
            { "Username", "john@doe" },
            { "Username", "john.doe\n" },
            { "Email", "" },
            { "Email", "not-an-email" },
            { "Email", new string('a', 90) + "@contoso.com" },
            { "Password", "" },
            { "Password", new string('a', 11) },
            { "Password", new string('a', 129) },
        };

        [Theory]
        [MemberData(nameof(InvalidFields))]
        public void Should_FailForThatField_When_FieldIsInvalid(string field, string value)
        {
            string ValueOf(string name, string valid) => name == field ? value : valid;
            var name = ValueOf("Name", "Mary Manager");
            var username = ValueOf("Username", "mary.manager");
            var email = ValueOf("Email", "mary@contoso.com");
            var password = ValueOf("Password", "a-long-password");

            foreach (var result in new[] { ValidateRequest(name, username, email, password), ValidateCommand(name, username, email, password) })
            {
                result.IsValid.Should().BeFalse();
                result.Errors.Select(error => error.PropertyName).Distinct().Should().Equal(field);
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("Admin")]
        [InlineData("admin")]
        [InlineData("Owner")]
        [InlineData("1")]
        [InlineData("2")]
        [InlineData("Manager, Member")]
        public void Should_FailWithTheRoleMessage_When_RequestRoleIsNotAssignable(string role)
        {
            AssertRoleError(ValidateRequest(role: role));
        }

        [Theory]
        [InlineData(TenantRole.Admin)]
        [InlineData((TenantRole)0)]
        [InlineData((TenantRole)99)]
        public void Should_FailWithTheRoleMessage_When_CommandRoleIsNotAssignable(TenantRole role)
        {
            AssertRoleError(ValidateCommand(role: role));
        }

        private static void AssertRoleError(ValidationResult result)
        {
            var error = result.Errors.Should().ContainSingle().Which;
            error.PropertyName.Should().Be("Role");
            error.ErrorMessage.Should().Be(RoleMessage);
        }

        private static ValidationResult ValidateRequest(string name = "Mary Manager", string username = "mary.manager",
            string email = "mary@contoso.com", string password = "a-long-password", string role = "Manager") =>
            new RegisterTenantUserRequestValidator().Validate(new RegisterTenantUserRequest
            {
                Name = name,
                Username = username,
                Email = email,
                Password = password,
                Role = role
            });

        private static ValidationResult ValidateCommand(string name = "Mary Manager", string username = "mary.manager",
            string email = "mary@contoso.com", string password = "a-long-password", TenantRole role = TenantRole.Manager) =>
            new RegisterTenantUserCommandValidator().Validate(new RegisterTenantUserCommand(name, username, email, password, role));
    }
}
