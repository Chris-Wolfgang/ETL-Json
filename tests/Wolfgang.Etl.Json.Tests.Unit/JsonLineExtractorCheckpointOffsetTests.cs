using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Wolfgang.Etl.ErrorPolicies;
using Wolfgang.Etl.Json.Tests.Unit.TestModels;
using Xunit;

namespace Wolfgang.Etl.Json.Tests.Unit;

/// <summary>
/// <see cref="JsonLineExtractor{TRecord}.CurrentByteOffset"/> must be an absolute, valid position in the stream
/// at the moment each item is yielded, even for a stream the caller already advanced and for a final line
/// without a terminator.
/// </summary>
public class JsonLineExtractorCheckpointOffsetTests
{
    private const string Header = "HEADER\n";
    private const string Line1 = "{\"FirstName\":\"A\",\"LastName\":\"B\",\"Age\":1}";
    private const string Line2 = "{\"FirstName\":\"C\",\"LastName\":\"D\",\"Age\":2}";



    [Fact]
    public async Task CurrentByteOffset_when_stream_is_pre_positioned_is_absolute_and_resumable()
    {
        var bytes = Encoding.UTF8.GetBytes(Header + Line1 + "\n" + Line2 + "\n");
        using var stream = new MemoryStream(bytes);
        stream.Position = Header.Length;

        var first = new JsonLineExtractor<PersonRecord>(stream, new JsonLineExtractorOptions { EnableCheckpointing = true, MaximumItemCount = 1 });
        var offsets = new List<long>();
        await foreach (var _ in first.ExtractAsync())
        {
            offsets.Add(first.CurrentByteOffset);
        }

        Assert.Equal(new long[] { Header.Length + Line1.Length + 1 }, offsets);

        var resumed = new JsonLineExtractor<PersonRecord>(stream, new JsonLineExtractorOptions { StartByteOffset = offsets[0] });
        var items = await resumed.ExtractAsync().ToListAsync();

        Assert.Equal(2, Assert.Single(items).Age);
    }



    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CurrentByteOffset_when_resuming_at_a_line_that_starts_with_U_FEFF_counts_its_bytes(bool explicitEncoding)
    {
        // Only the head of the stream carries a byte-order mark. At the resume offset, EF BB BF is a U+FEFF
        // character in the line, which is not valid JSON there (as in a fresh run), so the error policy skips
        // the line; the checkpoint after the next line must still be the end of the stream.
        var head = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Line1 + "\n")).ToArray();
        var bytes = head.Concat(Encoding.UTF8.GetBytes("\uFEFF" + Line2 + "\n" + Line1 + "\n")).ToArray();
        using var stream = new MemoryStream(bytes);
        var sut = new JsonLineExtractor<PersonRecord>
        (
            stream,
            new JsonLineExtractorOptions
            {
                StartByteOffset = head.Length,
                EnableCheckpointing = true,
                ErrorPolicy = ItemErrorPolicy.Skip,
                Encoding = explicitEncoding ? Encoding.UTF8 : null,
            }
        );

        var offsets = new List<long>();
        await foreach (var _ in sut.ExtractAsync())
        {
            offsets.Add(sut.CurrentByteOffset);
        }

        Assert.Equal(new long[] { bytes.Length }, offsets);
    }



    [Theory]
    [InlineData("utf-16LE")]
    [InlineData("utf-16BE")]
    [InlineData("utf-32LE")]
    [InlineData("utf-32BE")]
    public async Task CurrentByteOffset_when_resuming_in_UTF16_or_UTF32_at_a_line_that_starts_with_U_FEFF_counts_its_bytes(string name)
    {
        // As above, for the encodings whose preamble the resume reader must also drop: at the resume offset the
        // encoded U+FEFF is content, so the reader must not skip it as a byte-order mark.
        Encoding encoding = name switch
        {
            "utf-16LE" => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            "utf-16BE" => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            "utf-32LE" => new UTF32Encoding(bigEndian: false, byteOrderMark: true),
            _ => new UTF32Encoding(bigEndian: true, byteOrderMark: true),
        };
        var head = encoding.GetPreamble().Concat(encoding.GetBytes(Line1 + "\n")).ToArray();
        var bytes = head.Concat(encoding.GetBytes("﻿" + Line2 + "\n" + Line1 + "\n")).ToArray();
        using var stream = new MemoryStream(bytes);
        var sut = new JsonLineExtractor<PersonRecord>
        (
            stream,
            new JsonLineExtractorOptions
            {
                StartByteOffset = head.Length,
                EnableCheckpointing = true,
                ErrorPolicy = ItemErrorPolicy.Skip,
                Encoding = encoding,
            }
        );

        var offsets = new List<long>();
        await foreach (var _ in sut.ExtractAsync())
        {
            offsets.Add(sut.CurrentByteOffset);
        }

        Assert.Equal(new long[] { bytes.Length }, offsets);
    }



    [Theory]
    [InlineData("utf-16LE")]
    [InlineData("utf-16BE")]
    [InlineData("utf-32LE")]
    [InlineData("utf-32BE")]
    [InlineData("utf-8-strict")]
    [InlineData("us-ascii")]
    public async Task ExtractAsync_when_resuming_in_an_encoding_reads_the_next_line_and_counts_its_bytes(string name)
    {
        var encoding = name switch
        {
            "utf-16LE" => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            "utf-16BE" => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            "utf-32LE" => new UTF32Encoding(bigEndian: false, byteOrderMark: true),
            "utf-32BE" => new UTF32Encoding(bigEndian: true, byteOrderMark: true),
            "utf-8-strict" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true),
            _ => Encoding.ASCII,
        };
        var head = encoding.GetPreamble().Concat(encoding.GetBytes(Line1 + "\n")).ToArray();
        var bytes = head.Concat(encoding.GetBytes(Line2 + "\n")).ToArray();
        using var stream = new MemoryStream(bytes);
        var sut = new JsonLineExtractor<PersonRecord>
        (
            stream,
            new JsonLineExtractorOptions { StartByteOffset = head.Length, EnableCheckpointing = true, Encoding = encoding }
        );

        var offsets = new List<long>();
        var ages = new List<int>();
        await foreach (var item in sut.ExtractAsync())
        {
            ages.Add(item.Age);
            offsets.Add(sut.CurrentByteOffset);
        }

        Assert.Equal(new[] { 2 }, ages);
        Assert.Equal(new long[] { bytes.Length }, offsets);
    }



    [Fact]
    public async Task CurrentByteOffset_when_last_line_has_no_terminator_never_passes_the_end_inside_the_loop()
    {
        var bytes = Encoding.UTF8.GetBytes(Line1 + "\n" + Line2);
        using var stream = new MemoryStream(bytes);

        var sut = new JsonLineExtractor<PersonRecord>(stream, new JsonLineExtractorOptions { EnableCheckpointing = true });
        var offsets = new List<long>();
        await foreach (var _ in sut.ExtractAsync())
        {
            offsets.Add(sut.CurrentByteOffset);
        }

        Assert.Equal(new long[] { Line1.Length + 1, bytes.Length }, offsets);
        Assert.Equal(bytes.Length, sut.CurrentByteOffset);
    }
}
