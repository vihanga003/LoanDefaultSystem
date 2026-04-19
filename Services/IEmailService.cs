using System.Threading.Tasks;

namespace LoanDefaultSystem.Services
{
    public interface IEmailService
    {
        Task SendPasswordResetEmailAsync(string toEmail, string resetLink);
        Task SendEmailAsync(string toEmail, string subject, string body);
    }
}