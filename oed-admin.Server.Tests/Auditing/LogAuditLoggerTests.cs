using Microsoft.Extensions.Logging;
using oed_admin.Server.Infrastructure.Auditing;
using oed_admin.Server.Infrastructure.Auditing.Loggers;

namespace oed_admin.Server.Tests.Auditing;

public class LogAuditLoggerTests
{
    [Theory]
    [InlineData("RequestPath")]
    [InlineData("Query")]
    [InlineData("Body")]
    public async Task RequestValues_AreLoggedOnOneLine(string key)
    {
        var logger = new CapturingLogger();
        var record = new AuditLogRecord(
            new UserDetails("id", "name", ["Admin"]),
            new RequestDetails(
                "trace",
                "endpoint",
                QueryString: "?a=1\r\nforged",
                Body: "{\n\"a\": 1\r\n}",
                RequestPath: "/api/x\nforged"),
            new ResponseDetails(200));

        await new LogAuditLogger(logger).LogAsync(record);

        var value = Assert.IsType<string>(logger.State[key]);
        Assert.DoesNotContain('\r', value);
        Assert.DoesNotContain('\n', value);
    }

    private sealed class CapturingLogger : ILogger<LogAuditLogger>
    {
        public Dictionary<string, object?> State { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            foreach (var (key, value) in (IEnumerable<KeyValuePair<string, object?>>)state)
            {
                State[key] = value;
            }
        }
    }
}
