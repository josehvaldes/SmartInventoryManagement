using FluentAssertions;
using MediatR;
using SmartInventory.Application.Features.Auth.Commands;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class SessionCommandsLoggingTests
    {
        private const string RawToken = "raw-refresh-token";

        [Fact]
        public async Task Should_LogTheNameAndNotTheToken_When_RequestIsARefresh()
        {
            var entries = await LoggingBehaviorRunner.LogEntriesOf<RefreshTokenCommand, RefreshTokenResult>(new RefreshTokenCommand(RawToken));

            entries.Should().Contain(entry => entry.Contains(nameof(RefreshTokenCommand)));
            entries.Should().NotContain(entry => entry.Contains(RawToken));
        }

        [Fact]
        public async Task Should_LogTheNameAndNotTheToken_When_RequestIsARevoke()
        {
            var entries = await LoggingBehaviorRunner.LogEntriesOf<RevokeTokenCommand, Unit>(new RevokeTokenCommand(RawToken));

            entries.Should().Contain(entry => entry.Contains(nameof(RevokeTokenCommand)));
            entries.Should().NotContain(entry => entry.Contains(RawToken));
        }
    }
}
