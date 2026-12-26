// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using AwesomeAssertions;
using Xunit;

namespace EricksonLopez.Mediator.AspNetCore.Tests;

public sealed class AspNetCoreForensicTests
{
    [Fact]
    public void MapCommand_And_MapQuery_DeclareBothRequiresUnreferencedCodeAndRequiresDynamicCode()
    {
        MethodInfo[] methods = typeof(MediatorEndpointRouteBuilderExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static);

        MethodInfo[] mapCommands = System.Array.FindAll(methods, m => m.Name == "MapCommand");
        MethodInfo[] mapQueries = System.Array.FindAll(methods, m => m.Name == "MapQuery");

        mapCommands.Should().HaveCount(2);
        mapQueries.Should().HaveCount(1);

        foreach (MethodInfo method in mapCommands)
        {
            method.GetCustomAttribute<RequiresUnreferencedCodeAttribute>().Should().NotBeNull();
            method.GetCustomAttribute<RequiresDynamicCodeAttribute>().Should().NotBeNull();
        }

        foreach (MethodInfo method in mapQueries)
        {
            method.GetCustomAttribute<RequiresUnreferencedCodeAttribute>().Should().NotBeNull();
            method.GetCustomAttribute<RequiresDynamicCodeAttribute>().Should().NotBeNull();
        }
    }
}
