using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Etl.ErrorPolicies;
using Wolfgang.Etl.Json.Tests.Unit.TestModels;
using Wolfgang.Etl.TestKit.Xunit;
using Xunit;

namespace Wolfgang.Etl.Json.Tests.Unit;

/// <summary>
/// Pins what <see cref="JsonMultiStreamExtractor{TRecord}"/> logs and measures, the parameter its null guards
/// name, the cancellation check before each source and the progress-timer wiring, so the logger each
/// constructor receives and the calls in the extraction loop are observable.
/// </summary>
public class JsonMultiStreamExtractorMutationTests
{
    private static readonly PersonRecord[] People =
    {
        new() { FirstName = "Alice", LastName = "Smith", Age = 30 },
        new() { FirstName = "Bob", LastName = "Jones", Age = 25 },
        new() { FirstName = "Carol", LastName = "White", Age = 35 },
    };



    public static TheoryData<string> ConstructorNames => new()
    {
        "streams",
        "sources",
        "streams+serializerOptions",
        "sources+serializerOptions",
        "streams+options",
        "streams+typeInfo+options",
        "sources+options",
        "sources+typeInfo+options",
        "internal streams+options+timer",
        "internal sources+options+timer",
        "streams+typeInfo",
        "sources+typeInfo",
        "internal streams+typeInfo+timer",
    };



    public static TheoryData<string> StreamsConstructorNames => new()
    {
        "streams only",
        "streams",
        "streams+serializerOptions",
        "internal streams+options+timer",
        "streams+typeInfo",
        "internal streams+typeInfo+timer",
    };



    [Theory]
    [MemberData(nameof(ConstructorNames))]
    public async Task ExtractAsync_logs_through_the_logger_each_constructor_receives(string constructor)
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = Create(constructor, PeopleStreams(), logger);

        await ExtractAllAsync(sut);

