using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Etl.Abstractions;
using Wolfgang.Etl.Json.Tests.Unit.TestModels;
using Wolfgang.Etl.TestKit.Xunit;
using Xunit;

namespace Wolfgang.Etl.Json.Tests.Unit;

/// <summary>
/// Pins what <see cref="JsonMultiStreamLoader{TRecord}"/> logs and measures, the options each constructor
/// applies, the flush of each destination, the cancellation check before each item and the item number it
/// hands the error policy, so the logger each constructor receives and the calls in the load loop are observable.
/// </summary>
public class JsonMultiStreamLoaderMutationTests
{
    private static readonly PersonRecord[] People =
    {
        new() { FirstName = "Alice", LastName = "Smith", Age = 30 },
        new() { FirstName = "Bob", LastName = "Jones", Age = 25 },
        new() { FirstName = "Carol", LastName = "White", Age = 35 },
    };



    public static TheoryData<string> ConstructorNames => new()
    {
        "streamFactory",
        "destinationFactory",
        "streamFactory+serializerOptions",
        "destinationFactory+serializerOptions",
        "streamFactory+options",
        "streamFactory+typeInfo+options",
        "destinationFactory+options",
        "destinationFactory+typeInfo+options",
        "internal streamFactory+options+timer",
        "internal destinationFactory+options+timer",
        "streamFactory+typeInfo",
        "destinationFactory+typeInfo",
        "internal streamFactory+typeInfo+timer",
    };



    public static TheoryData<string> OptionsConstructorNames => new()
    {
        "destinationFactory+options",
        "destinationFactory+typeInfo+options",
        "internal streamFactory+options+timer",
        "internal destinationFactory+options+timer",
    };



    [Theory]
    [MemberData(nameof(ConstructorNames))]
    public async Task LoadAsync_logs_through_the_logger_each_constructor_receives(string constructor)
    {
        var logger = new RecordingLogger<JsonMultiStreamLoader<PersonRecord>>();
        var sut = Create(constructor, new JsonMultiStreamLoaderOptions(), logger);

        await sut.LoadAsync(People.ToAsyncEnumerable());

        Assert.Contains
        (
            "Starting JSON multi-stream loading of PersonRecord.",
            logger.Messages
        );
    }



    [Theory]
    [MemberData(nameof(OptionsConstructorNames))]
    public void Constructor_with_options_applies_IsDryRun(string constructor)
    {
        var sut = Create
        (
            constructor,
            new JsonMultiStreamLoaderOptions { IsDryRun = true },
            new RecordingLogger<JsonMultiStreamLoader<PersonRecord>>()
        );

        Assert.True(sut.IsDryRun);
    }



