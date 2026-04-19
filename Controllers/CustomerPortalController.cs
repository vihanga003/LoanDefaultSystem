using LoanDefaultSystem.Data;
using LoanDefaultSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LoanDefaultSystem.Controllers
{
    public class CustomerPortalController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public CustomerPortalController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(BankCustomer model, string password, string confirmPassword)
        {
            if (password != confirmPassword)
            {
                ViewBag.Error = "Passwords do not match";
                return View(model);
            }

            var existingUser = await _userManager.FindByEmailAsync(model.Email);
            if (existingUser != null)
            {
                ViewBag.Error = "Email already registered";
                return View(model);
            }

            var hasBankAccount = !string.IsNullOrEmpty(model.BankAccountNumber);

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = model.FullName,
                IsApproved = hasBankAccount
            };

            var result = await _userManager.CreateAsync(user, password);

            if (result.Succeeded)
            {
                if (!await _roleManager.RoleExistsAsync("Customer"))
                    await _roleManager.CreateAsync(new IdentityRole("Customer"));

                await _userManager.AddToRoleAsync(user, "Customer");

                model.UserId = user.Id;
                model.CustomerEmail = model.Email;
                model.CustomerFullName = model.FullName;
                model.HasBankAccount = hasBankAccount;
                model.IsVerified = hasBankAccount;
                model.IsApproved = hasBankAccount;
                model.CreditScoreBand = "Fair";
                model.CreatedAt = DateTime.Now;
                model.UpdatedAt = DateTime.Now;

                _context.BankCustomers.Add(model);
                await _context.SaveChangesAsync();

                if (hasBankAccount)
                {
                    await _signInManager.SignInAsync(user, isPersistent: false);
                    return RedirectToAction("Dashboard");
                }
                else
                {
                    TempData["Message"] = "Registration successful! Please wait for admin approval.";
                    return RedirectToAction("Login", "Account");
                }
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return View(model);
        }

        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpPost]
        public async Task<IActionResult> RegisterByOfficer([FromBody] BankCustomer model)
        {
            try
            {
                var existingUser = await _userManager.FindByEmailAsync(model.Email);
                if (existingUser != null)
                {
                    return Json(new { success = false, message = "Email already registered" });
                }

                var temporaryPassword = "Temp@123";

                var user = new ApplicationUser
                {
                    UserName = model.Email,
                    Email = model.Email,
                    FullName = model.FullName,
                    IsApproved = true
                };

                var result = await _userManager.CreateAsync(user, temporaryPassword);

                if (result.Succeeded)
                {
                    if (!await _roleManager.RoleExistsAsync("Customer"))
                        await _roleManager.CreateAsync(new IdentityRole("Customer"));

                    await _userManager.AddToRoleAsync(user, "Customer");

                    model.UserId = user.Id;
                    model.CustomerEmail = model.Email;
                    model.CustomerFullName = model.FullName;
                    model.HasBankAccount = !string.IsNullOrEmpty(model.BankAccountNumber);
                    model.IsVerified = true;
                    model.IsApproved = true;
                    model.CreditScoreBand = "Fair";
                    model.CreatedAt = DateTime.Now;
                    model.UpdatedAt = DateTime.Now;

                    _context.BankCustomers.Add(model);
                    await _context.SaveChangesAsync();

                    return Json(new { success = true, message = "Customer registered. Temporary password: Temp@123" });
                }

                return Json(new { success = false, message = string.Join(", ", result.Errors.Select(e => e.Description)) });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);

            if (customer == null) return RedirectToAction("Register");

            var loanApplications = await _context.LoanApplicationRequests
                .Where(l => l.CustomerId == customer.Id)
                .OrderByDescending(l => l.AppliedDate)
                .ToListAsync();

            var notifications = await _context.Notifications
                .Where(n => n.CustomerId == customer.Id && !n.IsRead)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            var bankRates = await _context.BankRates.Where(r => r.IsActive && r.RateType == "Loan").ToListAsync();

            // Calculate Financial Health Score
            int financialHealthScore = GetFinancialHealthScore(customer);
            string healthStatus = GetHealthStatus(customer);

            ViewBag.LoanApplications = loanApplications;
            ViewBag.Notifications = notifications;
            ViewBag.BankRates = bankRates;
            ViewBag.Customer = customer;
            ViewBag.FinancialHealthScore = financialHealthScore;
            ViewBag.HealthStatus = healthStatus;

            return View();
        }

        // Add these helper methods to CustomerPortalController.cs
        private int GetFinancialHealthScore(BankCustomer customer)
        {
            if (customer == null) return 50;

            int score = 50;

            // Income factor (30 points)
            if (customer.AnnualIncome > 100000) score += 30;
            else if (customer.AnnualIncome > 75000) score += 25;
            else if (customer.AnnualIncome > 50000) score += 20;
            else if (customer.AnnualIncome > 30000) score += 15;
            else if (customer.AnnualIncome > 10000) score += 10;

            // Employment factor (20 points)
            if (customer.EmploymentType == "Full-time") score += 20;
            else if (customer.EmploymentType == "Self-employed") score += 15;
            else if (customer.EmploymentType == "Part-time") score += 10;
            else if (customer.EmploymentType == "Unemployed") score -= 20;

            // Credit score factor (30 points)
            if (customer.CreditScoreBand == "Excellent") score += 30;
            else if (customer.CreditScoreBand == "Very Good") score += 25;
            else if (customer.CreditScoreBand == "Good") score += 20;
            else if (customer.CreditScoreBand == "Fair") score += 10;
            else if (customer.CreditScoreBand == "Poor") score -= 10;

            // Bank account factor (20 points)
            if (customer.HasBankAccount) score += 20;

            return Math.Clamp(score, 0, 100);
        }

        private string GetHealthStatus(BankCustomer customer)
        {
            int score = GetFinancialHealthScore(customer);

            if (score >= 80) return "Excellent Financial Health! Keep up the good work! 🎉";
            if (score >= 60) return "Good Financial Health. You're on the right track! 📈";
            if (score >= 40) return "Fair Financial Health. There's room for improvement! 💪";
            return "Poor Financial Health. Consider financial counseling to improve! ⚠️";
        }
        [Authorize(Roles = "Customer")]
        [HttpGet]
        public async Task<IActionResult> ApplyForLoan()
        {
            var user = await _userManager.GetUserAsync(User);
            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);
            if (customer == null) return RedirectToAction("Register");

            var baseRate = 12.5m;
            var suggestedRate = CalculateSuggestedRate(customer, baseRate);

            ViewBag.SuggestedRate = suggestedRate;
            ViewBag.Customer = customer;

            return View();
        }

        [Authorize(Roles = "Customer")]
        [HttpPost]
        public async Task<IActionResult> ApplyForLoan(decimal loanAmount, int loanTermMonths, string loanPurpose)
        {
            var user = await _userManager.GetUserAsync(User);
            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);
            if (customer == null) return RedirectToAction("Register");

            var baseRate = 12.5m;
            var interestRate = CalculateSuggestedRate(customer, baseRate);
            var monthlyIncome = customer.AnnualIncome / 12;
            var emi = CalculateEMI(loanAmount, (double)interestRate, loanTermMonths);

            var loanRequest = new LoanApplicationRequest
            {
                CustomerId = customer.Id,
                LoanAmount = loanAmount,
                LoanTermMonths = loanTermMonths,
                LoanPurpose = loanPurpose,
                Status = "Pending",
                SuggestedInterestRate = interestRate,
                MonthlyEMI = emi,
                AppliedDate = DateTime.Now
            };

            _context.LoanApplicationRequests.Add(loanRequest);
            await _context.SaveChangesAsync();

            await CreateNotification(customer.Id, "Loan Application Submitted",
                $"Your loan application for Rs {loanAmount:N2} has been submitted.", "Info");

            TempData["Success"] = "Loan application submitted successfully!";
            return RedirectToAction("Dashboard");
        }

        [Authorize(Roles = "Customer")]
        [HttpGet]
        public async Task<IActionResult> TrackApplication(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);
            var application = await _context.LoanApplicationRequests
                .FirstOrDefaultAsync(l => l.Id == id && l.CustomerId == customer.Id);
            if (application == null) return RedirectToAction("Dashboard");
            return View(application);
        }

        // Customer Messages
        [Authorize(Roles = "Customer")]
        [HttpGet]
        public async Task<IActionResult> Messages()
        {
            var user = await _userManager.GetUserAsync(User);
            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);

            if (customer == null)
            {
                return RedirectToAction("Register");
            }

            var officers = await _userManager.GetUsersInRoleAsync("CreditOfficer");

            ViewBag.Officers = officers;
            ViewBag.CurrentUserId = user.Id;
            ViewBag.Customer = customer;

            return View();
        }

        [Authorize(Roles = "Customer")]
        [HttpGet]
        public async Task<IActionResult> GetMessagesWithOfficer(string officerId)
        {
            var user = await _userManager.GetUserAsync(User);

            var messages = await _context.CustomerMessages
                .Where(m => (m.SenderId == user.Id && m.ReceiverId == officerId) ||
                           (m.SenderId == officerId && m.ReceiverId == user.Id))
                .OrderBy(m => m.SentAt)
                .Select(m => new
                {
                    m.Id,
                    m.Message,
                    m.SentAt,
                    m.IsRead,
                    SenderId = m.SenderId,
                    ReceiverId = m.ReceiverId
                })
                .ToListAsync();

            return Json(messages);
        }

        [Authorize(Roles = "Customer")]
        [HttpPost]
        public async Task<IActionResult> SendMessageToOfficer([FromBody] SendMessageModel model)
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);

                var message = new CustomerMessage
                {
                    CustomerId = customer.Id,
                    SenderId = user.Id,
                    ReceiverId = model.ReceiverId,
                    Message = model.Message,
                    IsRead = false,
                    SentAt = DateTime.Now
                };

                _context.CustomerMessages.Add(message);
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        // Officer Messages
        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpGet]
        public async Task<IActionResult> OfficerMessages()
        {
            var customers = await _context.BankCustomers
                .Where(c => c.IsApproved)
                .ToListAsync();

            ViewBag.Customers = customers;
            ViewBag.CurrentUserId = _userManager.GetUserId(User);

            return View();
        }

        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpGet]
        public async Task<IActionResult> GetMessagesWithCustomer(int customerId)
        {
            var currentUserId = _userManager.GetUserId(User);
            var customer = await _context.BankCustomers.FindAsync(customerId);

            if (customer == null)
            {
                return Json(new List<object>());
            }

            var messages = await _context.CustomerMessages
                .Where(m => (m.SenderId == currentUserId && m.ReceiverId == customer.UserId) ||
                           (m.SenderId == customer.UserId && m.ReceiverId == currentUserId))
                .OrderBy(m => m.SentAt)
                .Select(m => new
                {
                    m.Id,
                    m.Message,
                    m.SentAt,
                    m.IsRead,
                    SenderId = m.SenderId,
                    ReceiverId = m.ReceiverId
                })
                .ToListAsync();

            // Mark messages as read
            var unreadMessages = messages.Where(m => m.ReceiverId == currentUserId && !m.IsRead).ToList();
            foreach (var msg in unreadMessages)
            {
                var dbMsg = await _context.CustomerMessages.FindAsync(msg.Id);
                if (dbMsg != null)
                {
                    dbMsg.IsRead = true;
                }
            }
            await _context.SaveChangesAsync();

            return Json(messages);
        }

        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpPost]
        public async Task<IActionResult> SendMessageToCustomer([FromBody] SendMessageToCustomerModel model)
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                var customer = await _context.BankCustomers.FindAsync(model.CustomerId);

                if (customer == null)
                {
                    return Json(new { success = false, message = "Customer not found" });
                }

                var message = new CustomerMessage
                {
                    CustomerId = model.CustomerId,
                    SenderId = user.Id,
                    ReceiverId = customer.UserId,
                    Message = model.Message,
                    IsRead = false,
                    SentAt = DateTime.Now
                };

                _context.CustomerMessages.Add(message);
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [Authorize(Roles = "Customer")]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);
            return View(customer);
        }

        [Authorize(Roles = "Customer")]
        [HttpPost]
        public async Task<IActionResult> UpdateProfile(BankCustomer model)
        {
            var user = await _userManager.GetUserAsync(User);
            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.UserId == user.Id);
            if (customer == null) return NotFound();

            customer.PhoneNumber = model.PhoneNumber;
            customer.Address = model.Address;
            customer.AnnualIncome = model.AnnualIncome;
            customer.JobTitle = model.JobTitle;
            customer.CompanyName = model.CompanyName;
            customer.EmploymentType = model.EmploymentType;
            customer.NumberOfDependents = model.NumberOfDependents;
            customer.MaritalStatus = model.MaritalStatus;
            customer.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Profile updated";
            return RedirectToAction("Profile");
        }

        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpGet]
        public async Task<IActionResult> PendingRequests()
        {
            var pendingRequests = await _context.LoanApplicationRequests
                .Where(r => r.Status == "Pending")
                .OrderBy(r => r.AppliedDate)
                .ToListAsync();

            var customers = new Dictionary<int, BankCustomer>();
            var customerIds = pendingRequests.Select(r => r.CustomerId).Distinct();
            foreach (var id in customerIds)
            {
                var customer = await _context.BankCustomers.FindAsync(id);
                if (customer != null)
                {
                    customers[id] = customer;
                }
            }
            ViewBag.Customers = customers;

            return View(pendingRequests);
        }

        // Fixed Approve Request - Properly saves interest rate
        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpPost]
        public async Task<IActionResult> ApproveRequest(int id, string officerNotes, decimal finalRate)
        {
            try
            {
                var request = await _context.LoanApplicationRequests.FindAsync(id);
                if (request == null)
                {
                    return Json(new { success = false, message = "Request not found" });
                }

                // Update the request with approval details
                request.Status = "Approved";
                request.OfficerNotes = officerNotes ?? "Approved by officer";
                request.SuggestedInterestRate = finalRate > 0 ? finalRate : request.SuggestedInterestRate;
                request.ReviewedDate = DateTime.Now;
                request.ApprovedDate = DateTime.Now;

                await _context.SaveChangesAsync();

                // Create notification for customer
                await CreateNotification(request.CustomerId, "Loan Approved",
                    $"Your loan application for Rs {request.LoanAmount:N2} has been approved at {request.SuggestedInterestRate}% interest rate.", "Success");

                return Json(new { success = true, message = "Loan approved successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpPost]
        public async Task<IActionResult> RejectRequest(int id, string rejectionReason)
        {
            try
            {
                var request = await _context.LoanApplicationRequests.FindAsync(id);
                if (request == null)
                {
                    return Json(new { success = false, message = "Request not found" });
                }

                request.Status = "Rejected";
                request.RejectionReason = rejectionReason ?? "Rejected by officer";
                request.ReviewedDate = DateTime.Now;
                await _context.SaveChangesAsync();

                await CreateNotification(request.CustomerId, "Loan Rejected",
                    $"Your loan application was rejected. Reason: {rejectionReason}", "Error");

                return Json(new { success = true, message = "Loan rejected" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [Authorize(Roles = "Customer")]
        [HttpGet]
        public async Task<IActionResult> LoanRates()
        {
            var bankRates = await _context.BankRates.Where(r => r.IsActive && r.RateType == "Loan").ToListAsync();
            return View(bankRates);
        }

        private decimal CalculateSuggestedRate(BankCustomer customer, decimal baseRate)
        {
            decimal adjustment = 0;
            if (!customer.HasBankAccount) adjustment += 4;
            else if (customer.CreditScoreBand == "Excellent") adjustment -= 1.5m;
            else if (customer.CreditScoreBand == "Poor") adjustment += 2;
            if (customer.EmploymentType == "Unemployed") adjustment += 2;
            return baseRate + adjustment;
        }

        private decimal CalculateEMI(decimal principal, double interestRate, int months)
        {
            if (interestRate == 0 || months == 0) return principal / (months == 0 ? 1 : months);
            double monthlyRate = interestRate / 12 / 100;
            double denominator = Math.Pow(1 + monthlyRate, months) - 1;
            double emi = (double)principal * monthlyRate * Math.Pow(1 + monthlyRate, months) / denominator;
            return (decimal)emi;
        }

        private async Task CreateNotification(int customerId, string title, string message, string type)
        {
            var notification = new Notification
            {
                CustomerId = customerId,
                Title = title,
                Message = message,
                Type = type,
                IsRead = false,
                CreatedAt = DateTime.Now
            };
            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();
        }
    }

    public class SendMessageModel
    {
        public string ReceiverId { get; set; }
        public string Message { get; set; }
    }

    public class SendMessageToCustomerModel
    {
        public int CustomerId { get; set; }
        public string Message { get; set; }
    }
}