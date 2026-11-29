using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Wolfgang.Etl.Abstractions;
using Wolfgang.Etl.Json.Tests.Unit.TestModels;
using Wolfgang.Etl.TestKit.Xunit;
using Xunit;

namespace Wolfgang.Etl.Json.Tests.Unit;

/// <summary>
/// Pins what <see cref="JsonSingleStreamExtractor{TRecord}"/> logs and measures, the item number it hands the
/// error policy and the caller's stream it leaves open, so the logger each constructor receives and the
/// log, metric and cleanup calls in the extraction loop are observable.
/// </summary>
public class JsonSingleStreamExtractorMutationTests
{
    private static readonly PersonRecord[] People =
    {
        new() { FirstName = "Alice", LastName = "Smith", Age = 30 },
        new() { FirstName = "Bob", LastName = "Jones", Age = 25 },
        new() { FirstName = "Carol", LastName = "White", Age = 35 },
    };



    private static readonly string PeopleJson = JsonSerializer.Serialize(People);



    public static TheoryData<string> ConstructorNames => new()
    {
        "path+serializerOptions",
        "stream",
        "stream+serializerOptions",
        "stream+typeInfo+options",
        "path+typeInfo+options",
        "path+options",
        "internal stream+options+timer",
        "stream+typeInfo",
        "internal stream+typeInfo+timer",
    };



