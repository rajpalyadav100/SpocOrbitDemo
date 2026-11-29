using System.Reflection;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Services;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-FIX-001 no-write-back guarantee: the Fix Center can only read and recommend. Its code has no way to fetch
/// pages, call an AI service, or reach a customer's repository, server or CMS — checked on dependencies, not on intent.</summary>
public class FixArchitectureTests
{
    private static readonly string[] ForbiddenTypeNameFragments =
    {
        "HttpClient", "IHttpClientFactory", "IPageFetcher", "IPageFetcherResolver", "IBrowserPageRenderer", "ISeoCopyAssistant",
        "Octokit", "LibGit2", "FtpClient", "SftpClient", "SshClient", "WebClient"
    };

    private static IEnumerable<Type> FixModuleTypes() =>
        typeof(FixService).Assembly.GetTypes()
            .Where(t => t.Namespace is not null && t.Namespace.StartsWith(typeof(FixTemplateCatalog).Namespace!, StringComparison.Ordinal))
            .Concat(new[] { typeof(FixService), typeof(FixCenterService) });

    [Fact]
    public void FixModule_DoesNotDependOnAnythingThatCouldFetchOrWriteToACustomersSite()
    {
        var offenders = new List<string>();
        foreach (var type in FixModuleTypes())
        {
            var used = type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SelectMany(c => c.GetParameters().Select(p => p.ParameterType))
                .Concat(type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static).Select(f => f.FieldType))
                .Concat(type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .SelectMany(m => m.GetParameters().Select(p => p.ParameterType)));

            offenders.AddRange(used
                .Where(u => ForbiddenTypeNameFragments.Any(f => u.FullName?.Contains(f, StringComparison.Ordinal) == true))
                .Select(u => $"{type.Name} → {u.Name}"));
        }

        offenders.Should().BeEmpty();
    }

    [Fact]
    public void FixModule_HasNoApplyOrAutoApplyOperation()
    {
        var banned = new[] { "Apply", "AutoApply", "Deploy", "Push", "Publish", "WriteBack" };

        var methods = new[] { typeof(FixService), typeof(FixCenterService) }
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Select(m => m.Name)
            .Where(n => banned.Any(b => n.Contains(b, StringComparison.OrdinalIgnoreCase)));

        methods.Should().BeEmpty();
    }
}
