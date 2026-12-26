namespace Core.Utilities.Mail;

public class EmailConfiguration
{
    public string SmtpServer { get; set; }
    public int SmtpPort { get; set; }

    /// <summary>Requires an encrypted connection. Turn it off only for a local test server.</summary>
    public bool UseTls { get; set; } = true;

    public string SenderName { get; set; }
    public string SenderEmail { get; set; }

    /// <summary>Empty: the server needs no sign-in.</summary>
    public string UserName { get; set; }

    public string Password { get; set; }
}
