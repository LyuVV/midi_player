using Microsoft.Extensions.Logging;

namespace MidiPlayer.Desktop.Services;

internal sealed class TraceLogger<T> : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = $"[{logLevel}] {typeof(T).Name}: {formatter(state, exception)}";
        System.Diagnostics.Debug.WriteLine(message);
        Console.WriteLine(message);
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();

        public void Dispose()
        {
        }
    }
}
