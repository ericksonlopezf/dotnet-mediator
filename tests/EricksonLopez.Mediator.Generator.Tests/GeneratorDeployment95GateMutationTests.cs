// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mediator.Generator.Analyzers;
using EricksonLopez.Result;
using EricksonLopez.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

public sealed class GeneratorDeployment95GateMutationTests
{
    [Fact]
    public void DependencyInjectionGenerator_Generate_EmitsOrderedRegistrationsAndExecutesValidationAndResultFactories()
    {
        var emptyResultTypesModel = new MediatorModel(
            CommandHandlers: EquatableArray<HandlerDefinition>.Empty,
            QueryHandlers: EquatableArray<HandlerDefinition>.Empty,
            NotificationHandlers: EquatableArray<HandlerDefinition>.Empty,
            Notifications: EquatableArray<NotificationDefinition>.Empty,
            StreamHandlers: EquatableArray<HandlerDefinition>.Empty,
            AllBehaviors: EquatableArray<BehaviorDefinition>.Empty,
            ResultResponseTypes: EquatableArray<string>.Empty,
            HasResultFactoryContract: true,
            HasValidationFailureFactoryContract: true);

        string emptyDi = DependencyInjectionGenerator.Generate(emptyResultTypesModel);
        emptyDi.Should().NotContain("ResultFactory_");
        emptyDi.Should().NotContain("ValidationFailureFactory_");

        const string domainCode = """
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using EricksonLopez.Mediator;
        using EricksonLopez.Result;

        namespace DiExecSuite
        {
            public sealed record CmdZ : ICommand<Result<string>>;
            public sealed record CmdA : ICommand<Result<int>>;
            public sealed class CmdZHandler : ICommandHandler<CmdZ, Result<string>>
            {
                public ValueTask<Result<string>> Handle(CmdZ request, CancellationToken ct) => new(Result<string>.Success("Z"));
            }
            public sealed class CmdAHandler : ICommandHandler<CmdA, Result<int>>
            {
                public ValueTask<Result<int>> Handle(CmdA request, CancellationToken ct) => new(Result<int>.Success(1));
            }

            public sealed record QryZ : IQuery<int>;
            public sealed record QryA : IQuery<int>;
            public sealed class QryZHandler : IQueryHandler<QryZ, int>
            {
                public ValueTask<int> Handle(QryZ request, CancellationToken ct) => new(2);
            }
            public sealed class QryAHandler : IQueryHandler<QryA, int>
            {
                public ValueTask<int> Handle(QryA request, CancellationToken ct) => new(1);
            }

            public sealed record NoteItem : INotification;
            public sealed class NoteZHandler : INotificationHandler<NoteItem>
            {
                public ValueTask Handle(NoteItem notification, CancellationToken ct) => default;
            }
            public sealed class NoteAHandler : INotificationHandler<NoteItem>
            {
                public ValueTask Handle(NoteItem notification, CancellationToken ct) => default;
            }

            public sealed record StreamItemZ : IStreamRequest<int>;
            public sealed record StreamItemA : IStreamRequest<int>;
            public sealed class StreamZHandler : IStreamRequestHandler<StreamItemZ, int>
            {
                public async IAsyncEnumerable<int> Handle(StreamItemZ request, [EnumeratorCancellation] CancellationToken ct)
                {
                    await Task.CompletedTask;
                    yield return 2;
                }
            }
            public sealed class StreamAHandler : IStreamRequestHandler<StreamItemA, int>
            {
                public async IAsyncEnumerable<int> Handle(StreamItemA request, [EnumeratorCancellation] CancellationToken ct)
                {
                    await Task.CompletedTask;
                    yield return 1;
                }
            }

            public sealed class BehZ : IPipelineBehavior<CmdA, Result<int>>
            {
                public ValueTask<Result<int>> Handle<TNext>(CmdA request, TNext next, CancellationToken ct)
                    where TNext : struct, INext<Result<int>> => next.InvokeAsync();
            }
            public sealed class BehA : IPipelineBehavior<CmdA, Result<int>>
            {
                public ValueTask<Result<int>> Handle<TNext>(CmdA request, TNext next, CancellationToken ct)
                    where TNext : struct, INext<Result<int>> => next.InvokeAsync();
            }
        }
        """;

        var model = new MediatorModel(
            CommandHandlers: new[]
            {
                new HandlerDefinition("global::DiExecSuite.CmdZHandler", "global::DiExecSuite.CmdZ", "global::EricksonLopez.Result.Result<string>", EquatableArray<string>.Empty, "Scoped"),
                new HandlerDefinition("global::DiExecSuite.CmdAHandler", "global::DiExecSuite.CmdA", "EricksonLopez.Result.Result<int>", EquatableArray<string>.Empty, "Transient")
            },
            QueryHandlers: new[]
            {
                new HandlerDefinition("global::DiExecSuite.QryZHandler", "global::DiExecSuite.QryZ", "int", EquatableArray<string>.Empty, "Scoped"),
                new HandlerDefinition("global::DiExecSuite.QryAHandler", "global::DiExecSuite.QryA", "int", EquatableArray<string>.Empty, "Singleton")
            },
            NotificationHandlers: new[]
            {
                new HandlerDefinition("global::DiExecSuite.NoteZHandler", "global::DiExecSuite.NoteItem", "void", EquatableArray<string>.Empty, "Scoped"),
                new HandlerDefinition("global::DiExecSuite.NoteAHandler", "global::DiExecSuite.NoteItem", "void", EquatableArray<string>.Empty, "Transient")
            },
            Notifications: EquatableArray<NotificationDefinition>.Empty,
            StreamHandlers: new[]
            {
                new HandlerDefinition("global::DiExecSuite.StreamZHandler", "global::DiExecSuite.StreamItemZ", "int", EquatableArray<string>.Empty, "Scoped"),
                new HandlerDefinition("global::DiExecSuite.StreamAHandler", "global::DiExecSuite.StreamItemA", "int", EquatableArray<string>.Empty, "Singleton")
            },
            AllBehaviors: new[]
            {
                new BehaviorDefinition("global::DiExecSuite.BehZ", "Scoped"),
                new BehaviorDefinition("global::DiExecSuite.BehA", "Singleton")
            },
            ResultResponseTypes: new[]
            {
                "global::EricksonLopez.Result.Result<string>",
                "EricksonLopez.Result.Result<int>"
            },
            HasResultFactoryContract: true,
            HasValidationFailureFactoryContract: true);

        string diCode = DependencyInjectionGenerator.Generate(model);
        string dispatcherCode = DispatcherGenerator.Generate(model);

        // Verify strict ordinal sorting across every registration group and generated factory block
        diCode.IndexOf("TryAddTransient<global::DiExecSuite.CmdAHandler>()", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("TryAddScoped<global::DiExecSuite.CmdZHandler>()", StringComparison.Ordinal));
        diCode.IndexOf("TryAddSingleton<global::DiExecSuite.QryAHandler>()", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("TryAddScoped<global::DiExecSuite.QryZHandler>()", StringComparison.Ordinal));
        diCode.IndexOf("TryAddTransient<global::DiExecSuite.NoteAHandler>()", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("TryAddScoped<global::DiExecSuite.NoteZHandler>()", StringComparison.Ordinal));
        diCode.IndexOf("TryAddSingleton<global::DiExecSuite.StreamAHandler>()", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("TryAddScoped<global::DiExecSuite.StreamZHandler>()", StringComparison.Ordinal));
        diCode.IndexOf("TryAddSingleton<global::DiExecSuite.BehA>()", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("TryAddScoped<global::DiExecSuite.BehZ>()", StringComparison.Ordinal));

        // 'E' < 'g' in ASCII ordinal ordering: "EricksonLopez.Result.Result<int>" precedes "global::EricksonLopez.Result.Result<string>"
        diCode.IndexOf("IResultFactory<EricksonLopez.Result.Result<int>>", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("IResultFactory<global::EricksonLopez.Result.Result<string>>", StringComparison.Ordinal));
        diCode.IndexOf("IValidationFailureFactory<EricksonLopez.Result.Result<int>>", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("IValidationFailureFactory<global::EricksonLopez.Result.Result<string>>", StringComparison.Ordinal));
        diCode.IndexOf("class ResultFactory_EricksonLopez_Result_Result_int_", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("class ResultFactory_EricksonLopez_Result_Result_string_", StringComparison.Ordinal));
        diCode.IndexOf("class ValidationFailureFactory_EricksonLopez_Result_Result_int_", StringComparison.Ordinal)
            .Should().BeLessThan(diCode.IndexOf("class ValidationFailureFactory_EricksonLopez_Result_Result_string_", StringComparison.Ordinal));

        diCode.Should().Contain("[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]");

        var asm = CompileToAssembly("DiValidationExecAsm", out var alc, domainCode, dispatcherCode, diCode);
        try
        {
            var services = new ServiceCollection();
            var addMethod = asm.GetType("Microsoft.Extensions.DependencyInjection.GeneratedMediatorExtensions")!
                .GetMethod("AddEricksonLopezMediator")!;
            addMethod.Invoke(null, new object[] { services, ServiceLifetime.Scoped });

            using var provider = services.BuildServiceProvider();

            var valFactory = provider.GetRequiredService<IValidationFailureFactory<Result<int>>>();
            var valResult = ValidationResult.Failure(
                new ValidationFailure("Amount", "Must be positive", errorCode: "AMT_01"),
                new ValidationFailure("   ", "Whitespace model error", errorCode: "   "),
                new ValidationFailure(string.Empty, "Empty model error", errorCode: string.Empty),
                new ValidationFailure("Sku", "Invalid SKU", errorCode: null));

            Result<int> failedInt = valFactory.CreateFailure(valResult);
            failedInt.IsFailure.Should().BeTrue();
            failedInt.Error.Code.Should().Be("Validation.Failed");
            failedInt.Error.Message.Should().Be("4 validation error(s) occurred.");
            failedInt.Error.Type.Should().Be(ErrorType.Validation);
            failedInt.Error.Severity.Should().Be(ErrorSeverity.Warning);
            failedInt.Error.InnerErrors.Should().HaveCount(4);

            failedInt.Error.InnerErrors[0].Code.Should().Be("AMT_01");
            failedInt.Error.InnerErrors[0].Message.Should().Be("Must be positive");
            failedInt.Error.InnerErrors[0].Type.Should().Be(ErrorType.Validation);
            failedInt.Error.InnerErrors[0].Severity.Should().Be(ErrorSeverity.Error);
            failedInt.Error.InnerErrors[0].Metadata["propertyName"].Should().Be("Amount");

            failedInt.Error.InnerErrors[1].Code.Should().Be("Validation.Model");
            failedInt.Error.InnerErrors[1].Metadata["propertyName"].Should().Be("   ");

            failedInt.Error.InnerErrors[2].Code.Should().Be("Validation.Model");
            failedInt.Error.InnerErrors[2].Metadata["propertyName"].Should().Be(string.Empty);

            failedInt.Error.InnerErrors[3].Code.Should().Be("Validation.Sku");
            failedInt.Error.InnerErrors[3].Metadata["propertyName"].Should().Be("Sku");

            var resFactory = provider.GetRequiredService<EricksonLopez.Mediator.Result.IResultFactory<Result<string>>>();
            Result<string> failedStr = resFactory.CreateFailure(Error.Validation("E_STR", "String failure"));
            failedStr.IsFailure.Should().BeTrue();
            failedStr.Error.Code.Should().Be("E_STR");
        }
        finally
        {
            alc.Unload();
        }
    }

