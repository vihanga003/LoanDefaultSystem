using System;
using System.ComponentModel.DataAnnotations;

namespace LoanDefaultSystem.Models
{
    public class Notification
    {
        [Key]
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public string Type { get; set; } = "";
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}