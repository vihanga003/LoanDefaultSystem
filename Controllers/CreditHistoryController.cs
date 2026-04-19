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
    [Authorize]
    public class CreditHistoryController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CreditHistoryController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var creditHistories = await _context.CreditHistories.OrderByDescending(c => c.CreatedAt).ToListAsync();
            return View(creditHistories);
        }

        [HttpGet]
        public IActionResult Search()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Search(string email, string fullName)
        {
            if (string.IsNullOrEmpty(email))
            {
                ViewBag.Error = "Please enter an email address";
                return View();
            }

            var creditHistory = await _context.CreditHistories
                .FirstOrDefaultAsync(c => c.CustomerEmail == email);

            if (creditHistory != null)
            {
                return RedirectToAction("Details", new { id = creditHistory.Id });
            }

            ViewBag.SearchEmail = email;
            ViewBag.SearchFullName = fullName;
            ViewBag.NotFound = true;

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetCreditHistoryByEmail(string email)
        {
            if (string.IsNullOrEmpty(email))
            {
                return Json(new { success = false, message = "Email required" });
            }

            var creditHistory = await _context.CreditHistories
                .FirstOrDefaultAsync(c => c.CustomerEmail == email);

            if (creditHistory == null)
            {
                return Json(new { success = false, message = "No credit history found" });
            }

            var monthlyPayments = GenerateMonthlyPaymentData(creditHistory);

            return Json(new
            {
                success = true,
                creditHistory,
                monthlyPayments,
                riskLevel = GetCreditRiskLevel(creditHistory),
                warningMessage = GetCreditWarningMessage(creditHistory)
            });
        }

        private object GenerateMonthlyPaymentData(CreditHistory history)
        {
            var months = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            var payments = new List<decimal>();
            var statuses = new List<string>();

            var random = new Random(history.Id);
            decimal basePayment = (decimal)history.TotalSanctionedAmount / (history.TotalLoansTaken * 12);
            if (basePayment <= 0) basePayment = 10000;

            for (int i = 0; i < 12; i++)
            {
                decimal payment = basePayment + (random.Next(-2000, 2000));
                if (payment < 0) payment = basePayment;
                payments.Add(payment);

                string status;
                if (i < history.OnTimePayments % 12)
                    status = "On Time";
                else if (i < (history.OnTimePayments % 12) + history.LatePaymentsCount)
                    status = "Late";
                else
                    status = "On Time";

                statuses.Add(status);
            }

            return new { months, payments, statuses };
        }

        private string GetCreditRiskLevel(CreditHistory history)
        {
            if (history.DefaultedLoans > 0) return "Critical";
            if (history.LatePaymentsCount > 5) return "High";
            if (history.LatePaymentsCount > 2) return "Medium";
            if (history.CreditScoreBand == "Excellent" || history.CreditScoreBand == "Very Good") return "Low";
            return "Medium";
        }

        private string GetCreditWarningMessage(CreditHistory history)
        {
            if (history.DefaultedLoans > 0)
                return $"⚠️ CRITICAL: Customer has {history.DefaultedLoans} defaulted loan(s). High risk of default.";
            if (history.LatePaymentsCount > 5)
                return $"⚠️ WARNING: {history.LatePaymentsCount} late payments recorded. Poor repayment history.";
            if (history.LatePaymentsCount > 2)
                return $"⚠️ CAUTION: {history.LatePaymentsCount} late payments. Review payment behavior.";
            if (history.ActiveLoans > 3)
                return $"📊 NOTE: {history.ActiveLoans} active loans. High existing debt burden.";
            return "✅ Good credit history. Clean repayment record.";
        }

        public async Task<IActionResult> Details(int id)
        {
            var creditHistory = await _context.CreditHistories.FindAsync(id);
            if (creditHistory == null)
            {
                TempData["Error"] = "Credit history not found";
                return RedirectToAction("Index");
            }

            return View(creditHistory);
        }

        public IActionResult Create()
        {
            var model = new CreditHistory
            {
                CreditScoreBand = "Fair",
                LastCreditCheck = DateTime.Now,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                TotalLoansTaken = 0,
                ActiveLoans = 0,
                TotalSanctionedAmount = 0,
                TotalOutstandingAmount = 0,
                OnTimePayments = 0,
                LatePaymentsCount = 0,
                DefaultedLoans = 0
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreditHistory model)
        {
            // Remove validation for UserId as it will be set manually
            ModelState.Remove("UserId");

            // Validate required fields
            if (string.IsNullOrEmpty(model.CustomerEmail))
            {
                ModelState.AddModelError("CustomerEmail", "Customer Email is required");
            }
            if (string.IsNullOrEmpty(model.CustomerFullName))
            {
                ModelState.AddModelError("CustomerFullName", "Customer Full Name is required");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var user = await _userManager.GetUserAsync(User);
                    model.UserId = user?.Id ?? "";
                    model.CreatedAt = DateTime.Now;
                    model.UpdatedAt = DateTime.Now;
                    model.LastCreditCheck = DateTime.Now;

                    // AUTO-CALCULATE Credit Score Band based on data (System selects automatically)
                    model.CreditScoreBand = CalculateCreditScoreBand(model);

                    _context.CreditHistories.Add(model);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = $"Credit history for {model.CustomerFullName} added successfully! Credit Score: {model.CreditScoreBand}";
                    return RedirectToAction("Index");
                }
                catch (DbUpdateException ex)
                {
                    ModelState.AddModelError("", $"Database error: {ex.InnerException?.Message ?? ex.Message}");
                    TempData["Error"] = $"Failed to save: {ex.InnerException?.Message ?? ex.Message}";
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", $"Error saving: {ex.Message}");
                    TempData["Error"] = $"Failed to save: {ex.Message}";
                }
            }
            else
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                TempData["Error"] = $"Please fix the following errors: {string.Join(", ", errors)}";
            }

            return View(model);
        }

        /// <summary>
        /// Automatically calculates Credit Score Band based on credit history data
        /// System selects the appropriate band without user intervention
        /// </summary>
        private string CalculateCreditScoreBand(CreditHistory model)
        {
            int score = 650; // Start with base score

            // Factor 1: Defaulted Loans (Most Important - Heavy Penalty)
            if (model.DefaultedLoans > 0)
                score -= 100 * model.DefaultedLoans;

            // Factor 2: Late Payments
            if (model.LatePaymentsCount > 10)
                score -= 60;
            else if (model.LatePaymentsCount > 5)
                score -= 40;
            else if (model.LatePaymentsCount > 2)
                score -= 20;
            else if (model.LatePaymentsCount > 0)
                score -= 10;

            // Factor 3: On-Time Payments (Positive Impact)
            if (model.OnTimePayments > 30)
                score += 40;
            else if (model.OnTimePayments > 20)
                score += 30;
            else if (model.OnTimePayments > 10)
                score += 15;
            else if (model.OnTimePayments > 5)
                score += 5;

            // Factor 4: Loan Utilization Ratio
            if (model.TotalSanctionedAmount > 0)
            {
                var utilization = (model.TotalOutstandingAmount / model.TotalSanctionedAmount) * 100;
                if (utilization > 80)
                    score -= 40;
                else if (utilization > 60)
                    score -= 20;
                else if (utilization > 40)
                    score -= 10;
                else if (utilization < 20)
                    score += 20;
                else if (utilization < 10)
                    score += 30;
            }

            // Factor 5: Active Loans Burden
            if (model.ActiveLoans > 5)
                score -= 30;
            else if (model.ActiveLoans > 3)
                score -= 15;
            else if (model.ActiveLoans == 0 && model.TotalLoansTaken > 0)
                score += 10; // Good - all loans closed

            // Factor 6: Total Loans Experience
            if (model.TotalLoansTaken > 10)
                score += 20;
            else if (model.TotalLoansTaken > 5)
                score += 10;

            // Ensure score stays within valid range (300-850)
            score = Math.Clamp(score, 300, 850);

            // Determine Credit Score Band based on calculated score
            if (score >= 750) return "Excellent";
            if (score >= 700) return "Very Good";
            if (score >= 650) return "Good";
            if (score >= 600) return "Fair";
            return "Poor";
        }

        public async Task<IActionResult> Edit(int id)
        {
            var creditHistory = await _context.CreditHistories.FindAsync(id);
            if (creditHistory == null)
            {
                TempData["Error"] = "Credit history not found";
                return RedirectToAction("Index");
            }
            return View(creditHistory);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, CreditHistory model)
        {
            if (id != model.Id) return NotFound();

            ModelState.Remove("UserId");

            if (ModelState.IsValid)
            {
                try
                {
                    // Recalculate credit score band on edit
                    model.CreditScoreBand = CalculateCreditScoreBand(model);
                    model.UpdatedAt = DateTime.Now;

                    _context.Update(model);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Credit history updated successfully. Credit Score: {model.CreditScoreBand}";
                    return RedirectToAction("Details", new { id = model.Id });
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.CreditHistories.Any(e => e.Id == id))
                        return NotFound();
                    throw;
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", $"Error updating: {ex.Message}");
                    TempData["Error"] = $"Failed to update: {ex.Message}";
                }
            }
            return View(model);
        }

        public async Task<IActionResult> Delete(int id)
        {
            var creditHistory = await _context.CreditHistories.FindAsync(id);
            if (creditHistory == null) return NotFound();
            return View(creditHistory);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var creditHistory = await _context.CreditHistories.FindAsync(id);
                if (creditHistory != null)
                {
                    _context.CreditHistories.Remove(creditHistory);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Credit history deleted successfully";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error deleting: {ex.Message}";
            }
            return RedirectToAction("Index");
        }

        [HttpGet]
        public IActionResult PaymentHistory(string email)
        {
            ViewBag.SearchEmail = email;

            if (string.IsNullOrEmpty(email))
            {
                ViewBag.HasData = false;
                ViewBag.Searched = false;
                return View();
            }

            var creditHistory = _context.CreditHistories.FirstOrDefault(c => c.CustomerEmail == email);

            if (creditHistory != null)
            {
                ViewBag.CustomerName = creditHistory.CustomerFullName;
                ViewBag.HasData = true;
                ViewBag.Searched = true;

                var months = new List<string> { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
                var payments = new List<decimal>();
                var statuses = new List<string>();
                var dueDates = new List<string>();
                var paidDates = new List<string>();
                var daysLate = new List<string>();

                var random = new Random(creditHistory.Id);
                decimal monthlyPayment = (decimal)creditHistory.TotalSanctionedAmount / (creditHistory.TotalLoansTaken * 12);
                if (monthlyPayment <= 0) monthlyPayment = 15000;

                for (int i = 0; i < 12; i++)
                {
                    payments.Add(monthlyPayment);
                    dueDates.Add($"01/{months[i]}");

                    string status;
                    int lateDays = 0;
                    string paidDate = dueDates[i];

                    if (i < creditHistory.OnTimePayments % 12)
                    {
                        status = "On Time";
                        lateDays = 0;
                    }
                    else if (i < (creditHistory.OnTimePayments % 12) + creditHistory.LatePaymentsCount)
                    {
                        status = "Late";
                        lateDays = random.Next(5, 20);
                        paidDate = $"{(lateDays + 1).ToString()}/{months[i]}";
                    }
                    else
                    {
                        status = "On Time";
                        lateDays = 0;
                    }

                    statuses.Add(status);
                    paidDates.Add(paidDate);
                    daysLate.Add(lateDays == 0 ? "0" : lateDays.ToString());
                }

                ViewBag.Months = months;
                ViewBag.Payments = payments;
                ViewBag.Statuses = statuses;
                ViewBag.DueDates = dueDates;
                ViewBag.PaidDates = paidDates;
                ViewBag.DaysLate = daysLate;

                ViewBag.TotalPaid = payments.Sum();
                ViewBag.OnTimeCount = statuses.Count(s => s == "On Time");
                ViewBag.LateCount = statuses.Count(s => s == "Late");
                ViewBag.MissedCount = statuses.Count(s => s == "Missed");
                ViewBag.ReliabilityScore = (int)((decimal)ViewBag.OnTimeCount / statuses.Count * 100);
                ViewBag.AveragePayment = payments.Average();
                ViewBag.HighestPayment = payments.Max();
            }
            else
            {
                ViewBag.HasData = false;
                ViewBag.Searched = true;
            }

            return View();
        }
    }
}