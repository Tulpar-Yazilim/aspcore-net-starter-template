using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Core.Enums;

namespace Core.Entities.Dtos.Account;

public class AccountDetailDto
{
    [JsonIgnore] public Guid Id { get; set; }
    public Guid AccountId => Id;

    public AccountStatus AccountStatus { get; set; }
    public AccountType AccountType { get; set; }
    public string Username { get; set; } 
    public string Email { get; set; }
    public string Phone { get; set; } 
    public string Language { get; set; }
    public bool EnablePushNotifications { get; set; }
    public string PhotoUrl { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public List<string> Permissions { get; set; }
    public DateTime? Last2FaVerifiedAt { get; set; }
}