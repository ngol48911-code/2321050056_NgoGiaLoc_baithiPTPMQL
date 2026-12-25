using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace _2321050056_NgoGiaLoc_baithiPTPMQL.Services;

public sealed class EmailSender(IConfiguration configuration, ILogger<EmailSender> logger) : IEmailSender
{
    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var sender = configuration["EmailSettings:SenderEmail"];
        var password = configuration["EmailSettings:AppPassword"];
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(password))
        {
            Console.WriteLine($"Email link for {email}: {htmlMessage}");
            return;
        }

        using var message = new MailMessage(sender, email, subject, htmlMessage) { IsBodyHtml = true };
        using var client = new SmtpClient("smtp.gmail.com", 587)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(sender, password)
        };
        try
        {
            await client.SendMailAsync(message);
        }
        catch (SmtpException exception)
        {
            logger.LogError(exception, "Unable to send account email to {Email}.", email);
            throw;
        }
    }
}
