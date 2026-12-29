using FluentAssertions;
using SmartInventory.Identity.Abstractions.Security;
using SmartInventory.Provisioning.Application.Common.Security;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Security
{
    public class SecurityHelperTests
    {
        [Fact]
        public void Should_ReturnUpperCaseSha256Hex_When_Hashing()
        {
            // Known SHA-256 test vector for "abc".
            Hash.ComputeSha256Hash("abc")
                .Should().Be("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD");
        }

        [Fact]
        public void Should_GenerateUrlSafeDistinctCodes_When_GeneratingInvitationCodes()
        {
            var codes = Enumerable.Range(0, 100).Select(_ => InvitationCode.Generate()).ToList();

            codes.Should().OnlyHaveUniqueItems();
            codes.Should().AllSatisfy(code =>
            {
                code.Should().HaveLength(43);
                code.Should().MatchRegex("^[A-Za-z0-9_-]+$");
            });
        }
    }
}
