// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Mediator.Generator;

/// <summary>
/// Represents the complete result of mediator model extraction and diagnostics analysis.
/// Symbol-free and value-equatable for Roslyn incremental generator caching.
/// </summary>
internal sealed record MediatorGeneratorResult(
    MediatorModel? Model,
    EquatableArray<DiagnosticInfo> Diagnostics
);
