using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;

namespace Wolfgang.Etl.Json.Tests.Unit.TestModels;

/// <summary>
/// Records the measurements the <c>Wolfgang.Etl.Json</c> meter publishes, with their tags. Tests run in
/// parallel and every stage publishes to the same meter, so a test reads only the measurements tagged with
/// a record type no other test uses.
/// </summary>
internal sealed class MetricsRecorder : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly List<(string Instrument, double Value, Dictionary<string, object?> Tags)> _measurements = new();



    public MetricsRecorder()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (string.Equals(instrument.Meter.Name, "Wolfgang.Etl.Json", StringComparison.Ordinal))
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };

        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Add(instrument, value, tags));
        _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Add(instrument, value, tags));
        _listener.Start();
    }



    /// <summary>
    /// Sums the measurements of <paramref name="instrument"/> tagged with <paramref name="recordType"/>
    /// as <c>etl.record_type</c>.
    /// </summary>
    public long Sum(string instrument, Type recordType) =>
        (long)Matching(instrument, recordType).Sum(m => m.Value);



    /// <summary>
    /// Counts the measurements of <paramref name="instrument"/> tagged with <paramref name="recordType"/>
    /// as <c>etl.record_type</c>.
    /// </summary>
    public int Count(string instrument, Type recordType) =>
        Matching(instrument, recordType).Count;



    public void Dispose() => _listener.Dispose();



    private List<(string Instrument, double Value, Dictionary<string, object?> Tags)> Matching
    (
        string instrument,
        Type recordType
    )
    {
        lock (_measurements)
        {
            return _measurements
                .Where
                (
                    m => string.Equals(m.Instrument, instrument, StringComparison.Ordinal)
                        && m.Tags.TryGetValue("etl.record_type", out var tag)
                        && string.Equals(tag as string, recordType.Name, StringComparison.Ordinal)
                )
                .ToList();
        }
    }



    private void Add(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var tag in tags)
        {
            copy[tag.Key] = tag.Value;
        }

        lock (_measurements)
        {
            _measurements.Add((instrument.Name, value, copy));
        }
    }
}