    [Theory]
    [MemberData(nameof(ConstructorNames))]
    public async Task ExtractAsync_logs_through_the_logger_each_constructor_receives(string constructor)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, PeopleJson);
            var logger = new RecordingLogger<JsonSingleStreamExtractor<PersonRecord>>();
            using var sut = Create(constructor, path, logger);

            await ExtractAllAsync(sut);

            Assert.Contains
            (
                "Starting JSON single-stream extraction of PersonRecord.",
                logger.Messages
            );
        }
        finally
        {
            File.Delete(path);
        }
    }



    [Fact]
    public async Task ExtractAsync_logs_each_extracted_item()
    {
        var logger = new RecordingLogger<JsonSingleStreamExtractor<PersonRecord>>();
        var sut = new JsonSingleStreamExtractor<PersonRecord>(Utf8Stream(PeopleJson), logger);

        await ExtractAllAsync(sut);

        Assert.Equal
        (
            new[] { "Extracted item 1.", "Extracted item 2.", "Extracted item 3." },
            logger.Messages.Where(m => m.StartsWith("Extracted item", StringComparison.Ordinal)).ToArray()
        );
    }



    [Fact]
    public async Task ExtractAsync_when_items_are_skipped_logs_each_skipped_item()
    {
        var logger = new RecordingLogger<JsonSingleStreamExtractor<PersonRecord>>();
        var sut = new JsonSingleStreamExtractor<PersonRecord>
        (
            Utf8Stream(PeopleJson),
            new JsonSingleStreamExtractorOptions { SkipItemCount = 2 },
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
    public async Task ExtractAsync_when_MaximumItemCount_is_reached_logs_ReachedMaximumItemCount()
    {
        var logger = new RecordingLogger<JsonSingleStreamExtractor<PersonRecord>>();
        var sut = new JsonSingleStreamExtractor<PersonRecord>
        (
            Utf8Stream(PeopleJson),
            new JsonSingleStreamExtractorOptions { MaximumItemCount = 2 },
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
        var logger = new RecordingLogger<JsonSingleStreamExtractor<PersonRecord>>();
        var sut = new JsonSingleStreamExtractor<PersonRecord>
        (
            Utf8Stream(PeopleJson),
            new JsonSingleStreamExtractorOptions { MaximumItemCount = 10 },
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
    public async Task ExtractAsync_records_extracted_skipped_and_duration_metrics_tagged_with_the_record_type()
    {
        using var metrics = new MetricsRecorder();
        var sut = new JsonSingleStreamExtractor<SingleStreamMetricsRecord>
        (
            Utf8Stream("[{\"Id\":1},{\"Id\":2},{\"Id\":3}]"),
            new JsonSingleStreamExtractorOptions { SkipItemCount = 1 }
        );

        await foreach (var _ in sut.ExtractAsync())
        {
        }

        Assert.Equal
        (
            (2L, 1L, 1),
            (
                metrics.Sum("wolfgang.etl.json.items.extracted", typeof(SingleStreamMetricsRecord)),
                metrics.Sum("wolfgang.etl.json.items.skipped", typeof(SingleStreamMetricsRecord)),
                metrics.Count("wolfgang.etl.json.operation.duration", typeof(SingleStreamMetricsRecord))
            )
        );
    }



    [Fact]
    public async Task ExtractAsync_when_an_element_is_malformed_passes_its_one_based_position_to_the_error_policy()
    {
        var itemNumbers = new List<long>();
        var sut = new JsonSingleStreamExtractor<PersonRecord>
        (
            Utf8Stream("[{\"FirstName\":\"A\"},{\"FirstName\":\"B\"},{\"FirstName\":5}]"),
            new JsonSingleStreamExtractorOptions
            {
                SkipItemCount = 1,
                ErrorPolicy = context =>
                {
                    itemNumbers.Add(context.ItemNumber);
                    return ItemErrorAction.Skip;
                },
            }
        );

        await ExtractAllAsync(sut);

        // 1 extracted + 1 skipped + 0 errors + 1.
        Assert.Equal
        (
            new long[] { 3 },
            itemNumbers.ToArray()
        );
    }



    [Fact]
    public void Constructor_with_typeInfo_and_options_when_options_set_SerializerOptions_names_the_conflict()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => new JsonSingleStreamExtractor<PersonRecord>
            (
                new MemoryStream(),
                TestJsonContext.Default.PersonRecord,
                new JsonSingleStreamExtractorOptions { SerializerOptions = new JsonSerializerOptions() }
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
    public async Task Constructor_with_path_typeInfo_and_null_options_uses_the_defaults()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, PeopleJson);
            using var sut = new JsonSingleStreamExtractor<PersonRecord>
            (
                path,
                TestJsonContext.Default.PersonRecord,
                (JsonSingleStreamExtractorOptions?)null
            );

            var items = await ExtractAllAsync(sut);

            Assert.Equal(People, items);
        }
        finally
        {
            File.Delete(path);
        }
    }



    [Fact]
    public async Task ExtractAsync_when_the_caller_owns_the_stream_leaves_it_open()
    {
        var stream = Utf8Stream(PeopleJson);
        var sut = new JsonSingleStreamExtractor<PersonRecord>(stream, new JsonSingleStreamExtractorOptions());

        await ExtractAllAsync(sut);

        Assert.True(stream.CanRead);
    }



    [Fact]
    public void Dispose_when_the_caller_owns_the_stream_leaves_it_open()
    {
        var stream = Utf8Stream(PeopleJson);
        var sut = new JsonSingleStreamExtractor<PersonRecord>(stream, new JsonSingleStreamExtractorOptions());

        sut.Dispose();

        Assert.True(stream.CanRead);
    }



    internal sealed record SingleStreamMetricsRecord
    {
        public int Id { get; set; }
    }



    private static JsonSingleStreamExtractor<PersonRecord> Create
    (
        string constructor,
        string path,
        RecordingLogger<JsonSingleStreamExtractor<PersonRecord>> logger
    ) =>
        constructor switch
        {
            "path+serializerOptions" => new JsonSingleStreamExtractor<PersonRecord>(path, (JsonSerializerOptions?)null, logger),
            "stream" => new JsonSingleStreamExtractor<PersonRecord>(OpenRead(path), logger),
            "stream+serializerOptions" => new JsonSingleStreamExtractor<PersonRecord>(OpenRead(path), (JsonSerializerOptions?)null, logger),
            "stream+typeInfo+options" => new JsonSingleStreamExtractor<PersonRecord>(OpenRead(path), TestJsonContext.Default.PersonRecord, new JsonSingleStreamExtractorOptions(), logger),
            "path+typeInfo+options" => new JsonSingleStreamExtractor<PersonRecord>(path, TestJsonContext.Default.PersonRecord, new JsonSingleStreamExtractorOptions(), logger),
            "path+options" => new JsonSingleStreamExtractor<PersonRecord>(path, new JsonSingleStreamExtractorOptions(), logger),
            "internal stream+options+timer" => new JsonSingleStreamExtractor<PersonRecord>(OpenRead(path), new JsonSingleStreamExtractorOptions(), new ManualProgressTimer(), logger),
            "stream+typeInfo" => new JsonSingleStreamExtractor<PersonRecord>(OpenRead(path), TestJsonContext.Default.PersonRecord, logger),
            // "internal stream+typeInfo+timer"; the theory data names every constructor, so no other value arrives here.
            _ => new JsonSingleStreamExtractor<PersonRecord>(OpenRead(path), TestJsonContext.Default.PersonRecord, new ManualProgressTimer(), logger),
        };



    // Read into memory so the temporary file is not held open by a stream the extractor does not own.
    private static MemoryStream OpenRead(string path) => new(File.ReadAllBytes(path));



    private static MemoryStream Utf8Stream(string content) => new(Encoding.UTF8.GetBytes(content));



    private static async Task<List<PersonRecord>> ExtractAllAsync(JsonSingleStreamExtractor<PersonRecord> sut)
    {
        var items = new List<PersonRecord>();
        await foreach (var item in sut.ExtractAsync())
        {
            items.Add(item);
        }

        return items;
    }
}
