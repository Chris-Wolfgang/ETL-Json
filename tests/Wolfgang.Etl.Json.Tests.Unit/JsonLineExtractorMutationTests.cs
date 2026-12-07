using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Wolfgang.Etl.Abstractions;
using Wolfgang.Etl.ErrorPolicies;
using Wolfgang.Etl.Json.Tests.Unit.TestModels;
using Wolfgang.Etl.TestKit.Xunit;
using Xunit;

namespace Wolfgang.Etl.Json.Tests.Unit;

/// <summary>
/// Pins what <see cref="JsonLineExtractor{TRecord}"/> logs, the item number it hands the error policy, the
/// stream it leaves open and the checkpoint offsets it computes from the probe of the stream's head, so the
/// logger and options each constructor receives and the offset arithmetic are observable.
/// </summary>
public class JsonLineExtractorMutationTests
{
    private static readonly PersonRecord[] People =
    {
        new() { FirstName = "Alice", LastName = "Smith", Age = 30 },
        new() { FirstName = "Bob", LastName = "Jones", Age = 25 },
        new() { FirstName = "Carol", LastName = "White", Age = 35 },
    };



    private static readonly string[] Lines = People.Select(p => JsonSerializer.Serialize(p)).ToArray();



    public static TheoryData<string> ConstructorNames => new()
    {
        "path+serializerOptions",
        "stream",
        "stream+serializerOptions",
        "stream+options",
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
            File.WriteAllText(path, string.Join("\n", Lines));
            var logger = new RecordingLogger<JsonLineExtractor<PersonRecord>>();
            using var sut = Create(constructor, path, logger);

            await ExtractAllAsync(sut);

            Assert.Contains
            (
                "Starting JSONL extraction of PersonRecord.",
                logger.Messages
            );
        }
        finally
        {
            File.Delete(path);
        }
    }



    [Fact]
    public async Task ExtractAsync_logs_the_completed_counts_including_the_line_count()
    {
        var logger = new RecordingLogger<JsonLineExtractor<PersonRecord>>();
        var sut = new JsonLineExtractor<PersonRecord>
        (
            Utf8Stream(string.Join("\n", Lines)),
            new JsonLineExtractorOptions { SkipItemCount = 1 },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.Equal
        (
            "JSONL extraction completed. Extracted: 2, skipped: 1, lines: 3.",
            logger.Messages[logger.Messages.Count - 1]
        );
    }



    [Fact]
    public async Task ExtractAsync_when_re_run_on_same_instance_restarts_the_line_count()
    {
        var logger = new RecordingLogger<JsonLineExtractor<PersonRecord>>();
        var stream = Utf8Stream(string.Join("\n", Lines));
        var sut = new JsonLineExtractor<PersonRecord>(stream, logger);

        await ExtractAllAsync(sut);
        stream.Seek(0, SeekOrigin.Begin);
        await ExtractAllAsync(sut);

        Assert.Equal
        (
            "JSONL extraction completed. Extracted: 3, skipped: 0, lines: 3.",
            logger.Messages[logger.Messages.Count - 1]
        );
    }



    [Fact]
    public void CurrentByteOffset_when_checkpointing_is_disabled_names_the_setting_to_enable()
    {
        var sut = new JsonLineExtractor<PersonRecord>(new MemoryStream(), new JsonLineExtractorOptions());

        var exception = Assert.Throws<InvalidOperationException>(() => sut.CurrentByteOffset);

        Assert.Equal
        (
            "Set EnableCheckpointing to true before reading CurrentByteOffset.",
            exception.Message
        );
    }



    [Fact]
    public void Constructor_with_typeInfo_and_options_when_options_set_SerializerOptions_names_the_conflict()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => new JsonLineExtractor<PersonRecord>
            (
                new MemoryStream(),
                TestJsonContext.Default.PersonRecord,
                new JsonLineExtractorOptions { SerializerOptions = new JsonSerializerOptions() }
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
    public void Constructor_with_path_typeInfo_and_options_applies_the_options()
    {
        var path = Path.GetTempFileName();
        try
        {
            using var sut = new JsonLineExtractor<PersonRecord>
            (
                path,
                TestJsonContext.Default.PersonRecord,
                new JsonLineExtractorOptions { EnableCheckpointing = true }
            );

            Assert.True(sut.EnableCheckpointing);
        }
        finally
        {
            File.Delete(path);
        }
    }



    [Fact]
    public void Constructor_with_path_typeInfo_and_null_options_uses_the_defaults()
    {
        var path = Path.GetTempFileName();
        try
        {
            using var sut = new JsonLineExtractor<PersonRecord>
            (
                path,
                TestJsonContext.Default.PersonRecord,
                null
            );

            Assert.False(sut.EnableCheckpointing);
        }
        finally
        {
            File.Delete(path);
        }
    }



    [Fact]
    public void Internal_constructor_with_options_and_timer_applies_the_options()
    {
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new MemoryStream(),
            new JsonLineExtractorOptions { EnableCheckpointing = true },
            new ManualProgressTimer()
        );

        Assert.True(sut.EnableCheckpointing);
    }



    [Fact]
    public async Task ExtractAsync_when_StartByteOffset_is_set_on_a_non_seekable_stream_names_the_requirement()
    {
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new NonSeekableStream(Encoding.UTF8.GetBytes(string.Join("\n", Lines))),
            new JsonLineExtractorOptions { StartByteOffset = 1 }
        );

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ExtractAllAsync(sut));

        Assert.Equal
        (
            "Stream must be seekable when StartByteOffset is greater than zero.",
            exception.Message
        );
    }



    [Fact]
    public async Task ExtractAsync_when_lines_are_malformed_passes_each_ones_one_based_position_to_the_error_policy()
    {
        var itemNumbers = new List<long>();
        var sut = new JsonLineExtractor<PersonRecord>
        (
            Utf8Stream($"{Lines[0]}\nnot-json\n{Lines[1]}\nnot-json\n"),
            new JsonLineExtractorOptions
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

        // Line 2: 0 extracted + 1 skipped + 0 errors + 1; line 4: 1 extracted + 1 skipped + 1 error + 1.
        Assert.Equal
        (
            new long[] { 2, 4 },
            itemNumbers.ToArray()
        );
    }



    [Fact]
    public async Task ExtractAsync_when_a_malformed_line_is_skipped_does_not_log_it_as_deserialized_to_null()
    {
        var logger = new RecordingLogger<JsonLineExtractor<PersonRecord>>();
        var sut = new JsonLineExtractor<PersonRecord>
        (
            Utf8Stream($"not-json\n{Lines[0]}\n"),
            new JsonLineExtractorOptions { ErrorPolicy = ItemErrorPolicy.Skip },
            logger
        );

        await ExtractAllAsync(sut);

        Assert.DoesNotContain
        (
            logger.Entries,
            e => string.Equals(e.EventId.Name, "LineDeserializedToNull", StringComparison.Ordinal)
        );
    }



    [Fact]
    public void Dispose_when_the_caller_owns_the_stream_leaves_it_open()
    {
        var stream = Utf8Stream(string.Join("\n", Lines));
        var sut = new JsonLineExtractor<PersonRecord>(stream, new JsonLineExtractorOptions());

        sut.Dispose();

        Assert.True(stream.CanRead);
    }



    [Fact]
    public async Task ExtractAsync_when_resuming_on_a_caller_stream_leaves_it_open()
    {
        var stream = Utf8Stream(string.Join("\n", Lines));
        var sut = new JsonLineExtractor<PersonRecord>
        (
            stream,
            new JsonLineExtractorOptions { StartByteOffset = Lines[0].Length + 1 }
        );

        await ExtractAllAsync(sut);

        Assert.True(stream.CanRead);
    }



    [Fact]
    public async Task ExtractAsync_when_resuming_counts_the_offset_from_StartByteOffset()
    {
        var start = Lines[0].Length + 1;
        var sut = new JsonLineExtractor<PersonRecord>
        (
            Utf8Stream(string.Join("\n", Lines)),
            new JsonLineExtractorOptions { StartByteOffset = start, EnableCheckpointing = true }
        );

        var offset = await OffsetAfterFirstItemAsync(sut);

        Assert.Equal(start + Lines[1].Length + 1, offset);
    }



    [Fact]
    public async Task ExtractAsync_when_a_seekable_stream_holds_only_a_UTF16_byte_order_mark_yields_nothing()
    {
        // Two bytes are too few for the four-byte UTF-32 LE mark, whose first two bytes are the same FF FE.
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new MemoryStream(Encoding.Unicode.GetPreamble()),
            new JsonLineExtractorOptions { EnableCheckpointing = true }
        );

        var items = await ExtractAllAsync(sut);

        Assert.Empty(items);
    }



    [Fact]
    public async Task ExtractAsync_when_resuming_decodes_from_the_offset_with_the_encoding_of_the_head()
    {
        // The head is UTF-8. The bytes at the resume offset look like a UTF-16 LE byte-order mark and line;
        // they are still read as UTF-8, where they are not valid JSON.
        var head = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Lines[0] + "\n")).ToArray();
        var bytes = head.Concat(Encoding.Unicode.GetPreamble()).Concat(Encoding.Unicode.GetBytes(Lines[1])).ToArray();
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new MemoryStream(bytes),
            new JsonLineExtractorOptions { StartByteOffset = head.Length }
        );

        await Assert.ThrowsAnyAsync<JsonException>(() => ExtractAllAsync(sut));
    }



    [Fact]
    public async Task ExtractAsync_when_an_explicit_Encoding_is_set_does_not_switch_to_the_streams_byte_order_mark()
    {
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(Lines[0])).ToArray();
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new MemoryStream(bytes),
            new JsonLineExtractorOptions { Encoding = Encoding.UTF8, ErrorPolicy = ItemErrorPolicy.Skip }
        );

        var items = await ExtractAllAsync(sut);

        // Decoded as UTF-8, the UTF-16 bytes are not JSON; a reader that honoured the BOM would extract Alice.
        Assert.Empty(items);
    }



    [Fact]
    public async Task ExtractAsync_on_a_non_seekable_stream_sizes_each_line_with_the_explicit_Encoding()
    {
        var bytes = Encoding.Unicode.GetBytes(string.Join("\n", Lines));
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new NonSeekableStream(bytes),
            new JsonLineExtractorOptions { Encoding = Encoding.Unicode, EnableCheckpointing = true }
        );

        var offset = await OffsetAfterFirstItemAsync(sut);

        // A non-seekable stream assumes a one-byte terminator; the line itself is two bytes per char in UTF-16.
        Assert.Equal((2 * Lines[0].Length) + 1, offset);
    }



    [Fact]
    public async Task ExtractAsync_after_the_caller_read_a_header_probes_from_the_current_position()
    {
        const string header = "header\n";
        var preamble = Encoding.UTF8.GetPreamble();
        var bytes = preamble.Concat(Encoding.UTF8.GetBytes(header + string.Join("\n", Lines))).ToArray();
        var stream = new MemoryStream(bytes);
        var position = preamble.Length + header.Length;
        stream.Position = position;
        var sut = new JsonLineExtractor<PersonRecord>
        (
            stream,
            new JsonLineExtractorOptions { EnableCheckpointing = true }
        );

        var offset = await OffsetAfterFirstItemAsync(sut);

        // The byte-order mark lies before the reader's start, so it is not counted a second time.
        Assert.Equal(position + Lines[0].Length + 1, offset);
    }



    [Fact]
    public async Task ExtractAsync_when_the_stream_is_longer_than_the_probe_counts_its_byte_order_mark()
    {
        var preamble = Encoding.UTF8.GetPreamble();
        var lines = Enumerable.Repeat(Lines[0], 2000).ToArray();
        var bytes = preamble.Concat(Encoding.UTF8.GetBytes(string.Join("\n", lines))).ToArray();
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new MemoryStream(bytes),
            new JsonLineExtractorOptions { EnableCheckpointing = true }
        );

        var offset = await OffsetAfterFirstItemAsync(sut);

        Assert.Equal(preamble.Length + Lines[0].Length + 1, offset);
    }



    [Fact]
    public async Task ExtractAsync_when_the_first_line_is_blank_sizes_the_terminator_from_it()
    {
        var sut = new JsonLineExtractor<PersonRecord>
        (
            Utf8Stream($"\n{Lines[0]}\n{Lines[1]}"),
            new JsonLineExtractorOptions { EnableCheckpointing = true }
        );

        var offset = await OffsetAfterFirstItemAsync(sut);

        Assert.Equal(1 + Lines[0].Length + 1, offset);
    }



    [Fact]
    public async Task ExtractAsync_when_an_explicit_Encoding_finds_no_byte_order_mark_counts_none()
    {
        var sut = new JsonLineExtractor<PersonRecord>
        (
            Utf8Stream(string.Join("\n", Lines)),
            new JsonLineExtractorOptions { Encoding = Encoding.UTF8, EnableCheckpointing = true }
        );

        var offset = await OffsetAfterFirstItemAsync(sut);

        Assert.Equal(Lines[0].Length + 1, offset);
    }



    [Fact]
    public async Task ExtractAsync_when_the_stream_is_only_a_byte_order_mark_counts_it()
    {
        var preamble = Encoding.UTF8.GetPreamble();
        var sut = new JsonLineExtractor<PersonRecord>
        (
            new MemoryStream(preamble),
            new JsonLineExtractorOptions { EnableCheckpointing = true }
        );

        await ExtractAllAsync(sut);

        Assert.Equal(preamble.Length, sut.CurrentByteOffset);
    }



    [Fact]
    public async Task ExtractAsync_records_extracted_skipped_and_duration_metrics_tagged_with_the_record_type()
    {
        using var metrics = new MetricsRecorder();
        var sut = new JsonLineExtractor<LineExtractorMetricsRecord>
        (
            Utf8Stream("{\"Id\":1}\n{\"Id\":2}\n{\"Id\":3}"),
            new JsonLineExtractorOptions { SkipItemCount = 1 }
        );

        await foreach (var _ in sut.ExtractAsync())
        {
        }

        Assert.Equal
        (
            (2L, 1L, 1),
            (
                metrics.Sum("wolfgang.etl.json.items.extracted", typeof(LineExtractorMetricsRecord)),
                metrics.Sum("wolfgang.etl.json.items.skipped", typeof(LineExtractorMetricsRecord)),
                metrics.Count("wolfgang.etl.json.operation.duration", typeof(LineExtractorMetricsRecord))
            )
        );
    }



    internal sealed record LineExtractorMetricsRecord
    {
        public int Id { get; set; }
    }



    private static JsonLineExtractor<PersonRecord> Create
    (
        string constructor,
        string path,
        RecordingLogger<JsonLineExtractor<PersonRecord>> logger
    ) =>
        constructor switch
        {
            "path+serializerOptions" => new JsonLineExtractor<PersonRecord>(path, (JsonSerializerOptions?)null, logger),
            "stream" => new JsonLineExtractor<PersonRecord>(OpenRead(path), logger),
            "stream+serializerOptions" => new JsonLineExtractor<PersonRecord>(OpenRead(path), (JsonSerializerOptions?)null, logger),
            "stream+options" => new JsonLineExtractor<PersonRecord>(OpenRead(path), new JsonLineExtractorOptions(), logger),
            "stream+typeInfo+options" => new JsonLineExtractor<PersonRecord>(OpenRead(path), TestJsonContext.Default.PersonRecord, new JsonLineExtractorOptions(), logger),
            "path+typeInfo+options" => new JsonLineExtractor<PersonRecord>(path, TestJsonContext.Default.PersonRecord, new JsonLineExtractorOptions(), logger),
            "path+options" => new JsonLineExtractor<PersonRecord>(path, new JsonLineExtractorOptions(), logger),
            "internal stream+options+timer" => new JsonLineExtractor<PersonRecord>(OpenRead(path), new JsonLineExtractorOptions(), new ManualProgressTimer(), logger),
            "stream+typeInfo" => new JsonLineExtractor<PersonRecord>(OpenRead(path), TestJsonContext.Default.PersonRecord, logger),
            // "internal stream+typeInfo+timer"; the theory data names every constructor, so no other value arrives here.
            _ => new JsonLineExtractor<PersonRecord>(OpenRead(path), TestJsonContext.Default.PersonRecord, new ManualProgressTimer(), logger),
        };



    // Read into memory so the temporary file is not held open by a stream the extractor does not own.
    private static MemoryStream OpenRead(string path) => new(File.ReadAllBytes(path));



    private static MemoryStream Utf8Stream(string content) => new(Encoding.UTF8.GetBytes(content));



    private static async Task<List<PersonRecord>> ExtractAllAsync(JsonLineExtractor<PersonRecord> sut)
    {
        var items = new List<PersonRecord>();
        await foreach (var item in sut.ExtractAsync())
        {
            items.Add(item);
        }

        return items;
    }



    private static async Task<long> OffsetAfterFirstItemAsync(JsonLineExtractor<PersonRecord> sut)
    {
        var enumerator = sut.ExtractAsync().GetAsyncEnumerator();
        try
        {
            Assert.True(await enumerator.MoveNextAsync());
            return sut.CurrentByteOffset;
        }
        finally
        {
            await enumerator.DisposeAsync();
        }
    }



    // Reports itself non-seekable; the extractor checks CanSeek before it touches Length or Position.
    private sealed class NonSeekableStream : MemoryStream
    {
        internal NonSeekableStream(byte[] bytes)
            : base(bytes)
        {
        }



        public override bool CanSeek => false;
    }
}
