using System.Net;
using System.Net.Mail;

namespace ASTRA.Services;

public class EmailService
{
    public async Task SendAsync(
        string toEmail,
        string subject,
        string body)
    {
        using var smtp =
            new SmtpClient(
                "smtp.gmail.com",
                587);

        smtp.Credentials =
            new NetworkCredential(
                "qomariasiti17@gmail.com",
                "kvsj etnp jtmm mlcw");

        smtp.EnableSsl = true;

        var mail =
            new MailMessage(
                "qomariasiti17@gmail.com",
                toEmail,
                subject,
                body);

        await smtp.SendMailAsync(mail);
    }
}