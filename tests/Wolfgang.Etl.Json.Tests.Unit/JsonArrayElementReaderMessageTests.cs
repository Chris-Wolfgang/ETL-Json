using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Etl.Json.Tests.Unit.TestModels;
using Xunit;

namespace Wolfgang.Etl.Json.Tests.Unit;

/// <summary>
/// Pins the message <see cref="JsonArrayElementReader{TRecord}"/> gives when the document's root is not an array,
/// read from a stream that can neither seek nor report a position.
/// </summary>
public class JsonArrayElementReaderMessageTests
{
    [Fact]
    public async Task ReadAsync_when_the_root_is_not_an_array_names_the_record_type_and_the_root_token()
    {
        using var stream = new NonSeekableStream(Encoding.UTF8.GetBytes("{}"));
        var sut = new JsonArrayElementReader<PersonRecord>(stream, TestJsonContext.Default.PersonRecord);

        var exception = await Assert.ThrowsAsync<JsonException>
        (
            async () => await sut.ReadAsync(CancellationToken.None).ToListAsync()
        );

        Assert.Equal
        (
            $"The JSON value could not be converted to an array of {typeof(PersonRecord)}: the root token is StartObject, not StartArray.",
            exception.Message
        );
    }



    [Fact]
    public void NonSeekableStream_has_no_position_to_read_or_set()
    {
        using var stream = new NonSeekableStream(new byte[1]);

        Assert.Equal
        (
            (typeof(NotSupportedException), typeof(NotSupportedException)),
            (
                ExceptionTypeOf(stream, static s => _ = s.Position),
                ExceptionTypeOf(stream, static s => s.Position = 0)
            )
        );
    }



    // Passes the stream in rather than capturing it, so no closure can outlive the using scope.
    private static Type? ExceptionTypeOf(Stream stream, Action<Stream> action)
    {
        return Record.Exception(() => action(stream))?.GetType();
    }



    // A stream that cannot seek is read element by element, which is where the root token is checked.
    private sealed class NonSeekableStream : MemoryStream
    {
        public NonSeekableStream(byte[] bytes)
            : base(bytes)
        {
        }



        public override bool CanSeek => false;



        // A real non-seekable stream has no position either; the reader must not ask for one.
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
    }
}
