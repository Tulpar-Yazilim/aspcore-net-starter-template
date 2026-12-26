using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Business;
using Core.Entities;
using Core.Security;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebAPI.Controllers;
using Xunit;

namespace Tests;

/// <summary>
/// Rules the compiler cannot check. A failure message says what to fix. Missing DI registrations need no test:
/// the host validates them when it starts in Development, which every test here does.
/// </summary>
public class ConventionTests(ApiFixture api)
{
    private static readonly Type[] BusinessTypes = typeof(BusinessStartup).Assembly.GetTypes();

    [Fact]
    public void Requests_open_to_every_signed_in_user_are_deliberate()
    {
        string[] expected =
        [
            // Anonymous
            "LoginCommandRequest", "RefreshTokenCommandRequest", "RegisterCommandRequest", "ForgotPasswordCommandRequest",
            "ResetForgottenPasswordCommandRequest", "ConfirmEmailCommandRequest",
            //#if (UsePurchases)
            // Only ask the store about a purchase, and grant nothing
            "ValidateAppleReceiptCommandRequest", "ValidateGoogleReceiptCommandRequest",
            //#endif
            // Act on the caller's own account only
            "AccountSettingsCommandRequest", "ChangeEmailCommandRequest", "DisableTwoFactorCommandRequest",
            "ChangeLanguageCommandRequest", "ChangePasswordCommandRequest",
            "DeleteProfileCommandRequest", "GetAccountProfileQuery", "LogoutCommandRequest",
            "RegisterFirebaseTokenCommandRequest", "SetupTwoFactorCommandRequest",
            "UpdateDeviceInformationCommandRequest", "UploadProfilePictureCommandRequest",
            "VerifyPasswordCommandRequest", "VerifyTwoFactorCommandRequest",
            // Public data
            "GetTranslateQuery",
            // Sent by other handlers or the hub, not by a controller
            "ConnectCommandRequest", "DisconnectCommandRequest", "IceCandidateCommandRequest", "UploadFileCommandRequest"
        ];
        var actual = BusinessTypes
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IBaseRequest).IsAssignableFrom(t))
            .Where(t => !t.IsDefined(typeof(AdminOnlyAttribute)) && !t.IsDefined(typeof(RequiresPermissionAttribute)))
            .Select(t => t.Name);

        AssertSame(expected, actual,
            "Put [AdminOnly] or [RequiresPermission] on the request, or list it here if any signed-in user may send it.");
    }

    [Fact]
    public void Anonymous_endpoints_are_deliberate()
    {
        string[] expected =
        [
            "AccountController.Login", "AccountController.RefreshToken", "AccountController.Register",
            "AccountController.ForgotPassword", "AccountController.ResetForgottenPassword", "AccountController.ConfirmEmail"
        ];
        var actual = typeof(BaseApiController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.IsDefined(typeof(AllowAnonymousAttribute)) ||
                        m.DeclaringType!.IsDefined(typeof(AllowAnonymousAttribute)) ||
                        !m.DeclaringType!.IsDefined(typeof(AuthorizeAttribute), true))
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}");

        AssertSame(expected, actual, "Anonymous endpoints changed.");
    }

    [Fact]
    public void Every_validator_checks_its_own_request()
    {
        var targets = BusinessTypes
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IValidator).IsAssignableFrom(t))
            .Select(t => (Validator: t.Name, Target: t.GetInterfaces()
                .Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>))
                .GetGenericArguments()[0]))
            .ToArray();

        Assert.DoesNotContain(targets, t => !typeof(IBaseRequest).IsAssignableFrom(t.Target)); // would never run
        Assert.DoesNotContain(targets.GroupBy(t => t.Target), g => g.Count() > 1); // one probably has the wrong type
    }

    [Fact]
    public Task Every_entity_has_soft_delete_and_a_row_version() => api.WithDbAsync(db =>
    {
        var wrong = db.Model.GetEntityTypes()
            .Where(e => typeof(BaseEntity).IsAssignableFrom(e.ClrType))
            .Where(e => e.GetDeclaredQueryFilters().Count == 0 || !e.GetProperties().Any(p => p.IsConcurrencyToken))
            .Select(e => e.ClrType.Name).ToArray();

        Assert.True(wrong.Length == 0, "Derive the configuration from BaseConfiguration<T>: " + string.Join(", ", wrong));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Migrations_match_the_model() => api.WithDbAsync(db =>
    {
        Assert.False(db.Database.HasPendingModelChanges(),
            "Run: dotnet ef migrations add <Name> -p DataAccess -s WebAPI");
        return Task.CompletedTask;
    });

    private static void AssertSame(IEnumerable<string> expected, IEnumerable<string> actual, string help)
    {
        var (e, a) = (expected.ToHashSet(), actual.ToHashSet());
        Assert.True(e.SetEquals(a),
            $"{help}\nNew: {string.Join(", ", a.Except(e))}\nGone: {string.Join(", ", e.Except(a))}");
    }
}
