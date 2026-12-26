// Copyright © Erickson Lopez. MIT License.
using Xunit;

namespace EricksonLopez.Mediator.OpenTelemetry.Tests;

/// <summary>
/// Disables parallel execution between test classes that register process-global ActivityListener
/// instances and test classes that verify zero heap allocations on unobserved hot paths.
/// </summary>
[CollectionDefinition("OpenTelemetryTests", DisableParallelization = true)]
public class OpenTelemetryTestGroup
{
}
