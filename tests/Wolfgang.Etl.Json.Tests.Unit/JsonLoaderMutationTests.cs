using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Wolfgang.Etl.Abstractions;
using Wolfgang.Etl.Json.Tests.Unit.TestModels;
using Wolfgang.Etl.TestKit.Xunit;
using Xunit;

namespace Wolfgang.Etl.Json.Tests.Unit;

/// <summary>
/// Pins the <see cref="JsonLineLoader{TRecord}"/> and <see cref="JsonSingleStreamLoader{TRecord}"/> behaviour the
/// logging tests leave unobserved: the options the internal constructors apply, the metrics and their record-type
/// tag, the item number after an earlier error, the cancellation check before each item, and when the single-stream
/// loader writes and flushes the destination.
/// </summary>
public class JsonLoaderMutationTests
{
    private static readonly PersonRecord[] People =
    {
        new() { FirstName = "Alice", LastName = "Smith", Age = 30 },
        new() { FirstName = "Bob", LastName = "Jones", Age = 25 },
        new() { FirstName = "Carol", LastName = "White", Age = 35 },
    };



    [Fact]
    public void JsonLineLoader_internal_constructor_with_options_and_timer_applies_the_options()
    {
        var sut = new JsonLineLoader<PersonRecord>
        (
            new MemoryStream(),
            new JsonLineLoaderOptions { IsDryRun = true },
            new ManualProgressTimer()
        );

        Assert.True(sut.IsDryRun);
    }



    [Fact]
    public void JsonSingleStreamLoader_internal_constructor_with_options_and_timer_applies_the_options()
    {
        var sut = new JsonSingleStreamLoader<PersonRecord>
        (
            new MemoryStream(),
            new JsonSingleStreamLoaderOptions { IsDryRun = true },
            new ManualProgressTimer()
        );

        Assert.True(sut.IsDryRun);
    }



    [Fact]
    public async Task JsonLineLoader_LoadAsync_records_a_skipped_metric_tagged_with_the_record_type()
    {
        using var metrics = new MetricsRecorder();
        var sut = new JsonLineLoader<LineLoaderMetricsRecord>
        (
            new MemoryStream(),
            new JsonLineLoaderOptions { SkipItemCount = 2 }
        );

        await sut.LoadAsync(MetricsRecords<LineLoaderMetricsRecord>().ToAsyncEnumerable());

        Assert.Equal(2L, metrics.Sum("wolfgang.etl.json.items.skipped", typeof(LineLoaderMetricsRecord)));
    }



    [Fact]
    public async Task JsonSingleStreamLoader_LoadAsync_records_loaded_skipped_and_duration_metrics_tagged_with_the_record_type()
    {
        using var metrics = new MetricsRecorder();
        var sut = new JsonSingleStreamLoader<SingleStreamLoaderMetricsRecord>
        (
            new MemoryStream(),
            new JsonSingleStreamLoaderOptions { SkipItemCount = 1 }
        );

        await sut.LoadAsync(MetricsRecords<SingleStreamLoaderMetricsRecord>().ToAsyncEnumerable());

        Assert.Equal
        (
            (2L, 1L, 1),
            (
                metrics.Sum("wolfgang.etl.json.items.loaded", typeof(SingleStreamLoaderMetricsRecord)),
                metrics.Sum("wolfgang.etl.json.items.skipped", typeof(SingleStreamLoaderMetricsRecord)),
                metrics.Count("wolfgang.etl.json.operation.duration", typeof(SingleStreamLoaderMetricsRecord))
            )
        );
    }



    [Fact]
    public async Task JsonLineLoader_LoadAsync_after_an_earlier_error_counts_it_in_the_next_item_number()
    {
        var itemNumbers = new List<long>();
        var sut = new JsonLineLoader<LoaderErrorPolicyTests.Node>
        (
            new MemoryStream(),
            new JsonLineLoaderOptions { ErrorPolicy = RecordItemNumber(itemNumbers) }
        );

        await sut.LoadAsync(Nodes().ToAsyncEnumerable());

        // Item 2: 1 loaded + 0 skipped + 0 errors + 1; item 4: 2 loaded + 0 skipped + 1 error + 1.
        Assert.Equal
        (
            new long[] { 2, 4 },
            itemNumbers.ToArray()
        );
    }