    [Fact]
    public void Constructor_with_typeInfo_and_options_when_options_set_SerializerOptions_names_the_conflict()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => new JsonMultiStreamLoader<PersonRecord>
            (
                NewStream,
                TestJsonContext.Default.PersonRecord,
                new JsonMultiStreamLoaderOptions { SerializerOptions = new JsonSerializerOptions() }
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
    public async Task LoadAsync_logs_each_loaded_item_with_its_zero_based_stream_index_and_the_completed_counts()
    {
        var logger = new RecordingLogger<JsonMultiStreamLoader<PersonRecord>>();
        var sut = new JsonMultiStreamLoader<PersonRecord>
        (
            NewStream,
            new JsonMultiStreamLoaderOptions { SkipItemCount = 1 },
            logger
        );

        await sut.LoadAsync(People.ToAsyncEnumerable());

        Assert.Equal
        (
            new[]
            {
                "Skipped item 1 of 1.",
                "Loaded item 1 to stream 0.",
                "Loaded item 2 to stream 1.",
                "Multi-stream loading completed. Loaded: 2, skipped: 1, streams: 2.",
            },
            logger.Messages.Skip(1).ToArray()
        );
    }



    [Fact]
    public async Task LoadAsync_when_IsDryRun_logs_each_item_with_its_zero_based_stream_index_and_the_completed_counts()
    {
        var logger = new RecordingLogger<JsonMultiStreamLoader<PersonRecord>>();
        var sut = new JsonMultiStreamLoader<PersonRecord>
        (
            NewStream,
            new JsonMultiStreamLoaderOptions { IsDryRun = true },
            logger
        );

        await sut.LoadAsync(People.ToAsyncEnumerable());

        Assert.Equal
        (
            new[]
            {
                "Loaded item 1 to stream 0.",
                "Loaded item 2 to stream 1.",
                "Loaded item 3 to stream 2.",
                "Multi-stream loading completed. Loaded: 3, skipped: 0, streams: 3.",
            },
            logger.Messages.Skip(1).ToArray()
        );
    }



    [Fact]
    public async Task LoadAsync_when_MaximumItemCount_is_reached_logs_ReachedMaximumItemCount()
    {
        var logger = new RecordingLogger<JsonMultiStreamLoader<PersonRecord>>();
        var sut = new JsonMultiStreamLoader<PersonRecord>
        (
            NewStream,
            new JsonMultiStreamLoaderOptions { MaximumItemCount = 2 },
            logger
        );

        await sut.LoadAsync(People.ToAsyncEnumerable());

        Assert.Single
        (
            logger.Entries,
            e => string.Equals(e.EventId.Name, "ReachedMaximumItemCount", StringComparison.Ordinal)
        );
    }



    [Fact]
    public async Task LoadAsync_when_MaximumItemCount_is_not_reached_does_not_log_ReachedMaximumItemCount()
    {
        var logger = new RecordingLogger<JsonMultiStreamLoader<PersonRecord>>();
        var sut = new JsonMultiStreamLoader<PersonRecord>
        (
            NewStream,
            new JsonMultiStreamLoaderOptions { MaximumItemCount = 10 },
            logger
        );

        await sut.LoadAsync(People.ToAsyncEnumerable());

        Assert.DoesNotContain
        (
            logger.Entries,
            e => string.Equals(e.EventId.Name, "ReachedMaximumItemCount", StringComparison.Ordinal)
        );
    }



    [Fact]
    public async Task LoadAsync_when_the_destination_carries_a_null_stream_logs_and_names_the_item_index()
    {
        var logger = new RecordingLogger<JsonMultiStreamLoader<PersonRecord>>();
        var sut = new JsonMultiStreamLoader<PersonRecord>
        (
            _ => new JsonNamedDestination(null!),
            new JsonMultiStreamLoaderOptions(),
            logger
        );

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.LoadAsync(People.ToAsyncEnumerable()));

        Assert.Equal
        (
            ("Destination factory returned a null stream for item at index 0.", true),
            (exception.Message, logger.Messages.Contains("Destination factory returned null or a null stream for item at index 0."))
        );
    }



    [Fact]
    public async Task LoadAsync_flushes_each_destination_stream()
    {
        var streams = new List<FlushCountingStream>();
        var sut = new JsonMultiStreamLoader<PersonRecord>
        (
            _ =>
            {
                var stream = new FlushCountingStream();
                streams.Add(stream);
                return stream;
            },
            new JsonMultiStreamLoaderOptions()
        );

        await sut.LoadAsync(People.ToAsyncEnumerable());

        Assert.All(streams, s => Assert.Equal(1, s.FlushCount));
    }



    [Fact]
    public async Task LoadAsync_when_cancelled_between_items_does_not_open_another_destination()
    {
        using var cts = new CancellationTokenSource();
        var destinations = 0;
        var sut = new JsonMultiStreamLoader<PersonRecord>
        (
            _ =>
            {
                destinations++;
                return new MemoryStream();
            },
            new JsonMultiStreamLoaderOptions()
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.LoadAsync(CancelAfterFirst(cts), cts.Token));

        Assert.Equal(1, destinations);
    }



    [Fact]
    public async Task LoadAsync_when_records_fail_to_serialize_passes_each_ones_one_based_position_to_the_error_policy()
    {
        var itemNumbers = new List<long>();
        var sut = new JsonMultiStreamLoader<LoaderErrorPolicyTests.Node>
        (
            NewStream,
            new JsonMultiStreamLoaderOptions
            {
                SkipItemCount = 1,
                ErrorPolicy = context =>
                {
                    itemNumbers.Add(context.ItemNumber);
                    return ItemErrorAction.Skip;
                },
            }
        );

        await sut.LoadAsync(Nodes().ToAsyncEnumerable());

        // Item 3: 1 loaded + 1 skipped + 0 errors + 1; item 5: 2 loaded + 1 skipped + 1 error + 1.
        Assert.Equal
        (
            new long[] { 3, 5 },
            itemNumbers.ToArray()
        );
    }



