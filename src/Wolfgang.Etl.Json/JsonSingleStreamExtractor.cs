using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
#if NET5_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wolfgang.Etl.Abstractions;

namespace Wolfgang.Etl.Json;

/// <summary>
/// Extracts items of type <typeparamref name="TRecord"/> from a single JSON array stream.
/// </summary>
/// <typeparam name="TRecord">The type of items to extract. Must be <c>notnull</c>.</typeparam>
/// <remarks>
/// Reads a JSON array (e.g. <c>[{"name":"Alice"},{"name":"Bob"}]</c>) from a <see cref="Stream"/>
/// and yields each deserialized object as an item in the async enumerable sequence.
/// Elements are read and deserialized one at a time, only when the next item is requested, so
/// nothing past the item being returned is parsed: an element after <c>MaximumItemCount</c> is never
/// read, and a malformed element cannot fail the run before the items ahead of it are delivered.
/// <para>
/// A malformed array element ends the extraction under every error policy: the streaming
/// reader cannot resume past it. An abort policy rethrows the <see cref="JsonException"/>;
/// a skip or dead-letter policy records the error (see <c>CurrentErrorItemCount</c>), logs a
/// warning that the run stopped early, and completes without reading the rest of the array.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using var stream = File.OpenRead("data.json");
/// var extractor = new JsonSingleStreamExtractor&lt;Person&gt;(stream);
/// await foreach (var person in extractor.ExtractAsync(cancellationToken))
/// {
///     Console.WriteLine(person.Name);
/// }
/// </code>
/// </example>
public sealed class JsonSingleStreamExtractor<TRecord> : ExtractorBase<TRecord, JsonReport>
    where TRecord : notnull
{
    private static readonly string OperationName = $"JSON single-stream extraction of {typeof(TRecord).Name}";
    private static readonly KeyValuePair<string, object?> RecordTypeTag = new("etl.record_type", typeof(TRecord).Name);

    private readonly Stream _stream;
    private readonly bool _ownsStream;
    private readonly RecordTypeInfo<TRecord> _typeInfo;
    private readonly ILogger _logger;
    private readonly IProgressTimer? _progressTimer;
    private int _progressTimerWired;



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class.
    /// </summary>
    /// <param name="stream">The stream containing a JSON array to read from.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="stream"/> is <c>null</c>.
    /// </exception>
    /// <remarks>
    /// Retained for binary compatibility with assemblies compiled before the optional-logger overload
    /// existed: <c>new JsonSingleStreamExtractor&lt;T&gt;(stream)</c> in such an assembly is bound to this exact signature,
    /// and removing it would fail at runtime with <see cref="MissingMethodException"/> with no compile-time
    /// signal. Hidden from IntelliSense; source code binds here too, so nothing changes for callers. New
    /// code has no reason to name this overload.
    /// </remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonSingleStreamExtractor
    (
        Stream stream
    )
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _logger = NullLogger.Instance;
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options: null);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class that
    /// opens and owns the JSON array file at <paramref name="path"/>. The file is closed when
    /// extraction completes or the extractor is disposed.
    /// </summary>
    /// <param name="path">The path of the JSON array file to read.</param>
    /// <param name="options">The JSON serializer options to use, or <c>null</c> for the default.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <c>null</c>.</exception>
    /// <remarks>
    /// Superseded by the overload that takes a <see cref="JsonSingleStreamExtractorOptions"/> record before the serializer options.
    /// Retained for binary compatibility with assemblies compiled against 0.8.x, which are bound to this exact
    /// signature; removing it would fail them at runtime with <see cref="MissingMethodException"/> with no
    /// compile-time signal. Hidden from IntelliSense; source code binds here too, so nothing changes for callers.
    /// New code passes the record.
    /// </remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonSingleStreamExtractor
    (
        string path,
        JsonSerializerOptions? options = null,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger = null
    )
    {
        // Stryker disable once Statement,Block : equivalent; FileStreams.OpenRead throws the same ArgumentNullException for a null path.
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        _stream = FileStreams.OpenRead(path);
        _ownsStream = true;
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options);
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class
    /// with diagnostic logging.
    /// </summary>
    /// <param name="stream">The stream containing a JSON array to read from.</param>
    /// <param name="logger">
    /// An optional logger instance for diagnostic output. When <c>null</c> — or omitted —
    /// <see cref="NullLogger.Instance"/> is used and logging is disabled.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="stream"/> is <c>null</c>.
    /// </exception>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    public JsonSingleStreamExtractor
    (
        Stream stream,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger = null
    )
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _logger = logger ?? (ILogger)NullLogger.Instance;
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options: null);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class
    /// with custom serialization options.
    /// </summary>
    /// <param name="stream">The stream containing a JSON array to read from.</param>
    /// <param name="options">The JSON serializer options to use for deserialization, or <c>null</c> for the serializer default.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="stream"/> is <c>null</c>.
    /// </exception>
    /// <remarks>
    /// Superseded by the overload that takes a <see cref="JsonSingleStreamExtractorOptions"/> record before the serializer options.
    /// Retained for binary compatibility with assemblies compiled against 0.8.x, which are bound to this exact
    /// signature; removing it would fail them at runtime with <see cref="MissingMethodException"/> with no
    /// compile-time signal. Hidden from IntelliSense; source code binds here too, so nothing changes for callers.
    /// New code passes the record.
    /// </remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonSingleStreamExtractor
    (
        Stream stream,
        JsonSerializerOptions? options = null,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger = null
    )
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options);
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class configured through an options record.
    /// </summary>
    /// <param name="stream">The stream containing a single JSON array to read from.</param>
    /// <param name="options">The construction-time configuration for this stage, including the settings inherited from <see cref="ExtractorOptions"/>.</param>
    /// <param name="logger">An optional logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    public JsonSingleStreamExtractor
    (
        Stream stream,
        JsonSingleStreamExtractorOptions options,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger = null
    )
        : base(options)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions((options ?? throw new ArgumentNullException(nameof(options))).SerializerOptions);
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class configured through an options record and a source-generated <see cref="JsonTypeInfo{TRecord}"/>.
    /// </summary>
    /// <param name="stream">The stream containing a single JSON array to read from.</param>
    /// <param name="typeInfo">The source-generated type information used to deserialize <typeparamref name="TRecord"/>; it carries its own serializer options.</param>
    /// <param name="options">The construction-time configuration for this stage, including the settings inherited from <see cref="ExtractorOptions"/>.</param>
    /// <param name="logger">An optional logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> sets <see cref="JsonSingleStreamExtractorOptions.SerializerOptions"/>, which cannot be combined with a <paramref name="typeInfo"/>; the type info carries its own serializer options.</exception>
    public JsonSingleStreamExtractor
    (
        Stream stream,
        JsonTypeInfo<TRecord> typeInfo,
        JsonSingleStreamExtractorOptions options,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger = null
    )
        : base(options)
    {
        RejectSerializerOptions(options);
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? (ILogger)NullLogger.Instance;
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class that reads a file, using a source-generated <see cref="JsonTypeInfo{TRecord}"/> and the default configuration.
    /// </summary>
    /// <param name="path">The path of the file to read; it is opened for asynchronous reading and closed with the extractor.</param>
    /// <param name="typeInfo">The source-generated type information used to deserialize <typeparamref name="TRecord"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="typeInfo"/> is <see langword="null"/>.</exception>
    public JsonSingleStreamExtractor
    (
        string path,
        JsonTypeInfo<TRecord> typeInfo
    )
        : this(path, typeInfo, options: null, logger: null)
    {
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class that reads a file, using a source-generated <see cref="JsonTypeInfo{TRecord}"/> and the supplied configuration.
    /// </summary>
    /// <param name="path">The path of the file to read; it is opened for asynchronous reading and closed with the extractor.</param>
    /// <param name="typeInfo">The source-generated type information used to deserialize <typeparamref name="TRecord"/>.</param>
    /// <param name="options">The construction-time configuration for this stage, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="typeInfo"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> sets a serializer-options override, which cannot be combined with a <paramref name="typeInfo"/>.</exception>
    public JsonSingleStreamExtractor
    (
        string path,
        JsonTypeInfo<TRecord> typeInfo,
        JsonSingleStreamExtractorOptions? options
    )
        : this(path, typeInfo, options, logger: null)
    {
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class that reads a file, using a source-generated <see cref="JsonTypeInfo{TRecord}"/>.
    /// </summary>
    /// <param name="path">The path of the file to read; it is opened for asynchronous reading and closed with the extractor.</param>
    /// <param name="typeInfo">The source-generated type information used to deserialize <typeparamref name="TRecord"/>; it carries its own serializer options.</param>
    /// <param name="options">The construction-time configuration for this stage, or <see langword="null"/> for the defaults.</param>
    /// <param name="logger">The logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="typeInfo"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> sets <see cref="JsonSingleStreamExtractorOptions.SerializerOptions"/>, which cannot be combined with a <paramref name="typeInfo"/>; the type info carries its own serializer options.</exception>
    public JsonSingleStreamExtractor
    (
        string path,
        JsonTypeInfo<TRecord> typeInfo,
        JsonSingleStreamExtractorOptions? options,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger
    )
        : base(options)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        RejectSerializerOptions(options);
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? (ILogger)NullLogger.Instance;
        _stream = FileStreams.OpenRead(path);
        _ownsStream = true;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class configured through an options record.
    /// </summary>
    /// <param name="path">The path of the file to read; it is opened for reading and closed with the extractor.</param>
    /// <param name="options">The construction-time configuration for this stage, including the settings inherited from <see cref="ExtractorOptions"/>.</param>
    /// <param name="logger">An optional logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    public JsonSingleStreamExtractor
    (
        string path,
        JsonSingleStreamExtractorOptions options,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger = null
    )
        : base(options)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        _typeInfo = RecordTypeInfo<TRecord>.FromOptions((options ?? throw new ArgumentNullException(nameof(options))).SerializerOptions);
        _logger = logger ?? (ILogger)NullLogger.Instance;
        _stream = FileStreams.OpenRead(path);
        _ownsStream = true;
    }



    /// <summary>
    /// Rejects a record that sets <see cref="JsonSingleStreamExtractorOptions.SerializerOptions"/> when a source-generated type info is
    /// supplied: the type info carries its own serializer options, so the record's would be ignored, and an ignored
    /// setting is worse than an error.
    /// </summary>
    /// <param name="options">The record to check.</param>
    /// <exception cref="ArgumentException">The record sets <see cref="JsonSingleStreamExtractorOptions.SerializerOptions"/>.</exception>
    private static void RejectSerializerOptions(JsonSingleStreamExtractorOptions? options)
    {
        if (options?.SerializerOptions is not null)
        {
            throw new ArgumentException
            (
                "SerializerOptions cannot be combined with a JsonTypeInfo; the type info carries its own serializer options.",
                nameof(options)
            );
        }
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class
    /// with an injected progress timer for testing.
    /// </summary>
    /// <param name="stream">The stream containing a JSON array to read from.</param>
    /// <param name="options">The construction-time configuration, including <see cref="JsonSingleStreamExtractorOptions.SerializerOptions"/>.</param>
    /// <param name="timer">The progress timer to inject.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON deserialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    internal JsonSingleStreamExtractor
    (
        Stream stream,
        JsonSingleStreamExtractorOptions options,
        IProgressTimer timer,
        ILogger? logger = null
    )
        : base(options)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions((options ?? throw new ArgumentNullException(nameof(options))).SerializerOptions);
        _logger = logger ?? NullLogger.Instance;
        _progressTimer = timer ?? throw new ArgumentNullException(nameof(timer));
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class
    /// with source-generated type metadata for AOT-friendly, reflection-free deserialization.
    /// </summary>
    /// <param name="stream">The stream containing a JSON array to read from.</param>
    /// <param name="typeInfo">The source-generated type metadata for <typeparamref name="TRecord"/>.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="stream"/> or <paramref name="typeInfo"/> is <c>null</c>.
    /// </exception>
    public JsonSingleStreamExtractor
    (
        Stream stream,
        JsonTypeInfo<TRecord> typeInfo,
        ILogger<JsonSingleStreamExtractor<TRecord>>? logger = null
    )
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSingleStreamExtractor{TRecord}"/> class
    /// with source-generated type metadata and an injected progress timer for testing.
    /// </summary>
    /// <param name="stream">The stream containing a JSON array to read from.</param>
    /// <param name="typeInfo">The source-generated type metadata for <typeparamref name="TRecord"/>.</param>
    /// <param name="timer">The progress timer to inject.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    internal JsonSingleStreamExtractor
    (
        Stream stream,
        JsonTypeInfo<TRecord> typeInfo,
        IProgressTimer timer,
        ILogger? logger = null
    )
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? NullLogger.Instance;
        _progressTimer = timer ?? throw new ArgumentNullException(nameof(timer));
    }



    /// <inheritdoc />
    protected override async IAsyncEnumerable<TRecord> ExtractWorkerAsync
    (
        [EnumeratorCancellation] CancellationToken token
    )
    {
        JsonLogMessages.StartingOperation(_logger, OperationName, null);

        var skipBudget = SkipItemCount;
        var sw = Stopwatch.StartNew();
        var enumerable = new JsonArrayElementReader<TRecord>(_stream, _typeInfo.Value).ReadAsync(token);

        var enumerator = enumerable.GetAsyncEnumerator(token);
        var stoppedOnError = false;
        try
        {
            // The limit is tested before the next element is read, so a record past the limit is never consumed.
            while (CurrentItemCount < MaximumItemCount)
            {
                token.ThrowIfCancellationRequested();
                // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
                var (hasNext, item, caughtEx) = await TryMoveNextAsync(enumerator).ConfigureAwait(false);
                if (caughtEx is not null)
                {
                    stoppedOnError = HandleDeserializationError(caughtEx);
                    // Stryker disable once Statement : equivalent; the element reader has finished after it threw, so the next
                    // TryMoveNextAsync reports no more elements and the loop ends there.
                    break;
                }

                if (!hasNext)
                {
                    break;
                }

                if (item is null)
                {
                    JsonLogMessages.SkippingNullArrayItem(_logger, null);
                    continue;
                }

                if (skipBudget > 0)
                {
                    skipBudget--;
                    RecordSkippedItem();
                    continue;
                }

                IncrementCurrentItemCount();
                JsonMetrics.AddExtracted(JsonMetrics.ExtractOperationTag, JsonMetrics.JsonSingleStreamComponentTag, RecordTypeTag);
                JsonLogMessages.ExtractedItem(_logger, CurrentItemCount, null);
                yield return item;
            }
        }
        finally
        {
            // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
            await CleanupAsync(enumerator).ConfigureAwait(false);
            JsonMetrics.RecordDuration(sw.Elapsed.TotalMilliseconds, JsonMetrics.ExtractOperationTag, JsonMetrics.JsonSingleStreamComponentTag, RecordTypeTag);
        }

        LogCompletion(stoppedOnError);
    }



    private void RecordSkippedItem()
    {
        IncrementCurrentSkippedItemCount();
        JsonMetrics.AddSkipped(JsonMetrics.ExtractOperationTag, JsonMetrics.JsonSingleStreamComponentTag, RecordTypeTag);
        JsonLogMessages.SkippedItem(_logger, CurrentSkippedItemCount, SkipItemCount, null);
    }



    /// <summary>
    /// Advances the enumerator, capturing a <see cref="JsonException"/> from a malformed element
    /// instead of throwing it, so the caller can apply the error policy.
    /// </summary>
    private static async Task<(bool HasNext, TRecord? Item, JsonException? Error)> TryMoveNextAsync
    (
        IAsyncEnumerator<TRecord?> enumerator
    )
    {
        try
        {
            // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
            var hasNext = await enumerator.MoveNextAsync().ConfigureAwait(false);
            // Stryker disable once Conditional : equivalent; a finished async iterator's Current is default.
            return (hasNext, hasNext ? enumerator.Current : default, null);
        }
        catch (JsonException ex)
        {
            // Stryker disable once Boolean : equivalent; the caller checks the exception before hasNext.
            return (false, default, ex);
        }
    }



    /// <summary>
    /// Logs how the run ended, including whether it reached
    /// <see cref="ExtractorBase{TSource, TProgress}.MaximumItemCount"/>. A malformed element that the error
    /// policy did not turn into an exception still ends the run, because the streaming reader cannot resume
    /// past it, so that case is a warning rather than a normal completion.
    /// </summary>
    private void LogCompletion(bool stoppedOnError)
    {
        if (CurrentItemCount >= MaximumItemCount)
        {
            JsonLogMessages.ReachedMaximumItemCount(_logger, MaximumItemCount, null);
        }

        if (stoppedOnError)
        {
            JsonLogMessages.SingleStreamExtractionStoppedOnError(_logger, CurrentItemCount, CurrentErrorItemCount, null);
        }
        else
        {
            JsonLogMessages.SingleStreamExtractionCompleted(_logger, CurrentItemCount, CurrentSkippedItemCount, null);
        }
    }



    /// <summary>
    /// Applies the error policy to a malformed element: rethrows under an abort policy, otherwise
    /// records the error.
    /// </summary>
    /// <returns>
    /// Always <see langword="true"/> when it returns: the streaming deserializer cannot resume past
    /// a malformed element, so the run stops early.
    /// </returns>
    private bool HandleDeserializationError(JsonException ex)
    {
        var context = new ItemErrorContext
        (
            // No earlier element can have failed: the run stops at its first malformed element.
            CurrentItemCount + CurrentSkippedItemCount + 1,
            ex,
            rawContent: null
        );
        if (HandleItemError(context) == ItemErrorAction.Abort)
        {
            ExceptionDispatchInfo.Capture(ex).Throw();
        }

        return true;
    }



    /// <inheritdoc />
    protected override JsonReport CreateProgressReport() =>
        new
        (
            CurrentItemCount,
            CurrentSkippedItemCount
        );



    /// <inheritdoc />
    protected override IProgressTimer CreateProgressTimer(IProgress<JsonReport> progress)
    {
        if (_progressTimer is not null)
        {
            if (Interlocked.CompareExchange(ref _progressTimerWired, 1, 0) == 0)
            {
                _progressTimer.Elapsed += () => progress.Report(CreateProgressReport());
            }

            return _progressTimer;
        }

        return base.CreateProgressTimer(progress);
    }



    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && _ownsStream)
        {
            _stream.Dispose();
        }

        base.Dispose(disposing);
    }


    // Disposes the deserialization enumerator, then the file stream this extractor opened (if any).
    private async ValueTask CleanupAsync(IAsyncDisposable enumerator)
    {
        // Stryker disable once Boolean,Statement : ConfigureAwait(false) vs (true) is unobservable (no SynchronizationContext), and
        // disposing the element reader only returns its pooled buffer.
        await enumerator.DisposeAsync().ConfigureAwait(false);
        // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
        await DisposeOwnedStreamAsync().ConfigureAwait(false);
    }


    // Disposes the file stream this extractor opened (path-based ctor). No-op otherwise. Not async
    // itself — returns the underlying DisposeAsync ValueTask so there is no CS1998 on the sync TFMs.
    private ValueTask DisposeOwnedStreamAsync()
    {
        if (!_ownsStream)
        {
            return default;
        }

#if NETSTANDARD2_0 || NET462 || NET481
        _stream.Dispose();
        return default;
#else
        return _stream.DisposeAsync();
#endif
    }
}