    [Fact]
    public void Generate_WhenHandlersExceed500ChunkThreshold_EmitsExactChunkedSwitchAndValidationGuards()
    {
        var cmds501 = Enumerable.Range(0, 501)
            .Select(i => new HandlerDefinition(
                $"global::ChunkSync.CmdH{i}",
                $"global::ChunkSync.Cmd{i}",
                "int",
                i == 0 ? new EquatableArray<string>(new[] { "global::ChunkSync.Beh0" }) : EquatableArray<string>.Empty,
                "Singleton",
                Validations: i == 0
                    ? new EquatableArray<PropertyValidation>(new[]
                    {
                        new PropertyValidation("Id", "global::System.Guid", "NotEmpty", null, 0, 0, 0, 0, null, true, false, false),
                        new PropertyValidation("Items", "int[]", "NotEmpty", null, 0, 0, 0, 0, null, false, false, false)
                    })
                    : EquatableArray<PropertyValidation>.Empty,
                RequestSafeName: i == 0 ? null : $"SyncCmdSafe_{i}"))
            .ToArray();

        var qrys501 = Enumerable.Range(0, 501)
            .Select(i => new HandlerDefinition(
                $"global::ChunkSync.QryH{i}",
                $"global::ChunkSync.Qry{i}",
                "int",
                EquatableArray<string>.Empty,
                "Singleton",
                RequestSafeName: i == 0 ? null : $"SyncQrySafe_{i}"))
            .ToArray();

        var notes = new[]
        {
            new NotificationDefinition(
                "global::ChunkSync.Note0",
                EquatableArray<string>.Empty,
                "Sequential",
                new[] { new HandlerDefinition("global::ChunkSync.NoteH0", "global::ChunkSync.Note0", "void", EquatableArray<string>.Empty, "Scoped", RequestSafeName: null) },
                NotificationSafeName: null)
        };

        var streams = new[]
        {
            new HandlerDefinition("global::ChunkSync.StrH0", "global::ChunkSync.Str0", "int", EquatableArray<string>.Empty, "Scoped", RequestSafeName: null)
        };

        var model = new MediatorModel(
            CommandHandlers: cmds501,
            QueryHandlers: qrys501,
            NotificationHandlers: notes[0].Handlers,
            Notifications: notes,
            StreamHandlers: streams,
            AllBehaviors: EquatableArray<BehaviorDefinition>.Empty,
            ResultResponseTypes: EquatableArray<string>.Empty);

        string code = DispatcherGenerator.Generate(model);

        code.Should().Contain("if (TryDispatchCommandChunk_0<TResponse>(command, cancellationToken, out var result_0)) return result_0;");
        code.Should().Contain("if (TryDispatchCommandChunk_1<TResponse>(command, cancellationToken, out var result_1)) return result_1;");
        code.Should().NotContain("TryDispatchCommandChunk_2");
        code.Should().NotContain("TryDispatchCommandChunk_-1");
        code.Should().Contain("throw new InvalidOperationException($\"ELM001: No command handler found for {command.GetType()}\");");
        code.Should().Contain("private bool TryDispatchCommandChunk_0<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        code.Should().Contain("private bool TryDispatchCommandChunk_1<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        code.Should().Contain("switch (command)");
        code.Should().Contain("case global::ChunkSync.Cmd0 req:");
        code.Should().Contain("result = Dispatch_ChunkSync_Cmd0<TResponse>(req, cancellationToken);");
        code.Should().Contain("case global::ChunkSync.Cmd500 req:");
        code.Should().Contain("result = Dispatch_SyncCmdSafe_500<TResponse>(req, cancellationToken);");
        code.Should().Contain("return true;");
        code.Should().Contain("result = default;");
        code.Should().Contain("return false;");

        code.Should().Contain("if (TryDispatchQueryChunk_0<TResponse>(query, cancellationToken, out var result_0)) return result_0;");
        code.Should().Contain("if (TryDispatchQueryChunk_1<TResponse>(query, cancellationToken, out var result_1)) return result_1;");
        code.Should().NotContain("TryDispatchQueryChunk_2");
        code.Should().NotContain("TryDispatchQueryChunk_-1");
        code.Should().Contain("throw new InvalidOperationException($\"ELM001: No query handler found for {query.GetType()}\");");
        code.Should().Contain("private bool TryDispatchQueryChunk_0<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        code.Should().Contain("private bool TryDispatchQueryChunk_1<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken, out ValueTask<TResponse> result)");
        code.Should().Contain("switch (query)");
        code.Should().Contain("case global::ChunkSync.Qry0 req:");
        code.Should().Contain("result = Dispatch_ChunkSync_Qry0<TResponse>(req, cancellationToken);");
        code.Should().Contain("case global::ChunkSync.Qry500 req:");
        code.Should().Contain("result = Dispatch_SyncQrySafe_500<TResponse>(req, cancellationToken);");

        code.Should().Contain("if (req.Id == global::Guid.Empty) throw new global::EricksonLopez.Mediator.MediatorValidationException(\"Id must not be empty.\");");
        code.Should().Contain("if (req.Items == null || !global::System.Linq.Enumerable.Any(req.Items)) throw new global::EricksonLopez.Mediator.MediatorValidationException(\"Items must not be empty.\");");
        code.Should().Contain("await DispatchNotification_ChunkSync_Note0(n, cancellationToken).ConfigureAwait(false);");
        code.Should().Contain("s_attributedTypes_ChunkSync_Cmd0");
    }

    [Fact]
    public async Task DispatcherGenerator_Generate_Enforces500SwitchChunkBoundaryAndExecutesChunkedDispatch()
    {
        var cmds500 = Enumerable.Range(0, 500)
            .Select(i => new HandlerDefinition($"global::ChunkSuite.CmdH{i}", $"global::ChunkSuite.Cmd{i}", "int", EquatableArray<string>.Empty, "Singleton"))
            .ToArray();
        var qrys500 = Enumerable.Range(0, 500)
            .Select(i => new HandlerDefinition($"global::ChunkSuite.QryH{i}", $"global::ChunkSuite.Qry{i}", "int", EquatableArray<string>.Empty, "Singleton"))
            .ToArray();

        var exactBoundaryModel = new MediatorModel(
            CommandHandlers: cmds500,
            QueryHandlers: qrys500,
            NotificationHandlers: EquatableArray<HandlerDefinition>.Empty,
            Notifications: EquatableArray<NotificationDefinition>.Empty,
            StreamHandlers: EquatableArray<HandlerDefinition>.Empty,
            AllBehaviors: EquatableArray<BehaviorDefinition>.Empty,
            ResultResponseTypes: EquatableArray<string>.Empty);

        string boundaryCode = DispatcherGenerator.Generate(exactBoundaryModel);
        boundaryCode.Should().NotContain("TryDispatchCommandChunk_");
        boundaryCode.Should().NotContain("TryDispatchQueryChunk_");

        var sbSource = new StringBuilder();
        sbSource.AppendLine("using System.Threading;");
        sbSource.AppendLine("using System.Threading.Tasks;");
        sbSource.AppendLine("using EricksonLopez.Mediator;");
        sbSource.AppendLine("namespace ChunkSuite {");
        sbSource.AppendLine("public sealed record UnregisteredCmd : ICommand<int>;");
        sbSource.AppendLine("public sealed record UnregisteredQry : IQuery<int>;");

        var cmds501 = new HandlerDefinition[501];
        var qrys501 = new HandlerDefinition[501];
        for (int i = 0; i < 501; i++)
        {
            sbSource.AppendLine($"public sealed record Cmd{i} : ICommand<int>;");
            sbSource.AppendLine($"public sealed class CmdH{i} : ICommandHandler<Cmd{i}, int> {{ public ValueTask<int> Handle(Cmd{i} r, CancellationToken ct) => new({i}); }}");
            sbSource.AppendLine($"public sealed record Qry{i} : IQuery<int>;");
            sbSource.AppendLine($"public sealed class QryH{i} : IQueryHandler<Qry{i}, int> {{ public ValueTask<int> Handle(Qry{i} r, CancellationToken ct) => new({1000 + i}); }}");

            cmds501[i] = new HandlerDefinition($"global::ChunkSuite.CmdH{i}", $"global::ChunkSuite.Cmd{i}", "int", EquatableArray<string>.Empty, "Singleton", RequestSafeName: i == 0 ? null : $"CustomCmdSafe_{i}");
            qrys501[i] = new HandlerDefinition($"global::ChunkSuite.QryH{i}", $"global::ChunkSuite.Qry{i}", "int", EquatableArray<string>.Empty, "Singleton", RequestSafeName: i == 0 ? null : $"CustomQrySafe_{i}");
        }
        sbSource.AppendLine("}");

        var chunkedModel = new MediatorModel(
            CommandHandlers: cmds501,
            QueryHandlers: qrys501,
            NotificationHandlers: EquatableArray<HandlerDefinition>.Empty,
            Notifications: EquatableArray<NotificationDefinition>.Empty,
            StreamHandlers: EquatableArray<HandlerDefinition>.Empty,
            AllBehaviors: EquatableArray<BehaviorDefinition>.Empty,
            ResultResponseTypes: EquatableArray<string>.Empty);

        string chunkedDisp = DispatcherGenerator.Generate(chunkedModel);
        string chunkedDi = DependencyInjectionGenerator.Generate(chunkedModel);

        chunkedDisp.Should().Contain("TryDispatchCommandChunk_0<TResponse>");
        chunkedDisp.Should().Contain("TryDispatchCommandChunk_1<TResponse>");
        chunkedDisp.Should().NotContain("TryDispatchCommandChunk_2");
        chunkedDisp.Should().Contain("TryDispatchQueryChunk_0<TResponse>");
        chunkedDisp.Should().Contain("TryDispatchQueryChunk_1<TResponse>");
        chunkedDisp.Should().NotContain("TryDispatchQueryChunk_2");

        var asm = CompileToAssembly("Chunked501ExecAsm", out var alc, sbSource.ToString(), chunkedDisp, chunkedDi);
        try
        {
            var services = new ServiceCollection();
            asm.GetType("Microsoft.Extensions.DependencyInjection.GeneratedMediatorExtensions")!
                .GetMethod("AddEricksonLopezMediator")!
                .Invoke(null, new object[] { services, ServiceLifetime.Scoped });

            using var sp = services.BuildServiceProvider();
            var mediator = sp.GetRequiredService<IMediator>();

            var cmd0 = (ICommand<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.Cmd0")!)!;
            var cmd499 = (ICommand<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.Cmd499")!)!;
            var cmd500 = (ICommand<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.Cmd500")!)!;
            (await mediator.Send(cmd0)).Should().Be(0);
            (await mediator.Send(cmd499)).Should().Be(499);
            (await mediator.Send(cmd500)).Should().Be(500);

            var qry0 = (IQuery<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.Qry0")!)!;
            var qry499 = (IQuery<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.Qry499")!)!;
            var qry500 = (IQuery<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.Qry500")!)!;
            (await mediator.Send(qry0)).Should().Be(1000);
            (await mediator.Send(qry499)).Should().Be(1499);
            (await mediator.Send(qry500)).Should().Be(1500);

            var unregCmd = (ICommand<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.UnregisteredCmd")!)!;
            Func<Task> actCmd = async () => await mediator.Send(unregCmd);
            await actCmd.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("ELM001: No command handler found for ChunkSuite.UnregisteredCmd");

            var unregQry = (IQuery<int>)Activator.CreateInstance(asm.GetType("ChunkSuite.UnregisteredQry")!)!;
            Func<Task> actQry = async () => await mediator.Send(unregQry);
            await actQry.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("ELM001: No query handler found for ChunkSuite.UnregisteredQry");
        }
        finally
        {
            alc.Unload();
        }
    }

    [Fact]
    public async Task DispatcherGenerator_Generate_ParallelAndSequentialAggregateNotifications_ExecuteChildScopesAndAggregateExceptions()
    {
        const string noteSource = """
        using System;
        using System.Collections.Concurrent;
        using System.Threading;
        using System.Threading.Tasks;
        using EricksonLopez.Mediator;

        namespace ParallelNoteSuite
        {
            public sealed class ScopedMarker
            {
                public Guid ScopeId { get; } = Guid.NewGuid();
            }

            public static class ScopeRecorder
            {
                public static readonly ConcurrentBag<Guid> ObservedScopes = new();
                public static bool ShouldThrow;
            }

            public sealed record EmptyParallelNote : INotification;
            public sealed record ParallelWorkNote : INotification;
            public sealed record SeqAggWorkNote : INotification;

            public sealed class ParallelHandlerA : INotificationHandler<ParallelWorkNote>
            {
                private readonly ScopedMarker _marker;
                public ParallelHandlerA(ScopedMarker marker) => _marker = marker;
                public ValueTask Handle(ParallelWorkNote notification, CancellationToken ct)
                {
                    ScopeRecorder.ObservedScopes.Add(_marker.ScopeId);
                    if (ScopeRecorder.ShouldThrow) throw new InvalidOperationException("ParallelBoomA");
                    return default;
                }
            }

            public sealed class ParallelHandlerB : INotificationHandler<ParallelWorkNote>
            {
                private readonly ScopedMarker _marker;
                public ParallelHandlerB(ScopedMarker marker) => _marker = marker;
                public ValueTask Handle(ParallelWorkNote notification, CancellationToken ct)
                {
                    ScopeRecorder.ObservedScopes.Add(_marker.ScopeId);
                    if (ScopeRecorder.ShouldThrow) throw new ArgumentException("ParallelBoomB");
                    return default;
                }
            }

            public sealed class SeqAggHandlerA : INotificationHandler<SeqAggWorkNote>
            {
                public ValueTask Handle(SeqAggWorkNote notification, CancellationToken ct)
                {
                    if (ScopeRecorder.ShouldThrow) throw new InvalidOperationException("SeqBoomA");
                    return default;
                }
            }

            public sealed class SeqAggHandlerB : INotificationHandler<SeqAggWorkNote>
            {
                public ValueTask Handle(SeqAggWorkNote notification, CancellationToken ct)
                {
                    if (ScopeRecorder.ShouldThrow) throw new ArgumentException("SeqBoomB");
                    return default;
                }
            }
        }
        """;

        var pHandlers = new[]
        {
            new HandlerDefinition("global::ParallelNoteSuite.ParallelHandlerA", "global::ParallelNoteSuite.ParallelWorkNote", "void", EquatableArray<string>.Empty, "Scoped"),
            new HandlerDefinition("global::ParallelNoteSuite.ParallelHandlerB", "global::ParallelNoteSuite.ParallelWorkNote", "void", EquatableArray<string>.Empty, "Scoped")
        };
        var sHandlers = new[]
        {
            new HandlerDefinition("global::ParallelNoteSuite.SeqAggHandlerA", "global::ParallelNoteSuite.SeqAggWorkNote", "void", EquatableArray<string>.Empty, "Scoped"),
            new HandlerDefinition("global::ParallelNoteSuite.SeqAggHandlerB", "global::ParallelNoteSuite.SeqAggWorkNote", "void", EquatableArray<string>.Empty, "Scoped")
        };

        var model = new MediatorModel(
            CommandHandlers: EquatableArray<HandlerDefinition>.Empty,
            QueryHandlers: EquatableArray<HandlerDefinition>.Empty,
            NotificationHandlers: pHandlers.Concat(sHandlers).ToArray(),
            Notifications: new[]
            {
                new NotificationDefinition("global::ParallelNoteSuite.EmptyParallelNote", EquatableArray<string>.Empty, "Parallel", EquatableArray<HandlerDefinition>.Empty),
                new NotificationDefinition("global::ParallelNoteSuite.ParallelWorkNote", EquatableArray<string>.Empty, "Parallel", pHandlers),
                new NotificationDefinition("global::ParallelNoteSuite.SeqAggWorkNote", EquatableArray<string>.Empty, "SequentialAggregateExceptions", sHandlers)
            },
            StreamHandlers: EquatableArray<HandlerDefinition>.Empty,
            AllBehaviors: EquatableArray<BehaviorDefinition>.Empty,
            ResultResponseTypes: EquatableArray<string>.Empty);

        string disp = DispatcherGenerator.Generate(model);
        string di = DependencyInjectionGenerator.Generate(model);

        var asm = CompileToAssembly("ParallelNoteExecAsm", out var alc, noteSource, disp, di);
        try
        {
            var services = new ServiceCollection();
            var markerType = asm.GetType("ParallelNoteSuite.ScopedMarker")!;
            services.AddScoped(markerType);
            asm.GetType("Microsoft.Extensions.DependencyInjection.GeneratedMediatorExtensions")!
                .GetMethod("AddEricksonLopezMediator")!
                .Invoke(null, new object[] { services, ServiceLifetime.Scoped });

            using var rootSp = services.BuildServiceProvider();
            using var callerScope = rootSp.CreateScope();
            var callerScopeId = (Guid)markerType.GetProperty("ScopeId")!.GetValue(callerScope.ServiceProvider.GetRequiredService(markerType))!;
            var mediator = callerScope.ServiceProvider.GetRequiredService<IMediator>();

            var emptyNote = (INotification)Activator.CreateInstance(asm.GetType("ParallelNoteSuite.EmptyParallelNote")!)!;
            var parallelNote = (INotification)Activator.CreateInstance(asm.GetType("ParallelNoteSuite.ParallelWorkNote")!)!;
            var seqAggNote = (INotification)Activator.CreateInstance(asm.GetType("ParallelNoteSuite.SeqAggWorkNote")!)!;

            var recorderType = asm.GetType("ParallelNoteSuite.ScopeRecorder")!;
            var bag = (ConcurrentBag<Guid>)recorderType.GetField("ObservedScopes")!.GetValue(null)!;
            var shouldThrowField = recorderType.GetField("ShouldThrow")!;

            await mediator.Publish(emptyNote);
            await mediator.Publish(parallelNote);
            await mediator.Publish(seqAggNote);

            var scopes = bag.ToArray();
            scopes.Should().HaveCount(2);
            scopes[0].Should().NotBe(scopes[1]);
            scopes.Should().NotContain(callerScopeId);

            shouldThrowField.SetValue(null, true);
            Func<Task> parallelFail = async () => await mediator.Publish(parallelNote);
            var pEx = await parallelFail.Should().ThrowAsync<NotificationHandlerAggregateException>();
            pEx.Which.HandlerExceptions.Should().HaveCount(2);

            Func<Task> seqFail = async () => await mediator.Publish(seqAggNote);
            var sEx = await seqFail.Should().ThrowAsync<NotificationHandlerAggregateException>();
            sEx.Which.HandlerExceptions.Should().HaveCount(2);
        }
        finally
        {
            alc.Unload();
        }
    }

    [Fact]
    public void DiagnosticDescriptors_DiagnosticInfo_And_EquatableArray_AllContractsAndBoundaries_KillMutants()
    {
        var fields = typeof(DiagnosticDescriptors)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(DiagnosticDescriptor))
            .ToList();

        fields.Should().HaveCount(17);
        foreach (var field in fields)
        {
            var d = (DiagnosticDescriptor)field.GetValue(null)!;
            d.Id.Should().StartWith("ELM");
            d.HelpLinkUri.Should().Be($"https://github.com/ericksonlopezf/dotnet-mediator/blob/main/docs/rules/{d.Id.ToLowerInvariant()}.md");
        }
        DiagnosticDescriptors.ELM012.Description.ToString().Should().Contain("StaticMediator");
        DiagnosticDescriptors.ELM013.Description.ToString().Should().Contain("immutable");
        DiagnosticDescriptors.ELM014.Description.ToString().Should().Contain("UseGlobalBehavior");

        // DiagnosticInfo boundaries (invoked via reflection since DiagnosticInfo is internal)
        var diagInfoType = typeof(DispatcherGenerator).Assembly.GetType("EricksonLopez.Mediator.Generator.DiagnosticInfo")!;
        var createMethod = diagInfoType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!;
        var toDiagnosticMethod = diagInfoType.GetMethod("ToDiagnostic", BindingFlags.Public | BindingFlags.Instance)!;
        var hasLocationProp = diagInfoType.GetProperty("HasLocation")!;
        var messageArgsProp = diagInfoType.GetProperty("MessageArgs")!;
        var ctor = diagInfoType.GetConstructors().Single();

        var filePathProp = diagInfoType.GetProperty("FilePath")!;
        var noLocNull = createMethod.Invoke(null, new object?[] { DiagnosticDescriptors.ELM001, null, new[] { "ReqA" } })!;
        ((bool)hasLocationProp.GetValue(noLocNull)!).Should().BeFalse();
        ((string)filePathProp.GetValue(noLocNull)!).Should().BeEmpty();
        var dNull = (Diagnostic)toDiagnosticMethod.Invoke(noLocNull, new object?[] { null })!;
        dNull.Location.Should().Be(Location.None);
        dNull.GetMessage().Should().Be("No handler found for ReqA");

        var braceDescriptor = new DiagnosticDescriptor("ELM999", "Title", "Literal {unformatted} braces", "Design", DiagnosticSeverity.Warning, isEnabledByDefault: true);
        var noArgsBrace = createMethod.Invoke(null, new object?[] { braceDescriptor, Location.None, Array.Empty<string>() })!;
        var dBrace = (Diagnostic)toDiagnosticMethod.Invoke(noArgsBrace, new object?[] { null })!;
        dBrace.GetMessage().Should().Be("Literal {unformatted} braces");

        var treeDup1 = CSharpSyntaxTree.ParseText("class DupFirst { int X; }", path: "Dup.cs");
        var treeDup2 = CSharpSyntaxTree.ParseText("class DupSecond { int Y; int Z; }", path: "Dup.cs");
        var dupComp = CSharpCompilation.Create("DupTreeComp", new[] { treeDup1, treeDup2 });
        var firstMatchInfo = ctor.Invoke(new object[]
        {
            braceDescriptor,
            true,
            "Dup.cs",
            new TextSpan(0, 5),
            default(LinePositionSpan),
            EquatableArray<string>.Empty
        });
        ((Diagnostic)toDiagnosticMethod.Invoke(firstMatchInfo, new object?[] { dupComp })!).Location.SourceTree.Should().BeSameAs(treeDup1);

        var noLocNone = createMethod.Invoke(null, new object?[] { DiagnosticDescriptors.ELM001, Location.None, Array.Empty<string>() })!;
        ((bool)hasLocationProp.GetValue(noLocNone)!).Should().BeFalse();
        ((EquatableArray<string>)messageArgsProp.GetValue(noLocNone)!).Count.Should().Be(0);
        ((Diagnostic)toDiagnosticMethod.Invoke(noLocNone, new object?[] { null })!).Location.Should().Be(Location.None);

        var tree = CSharpSyntaxTree.ParseText("class Sample {}", path: "Sample.cs");
        var comp = CSharpCompilation.Create(
            "DiagBoundaryComp",
            new[] { tree },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });
        var objSym = comp.GetSpecialType(SpecialType.System_Object);
        var metadataDiag = createMethod.Invoke(null, new object?[] { DiagnosticDescriptors.ELM001, objSym.Locations.First(), new[] { "Obj" } })!;
        ((bool)hasLocationProp.GetValue(metadataDiag)!).Should().BeFalse();

        // Exact boundary TextSpan.End == tree.Length binds to in-tree Location; TextSpan.End == tree.Length + 1 falls back
        var exactEndInfo = ctor.Invoke(new object[]
        {
            DiagnosticDescriptors.ELM001,
            true,
            "Sample.cs",
            new TextSpan(0, tree.Length),
            default(LinePositionSpan),
            (EquatableArray<string>)new[] { "BoundaryOk" }
        });
        ((Diagnostic)toDiagnosticMethod.Invoke(exactEndInfo, new object?[] { comp })!).Location.SourceTree.Should().BeSameAs(tree);

        var overEndInfo = ctor.Invoke(new object[]
        {
            DiagnosticDescriptors.ELM001,
            true,
            "Sample.cs",
            new TextSpan(0, tree.Length + 1),
            default(LinePositionSpan),
            (EquatableArray<string>)new[] { "BoundaryOver" }
        });
        ((Diagnostic)toDiagnosticMethod.Invoke(overEndInfo, new object?[] { comp })!).Location.SourceTree.Should().BeNull();

        var wrongFileInfo = ctor.Invoke(new object[]
        {
            DiagnosticDescriptors.ELM001,
            true,
            "Other.cs",
            new TextSpan(0, 2),
            default(LinePositionSpan),
            EquatableArray<string>.Empty
        });
        ((Diagnostic)toDiagnosticMethod.Invoke(wrongFileInfo, new object?[] { comp })!).Location.SourceTree.Should().BeNull();

        // EquatableArray<ISymbol> & polynomial GetHashCode
        var intSym = comp.GetSpecialType(SpecialType.System_Int32);
        var symArr1 = new EquatableArray<ISymbol>(new ISymbol[] { objSym, intSym });
        var symArr2 = new EquatableArray<ISymbol>(new ISymbol[] { objSym, intSym });
        var symArr3 = new EquatableArray<ISymbol>(new ISymbol[] { intSym, objSym });
        symArr1.Equals(symArr2).Should().BeTrue();
        symArr1.GetHashCode().Should().Be(symArr2.GetHashCode());
        symArr1.Equals(symArr3).Should().BeFalse();

        EquatableArray<string?> defaultArr = default;
        defaultArr.GetHashCode().Should().Be(0);
        defaultArr.ToArray().Should().BeEmpty();
        defaultArr.ToList().Should().BeEmpty();
        defaultArr.AsEnumerable().Should().BeEmpty();

        var polyArr = new EquatableArray<string?>(new[] { "alpha", null, "beta" });
        int expectedHash = unchecked(((17 * 31 + "alpha".GetHashCode()) * 31 + 0) * 31 + "beta".GetHashCode());
        polyArr.GetHashCode().Should().Be(expectedHash);
    }

    [Fact]
    public async Task Analyzers_Immutability_PipelineRegistrationParity_And_StaticMediatorCaptive_AllBranches_KillMutants()
    {
        const string analyzerSuiteCode = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.Threading;
        using System.Threading.Tasks;
        using EricksonLopez.Mediator;
        using Microsoft.Extensions.DependencyInjection;
        using Microsoft.Extensions.DependencyInjection.Extensions;

        [assembly: UseGlobalBehavior(typeof(AnalyzerKillSuite.DeclaredGlobalBehavior<,>), 1)]

        namespace EricksonLopez.Mediator.FluentValidation
        {
            public sealed class ValidationPipelineBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
            {
                public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.InvokeAsync();
            }
        }
        namespace EricksonLopez.Mediator.Caching
        {
            public sealed class CachingPipelineBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
            {
                public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.InvokeAsync();
            }
            public sealed class CacheInvalidationPipelineBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
            {
                public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.InvokeAsync();
            }
        }
        namespace EricksonLopez.Mediator.OpenTelemetry
        {
            public sealed class OpenTelemetryBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
            {
                public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.InvokeAsync();
            }
        }
        namespace EricksonLopez.Mediator.RateLimiting
        {
            public sealed class RateLimitingBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
            {
                public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.InvokeAsync();
            }
        }

        namespace AnalyzerKillSuite
        {
            public enum IgnoredEnum { A }
            public interface IIgnoredContract : ICommand<int> { }

            public struct MutableStructCmd : ICommand<int>
            {
                public int MutableField;
                internal int InternalMutableField;
                public readonly List<int> ReadonlyMutableCollectionField;
                internal readonly Dictionary<string, int> InternalDictField;
                public int MutableProp { get; set; }
                internal int InternalSetterProp { get; internal set; }
                internal string[] ArrayProp { get; init; }
                public HashSet<int> HashSetProp { get; }
                public Queue<int> QueueProp { get; }
                public Stack<int> StackProp { get; }
                public LinkedList<int> LinkedListProp { get; }
                public SortedList<int, int> SortedListProp { get; }
                public SortedDictionary<int, int> SortedDictProp { get; }
                public SortedSet<int> SortedSetProp { get; }
                public Collection<int> CollectionProp { get; }
                public IList<int> IListProp { get; }
                public ICollection<int> ICollectionProp { get; }
                public IDictionary<string, int> IDictProp { get; }
                public ISet<int> ISetProp { get; }
                public ArrayList ArrayListProp { get; }
                private int PrivateMutableField;
                private int PrivateMutableProp { get; set; }
                public static int StaticMutableField;
                public static int StaticMutableProp { get; set; }
            }

            public class MutableClassCmd : ICommand<int>
            {
                protected int ProtectedMutableField;
                protected internal int ProtIntMutableField;
                protected readonly ObservableCollection<string> ProtectedObsField = new();
                protected internal readonly Hashtable ProtIntHashField = new();
                protected int ProtectedSetterProp { get; protected set; }
                protected internal int ProtIntSetterProp { get; protected internal set; }
                protected ObservableCollection<string> ObsProp { get; } = new();
                protected internal Hashtable HashProp { get; } = new();
            }

            public readonly record struct CleanImmutableCmd(int Id) : ICommand<int>;

            public sealed class DeclaredGlobalBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
            {
                public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.InvokeAsync();
            }

            public sealed class MissingGlobalBehavior<TReq, TRes> : IPipelineBehavior<TReq, TRes>
            {
                public ValueTask<TRes> Handle<TNext>(TReq r, TNext n, CancellationToken ct) where TNext : struct, INext<TRes> => n.InvokeAsync();
            }

            public static class HelperRegistrations
            {
                public static void AddMediatorFluentValidation(this IServiceCollection s) { }
                public static void AddMediatorCaching(this IServiceCollection s) { }
                public static void AddMediatorCacheInvalidation(this IServiceCollection s) { }
                public static void AddMediatorOpenTelemetry(this IServiceCollection s) { }
                public static void AddMediatorRateLimiting(this IServiceCollection s) { }

                public static void Configure(IServiceCollection services)
                {
                    services.AddMediatorFluentValidation();
                    services.AddMediatorCaching();
                    services.AddMediatorCacheInvalidation();
                    services.AddMediatorOpenTelemetry();
                    services.AddMediatorRateLimiting();
                    services.AddTransient(typeof(IPipelineBehavior<,>), typeof(MissingGlobalBehavior<,>));
                    services.AddScoped(typeof(IPipelineBehavior<,>), typeof(MissingGlobalBehavior<,>));
                    services.AddSingleton(typeof(IPipelineBehavior<,>), typeof(MissingGlobalBehavior<,>));
                    services.TryAddTransient(typeof(IPipelineBehavior<,>), typeof(MissingGlobalBehavior<,>));
                    services.TryAddScoped(typeof(IPipelineBehavior<,>), typeof(MissingGlobalBehavior<,>));
                    services.TryAddSingleton(typeof(IPipelineBehavior<,>), typeof(MissingGlobalBehavior<,>));
                    services.AddScoped(typeof(IPipelineBehavior<,>), typeof(DeclaredGlobalBehavior<,>));
                    services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(MissingGlobalBehavior<,>)));
                }
            }

            public class DbContext { }
            public class IntermediateDbLayer : DbContext { }
            public sealed class DerivedSalesContext : IntermediateDbLayer { }
            public sealed class OrderDbContext { }

            [AttributeUsage(AttributeTargets.Class)]
            public sealed class ServiceLifetimeAttribute : Attribute
            {
                public ServiceLifetimeAttribute(int lifetime) { }
            }

            [ServiceLifetime(1)]
            public sealed class ScopedDep { }

            public sealed class DisposableHandler : ICommandHandler<CleanImmutableCmd, int>, IDisposable
            {
                public ValueTask<int> Handle(CleanImmutableCmd r, CancellationToken ct) => new(1);
                public void Dispose() { }
            }

            [ServiceLifetime(1)]
            public sealed class ScopedAnnotatedHandler : ICommandHandler<CleanImmutableCmd, int>
            {
                public ValueTask<int> Handle(CleanImmutableCmd r, CancellationToken ct) => new(1);
            }

            public sealed class DbCtorHandler : ICommandHandler<CleanImmutableCmd, int>
            {
                public DbCtorHandler(DerivedSalesContext db) { }
                public ValueTask<int> Handle(CleanImmutableCmd r, CancellationToken ct) => new(1);
            }

            public sealed class DisposableCtorHandler : ICommandHandler<CleanImmutableCmd, int>
            {
                public DisposableCtorHandler(IDisposable disp) { }
                public ValueTask<int> Handle(CleanImmutableCmd r, CancellationToken ct) => new(1);
            }

            public sealed class ScopedCtorHandler : ICommandHandler<CleanImmutableCmd, int>
            {
                public ScopedCtorHandler(ScopedDep dep) { }
                public ValueTask<int> Handle(CleanImmutableCmd r, CancellationToken ct) => new(1);
            }

            public sealed class DbFieldHandler : ICommandHandler<CleanImmutableCmd, int>
            {
                private readonly OrderDbContext _db = new();
                public ValueTask<int> Handle(CleanImmutableCmd r, CancellationToken ct) => new(1);
            }

            public sealed class DisposablePropHandler : ICommandHandler<CleanImmutableCmd, int>
            {
                public IAsyncDisposable Resource { get; init; } = null!;
                public ValueTask<int> Handle(CleanImmutableCmd r, CancellationToken ct) => new(1);
            }

            public static class StaticWiring
            {
                private static ICommandHandler<CleanImmutableCmd, int> BuildViaInterfaceReturn()
                {
                    return new DbFieldHandler();
                }

                private static DisposablePropHandler BuildDirect() => new();

                public static void WireAll()
                {
                    StaticMediator.RegisterCommandHandler<CleanImmutableCmd, int>(new DisposableHandler());
                    var localScoped = new ScopedAnnotatedHandler();
                    StaticMediator.RegisterCommandHandler<CleanImmutableCmd, int>(localScoped);
                    StaticMediator.RegisterCommandHandler<CleanImmutableCmd, int>(new DbCtorHandler(new DerivedSalesContext()));
                    StaticMediator.RegisterCommandHandler<CleanImmutableCmd, int>(new DisposableCtorHandler(new DisposableHandler()));
                    StaticMediator.RegisterCommandHandler<CleanImmutableCmd, int>(new ScopedCtorHandler(new ScopedDep()));
                    StaticMediator.RegisterCommandHandler<CleanImmutableCmd, int>(BuildViaInterfaceReturn());
                    StaticMediator.RegisterCommandHandler<CleanImmutableCmd, int>(BuildDirect());
                }
            }
        }
        """;

        var extRef = MetadataReference.CreateFromFile(typeof(Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions).Assembly.Location);
        var objModelRef = MetadataReference.CreateFromFile(typeof(System.Collections.ObjectModel.ObservableCollection<>).Assembly.Location);
        var nonGenColRef = MetadataReference.CreateFromFile(typeof(System.Collections.Hashtable).Assembly.Location);
        var colRef = MetadataReference.CreateFromFile(typeof(System.Collections.Generic.LinkedList<>).Assembly.Location);
        var comp = RoslynTestHelper.CreateCompilation(analyzerSuiteCode, "AnalyzerSuiteComp", new[] { extRef, objModelRef, nonGenColRef, colRef });

        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(
            new ImmutabilityAnalyzer(),
            new PipelineRegistrationParityAnalyzer(),
            new StaticMediatorCaptiveDependencyAnalyzer());

        var withAnalyzers = comp.WithAnalyzers(
            analyzers,
            new CompilationWithAnalyzersOptions(
                options: new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty),
                onAnalyzerException: null,
                concurrentAnalysis: false,
                logAnalyzerExecutionTime: false));
        var allDiags = await withAnalyzers.GetAnalyzerDiagnosticsAsync();

        var elm013 = allDiags.Where(d => d.Id == "ELM013").Select(d => d.GetMessage()).ToList();
        elm013.Should().Contain(m => m.Contains("struct is not marked 'readonly'"));
        elm013.Should().Contain(m => m.Contains("field 'MutableField' is not marked readonly"));
        elm013.Should().Contain(m => m.Contains("field 'InternalMutableField' is not marked readonly"));
        elm013.Should().Contain(m => m.Contains("field 'ProtectedMutableField' is not marked readonly"));
        elm013.Should().Contain(m => m.Contains("field 'ProtIntMutableField' is not marked readonly"));
        elm013.Should().Contain(m => m.Contains("field 'ReadonlyMutableCollectionField' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("field 'InternalDictField' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("field 'ProtectedObsField' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("field 'ProtIntHashField' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'MutableProp' has a mutable setter"));
        elm013.Should().Contain(m => m.Contains("property 'InternalSetterProp' has a mutable setter"));
        elm013.Should().Contain(m => m.Contains("property 'ProtectedSetterProp' has a mutable setter"));
        elm013.Should().Contain(m => m.Contains("property 'ProtIntSetterProp' has a mutable setter"));
        elm013.Should().Contain(m => m.Contains("property 'ArrayProp' exposes mutable array"));
        elm013.Should().Contain(m => m.Contains("property 'HashSetProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'QueueProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'StackProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'LinkedListProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'SortedListProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'SortedDictProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'SortedSetProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'CollectionProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'IListProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'ICollectionProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'IDictProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'ISetProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'ArrayListProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'ObsProp' exposes mutable collection"));
        elm013.Should().Contain(m => m.Contains("property 'HashProp' exposes mutable collection"));
        elm013.Should().NotContain(m => m.Contains("CleanImmutableCmd") || m.Contains("Private") || m.Contains("Static"));

        var elm014 = allDiags.Where(d => d.Id == "ELM014").Select(d => d.GetMessage()).ToList();
        elm014.Should().HaveCount(12);
        elm014.Should().Contain(m => m.Contains("ValidationPipelineBehavior<,>"));
        elm014.Should().Contain(m => m.Contains("CachingPipelineBehavior<,>"));
        elm014.Should().Contain(m => m.Contains("CacheInvalidationPipelineBehavior<,>"));
        elm014.Should().Contain(m => m.Contains("OpenTelemetryBehavior<,>"));
        elm014.Should().Contain(m => m.Contains("RateLimitingBehavior<,>"));
        elm014.Count(m => m.Contains("MissingGlobalBehavior<,>")).Should().Be(7);

        var elm012 = allDiags.Where(d => d.Id == "ELM012").Select(d => d.GetMessage()).ToList();
        elm012.Should().HaveCount(7);
        elm012.Should().Contain(m => m.Contains("implements IDisposable or IAsyncDisposable"));
        elm012.Should().Contain(m => m.Contains("is declared with Scoped lifetime"));
        elm012.Should().Contain(m => m.Contains("injects DbContext dependency"));
        elm012.Should().Contain(m => m.Contains("injects disposable dependency"));
        elm012.Should().Contain(m => m.Contains("injects scoped dependency"));
        elm012.Should().Contain(m => m.Contains("holds DbContext member"));
        elm012.Should().Contain(m => m.Contains("holds disposable member"));
    }

    private static Assembly CompileToAssembly(string assemblyName, out AssemblyLoadContext alc, params string[] sources)
    {
        var trees = sources.Select(s => CSharpSyntaxTree.ParseText(s)).ToArray();
        var refs = AssemblyLoadContext.Default.Assemblies
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();

        refs.Add(MetadataReference.CreateFromFile(typeof(IMediator).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(Result<>).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(EricksonLopez.Mediator.Result.IResultFactory<>).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(IValidationFailureFactory<>).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(IServiceProvider).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(ServiceCollection).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions).Assembly.Location));

        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var ms = new MemoryStream();
        var emit = compilation.Emit(ms);
        if (!emit.Success)
        {
            var errors = string.Join(Environment.NewLine, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
            throw new InvalidOperationException($"In-memory compilation failed:{Environment.NewLine}{errors}");
        }

        ms.Position = 0;
        return RoslynTestHelper.LoadCollectibleAssembly(ms.ToArray(), out alc);
    }
}