    [Fact]
    public async Task LoadAsync_records_loaded_skipped_and_duration_metrics_tagged_with_the_record_type()
    {
        using var metrics = new MetricsRecorder();
        var sut = new JsonMultiStreamLoader<MultiStreamLoaderMetricsRecord>
        (
            NewStream,
            new JsonMultiStreamLoaderOptions { SkipItemCount = 1 }
        );
        var dryRun = new JsonMultiStreamLoader<MultiStreamLoaderMetricsRecord>
        (
            NewStream,
            new JsonMultiStreamLoaderOptions { IsDryRun = true }
        );
        var records = new[] { new MultiStreamLoaderMetricsRecord(), new MultiStreamLoaderMetricsRecord(), new MultiStreamLoaderMetricsRecord() };

        await sut.LoadAsync(records.ToAsyncEnumerable());
        await dryRun.LoadAsync(records.ToAsyncEnumerable());

        // 2 loaded + 3 dry-run loaded; 1 skipped; one duration per run.
        Assert.Equal
        (
            (5L, 1L, 2),
            (
                metrics.Sum("wolfgang.etl.json.items.loaded", typeof(MultiStreamLoaderMetricsRecord)),
                metrics.Sum("wolfgang.etl.json.items.skipped", typeof(MultiStreamLoaderMetricsRecord)),
                metrics.Count("wolfgang.etl.json.operation.duration", typeof(MultiStreamLoaderMetricsRecord))
            )
        );
    }



    internal sealed record MultiStreamLoaderMetricsRecord
    {
        public int Id { get; set; }
    }



    private static JsonMultiStreamLoader<PersonRecord> Create
    (
        string constructor,
        JsonMultiStreamLoaderOptions options,
        RecordingLogger<JsonMultiStreamLoader<PersonRecord>> logger
    )
    {
        Func<PersonRecord, Stream> streams = _ => new MemoryStream();
        Func<PersonRecord, JsonNamedDestination> destinations = p => new JsonNamedDestination(new MemoryStream(), p.FirstName);
        var typeInfo = TestJsonContext.Default.PersonRecord;
        return constructor switch
        {
            "streamFactory" => new JsonMultiStreamLoader<PersonRecord>(streams, logger),
            "destinationFactory" => new JsonMultiStreamLoader<PersonRecord>(destinations, logger),
            "streamFactory+serializerOptions" => new JsonMultiStreamLoader<PersonRecord>(streams, (JsonSerializerOptions?)null, logger),
            "destinationFactory+serializerOptions" => new JsonMultiStreamLoader<PersonRecord>(destinations, (JsonSerializerOptions?)null, logger),
            "streamFactory+options" => new JsonMultiStreamLoader<PersonRecord>(streams, options, logger),
            "streamFactory+typeInfo+options" => new JsonMultiStreamLoader<PersonRecord>(streams, typeInfo, options, logger),
            "destinationFactory+options" => new JsonMultiStreamLoader<PersonRecord>(destinations, options, logger),
            "destinationFactory+typeInfo+options" => new JsonMultiStreamLoader<PersonRecord>(destinations, typeInfo, options, logger),
            "internal streamFactory+options+timer" => new JsonMultiStreamLoader<PersonRecord>(streams, options, new ManualProgressTimer(), logger),
            "internal destinationFactory+options+timer" => new JsonMultiStreamLoader<PersonRecord>(destinations, options, new ManualProgressTimer(), logger),
            "streamFactory+typeInfo" => new JsonMultiStreamLoader<PersonRecord>(streams, typeInfo, logger),
            "destinationFactory+typeInfo" => new JsonMultiStreamLoader<PersonRecord>(destinations, typeInfo, logger),
            // "internal streamFactory+typeInfo+timer"; the theory data names every constructor, so no other value arrives here.
            _ => new JsonMultiStreamLoader<PersonRecord>(streams, typeInfo, new ManualProgressTimer(), logger),
        };
    }



    private static Stream NewStream<T>(T _) => new MemoryStream();



    private static async IAsyncEnumerable<PersonRecord> CancelAfterFirst(CancellationTokenSource cts)
    {
        yield return People[0];
        await Task.Yield();
        cts.Cancel();
        yield return People[1];
    }



    private static IEnumerable<LoaderErrorPolicyTests.Node> Nodes()
    {
        yield return new LoaderErrorPolicyTests.Node { Id = 1 };
        yield return new LoaderErrorPolicyTests.Node { Id = 2 };
        yield return Cyclic(3);
        yield return new LoaderErrorPolicyTests.Node { Id = 4 };
        yield return Cyclic(5);
    }



    private static LoaderErrorPolicyTests.Node Cyclic(int id)
    {
        var node = new LoaderErrorPolicyTests.Node { Id = id };
        node.Next = node;
        return node;
    }



    private sealed class FlushCountingStream : MemoryStream
    {
        public int FlushCount { get; private set; }



        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            FlushCount++;
            return base.FlushAsync(cancellationToken);
        }
    }
}
