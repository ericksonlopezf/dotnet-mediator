// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mediator.Generator.Analyzers;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mediator.Generator.Tests;

/// <summary>
/// Kills Category A mutants in Clusters 11, 12, 13 (24 mutants in MediatorModelBuilder.cs & DiagnosticDescriptors.cs).
/// Verifies diagnostic descriptor properties (ELM001-ELM013) and emission for missing stream handlers.
/// </summary>
public class DiagnosticDescriptorsKillTests
{
    private static (string DispatcherCode, string DiCode, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(string source)
    {
        var compilation = RoslynTestHelper.CreateCompilation(source, "DiagnosticKillComp");
        RoslynTestHelper.RunMediatorGenerator(compilation, out var outputCompilation, out var diagnostics);
        var dispTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediator.g.cs"));
        var diTree = outputCompilation.SyntaxTrees.FirstOrDefault(t => t.FilePath.EndsWith("GeneratedMediatorExtensions.g.cs"));
        return (dispTree?.ToString() ?? string.Empty, diTree?.ToString() ?? string.Empty, diagnostics);
    }

    [Fact]
    public void KillProof_Cluster11_DiagnosticDescriptorsAndStreamHandling()
    {
        var source = @"
namespace TestApp
{
    public class MissingStreamReq : IStreamRequest<int> { }
}";
        var (_, _, diags) = RunGenerator(source);

        // Kills Cluster 11: Missing stream handler ELM009 descriptor and metadata
        var elm009 = diags.FirstOrDefault(d => d.Id == "ELM009");
        elm009.Should().NotBeNull("ELM009 diagnostic must be emitted for missing stream handler!");
        elm009!.Descriptor.Title.ToString().Should().Be("Stream Handler Not Found");
        elm009.Descriptor.Category.Should().Be("Design");
        elm009.Descriptor.DefaultSeverity.Should().Be(DiagnosticSeverity.Error);
        elm009.Descriptor.IsEnabledByDefault.Should().BeTrue();
    }

    [Fact]
    public void KillProof_DiagnosticDescriptors_AllMetadataPropertiesVerified()
    {
        // ELM001 - ELM013 static descriptor metadata verification killing getters & constant mutants
        DiagnosticDescriptors.ELM001.Id.Should().Be("ELM001");
        DiagnosticDescriptors.ELM001.Title.ToString().Should().Be("Handler Not Found");
        DiagnosticDescriptors.ELM001.Category.Should().Be("Design");
        DiagnosticDescriptors.ELM001.DefaultSeverity.Should().Be(DiagnosticSeverity.Error);

        DiagnosticDescriptors.ELM002.Id.Should().Be("ELM002");
        DiagnosticDescriptors.ELM002.Title.ToString().Should().Be("Multiple Handlers");

        DiagnosticDescriptors.ELM003.Id.Should().Be("ELM003");
        DiagnosticDescriptors.ELM003.Title.ToString().Should().Be("Multiple Handlers");

        DiagnosticDescriptors.ELM004Handler.Id.Should().Be("ELM004");
        DiagnosticDescriptors.ELM004Handler.Title.ToString().Should().Be("Invalid Handler Signature");

        DiagnosticDescriptors.ELM005.Id.Should().Be("ELM005");
        DiagnosticDescriptors.ELM005.DefaultSeverity.Should().Be(DiagnosticSeverity.Warning);

        DiagnosticDescriptors.ELM006.Id.Should().Be("ELM006");
        DiagnosticDescriptors.ELM006.DefaultSeverity.Should().Be(DiagnosticSeverity.Warning);

        DiagnosticDescriptors.ELM007Request.Id.Should().Be("ELM007");
        DiagnosticDescriptors.ELM007Request.Title.ToString().Should().Be("Unsupported Open Generic Behavior");

        DiagnosticDescriptors.ELM008.Id.Should().Be("ELM008");
        DiagnosticDescriptors.ELM008.DefaultSeverity.Should().Be(DiagnosticSeverity.Warning);

        DiagnosticDescriptors.ELM009.Id.Should().Be("ELM009");
        DiagnosticDescriptors.ELM010.Id.Should().Be("ELM010");
        DiagnosticDescriptors.ELM011.Id.Should().Be("ELM011");

        DiagnosticDescriptors.ELM012.Id.Should().Be("ELM012");
        DiagnosticDescriptors.ELM012.Title.ToString().Should().Be("Captive Scoped Dependency or Disposable Handler in StaticMediator");
        DiagnosticDescriptors.ELM012.DefaultSeverity.Should().Be(DiagnosticSeverity.Warning);

        DiagnosticDescriptors.ELM013.Id.Should().Be("ELM013");
        DiagnosticDescriptors.ELM013.Title.ToString().Should().Be("Message Contract Must Be Immutable");
        DiagnosticDescriptors.ELM013.DefaultSeverity.Should().Be(DiagnosticSeverity.Warning);

        DiagnosticDescriptors.ELM014.Id.Should().Be("ELM014");
        DiagnosticDescriptors.ELM014.Title.ToString().Should().Be("Pipeline Behavior Registered in DI Without [UseGlobalBehavior]");
        DiagnosticDescriptors.ELM014.DefaultSeverity.Should().Be(DiagnosticSeverity.Warning);
    }

    [Fact]
    public void DiagnosticDescriptors_AllDescriptors_ExposeExactMetadataAndEnabledDefaults()
    {
        var all = new (DiagnosticDescriptor Descriptor, string Id, string Title, string MessageFormat, DiagnosticSeverity Severity)[]
        {
            (DiagnosticDescriptors.ELM001, "ELM001", "Handler Not Found", "No handler found for {0}", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM002, "ELM002", "Multiple Handlers", "Multiple command handlers found for {0}", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM003, "ELM003", "Multiple Handlers", "Multiple query handlers found for {0}", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM004Handler, "ELM004", "Invalid Handler Signature", "Handler {0} must have a method 'ValueTask<{1}> Handle({2} command, CancellationToken cancellationToken)'.", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM004NotificationHandler, "ELM004", "Invalid Handler Signature", "Notification handler {0} must have a method 'ValueTask Handle({1} notification, CancellationToken cancellationToken)'.", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM004Behavior, "ELM004", "Invalid Behavior Signature", "Behavior {0} must have a method 'ValueTask<TResponse> Handle<TNext>(TRequest request, TNext next, CancellationToken cancellationToken) where TNext : struct, INext<TResponse>'.", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM005, "ELM005", "Open Generic Handler Not Supported", "Handler '{0}' is an open generic type and will NOT be registered by the source generator. Only concrete (closed) handler types are supported. Create a concrete handler that inherits from or wraps this generic handler if needed.", DiagnosticSeverity.Warning),
            (DiagnosticDescriptors.ELM006, "ELM006", "Notification Handler Not Found", "No handler found for notification {0}. It will be ignored when published.", DiagnosticSeverity.Warning),
            (DiagnosticDescriptors.ELM007Request, "ELM007", "Unsupported Open Generic Behavior", "Behavior {0} has {1} type parameters. Only 2 are supported (TRequest, TResponse).", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM007Notification, "ELM007", "Unsupported Open Generic Behavior", "Behavior {0} has {1} type parameters. Only 1 is supported (TNotification) for notifications.", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM008, "ELM008", "Behavior Order Conflict", "Behaviors {0} have the same order ({1}). The execution order between them is not deterministic.", DiagnosticSeverity.Warning),
            (DiagnosticDescriptors.ELM009, "ELM009", "Stream Handler Not Found", "No stream handler found for {0}", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM010, "ELM010", "Multiple Handlers", "Multiple stream handlers found for {0}", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM011, "ELM011", "Invalid Stream Handler Signature", "Stream Handler {0} must have a method 'IAsyncEnumerable<{1}> Handle({2} request, CancellationToken cancellationToken)'.", DiagnosticSeverity.Error),
            (DiagnosticDescriptors.ELM012, "ELM012", "Captive Scoped Dependency or Disposable Handler in StaticMediator", "Handler '{0}' registered with StaticMediator {1}. StaticMediator retains handlers as process-wide singletons and does not manage lifetimes, risking captive dependencies, concurrency crashes, or resource leaks.", DiagnosticSeverity.Warning),
            (DiagnosticDescriptors.ELM013, "ELM013", "Message Contract Must Be Immutable", "Message contract '{0}' is mutable: {1}. Message contracts implementing ICommand, IQuery, or INotification must be immutable to prevent in-flight state tampering.", DiagnosticSeverity.Warning),
            (DiagnosticDescriptors.ELM014, "ELM014", "Pipeline Behavior Registered in DI Without [UseGlobalBehavior]", "Open-generic pipeline behavior '{0}' is registered in IServiceCollection without a matching [assembly: UseGlobalBehavior(typeof({0}), order)] attribute, so GeneratedMediator will bypass it at runtime", DiagnosticSeverity.Warning),
        };

        foreach (var item in all)
        {
            item.Descriptor.Id.Should().Be(item.Id);
            item.Descriptor.Title.ToString().Should().Be(item.Title);
            item.Descriptor.MessageFormat.ToString().Should().Be(item.MessageFormat);
            item.Descriptor.Category.Should().Be("Design");
            item.Descriptor.DefaultSeverity.Should().Be(item.Severity);
            item.Descriptor.IsEnabledByDefault.Should().BeTrue();
        }

        DiagnosticDescriptors.ELM012.Description.ToString().Should().Contain("multi-tenant data leaks and concurrency collisions (BREAK-002)");
        DiagnosticDescriptors.ELM013.Description.ToString().Should().Contain("in-flight payload tampering by pipeline behaviors (BREAK-010)");
        DiagnosticDescriptors.ELM014.Description.ToString().Should().Contain("GeneratedMediator invokes it");
    }
}
