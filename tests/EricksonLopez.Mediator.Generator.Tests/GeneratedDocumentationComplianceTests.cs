// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Verifies that generated mediator sources include complete XML documentation on all public types and members,
/// compile cleanly with documentation generation and warnings-as-errors enabled, and preserve incremental caching.
/// </summary>
public class GeneratedDocumentationComplianceTests
{
    [Fact]
    public void MediatorSourceGenerator_WithDocumentationFileAndWarnAsError_ProducesZeroCS1591AndCaches()
    {
        const string source = @"
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

namespace DocTestApp
{
    /// <summary>
    /// Sample command.
    /// </summary>
    public sealed record SampleCommand(int Value) : ICommand<int>;

    /// <summary>
    /// Sample command handler.
    /// </summary>
    public sealed class SampleCommandHandler : ICommandHandler<SampleCommand, int>
    {
        /// <summary>
        /// Handles the command.
        /// </summary>
        /// <param name=""command"">The command.</param>
        /// <param name=""cancellationToken"">The cancellation token.</param>
        /// <returns>The doubled value.</returns>
        public ValueTask<int> Handle(SampleCommand command, CancellationToken cancellationToken)
            => new(command.Value * 2);
    }

    /// <summary>
    /// Sample query.
    /// </summary>
    public sealed record SampleQuery(string Name) : IQuery<string>;

    /// <summary>
    /// Sample query handler.
    /// </summary>
    public sealed class SampleQueryHandler : IQueryHandler<SampleQuery, string>
    {
        /// <summary>
        /// Handles the query.
        /// </summary>
        /// <param name=""query"">The query.</param>
        /// <param name=""cancellationToken"">The cancellation token.</param>
        /// <returns>The greeting.</returns>
        public ValueTask<string> Handle(SampleQuery query, CancellationToken cancellationToken)
            => new(query.Name);
    }

    /// <summary>
    /// Sample notification.
    /// </summary>
    public sealed record SampleNotification(int Id) : INotification;

    /// <summary>
    /// Sample notification handler.
    /// </summary>
    public sealed class SampleNotificationHandler : INotificationHandler<SampleNotification>
    {
        /// <summary>
        /// Handles the notification.
        /// </summary>
        /// <param name=""notification"">The notification.</param>
        /// <param name=""cancellationToken"">The cancellation token.</param>
        /// <returns>A completed task.</returns>
        public ValueTask Handle(SampleNotification notification, CancellationToken cancellationToken)
            => default;
    }

    /// <summary>
    /// Sample stream request.
    /// </summary>
    public sealed record SampleStreamRequest(int Count) : IStreamRequest<int>;

    /// <summary>
    /// Sample stream handler.
    /// </summary>
    public sealed class SampleStreamHandler : IStreamRequestHandler<SampleStreamRequest, int>
    {
        /// <summary>
        /// Handles the stream request.
        /// </summary>
        /// <param name=""request"">The stream request.</param>
        /// <param name=""cancellationToken"">The cancellation token.</param>
        /// <returns>An async enumerable of integers.</returns>
        public async IAsyncEnumerable<int> Handle(
            SampleStreamRequest request,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            yield return request.Count;
        }
    }
}
";

        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(IMediator).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(IServiceProvider).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(ServiceCollectionServiceExtensions).Assembly.Location));

        var compilation = CSharpCompilation.Create(
            "DocComplianceAssembly",
            new[] { CSharpSyntaxTree.ParseText(source, parseOptions) },
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error));

        var generator = new MediatorSourceGenerator();
        var driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            parseOptions: parseOptions,
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

        driver = (CSharpGeneratorDriver)driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var outputCompilation,
            out var generatorDiagnostics);

        generatorDiagnostics.Should().BeEmpty();

        using var peStream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream, xmlDocumentationStream: xmlStream);

        emitResult.Diagnostics.Where(d => d.Id == "CS1591").Should().BeEmpty();
        emitResult.Diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).Should().BeEmpty();
        emitResult.Success.Should().BeTrue();
        xmlStream.Length.Should().BeGreaterThan(0);

        // Also verify GeneratedMediator.g.cs compiles with zero CS1591/XML doc warnings even without #pragma warning disable 1591
        var dispatcherTree = outputCompilation.SyntaxTrees
            .First(t => t.FilePath.EndsWith("GeneratedMediator.g.cs", StringComparison.Ordinal));
        var diTree = outputCompilation.SyntaxTrees
            .First(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs", StringComparison.Ordinal));

        var dispatcherWithoutPragma = dispatcherTree.ToString()
            .Replace("#pragma warning disable 1591", string.Empty, StringComparison.Ordinal);
        var strictCompilation = CSharpCompilation.Create(
            "StrictDocComplianceAssembly",
            new[]
            {
                CSharpSyntaxTree.ParseText(source, parseOptions, path: "UserSource.cs"),
                CSharpSyntaxTree.ParseText(dispatcherWithoutPragma, parseOptions, path: "GeneratedMediator.g.cs"),
                CSharpSyntaxTree.ParseText(diTree.ToString(), parseOptions, path: "GeneratedMediatorExtensions.g.cs")
            },
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error));

        using var strictPeStream = new MemoryStream();
        using var strictXmlStream = new MemoryStream();
        var strictEmitResult = strictCompilation.Emit(strictPeStream, xmlDocumentationStream: strictXmlStream);

        strictEmitResult.Diagnostics.Where(d => d.Id == "CS1591").Should().BeEmpty();
        strictEmitResult.Diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).Should().BeEmpty();
        strictEmitResult.Success.Should().BeTrue();

        // Exact XML doc assertions (kills all string-literal mutations in DI and Dispatcher XML doc emission)
        var diCode = diTree.ToString().Replace("\r\n", "\n");
        var dispatcherCode = dispatcherTree.ToString().Replace("\r\n", "\n");

        diCode.Should().Contain(string.Join("\n", new[]
        {
            "    /// <summary>",
            "    /// Provides dependency injection extension methods for registering generated mediator services.",
            "    /// </summary>",
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    public static class GeneratedMediatorExtensions"
        }));

        diCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Registers mediator components into the <see cref=\"IServiceCollection\"/> with Scoped lifetime by default (ADR-037).",
            "        /// </summary>",
            "        /// <param name=\"services\">The service collection to register into.</param>",
            "        /// <param name=\"lifetime\">The service lifetime for <see cref=\"IMediator\"/>, <see cref=\"ISender\"/>, and <see cref=\"IPublisher\"/> (default: <see cref=\"ServiceLifetime.Scoped\"/>).</param>",
            "        /// <returns>The updated <see cref=\"IServiceCollection\"/> for chaining.</returns>",
            "        /// <exception cref=\"global::System.ArgumentNullException\"><paramref name=\"services\"/> is <see langword=\"null\"/>.</exception>",
            "        public static IServiceCollection AddEricksonLopezMediator(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "    /// <summary>",
            "    /// Source-generated compile-time mediator dispatcher implementing <see cref=\"IMediator\"/>.",
            "    /// </summary>",
            "    [global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mediator.Generator\", \"2.0.0\")]",
            "    [global::System.Runtime.CompilerServices.CompilerGenerated]",
            "    public sealed class GeneratedMediator : IMediator"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Initializes a new instance of the <see cref=\"GeneratedMediator\"/> class.",
            "        /// </summary>",
            "        /// <param name=\"serviceProvider\">The service provider used to resolve handlers and pipeline behaviors.</param>",
            "        public GeneratedMediator(IServiceProvider serviceProvider)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Dispatches a command to its registered handler and returns the response.",
            "        /// </summary>",
            "        /// <typeparam name=\"TResponse\">The response type produced by the command handler.</typeparam>",
            "        /// <param name=\"command\">The command instance to dispatch.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask{TResult}\"/> representing the asynchronous command result.</returns>",
            "        /// <exception cref=\"OperationCanceledException\"><paramref name=\"cancellationToken\"/> is canceled.</exception>",
            "        /// <exception cref=\"ArgumentNullException\"><paramref name=\"command\"/> is <see langword=\"null\"/>.</exception>",
            "        /// <exception cref=\"InvalidOperationException\">No command handler is registered for the runtime type of <paramref name=\"command\"/>.</exception>",
            "        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Dispatches a strongly typed command using zero-allocation monomorphized routing.",
            "        /// </summary>",
            "        /// <typeparam name=\"TCommand\">The concrete command type.</typeparam>",
            "        /// <typeparam name=\"TResponse\">The response type produced by the command handler.</typeparam>",
            "        /// <param name=\"command\">The command instance to dispatch.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask{TResult}\"/> representing the asynchronous command result.</returns>",
            "        /// <exception cref=\"OperationCanceledException\"><paramref name=\"cancellationToken\"/> is canceled.</exception>",
            "        /// <exception cref=\"ArgumentNullException\"><paramref name=\"command\"/> is <see langword=\"null\"/>.</exception>",
            "        /// <exception cref=\"InvalidOperationException\">No command handler is registered for <typeparamref name=\"TCommand\"/>.</exception>",
            "        public ValueTask<TResponse> SendCommand<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Dispatches a query to its registered handler and returns the response.",
            "        /// </summary>",
            "        /// <typeparam name=\"TResponse\">The response type produced by the query handler.</typeparam>",
            "        /// <param name=\"query\">The query instance to dispatch.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask{TResult}\"/> representing the asynchronous query result.</returns>",
            "        /// <exception cref=\"OperationCanceledException\"><paramref name=\"cancellationToken\"/> is canceled.</exception>",
            "        /// <exception cref=\"ArgumentNullException\"><paramref name=\"query\"/> is <see langword=\"null\"/>.</exception>",
            "        /// <exception cref=\"InvalidOperationException\">No query handler is registered for the runtime type of <paramref name=\"query\"/>.</exception>",
            "        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Dispatches a strongly typed query using zero-allocation monomorphized routing.",
            "        /// </summary>",
            "        /// <typeparam name=\"TQuery\">The concrete query type.</typeparam>",
            "        /// <typeparam name=\"TResponse\">The response type produced by the query handler.</typeparam>",
            "        /// <param name=\"query\">The query instance to dispatch.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask{TResult}\"/> representing the asynchronous query result.</returns>",
            "        /// <exception cref=\"OperationCanceledException\"><paramref name=\"cancellationToken\"/> is canceled.</exception>",
            "        /// <exception cref=\"ArgumentNullException\"><paramref name=\"query\"/> is <see langword=\"null\"/>.</exception>",
            "        /// <exception cref=\"InvalidOperationException\">No query handler is registered for <typeparamref name=\"TQuery\"/>.</exception>",
            "        public ValueTask<TResponse> SendQuery<TQuery, TResponse>(TQuery query, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Publishes a notification to all registered notification handlers.",
            "        /// </summary>",
            "        /// <typeparam name=\"TNotification\">The notification type.</typeparam>",
            "        /// <param name=\"notification\">The notification instance to publish.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask\"/> representing the asynchronous publish operation.</returns>",
            "        /// <exception cref=\"OperationCanceledException\"><paramref name=\"cancellationToken\"/> is canceled.</exception>",
            "        /// <exception cref=\"ArgumentNullException\"><paramref name=\"notification\"/> is <see langword=\"null\"/>.</exception>",
            "        public async ValueTask Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Creates an asynchronous response stream for the specified stream request.",
            "        /// </summary>",
            "        /// <typeparam name=\"TResponse\">The streamed item type.</typeparam>",
            "        /// <param name=\"request\">The stream request instance to execute.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while enumerating the stream.</param>",
            "        /// <returns>An <see cref=\"IAsyncEnumerable{T}\"/> yielding streamed responses.</returns>",
            "        /// <exception cref=\"OperationCanceledException\"><paramref name=\"cancellationToken\"/> is canceled.</exception>",
            "        /// <exception cref=\"ArgumentNullException\"><paramref name=\"request\"/> is <see langword=\"null\"/>.</exception>",
            "        /// <exception cref=\"InvalidOperationException\">No stream handler is registered for the runtime type of <paramref name=\"request\"/>.</exception>",
            "        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Dispatches a command using the static, non-DI mediator registry.",
            "        /// </summary>",
            "        /// <typeparam name=\"TCommand\">The concrete command type.</typeparam>",
            "        /// <typeparam name=\"TResponse\">The response type produced by the command handler.</typeparam>",
            "        /// <param name=\"command\">The command instance to dispatch.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask{TResult}\"/> representing the asynchronous command result.</returns>",
            "        public static ValueTask<TResponse> SendCommandStatic<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Dispatches a query using the static, non-DI mediator registry.",
            "        /// </summary>",
            "        /// <typeparam name=\"TQuery\">The concrete query type.</typeparam>",
            "        /// <typeparam name=\"TResponse\">The response type produced by the query handler.</typeparam>",
            "        /// <param name=\"query\">The query instance to dispatch.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask{TResult}\"/> representing the asynchronous query result.</returns>",
            "        public static ValueTask<TResponse> SendQueryStatic<TQuery, TResponse>(TQuery query, CancellationToken cancellationToken = default)"
        }));

        dispatcherCode.Should().Contain(string.Join("\n", new[]
        {
            "        /// <summary>",
            "        /// Publishes a notification using the static, non-DI mediator registry.",
            "        /// </summary>",
            "        /// <typeparam name=\"TNotification\">The notification type.</typeparam>",
            "        /// <param name=\"notification\">The notification instance to publish.</param>",
            "        /// <param name=\"cancellationToken\">A token to observe while waiting for the task to complete.</param>",
            "        /// <returns>A <see cref=\"ValueTask\"/> representing the asynchronous publish operation.</returns>",
            "        public static ValueTask PublishStatic<TNotification>(TNotification notification, CancellationToken cancellationToken = default)"
        }));

        // Verify incremental generator caching on whitespace/comment edit
        var originalTree = compilation.SyntaxTrees.First();
        var updatedTree = CSharpSyntaxTree.ParseText(
            originalTree.ToString() + "\n// Documentation verification comment\n",
            parseOptions);
        var updatedCompilation = compilation.ReplaceSyntaxTree(originalTree, updatedTree);

        driver = (CSharpGeneratorDriver)driver.RunGenerators(updatedCompilation);
        var runResult2 = driver.GetRunResult();
        var genResult = Assert.Single(runResult2.Results);
        Assert.True(genResult.TrackedOutputSteps.TryGetValue("SourceOutput", out var sourceOutputSteps));
        var outputs = sourceOutputSteps.SelectMany(s => s.Outputs).ToList();
        outputs.Should().NotBeEmpty();
        outputs.Should().OnlyContain(o =>
            o.Reason == IncrementalStepRunReason.Cached || o.Reason == IncrementalStepRunReason.Unchanged);
    }
}
