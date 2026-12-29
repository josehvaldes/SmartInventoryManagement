using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using SmartInventory.Application.Common.Behaviors;
using SmartInventory.Application.Features.Auth.Commands;
using SmartInventory.Contracts.Responses.Auth;
using Xunit;

namespace SmartInventory.UnitTests.Auth
{
    public class SessionCommandsLoggingTests
    {
        private const string RawToken = "raw-refresh-token";

        [Fact]
        public async Task Should_LogTheNameAndNotTheToken_When_RequestIsARefresh()
        {
            var entries = await LogEntriesOf<RefreshTokenCommand, LoginResponse>(new RefreshTokenCommand(RawToken));

            entries.Should().Contain(entry => entry.Contains(nameof(RefreshTokenCommand)));
            entries.Should().NotContain(entry => entry.Contains(RawToken));
        }

        [Fact]
        public async Task Should_LogTheNameAndNotTheToken_When_RequestIsARevoke()
        {
            var entries = await LogEntriesOf<RevokeTokenCommand, Unit>(new RevokeTokenCommand(RawToken));

            entries.Should().Contain(entry => entry.Contains(nameof(RevokeTokenCommand)));
            entries.Should().NotContain(entry => entry.Contains(RawToken));
        }

        private static async Task<List<string>> LogEntriesOf<TRequest, TResponse>(TRequest request) where TRequest : IRequest<TResponse>
        {
            var logger = new RecordingLogger<LoggingBehavior<TRequest, TResponse>>();
            await new LoggingBehavior<TRequest, TResponse>(logger)
                .Handle(request, _ => Task.FromResult(default(TResponse)!), TestContext.Current.CancellationToken);
            return logger.Entries;
        }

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
