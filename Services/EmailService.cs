using System.Net;
using System.Net.Mail;

namespace ASTRA.Services;

public class EmailService
{
    public async Task SendAsync(
        string toEmail,
        string subject,
        string body,
        string? attachmentPath = null)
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

        using var mail =
            new MailMessage(
                "qomariasiti17@gmail.com",
                toEmail,
                subject,
                body);

        // Lampiran opsional (mis. PDF Nota Dinas). Dilewati bila path kosong / file tidak ada.
        if (!string.IsNullOrWhiteSpace(attachmentPath) && File.Exists(attachmentPath))
            mail.Attachments.Add(new Attachment(attachmentPath));

        await smtp.SendMailAsync(mail);
    }
}