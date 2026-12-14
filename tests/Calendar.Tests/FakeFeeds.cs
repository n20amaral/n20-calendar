using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Logging;

namespace Calendar.Tests;

/// <summary>Stands in for Outlook and iCloud: answers each feed URL with a canned response.</summary>
public sealed class FakeFeeds : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, Func<HttpResponseMessage>> _responses = new();

    public ConcurrentQueue<Uri> Requests { get; } = new();

    /// <summary>Completes requests only once set, to hold the first refresh.</summary>
    public TaskCompletionSource Gate { get; set; } = CompletedGate();

    public void Serve(string url, string ics) =>
        _responses[url] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(ics) };

    public void Fail(string url, HttpStatusCode status = HttpStatusCode.InternalServerError) =>
        _responses[url] = () => new HttpResponseMessage(status);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Enqueue(request.RequestUri!);
        await Gate.Task.WaitAsync(ct);
        return _responses.TryGetValue(request.RequestUri!.ToString(), out var respond)
            ? respond()
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static TaskCompletionSource CompletedGate()
    {
        var gate = new TaskCompletionSource();
        gate.SetResult();
        return gate;
    }

    /// <summary>An ICS feed with one event per (title, start in UTC, minutes).</summary>
    public static string Ics(params (string Title, DateTimeOffset Start, int Minutes)[] events) =>
        "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//test//EN\r\n"
        + string.Concat(events.Select((e, i) =>
            $"BEGIN:VEVENT\r\nUID:{i}\r\nDTSTART:{e.Start.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}\r\n"
            + $"DTEND:{e.Start.AddMinutes(e.Minutes).UtcDateTime:yyyyMMdd'T'HHmmss'Z'}\r\nSUMMARY:{e.Title}\r\nEND:VEVENT\r\n"))
        + "END:VCALENDAR\r\n";
}

/// <summary>Keeps every log line, to prove no feed link is ever logged.</summary>
public sealed class CapturedLogs : ILoggerProvider
{
    public ConcurrentQueue<string> Lines { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Lines);

    public void Dispose() { }

    private sealed class Logger(string category, ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            lines.Enqueue($"{category}: {formatter(state, exception)} {exception}");
    }
}
