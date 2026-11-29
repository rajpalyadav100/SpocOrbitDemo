using System.Reflection;
using SpocOrbit.Platform.WebApi.Controllers.v1;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace SpocOrbit.Platform.Tests.WebApi;

/// <summary>DG-LAUNCH-001 security review, made permanent as a regression test rather than a one-time
/// audit note. Two layers of defense are checked:
/// 1. Every action must make an EXPLICIT choice ([Authorize] or [AllowAnonymous]) — this test fails
///    loudly if a new controller/action is added without one, forcing a conscious decision rather
///    than silently inheriting ASP.NET Core's actual default (unauthenticated access is allowed
///    unless something says otherwise — the classic gotcha this whole test exists to catch).
/// 2. [AllowAnonymous] may only appear on a small, explicitly reviewed allowlist. Anything else
///    triggers a failure that names the exact action, so a genuinely-intentional new anonymous
///    endpoint requires updating this list by name — not something that can happen by accident.
///
/// This is deliberately independent of (not a replacement for) the runtime FallbackPolicy
/// (RequireAuthenticatedUser) configured in BuilderExtensions.Auth.cs, which is the actual
/// production safety net — this test catches the same class of mistake earlier, at build/test time.
///
/// Uses Type.IsDefined(..., inherit: true) / MethodInfo.IsDefined(..., inherit: true) rather than the
/// GetCustomAttribute&lt;T&gt;() extension, so attributes declared on a base controller (e.g.
/// BaseAnonymousController's class-level [AllowAnonymous], which PingController relies on) are
/// picked up correctly and unambiguously.</summary>
public class ControllerAuthorizationTests
{
    // Every (Controller, Action) pair that is intentionally reachable without authentication,
    // with the reason inline. Anything not listed here failing the "must be explicit" check, or
    // anything unlisted using [AllowAnonymous], fails the test.
    private static readonly HashSet<(string Controller, string Action)> AllowedAnonymous = new()
    {
        (nameof(AuthController), nameof(AuthController.Register)),          // account creation
        (nameof(AuthController), nameof(AuthController.Login)),             // credential exchange
        (nameof(AuthController), nameof(AuthController.Refresh)),           // session refresh via HttpOnly cookie
        (nameof(AuthController), nameof(AuthController.Logout)),            // must work even with an expired session
        (nameof(AuthController), nameof(AuthController.ForgotPassword)),    // pre-authentication by definition
        (nameof(AuthController), nameof(AuthController.ResetPassword)),     // pre-authentication by definition
        (nameof(AuthController), nameof(AuthController.ValidateResetToken)), // UTH-001: reset link check before sign-in
        (nameof(AuthController), nameof(AuthController.VerifyEmail)),       // AUTH-002: emailed link, the token is the credential
        (nameof(AuthController), nameof(AuthController.ResendVerification)), // AUTH-002: generic response, IP + per-account throttled
        (nameof(AuthController), nameof(AuthController.ExternalStart)),     // OAuth redirect entry point
        (nameof(AuthController), nameof(AuthController.ExternalCallback)),  // OAuth provider callback
        (nameof(PingController), nameof(PingController.Get)),               // deliberately anonymous smoke test
        (nameof(BillingController), nameof(BillingController.Webhook)),     // BE-FIX-BILL-001: provider callback, authenticated by signature
        (nameof(PlanController), nameof(PlanController.List)),              // FE-HOME-001: public plan catalog for signed-out pricing (tenant-free)
        (nameof(SystemController), nameof(SystemController.Status)),        // FE-MNT-001: maintenance window read before sign-in (config + server time only, tenant-free)
    };

