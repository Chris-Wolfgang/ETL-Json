using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
#if NET5_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wolfgang.Etl.Abstractions;

namespace Wolfgang.Etl.Json;

/// <summary>
/// Loads items of type <typeparamref name="TRecord"/> into multiple streams,
/// writing one JSON object per stream.
/// </summary>
/// <typeparam name="TRecord">The type of items to load. Must be <c>notnull</c>.</typeparam>
/// <remarks>
/// For each item in the input sequence, calls a factory function to obtain a stream,
/// serializes the item as a single JSON object, and disposes the stream.
/// Supply a <see cref="JsonNamedDestination"/> factory to surface the current destination name
/// in progress reports via <see cref="JsonReport.CurrentSourceName"/>.
/// </remarks>
/// <example>
/// <code>
/// var loader = new JsonMultiStreamLoader&lt;Person&gt;
/// (
///     person => new JsonNamedDestination(File.Create($"output/{person.Name}.json"), $"output/{person.Name}.json")
/// );
/// await loader.LoadAsync(items, cancellationToken);
/// </code>
/// </example>
public sealed class JsonMultiStreamLoader<TRecord> : LoaderBase<TRecord, JsonReport>
    where TRecord : notnull
{
    private static readonly string OperationName = $"JSON multi-stream loading of {typeof(TRecord).Name}";
    private static readonly KeyValuePair<string, object?> RecordTypeTag = new("etl.record_type", typeof(TRecord).Name);
    private readonly Func<TRecord, JsonNamedDestination> _destinationFactory;
    private readonly RecordTypeInfo<TRecord> _typeInfo;
    private readonly ILogger _logger;
    private readonly IProgressTimer? _progressTimer;
    private int _progressTimerWired;
    private volatile string? _currentDestinationName;



    private bool _isDryRun;

    /// <summary>
    /// Gets or sets a value indicating whether the run is a dry run that exercises the pipeline without
    /// writing any output.
    /// </summary>
    /// <remarks>
    /// When <see langword="true"/>, the loader enumerates the source and increments
    /// progress counters as usual but skips calling the stream factory and writing
    /// any JSON to output streams.
    /// </remarks>
    public bool IsDryRun { get => _isDryRun; [Obsolete("Configure IsDryRun through JsonMultiStreamLoaderOptions passed to the constructor instead. The setter will be removed in a later release.")] set => _isDryRun = value; }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class.
    /// </summary>
    /// <param name="streamFactory">
    /// A factory function that receives the item to be written and returns a <see cref="Stream"/> to write it to.
    /// The loader will dispose the stream after writing.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="streamFactory"/> is <c>null</c>.
    /// </exception>
    /// <remarks>
    /// Retained for binary compatibility with assemblies compiled before the optional-logger overload
    /// existed: <c>new JsonMultiStreamLoader&lt;T&gt;(streamFactory)</c> in such an assembly is bound to this exact signature,
    /// and removing it would fail at runtime with <see cref="MissingMethodException"/> with no compile-time
    /// signal. Hidden from IntelliSense; source code binds here too, so nothing changes for callers. New
    /// code has no reason to name this overload.
    /// </remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory
    )
    {
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _logger = NullLogger.Instance;
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options: null);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with a named-destination factory for progress reporting.
    /// </summary>
    /// <param name="destinationFactory">
    /// A factory function that receives the item to be written and returns a <see cref="JsonNamedDestination"/>
    /// containing the stream and an optional name. The loader will dispose the stream after writing.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="destinationFactory"/> is <c>null</c>.
    /// </exception>
    /// <remarks>
    /// Retained for binary compatibility with assemblies compiled before the optional-logger overload
    /// existed: <c>new JsonMultiStreamLoader&lt;T&gt;(destinationFactory)</c> in such an assembly is bound to this exact signature,
    /// and removing it would fail at runtime with <see cref="MissingMethodException"/> with no compile-time
    /// signal. Hidden from IntelliSense; source code binds here too, so nothing changes for callers. New
    /// code has no reason to name this overload.
    /// </remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonMultiStreamLoader
    (
        Func<TRecord, JsonNamedDestination> destinationFactory
    )
    {
        _destinationFactory = destinationFactory ?? throw new ArgumentNullException(nameof(destinationFactory));
        _logger = NullLogger.Instance;
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options: null);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with diagnostic logging.
    /// </summary>
    /// <param name="streamFactory">
    /// A factory function that receives the item to be written and returns a <see cref="Stream"/> to write it to.
    /// The loader will dispose the stream after writing.
    /// </param>
    /// <param name="logger">
    /// An optional logger instance for diagnostic output. When <c>null</c> — or omitted —
    /// <see cref="NullLogger.Instance"/> is used and logging is disabled.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="streamFactory"/> is <c>null</c>.
    /// </exception>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    public JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
    {
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _logger = logger ?? (ILogger)NullLogger.Instance;
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options: null);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with a named-destination factory and diagnostic logging.
    /// </summary>
    /// <param name="destinationFactory">
    /// A factory function that receives the item to be written and returns a <see cref="JsonNamedDestination"/>
    /// containing the stream and an optional name. The loader will dispose the stream after writing.
    /// </param>
    /// <param name="logger">
    /// An optional logger instance for diagnostic output. When <c>null</c> — or omitted —
    /// <see cref="NullLogger.Instance"/> is used and logging is disabled.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="destinationFactory"/> is <c>null</c>.
    /// </exception>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    public JsonMultiStreamLoader
    (
        Func<TRecord, JsonNamedDestination> destinationFactory,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
    {
        _destinationFactory = destinationFactory ?? throw new ArgumentNullException(nameof(destinationFactory));
        _logger = logger ?? (ILogger)NullLogger.Instance;
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options: null);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with custom serialization options.
    /// </summary>
    /// <param name="streamFactory">
    /// A factory function that receives the item to be written and returns a <see cref="Stream"/> to write it to.
    /// The loader will dispose the stream after writing.
    /// </param>
    /// <param name="options">The JSON serializer options to use for serialization, or <c>null</c> for the serializer default.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="streamFactory"/> is <c>null</c>.
    /// </exception>
    /// <remarks>
    /// Superseded by the overload that takes a <see cref="JsonMultiStreamLoaderOptions"/> record before the serializer options.
    /// Retained for binary compatibility with assemblies compiled against 0.8.x, which are bound to this exact
    /// signature; removing it would fail them at runtime with <see cref="MissingMethodException"/> with no
    /// compile-time signal. Hidden from IntelliSense; source code binds here too, so nothing changes for callers.
    /// New code passes the record.
    /// </remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory,
        JsonSerializerOptions? options = null,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
    {
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options);
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with a named-destination factory and custom serialization options.
    /// </summary>
    /// <param name="destinationFactory">
    /// A factory function that receives the item to be written and returns a <see cref="JsonNamedDestination"/>
    /// containing the stream and an optional name. The loader will dispose the stream after writing.
    /// </param>
    /// <param name="options">The JSON serializer options to use for serialization, or <c>null</c> for the serializer default.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="destinationFactory"/> is <c>null</c>.
    /// </exception>
    /// <remarks>
    /// Superseded by the overload that takes a <see cref="JsonMultiStreamLoaderOptions"/> record before the serializer options.
    /// Retained for binary compatibility with assemblies compiled against 0.8.x, which are bound to this exact
    /// signature; removing it would fail them at runtime with <see cref="MissingMethodException"/> with no
    /// compile-time signal. Hidden from IntelliSense; source code binds here too, so nothing changes for callers.
    /// New code passes the record.
    /// </remarks>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    [EditorBrowsable(EditorBrowsableState.Never)]
    public JsonMultiStreamLoader
    (
        Func<TRecord, JsonNamedDestination> destinationFactory,
        JsonSerializerOptions? options = null,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
    {
        _destinationFactory = destinationFactory ?? throw new ArgumentNullException(nameof(destinationFactory));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions(options);
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class configured through an options record.
    /// </summary>
    /// <param name="streamFactory">The factory that supplies the destination stream for each record.</param>
    /// <param name="options">The construction-time configuration for this stage, including the settings inherited from <see cref="LoaderOptions"/>.</param>
    /// <param name="logger">An optional logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    public JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory,
        JsonMultiStreamLoaderOptions options,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
        : base(options)
    {
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions((options ?? throw new ArgumentNullException(nameof(options))).SerializerOptions);
        _logger = logger ?? (ILogger)NullLogger.Instance;
        ApplyOptions(options);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class configured through an options record and a source-generated <see cref="JsonTypeInfo{TRecord}"/>.
    /// </summary>
    /// <param name="streamFactory">The factory that supplies the destination stream for each record.</param>
    /// <param name="typeInfo">The source-generated type information used to serialize <typeparamref name="TRecord"/>; it carries its own serializer options.</param>
    /// <param name="options">The construction-time configuration for this stage, including the settings inherited from <see cref="LoaderOptions"/>.</param>
    /// <param name="logger">An optional logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> sets <see cref="JsonMultiStreamLoaderOptions.SerializerOptions"/>, which cannot be combined with a <paramref name="typeInfo"/>; the type info carries its own serializer options.</exception>
    public JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory,
        JsonTypeInfo<TRecord> typeInfo,
        JsonMultiStreamLoaderOptions options,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
        : base(options)
    {
        RejectSerializerOptions(options);
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? (ILogger)NullLogger.Instance;
        ApplyOptions(options);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class configured through an options record.
    /// </summary>
    /// <param name="destinationFactory">The factory that supplies the named destination for each record.</param>
    /// <param name="options">The construction-time configuration for this stage, including the settings inherited from <see cref="LoaderOptions"/>.</param>
    /// <param name="logger">An optional logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    public JsonMultiStreamLoader
    (
        Func<TRecord, JsonNamedDestination> destinationFactory,
        JsonMultiStreamLoaderOptions options,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
        : base(options)
    {
        _destinationFactory = destinationFactory ?? throw new ArgumentNullException(nameof(destinationFactory));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions((options ?? throw new ArgumentNullException(nameof(options))).SerializerOptions);
        _logger = logger ?? (ILogger)NullLogger.Instance;
        ApplyOptions(options);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class configured through an options record and a source-generated <see cref="JsonTypeInfo{TRecord}"/>.
    /// </summary>
    /// <param name="destinationFactory">The factory that supplies the named destination for each record.</param>
    /// <param name="typeInfo">The source-generated type information used to serialize <typeparamref name="TRecord"/>; it carries its own serializer options.</param>
    /// <param name="options">The construction-time configuration for this stage, including the settings inherited from <see cref="LoaderOptions"/>.</param>
    /// <param name="logger">An optional logger; <see langword="null"/> disables logging.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="options"/> sets <see cref="JsonMultiStreamLoaderOptions.SerializerOptions"/>, which cannot be combined with a <paramref name="typeInfo"/>; the type info carries its own serializer options.</exception>
    public JsonMultiStreamLoader
    (
        Func<TRecord, JsonNamedDestination> destinationFactory,
        JsonTypeInfo<TRecord> typeInfo,
        JsonMultiStreamLoaderOptions options,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
        : base(options)
    {
        RejectSerializerOptions(options);
        _destinationFactory = destinationFactory ?? throw new ArgumentNullException(nameof(destinationFactory));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? (ILogger)NullLogger.Instance;
        ApplyOptions(options);
    }



    /// <summary>
    /// Rejects a record that sets <see cref="JsonMultiStreamLoaderOptions.SerializerOptions"/> when a source-generated type info is
    /// supplied: the type info carries its own serializer options, so the record's would be ignored, and an ignored
    /// setting is worse than an error.
    /// </summary>
    /// <param name="options">The record to check.</param>
    /// <exception cref="ArgumentException">The record sets <see cref="JsonMultiStreamLoaderOptions.SerializerOptions"/>.</exception>
    private static void RejectSerializerOptions(JsonMultiStreamLoaderOptions? options)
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
    /// Copies the stage-specific settings from <paramref name="options"/> onto this instance; the inherited
    /// settings were applied by the <see cref="LoaderBase{TDestination, TProgress}"/> constructor.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    private void ApplyOptions(JsonMultiStreamLoaderOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        _isDryRun = options.IsDryRun;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with an injected progress timer for testing.
    /// </summary>
    /// <param name="streamFactory">
    /// A factory function that receives the item to be written and returns a <see cref="Stream"/> to write it to.
    /// </param>
    /// <param name="options">The construction-time configuration, including <see cref="JsonMultiStreamLoaderOptions.SerializerOptions"/>.</param>
    /// <param name="timer">The progress timer to inject.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    internal JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory,
        JsonMultiStreamLoaderOptions options,
        IProgressTimer timer,
        ILogger? logger = null
    )
        : base(options)
    {
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions((options ?? throw new ArgumentNullException(nameof(options))).SerializerOptions);
        _logger = logger ?? NullLogger.Instance;
        _progressTimer = timer ?? throw new ArgumentNullException(nameof(timer));
        ApplyOptions(options);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with a named-destination factory and an injected progress timer for testing.
    /// </summary>
    /// <param name="destinationFactory">
    /// A factory function that returns a <see cref="JsonNamedDestination"/> for each item.
    /// The loader will dispose the stream after writing.
    /// </param>
    /// <param name="options">The construction-time configuration, including <see cref="JsonMultiStreamLoaderOptions.SerializerOptions"/>.</param>
    /// <param name="timer">The progress timer to inject.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
#if NET5_0_OR_GREATER
    [RequiresUnreferencedCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("JSON serialization of unknown types may require types that cannot be statically analyzed. Use the JsonTypeInfo overload for AOT compatibility.")]
#endif
#endif
    internal JsonMultiStreamLoader
    (
        Func<TRecord, JsonNamedDestination> destinationFactory,
        JsonMultiStreamLoaderOptions options,
        IProgressTimer timer,
        ILogger? logger = null
    )
        : base(options)
    {
        _destinationFactory = destinationFactory ?? throw new ArgumentNullException(nameof(destinationFactory));
        _typeInfo = RecordTypeInfo<TRecord>.FromOptions((options ?? throw new ArgumentNullException(nameof(options))).SerializerOptions);
        _logger = logger ?? NullLogger.Instance;
        _progressTimer = timer ?? throw new ArgumentNullException(nameof(timer));
        ApplyOptions(options);
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with source-generated type metadata for AOT-friendly, reflection-free serialization.
    /// </summary>
    /// <param name="streamFactory">
    /// A factory function that receives the item to be written and returns a <see cref="Stream"/> to write it to.
    /// The loader will dispose the stream after writing.
    /// </param>
    /// <param name="typeInfo">The source-generated type metadata for <typeparamref name="TRecord"/>.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="streamFactory"/> or <paramref name="typeInfo"/> is <c>null</c>.
    /// </exception>
    public JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory,
        JsonTypeInfo<TRecord> typeInfo,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
    {
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with a named-destination factory and source-generated type metadata for AOT-friendly serialization.
    /// </summary>
    /// <param name="destinationFactory">
    /// A factory function that receives the item to be written and returns a <see cref="JsonNamedDestination"/>
    /// containing the stream and an optional name. The loader will dispose the stream after writing.
    /// </param>
    /// <param name="typeInfo">The source-generated type metadata for <typeparamref name="TRecord"/>.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="destinationFactory"/> or <paramref name="typeInfo"/> is <c>null</c>.
    /// </exception>
    public JsonMultiStreamLoader
    (
        Func<TRecord, JsonNamedDestination> destinationFactory,
        JsonTypeInfo<TRecord> typeInfo,
        ILogger<JsonMultiStreamLoader<TRecord>>? logger = null
    )
    {
        _destinationFactory = destinationFactory ?? throw new ArgumentNullException(nameof(destinationFactory));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? (ILogger)NullLogger.Instance;
    }



    /// <summary>
    /// Initializes a new instance of the <see cref="JsonMultiStreamLoader{TRecord}"/> class
    /// with source-generated type metadata and an injected progress timer for testing.
    /// </summary>
    /// <param name="streamFactory">
    /// A factory function that receives the item to be written and returns a <see cref="Stream"/> to write it to.
    /// </param>
    /// <param name="typeInfo">The source-generated type metadata for <typeparamref name="TRecord"/>.</param>
    /// <param name="timer">The progress timer to inject.</param>
    /// <param name="logger">An optional logger instance for diagnostic output.</param>
    internal JsonMultiStreamLoader
    (
        Func<TRecord, Stream> streamFactory,
        JsonTypeInfo<TRecord> typeInfo,
        IProgressTimer timer,
        ILogger? logger = null
    )
    {
        if (streamFactory is null)
        {
            throw new ArgumentNullException(nameof(streamFactory));
        }

        _destinationFactory = item => new JsonNamedDestination(streamFactory(item));
        _typeInfo = RecordTypeInfo<TRecord>.FromTypeInfo(typeInfo ?? throw new ArgumentNullException(nameof(typeInfo)));
        _logger = logger ?? NullLogger.Instance;
        _progressTimer = timer ?? throw new ArgumentNullException(nameof(timer));
    }



    /// <inheritdoc />
    protected override async Task LoadWorkerAsync
    (
        IAsyncEnumerable<TRecord> items,
        CancellationToken token
    )
    {
        JsonLogMessages.StartingOperation(_logger, OperationName, null);
        token.ThrowIfCancellationRequested();

        var streamIndex = 0;
        var sw = Stopwatch.StartNew();

        try
        {
            // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
            var limitedItems = ItemLimit.Until(items, () => CurrentItemCount >= MaximumItemCount, token).ConfigureAwait(false);
            await foreach (var item in limitedItems)
            {
                token.ThrowIfCancellationRequested();

                if (CurrentSkippedItemCount < SkipItemCount)
                {
                    IncrementCurrentSkippedItemCount();
                    JsonMetrics.AddSkipped(JsonMetrics.LoadOperationTag, JsonMetrics.JsonMultiStreamComponentTag, RecordTypeTag);
                    JsonLogMessages.SkippedItem(_logger, CurrentSkippedItemCount, SkipItemCount, null);
                    continue;
                }

                if (IsDryRun)
                {
                    _currentDestinationName = null;
                    IncrementCurrentItemCount();
                    JsonMetrics.AddLoaded(JsonMetrics.LoadOperationTag, JsonMetrics.JsonMultiStreamComponentTag, RecordTypeTag);
                    streamIndex++;
                    JsonLogMessages.LoadedItemToStream(_logger, CurrentItemCount, streamIndex - 1, null);
                    continue;
                }

                // Serialized before the destination is created, so a record that fails to serialize (and is
                // skipped by the error policy) neither opens nor leaves an empty destination behind.
                var bytes = TrySerialize(item);
                if (bytes is null)
                {
                    continue;
                }

                // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
                await WriteToDestinationAsync(item, bytes, streamIndex, token).ConfigureAwait(false);
                IncrementCurrentItemCount();
                JsonMetrics.AddLoaded(JsonMetrics.LoadOperationTag, JsonMetrics.JsonMultiStreamComponentTag, RecordTypeTag);
                streamIndex++;
                JsonLogMessages.LoadedItemToStream(_logger, CurrentItemCount, streamIndex - 1, null);
            }

            // The limit is tested before the upstream sequence is advanced, so no item past it is pulled.
            if (CurrentItemCount >= MaximumItemCount)
            {
                JsonLogMessages.ReachedMaximumItemCount(_logger, MaximumItemCount, null);
            }

            JsonLogMessages.MultiStreamLoadingCompleted(_logger, CurrentItemCount, CurrentSkippedItemCount, streamIndex, null);
        }
        finally
        {
            JsonMetrics.RecordDuration(sw.Elapsed.TotalMilliseconds, JsonMetrics.LoadOperationTag, JsonMetrics.JsonMultiStreamComponentTag, RecordTypeTag);
        }
    }



    /// <summary>
    /// Returns the stream carried by <paramref name="destination"/>, throwing if the
    /// caller-supplied factory produced one without a stream.
    /// </summary>
    /// <remarks>
    /// The destination factory is a caller-supplied delegate, so the nullable annotation on
    /// <see cref="JsonNamedDestination.Stream"/> is a compile-time contract only — nothing
    /// stops a caller handing back a destination whose stream is <see langword="null"/>.
    /// Static analysis sees only the non-nullable annotation and reports the guard as dead;
    /// it is not. Both entry points are covered by
    /// <c>LoadAsync_when_stream_factory_returns_null_throws_InvalidOperationException</c> and
    /// <c>LoadAsync_when_destination_factory_returns_a_null_stream_throws_InvalidOperationException</c>.
    /// </remarks>
    /// <param name="destination">The destination produced by the caller-supplied factory.</param>
    /// <param name="streamIndex">The zero-based index of the destination, used in diagnostics.</param>
    /// <returns>The non-null stream carried by <paramref name="destination"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <paramref name="destination"/> carries no stream.
    /// </exception>
    private Stream ResolveDestinationStream(JsonNamedDestination destination, int streamIndex)
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (destination.Stream is null)
        {
            JsonLogMessages.StreamFactoryReturnedNull(_logger, streamIndex, null);
            throw new InvalidOperationException
            (
                $"Destination factory returned a null stream for item at index {streamIndex}."
            );
        }

        return destination.Stream;
    }



    private Task WriteToDestinationAsync(TRecord item, byte[] bytes, int streamIndex, CancellationToken token)
    {
        var destination = _destinationFactory(item);
        _currentDestinationName = destination.Name;
        var destinationStream = ResolveDestinationStream(destination, streamIndex);
        return WriteItemToStreamAsync(destinationStream, bytes, token);
    }



    private static async Task WriteItemToStreamAsync(Stream stream, byte[] bytes, CancellationToken token)
    {
        try
        {
            // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
            await stream.WriteAsync(bytes, offset: 0, count: bytes.Length, token).ConfigureAwait(false);
            // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
            await stream.FlushAsync(token).ConfigureAwait(false);
        }
        finally
        {
#if NETSTANDARD2_0 || NET462 || NET481
            stream.Dispose();
#else
            // Stryker disable once Boolean : ConfigureAwait(false) vs (true) is unobservable; the test host has no SynchronizationContext.
            await stream.DisposeAsync().ConfigureAwait(false);
#endif
        }
    }



    /// <summary>
    /// Serializes <paramref name="item"/>; a failure goes through the stage's error policy.
    /// </summary>
    /// <returns>The UTF-8 JSON, or <see langword="null"/> when the policy skipped the item.</returns>
    private byte[]? TrySerialize(TRecord item)
    {
        try
        {
            return JsonSerializer.SerializeToUtf8Bytes(item, _typeInfo.Value);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            HandleSerializationError(ex);
            return null;
        }
    }



    /// <summary>
    /// Applies the stage's error policy to an item that failed to serialize: returns when the policy skips
    /// the item and re-throws the original failure when it aborts.
    /// </summary>
    /// <param name="exception">The serialization failure.</param>
    private void HandleSerializationError(Exception exception)
    {
        var context = new ItemErrorContext
        (
            CurrentItemCount + CurrentSkippedItemCount + CurrentErrorItemCount + 1,
            exception,
            rawContent: null
        );

        if (HandleItemError(context) == ItemErrorAction.Abort)
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }
    }



    /// <inheritdoc />
    protected override JsonReport CreateProgressReport() =>
        new
        (
            CurrentItemCount,
            CurrentSkippedItemCount,
            _currentDestinationName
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
}
