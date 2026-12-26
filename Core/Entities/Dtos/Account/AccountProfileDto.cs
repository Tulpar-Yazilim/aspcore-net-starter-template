using System;
using System.Text.Json.Serialization;
using Core.Helpers;

namespace Core.Entities.Dtos.Account;

public class AccountProfileDto
{
    [JsonIgnore] public Guid Id { get; set; }
    public Guid AccountId => Id;

    public string Username { get; set; }
    public string ProfileQrCodeLink => GenerateQrCodeHelper.Generate(Username);

    public string Email { get; set; }
    public string Phone { get; set; }
    public string Language { get; set; }
    public bool EnablePushNotifications { get; set; }
    public string PhotoUrl { get; set; }
    public bool TwoFactorEnabled { get; set; }
}