using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Core.Enums;

namespace Core.Entities.Concrete;

public class Account : BaseEntity
{
    public AccountStatus AccountStatus { get; set; }
    public AccountType AccountType { get; set; }

    [Required, StringLength(250)] public string Username { get; set; }

    /// <summary>BCrypt hash.</summary>
    [Required, NotAudited] public string Password { get; set; }

    /// <summary>Always confirmed: AccountLinkService stores it only after its owner opened a mailed link.</summary>
    [EmailAddress, StringLength(250)] public string Email { get; set; }

    /// <summary>Limits how often someone else can have a reset mail sent.</summary>
    public DateTime? PasswordResetSentAt { get; set; }

    [Phone] public string Phone { get; set; }

    [NotAudited] public string FirebaseToken { get; set; }

    [StringLength(2)] public string Language { get; set; } = "en";

    public bool EnablePushNotifications { get; set; } = true;

    public string PhotoUrl { get; set; }

    /// <summary>Values from Core.Security.Permissions. Not needed for admins.</summary>
    public List<string> Permissions { get; set; } = [];

    public DeviceInformation DeviceInformation { get; set; }

    /// <summary>True once the owner has confirmed the secret with a code. Only then does login ask for one.</summary>
    public bool TwoFactorEnabled { get; set; }

    /// <summary>Authenticator base32 secret.</summary>
    [NotAudited] public string TwoFactorSecretKey { get; set; }

    /// <summary>The last accepted time step, so a code works only once.</summary>
    public long TwoFactorLastStep { get; set; }

    public DateTime? Last2FaVerifiedAt { get; set; }

    /// <summary>SHA-256 of the unused codes that replace a lost authenticator.</summary>
    [NotAudited] public List<string> RecoveryCodes { get; set; } = [];

    public int FailedLoginAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }

    public void RemoveTwoFactor()
    {
        TwoFactorEnabled = false;
        TwoFactorSecretKey = null;
        Last2FaVerifiedAt = null;
        RecoveryCodes = [];
    }
}