    private static IEnumerable<(Type Controller, MethodInfo Action)> AllControllerActions()
    {
        var controllerAssembly = typeof(AuthController).Assembly;
        var controllerTypes = controllerAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));

        foreach (var controllerType in controllerTypes)
        {
            var actions = controllerType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName) // skip property accessors etc.
                .Where(m => m.GetCustomAttribute<NonActionAttribute>() is null)
                .Where(m => typeof(IActionResult).IsAssignableFrom(UnwrapTaskResult(m.ReturnType)));

            foreach (var action in actions)
            {
                yield return (controllerType, action);
            }
        }
    }

    private static Type UnwrapTaskResult(Type returnType) =>
        returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>)
            ? returnType.GetGenericArguments()[0]
            : returnType;

    private static bool HasAuthorize(Type controller, MethodInfo action) =>
        controller.IsDefined(typeof(AuthorizeAttribute), inherit: true) || action.IsDefined(typeof(AuthorizeAttribute), inherit: true);

    private static bool HasAllowAnonymous(Type controller, MethodInfo action) =>
        controller.IsDefined(typeof(AllowAnonymousAttribute), inherit: true) || action.IsDefined(typeof(AllowAnonymousAttribute), inherit: true);

    [Fact]
    public void EveryControllerAction_MakesAnExplicitAuthorizationDecision()
    {
        var violations = new List<string>();

        foreach (var (controller, action) in AllControllerActions())
        {
            if (!HasAuthorize(controller, action) && !HasAllowAnonymous(controller, action))
            {
                violations.Add($"{controller.Name}.{action.Name} has neither [Authorize] nor [AllowAnonymous] — " +
                                "add one explicitly (this is a security gap, not a style nit: ASP.NET Core's actual " +
                                "default for an unmarked action is PUBLIC, not protected).");
            }
        }

        violations.Should().BeEmpty(because: string.Join("\n", violations));
    }

    [Fact]
    public void AllowAnonymous_OnlyAppearsOnTheReviewedAllowlist()
    {
        var unexpectedlyAnonymous = new List<string>();

        foreach (var (controller, action) in AllControllerActions())
        {
            if (HasAllowAnonymous(controller, action) && !AllowedAnonymous.Contains((controller.Name, action.Name)))
            {
                unexpectedlyAnonymous.Add($"{controller.Name}.{action.Name}");
            }
        }

        unexpectedlyAnonymous.Should().BeEmpty(
            because: "a new [AllowAnonymous] endpoint must be added to AllowedAnonymous above by name, " +
                     "with a one-line reason, as a conscious decision — not left implicit. Found: " +
                     string.Join(", ", unexpectedlyAnonymous));
    }

    [Fact]
    public void AllowlistedAnonymousActions_StillExist()
    {
        // Catches the inverse mistake: an entry in AllowedAnonymous that no longer matches a real
        // action (e.g. renamed/removed) silently stops protecting anything.
        var allActions = AllControllerActions().Select(a => (a.Controller.Name, a.Action.Name)).ToHashSet();

        var stale = AllowedAnonymous.Where(entry => !allActions.Contains(entry)).ToList();

        stale.Should().BeEmpty(because: "these allowlist entries no longer match any real controller action: " +
                                         string.Join(", ", stale.Select(s => $"{s.Controller}.{s.Action}")));
    }

    [Fact]
    public void ChangePassword_RequiresAnAuthenticatedUser()
    {
        // UTH-001 AC7: the account is taken from the signed-in principal, so the endpoint must never be anonymous.
        var action = typeof(AuthController).GetMethod(nameof(AuthController.ChangePassword))!;

        action.IsDefined(typeof(AuthorizeAttribute), inherit: true).Should().BeTrue();
        action.IsDefined(typeof(AllowAnonymousAttribute), inherit: true).Should().BeFalse();
    }

    /// <summary>GAP-03: crawl and audit-schedule writes need the OrgMember policy, so a caller without an organization role gets 403.</summary>
    [Theory]
    [InlineData(typeof(CrawlController), nameof(CrawlController.SaveConfiguration))]
    [InlineData(typeof(CrawlController), nameof(CrawlController.UpdateConfiguration))]
    [InlineData(typeof(CrawlController), nameof(CrawlController.CreateJob))]
    [InlineData(typeof(CrawlController), nameof(CrawlController.CancelJob))]
    [InlineData(typeof(CrawlController), nameof(CrawlController.SetSchedule))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.Create))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.Update))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.SetStatus))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.Archive))]
    public void CrawlWriteAction_RequiresOrgMemberPolicy(Type controller, string actionName)
    {
        var policies = controller.GetMethod(actionName)!.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Select(a => a.Policy);

        policies.Should().Contain("OrgMember");
    }

    /// <summary>GAP-03: crawl and audit-schedule reads stay open to every signed-in user of the organization (no role policy).</summary>
    [Theory]
    [InlineData(typeof(CrawlController), nameof(CrawlController.Status))]
    [InlineData(typeof(CrawlController), nameof(CrawlController.ListJobs))]
    [InlineData(typeof(CrawlController), nameof(CrawlController.GetJob))]
    [InlineData(typeof(CrawlController), nameof(CrawlController.GetPostRuns))] // GAP-08
    [InlineData(typeof(CrawlController), nameof(CrawlController.GetConfiguration))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.ListAll))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.List))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.Detail))]
    [InlineData(typeof(AuditSchedulesController), nameof(AuditSchedulesController.Executions))]
    public void CrawlReadAction_HasNoRolePolicy(Type controller, string actionName)
    {
        var action = controller.GetMethod(actionName)!;

        // GAP-13: read actions usually carry no [Authorize] of their own (the class-level one applies); OnlyContain fails on an empty list.
        action.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Should().NotContain(a => a.Policy != null || a.Roles != null);
        controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Should().OnlyContain(a => a.Policy == null && a.Roles == null);
    }
}