        Assert.Contains
        (
            "Starting JSON multi-stream extraction of PersonRecord.",
            logger.Messages
        );
    }



    [Theory]
    [MemberData(nameof(StreamsConstructorNames))]
    public void Constructor_when_streams_is_null_names_the_streams_parameter(string constructor)
    {
        var exception = Assert.Throws<ArgumentNullException>(() => CreateWithNullStreams(constructor));

        Assert.Equal("streams", exception.ParamName);
    }



    [Fact]
    public void Constructor_with_typeInfo_and_options_when_options_set_SerializerOptions_names_the_conflict()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => new JsonMultiStreamExtractor<PersonRecord>
            (
                PeopleStreams(),
                TestJsonContext.Default.PersonRecord,
                new JsonMultiStreamExtractorOptions { SerializerOptions = new JsonSerializerOptions() }
            )
        );

        Assert.StartsWith
        (
            "SerializerOptions cannot be combined with a JsonTypeInfo; the type info carries its own serializer options.",
            exception.Message,
            StringComparison.Ordinal
        );
    }



    [Fact]
    public async Task ExtractAsync_logs_each_stream_read_and_item_extracted_with_its_zero_based_index()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>(PeopleStreams(), logger);

        await ExtractAllAsync(sut);

        Assert.Equal
        (
            new[]
            {
                "Reading stream 0.",
                "Extracted item 1 from stream 0.",
                "Reading stream 1.",
                "Extracted item 2 from stream 1.",
                "Reading stream 2.",
                "Extracted item 3 from stream 2.",
            },
            logger.Messages
                .Where(m => m.StartsWith("Reading stream", StringComparison.Ordinal) || m.StartsWith("Extracted item", StringComparison.Ordinal))
                .ToArray()
        );
    }



    [Fact]
    public async Task ExtractAsync_logs_the_completed_counts_including_the_stream_count()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            PeopleStreams(),
            new JsonMultiStreamExtractorOptions { SkipItemCount = 1 },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.Equal
        (
            "Multi-stream extraction completed. Extracted: 2, skipped: 1, streams: 3.",
            logger.Messages[logger.Messages.Count - 1]
        );
    }



    [Fact]
    public async Task ExtractAsync_when_items_are_skipped_logs_each_skipped_item()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            PeopleStreams(),
            new JsonMultiStreamExtractorOptions { SkipItemCount = 2 },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.Equal
        (
            new[] { "Skipped item 1 of 2.", "Skipped item 2 of 2." },
            logger.Messages.Where(m => m.StartsWith("Skipped item", StringComparison.Ordinal)).ToArray()
        );
    }



    [Fact]
    public async Task ExtractAsync_when_a_stream_deserializes_to_null_logs_its_zero_based_index()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            new[] { Utf8Stream(JsonSerializer.Serialize(People[0])), Utf8Stream("null") },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.Contains
        (
            "Stream 1 deserialized to null.",
            logger.Messages
        );
    }



    [Fact]
    public async Task ExtractAsync_when_a_malformed_stream_is_skipped_does_not_log_it_as_deserialized_to_null()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            new[] { Utf8Stream("not-json"), Utf8Stream(JsonSerializer.Serialize(People[0])) },
            new JsonMultiStreamExtractorOptions { ErrorPolicy = ItemErrorPolicy.Skip },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.DoesNotContain
        (
            logger.Entries,
            e => string.Equals(e.EventId.Name, "StreamDeserializedToNull", StringComparison.Ordinal)
        );
    }



    [Fact]
    public async Task ExtractAsync_when_MaximumItemCount_is_reached_logs_ReachedMaximumItemCount()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            PeopleStreams(),
            new JsonMultiStreamExtractorOptions { MaximumItemCount = 2 },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.Single
        (
            logger.Entries,
            e => string.Equals(e.EventId.Name, "ReachedMaximumItemCount", StringComparison.Ordinal)
        );
    }



    [Fact]
    public async Task ExtractAsync_when_MaximumItemCount_is_not_reached_does_not_log_ReachedMaximumItemCount()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            PeopleStreams(),
            new JsonMultiStreamExtractorOptions { MaximumItemCount = 10 },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.DoesNotContain
        (
            logger.Entries,
            e => string.Equals(e.EventId.Name, "ReachedMaximumItemCount", StringComparison.Ordinal)
        );
    }



    [Fact]
    public async Task ExtractAsync_when_a_source_carries_a_null_stream_logs_its_index_and_name()
    {
        var logger = new RecordingLogger<JsonMultiStreamExtractor<PersonRecord>>();
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            new[] { new JsonNamedStream(null!, "orders") },
            logger
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() => ExtractAllAsync(sut));

        Assert.Contains
        (
            "Source 0 ('orders') carries a null stream.",
            logger.Messages
        );
    }



    [Fact]
    public async Task ExtractAsync_when_cancelled_after_an_item_does_not_read_the_next_stream()
    {
        var streams = PeopleStreams();
        var sut = new JsonMultiStreamExtractor<PersonRecord>(streams, new JsonMultiStreamExtractorOptions());
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            async () =>
            {
                await foreach (var _ in sut.ExtractAsync(cts.Token))
                {
                    cts.Cancel();
                }
            }
        );

        // The first stream was read (and disposed); the second was never handed to the deserializer.
        Assert.True(streams[1].CanRead);
    }



    [Fact]
    public async Task ExtractAsync_records_extracted_skipped_and_duration_metrics_tagged_with_the_record_type()
    {
        using var metrics = new MetricsRecorder();
        var sut = new JsonMultiStreamExtractor<MultiStreamExtractorMetricsRecord>
        (
            new[] { Utf8Stream("{\"Id\":1}"), Utf8Stream("{\"Id\":2}"), Utf8Stream("{\"Id\":3}") },
            new JsonMultiStreamExtractorOptions { SkipItemCount = 1 }
        );

        await foreach (var _ in sut.ExtractAsync())
        {
        }

        Assert.Equal
        (
            (2L, 1L, 1),
            (
                metrics.Sum("wolfgang.etl.json.items.extracted", typeof(MultiStreamExtractorMetricsRecord)),
                metrics.Sum("wolfgang.etl.json.items.skipped", typeof(MultiStreamExtractorMetricsRecord)),
                metrics.Count("wolfgang.etl.json.operation.duration", typeof(MultiStreamExtractorMetricsRecord))
            )
        );
    }



    [Fact]
    public async Task ExtractAsync_with_progress_wires_timer_callback_exactly_once()
    {
        var timer = new ManualProgressTimer();
        var callbacks = 0;
        var progress = new SynchronousProgress<JsonReport>(_ => callbacks++);
        var sut = new JsonMultiStreamExtractor<PersonRecord>
        (
            PeopleStreams(),
            new JsonMultiStreamExtractorOptions(),
            timer
        );

        var enumerator = sut.ExtractAsync(progress).GetAsyncEnumerator();
        int callbacksDuringTick;
        try
        {
            await enumerator.MoveNextAsync();
            var before = callbacks;
            timer.Fire();
            callbacksDuringTick = callbacks - before;
        }
        finally
        {
            await enumerator.DisposeAsync();
        }

        Assert.Equal(1, callbacksDuringTick);
    }



    internal sealed record MultiStreamExtractorMetricsRecord
    {
        public int Id { get; set; }
    }



    private static MemoryStream[] PeopleStreams() =>
        People.Select(p => Utf8Stream(JsonSerializer.Serialize(p))).ToArray();



    private static MemoryStream Utf8Stream(string content) => new(Encoding.UTF8.GetBytes(content));



    private static JsonMultiStreamExtractor<PersonRecord> Create
    (
        string constructor,
        MemoryStream[] streams,
        RecordingLogger<JsonMultiStreamExtractor<PersonRecord>> logger
    )
    {
        var sources = streams.Select((s, i) => new JsonNamedStream(s, $"source-{i}")).ToArray();
        var typeInfo = TestJsonContext.Default.PersonRecord;
        return constructor switch
        {
            "streams" => new JsonMultiStreamExtractor<PersonRecord>(streams, logger),
            "sources" => new JsonMultiStreamExtractor<PersonRecord>(sources, logger),
            "streams+serializerOptions" => new JsonMultiStreamExtractor<PersonRecord>(streams, (JsonSerializerOptions?)null, logger),
            "sources+serializerOptions" => new JsonMultiStreamExtractor<PersonRecord>(sources, (JsonSerializerOptions?)null, logger),
            "streams+options" => new JsonMultiStreamExtractor<PersonRecord>(streams, new JsonMultiStreamExtractorOptions(), logger),
            "streams+typeInfo+options" => new JsonMultiStreamExtractor<PersonRecord>(streams, typeInfo, new JsonMultiStreamExtractorOptions(), logger),
            "sources+options" => new JsonMultiStreamExtractor<PersonRecord>(sources, new JsonMultiStreamExtractorOptions(), logger),
            "sources+typeInfo+options" => new JsonMultiStreamExtractor<PersonRecord>(sources, typeInfo, new JsonMultiStreamExtractorOptions(), logger),
            "internal streams+options+timer" => new JsonMultiStreamExtractor<PersonRecord>(streams, new JsonMultiStreamExtractorOptions(), new ManualProgressTimer(), logger),
            "internal sources+options+timer" => new JsonMultiStreamExtractor<PersonRecord>(sources, new JsonMultiStreamExtractorOptions(), new ManualProgressTimer(), logger),
            "streams+typeInfo" => new JsonMultiStreamExtractor<PersonRecord>(streams, typeInfo, logger),
            "sources+typeInfo" => new JsonMultiStreamExtractor<PersonRecord>(sources, typeInfo, logger),
            // "internal streams+typeInfo+timer"; the theory data names every constructor, so no other value arrives here.
            _ => new JsonMultiStreamExtractor<PersonRecord>(streams, typeInfo, new ManualProgressTimer(), logger),
        };
    }



    private static JsonMultiStreamExtractor<PersonRecord> CreateWithNullStreams(string constructor)
    {
        IEnumerable<Stream> streams = null!;
        var typeInfo = TestJsonContext.Default.PersonRecord;
        return constructor switch
        {
            "streams only" => new JsonMultiStreamExtractor<PersonRecord>(streams),
            "streams" => new JsonMultiStreamExtractor<PersonRecord>(streams, logger: null),
            "streams+serializerOptions" => new JsonMultiStreamExtractor<PersonRecord>(streams, (JsonSerializerOptions?)null),
            "internal streams+options+timer" => new JsonMultiStreamExtractor<PersonRecord>(streams, new JsonMultiStreamExtractorOptions(), new ManualProgressTimer()),
            "streams+typeInfo" => new JsonMultiStreamExtractor<PersonRecord>(streams, typeInfo),
            // "internal streams+typeInfo+timer"; the theory data names every constructor, so no other value arrives here.
            _ => new JsonMultiStreamExtractor<PersonRecord>(streams, typeInfo, new ManualProgressTimer()),
        };
    }



    private static async Task<List<PersonRecord>> ExtractAllAsync(JsonMultiStreamExtractor<PersonRecord> sut)
    {
        var items = new List<PersonRecord>();
        await foreach (var item in sut.ExtractAsync())
        {
            items.Add(item);
        }

        return items;
    }
}
