using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using SmartInventory.Provisioning.Application.Common.Behaviors;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.Commands.AcceptTenantInvitation;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.DTO;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Behaviors
{
    public class LoggingBehaviorTests
    {
        private const string Code = "raw-invitation-code";

        [Fact]
        public async Task Should_NotLogTheCode_When_AcceptInvitationSucceeds()
        {
            var logger = new RecordingLogger<LoggingBehavior<AcceptTenantInvitationCommand, AcceptTenantInvitationResultDto>>();

            await new LoggingBehavior<AcceptTenantInvitationCommand, AcceptTenantInvitationResultDto>(logger)
                .Handle(new AcceptTenantInvitationCommand(Code), _ => Task.FromResult(new AcceptTenantInvitationResultDto()),
                    TestContext.Current.CancellationToken);

            logger.Entries.Should().Contain(entry => entry.Contains(nameof(AcceptTenantInvitationCommand)));
            logger.Entries.Should().NotContain(entry => entry.Contains(Code));
        }

        [Fact]
        public async Task Should_LogTheErrorWithoutTheCode_When_AcceptInvitationFails()
        {
            var logger = new RecordingLogger<LoggingBehavior<AcceptTenantInvitationCommand, AcceptTenantInvitationResultDto>>();

            var act = () => new LoggingBehavior<AcceptTenantInvitationCommand, AcceptTenantInvitationResultDto>(logger)
                .Handle(new AcceptTenantInvitationCommand(Code), _ => throw new InvalidOperationException("failed"),
                    TestContext.Current.CancellationToken);

            await act.Should().ThrowAsync<InvalidOperationException>();
            logger.Entries.Should().Contain(entry => entry.StartsWith("Error"));
            logger.Entries.Should().NotContain(entry => entry.Contains(Code));
        }

        [Fact]
        public async Task Should_LogTheContent_When_RequestIsNotSensitive()
        {
            var logger = new RecordingLogger<LoggingBehavior<PlainRequest, Unit>>();

            await new LoggingBehavior<PlainRequest, Unit>(logger)
                .Handle(new PlainRequest("plain-content"), _ => Task.FromResult(Unit.Value), TestContext.Current.CancellationToken);

            logger.Entries.Should().Contain(entry => entry.Contains("plain-content"));
        }

        public sealed record PlainRequest(string Content) : IRequest<Unit>;

        // Keeps the message and every structured property: the JSON formatter writes both.
        private sealed class RecordingLogger<T> : ILogger<T>
        {
            public List<string> Entries { get; } = [];

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                var properties = state is IEnumerable<KeyValuePair<string, object?>> values
                    ? string.Join(", ", values.Select(value => $"{value.Key}={value.Value}"))
                    : string.Empty;
                Entries.Add($"{logLevel}: {formatter(state, exception)} | {properties} | {exception}");
            }

            public bool IsEnabled(LogLevel logLevel) => true;

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        }
    }
}