    [Fact]
    public async Task JsonSingleStreamLoader_LoadAsync_after_an_earlier_error_counts_it_in_the_next_item_number()
    {
        var itemNumbers = new List<long>();
        var sut = new JsonSingleStreamLoader<LoaderErrorPolicyTests.Node>
        (
            new MemoryStream(),
            new JsonSingleStreamLoaderOptions { ErrorPolicy = RecordItemNumber(itemNumbers) }
        );

        await sut.LoadAsync(Nodes().ToAsyncEnumerable());

        Assert.Equal
        (
            new long[] { 2, 4 },
            itemNumbers.ToArray()
        );
    }



    [Fact]
    public async Task JsonLineLoader_LoadAsync_when_cancelled_between_items_does_not_write_the_next_one()
    {
        using var cts = new CancellationTokenSource();
        var stream = new TokenIgnoringStream();
        var sut = new JsonLineLoader<PersonRecord>(stream, new JsonLineLoaderOptions());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.LoadAsync(CancelAfterFirst(cts), cts.Token));

        // The stream ignores the token, so only the loader's own check keeps the second record out.
        Assert.Single
        (
            Encoding.UTF8.GetString(stream.ToArray()).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
        );
    }



    [Fact]
    public async Task JsonSingleStreamLoader_LoadAsync_writes_to_the_stream_before_the_source_completes()
    {
        var stream = new MemoryStream();
        var sut = new JsonSingleStreamLoader<PersonRecord>(stream, new JsonSingleStreamLoaderOptions());
        var lengthBeforeLastItem = -1L;

        await sut.LoadAsync(ManyPeople(2000, () => lengthBeforeLastItem = stream.Length));

        // 2000 records exceed the 32 KiB buffer, so part of the array reaches the stream before the end.
        Assert.True(lengthBeforeLastItem > 0);
    }



    [Fact]
    public async Task JsonSingleStreamLoader_LoadAsync_flushes_the_stream_after_the_array()
    {
        var stream = new FlushCountingStream();
        var sut = new JsonSingleStreamLoader<PersonRecord>(stream, new JsonSingleStreamLoaderOptions());

        await sut.LoadAsync(People.ToAsyncEnumerable());

        Assert.Equal(1, stream.FlushCount);
    }



    internal sealed record LineLoaderMetricsRecord
    {
        public int Id { get; set; }
    }



    internal sealed record SingleStreamLoaderMetricsRecord
    {
        public int Id { get; set; }
    }



    private static T[] MetricsRecords<T>()
        where T : new() =>
        new[] { new T(), new T(), new T() };



    private static Func<ItemErrorContext, ItemErrorAction> RecordItemNumber(List<long> itemNumbers) =>
        context =>
        {
            itemNumbers.Add(context.ItemNumber);
            return ItemErrorAction.Skip;
        };



    private static IEnumerable<LoaderErrorPolicyTests.Node> Nodes()
    {
        yield return new LoaderErrorPolicyTests.Node { Id = 1 };
        yield return Cyclic(2);
        yield return new LoaderErrorPolicyTests.Node { Id = 3 };
        yield return Cyclic(4);
    }



    private static LoaderErrorPolicyTests.Node Cyclic(int id)
    {
        var node = new LoaderErrorPolicyTests.Node { Id = id };
        node.Next = node;
        return node;
    }



    private static async IAsyncEnumerable<PersonRecord> CancelAfterFirst(CancellationTokenSource cts)
    {
        yield return People[0];
        await Task.Yield();
        cts.Cancel();
        yield return People[1];
    }



    private static async IAsyncEnumerable<PersonRecord> ManyPeople(int count, Action beforeLast)
    {
        for (var i = 0; i < count; i++)
        {
            if (i == count - 1)
            {
                await Task.Yield();
                beforeLast();
            }

            yield return People[i % People.Length];
        }
    }



    private sealed class TokenIgnoringStream : MemoryStream
    {
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            base.WriteAsync(buffer, offset, count, CancellationToken.None);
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
