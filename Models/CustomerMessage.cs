using System;
using System.ComponentModel.DataAnnotations;

namespace LoanDefaultSystem.Models
{
    public class CustomerMessage
    {
        [Key]
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string SenderId { get; set; } = "";
        public string ReceiverId { get; set; } = "";
        public string Message { get; set; } = "";
        public bool IsRead { get; set; }
        public DateTime SentAt { get; set; } = DateTime.Now;
        public string AttachmentUrl { get; set; } = "";
    }
}