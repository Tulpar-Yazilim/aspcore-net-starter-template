using System.Collections.Generic;

namespace Core.Utilities.Mail;

public class EmailMessage
{
    public List<EmailAddress> ToAddresses { get; set; } = [];

    /// <summary>Empty: the sender from the configuration.</summary>
    public List<EmailAddress> FromAddresses { get; set; } = [];

    public string Subject { get; set; }

    /// <summary>HTML. Encode values that come from users with WebUtility.HtmlEncode.</summary>
    public string Content { get; set; }
}
