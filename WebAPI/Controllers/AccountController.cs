using System;
using System.Threading;
using System.Threading.Tasks;
using Business.Handlers.Accounts.Commands.ChangeAccountStatus;
using Business.Handlers.Accounts.Commands.ChangeEmail;
using Business.Handlers.Accounts.Commands.ChangePassword;
using Business.Handlers.Accounts.Commands.ConfirmEmail;
using Business.Handlers.Accounts.Commands.CreateAccount;
using Business.Handlers.Accounts.Commands.DeleteAccount;
using Business.Handlers.Accounts.Commands.DeleteProfile;
using Business.Handlers.Accounts.Commands.DisableTwoFactor;
using Business.Handlers.Accounts.Commands.ForgotPassword;
using Business.Handlers.Accounts.Commands.Login;
using Business.Handlers.Accounts.Commands.Logout;
using Business.Handlers.Accounts.Commands.RefreshToken;
using Business.Handlers.Accounts.Commands.Register;
using Business.Handlers.Accounts.Commands.ResetForgottenPassword;
using Business.Handlers.Accounts.Commands.ResetPassword;
using Business.Handlers.Accounts.Commands.ResetTwoFactor;
using Business.Handlers.Accounts.Commands.SetPermissions;
using Business.Handlers.Accounts.Commands.SetupTwoFactor;
using Business.Handlers.Accounts.Commands.UpdateDeviceInformation;
using Business.Handlers.Accounts.Commands.UploadProfilePicture;
using Business.Handlers.Accounts.Commands.VerifyTwoFactor;
using Business.Handlers.Accounts.Queries.GetAccount;
using Business.Handlers.Accounts.Queries.GetAccountProfile;
using Business.Handlers.Accounts.Queries.GetAccounts;
using Core.Entities.Dtos.Account;
using Core.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace WebAPI.Controllers;

/// <summary>Sign-in, two-factor authentication and account management</summary>
public class AccountController : BaseApiController
{
    /// <summary>Sign in. Answers TwoFactorVerifyRequired when twoFactorCode is needed.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("login")]
    public Task<LoginCommandResult> Login([FromBody] LoginCommandRequest request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Create an account and sign in</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("register")]
    public Task<RegisterCommandResult> Register([FromBody] RegisterCommandRequest request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Exchange a refresh token for new tokens. Each one works once.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("refresh-token")]
    public Task<RefreshTokenCommandResult> RefreshToken([FromBody] RefreshTokenCommandRequest request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Mail a link to choose a new password. Succeeds for unknown addresses too.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Choose a new password with the token from the mailed link. Signs out everywhere.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("reset-forgotten-password")]
    public async Task<IActionResult> ResetForgottenPassword([FromBody] ResetForgottenPasswordCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Mail a confirmation link to a new address. The old one stays until it is opened.</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("change-email")]
    public async Task<IActionResult> ChangeEmail([FromBody] ChangeEmailCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Store the address the mailed link was sent to</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>End the current session</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await Mediator.Send(new LogoutCommandRequest(), cancellationToken);
        return NoContent();
    }

    /// <summary>Create an authenticator secret. Takes effect after verify-two-factor.</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("setup-two-factor")]
    public Task<SetupTwoFactorCommandResult> SetupTwoFactor([FromBody] SetupTwoFactorCommandRequest request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Turn two-factor authentication on with a code from the authenticator. Returns the recovery codes.</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("verify-two-factor")]
    public Task<VerifyTwoFactorCommandResult> VerifyTwoFactor([FromBody] VerifyTwoFactorCommandRequest request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Turn two-factor authentication off, with the password and a code or recovery code</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("disable-two-factor")]
    public async Task<IActionResult> DisableTwoFactor([FromBody] DisableTwoFactorCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Change the own password. Ends all other sessions.</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Get the own profile</summary>
    [HttpGet("get-profile")]
    public Task<AccountProfileDto> GetProfile(CancellationToken cancellationToken) =>
        Mediator.Send(new GetAccountProfileQuery(), cancellationToken);

    /// <summary>Update the own device information</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("update-device-information")]
    public async Task<IActionResult> UpdateDeviceInformation([FromBody] UpdateDeviceInformationCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Upload a profile picture. Returns its URL.</summary>
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(8_000_000)] // 8 MB
    [HttpPost("upload-profile-picture")]
    public Task<string> UploadProfilePicture(IFormFile file, CancellationToken cancellationToken) =>
        Mediator.Send(new UploadProfilePictureCommandRequest { File = file }, cancellationToken);

    /// <summary>Delete the own account</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("delete-profile")]
    public async Task<IActionResult> DeleteProfile([FromBody] DeleteProfileCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>List accounts, newest first (admin)</summary>
    [HttpGet("get-accounts")]
    public Task<PagedResult<AccountDto>> GetAccounts([FromQuery] GetAccountsQuery request,
        CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken); // named "query", it would swallow ?query= as a prefix

    /// <summary>Get an account with its permissions (admin)</summary>
    [HttpGet("get-account")]
    public Task<AccountDetailDto> GetAccount([FromQuery] Guid accountId, CancellationToken cancellationToken) =>
        Mediator.Send(new GetAccountQuery { AccountId = accountId }, cancellationToken);

    /// <summary>Create a user or admin account (admin)</summary>
    [HttpPost("create-account")]
    public Task<CreateAccountCommandResult> CreateAccount([FromBody] CreateAccountCommandRequest request,
        CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Activate or deactivate an account. Deactivating signs it out everywhere (admin).</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("change-account-status")]
    public async Task<IActionResult> ChangeAccountStatus([FromBody] ChangeAccountStatusCommandRequest request,
        CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Set a new password for an account (admin)</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Turn two-factor authentication off for an account (admin)</summary>
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("reset-two-factor")]
    public async Task<IActionResult> ResetTwoFactor([FromBody] ResetTwoFactorCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Replace the permissions of an account (admin)</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpPost("set-permissions")]
    public async Task<IActionResult> SetPermissions([FromBody] SetPermissionsCommandRequest request, CancellationToken cancellationToken)
    {
        await Mediator.Send(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Delete an account (admin)</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [HttpDelete("delete-account")]
    public async Task<IActionResult> Delete([FromQuery] Guid accountId, CancellationToken cancellationToken)
    {
        await Mediator.Send(new DeleteAccountCommandRequest { AccountId = accountId }, cancellationToken);
        return NoContent();
    }
}
