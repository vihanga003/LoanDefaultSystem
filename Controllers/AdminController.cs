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
using System.Text;
using System.Threading.Tasks;

namespace LoanDefaultSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;

        public AdminController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
        }

        public async Task<IActionResult> Users()
        {
            var users = await _userManager.Users.ToListAsync();
            var userList = new List<UserApprovalViewModel>();

            foreach (var user in users)
            {
                var isAdmin = await _userManager.IsInRoleAsync(user, "Admin");
                var isCreditOfficer = await _userManager.IsInRoleAsync(user, "CreditOfficer");
                var isCustomer = await _userManager.IsInRoleAsync(user, "Customer");

                userList.Add(new UserApprovalViewModel
                {
                    Id = user.Id,
                    Email = user.Email,
                    FullName = user.FullName,
                    IsApproved = user.IsApproved,
                    IsAdmin = isAdmin,
                    IsCreditOfficer = isCreditOfficer,
                    IsCustomer = isCustomer
                });
            }

            return View(userList);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRole(string userId, string role)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(userId);
                if (user == null)
                {
                    return Json(new { success = false, message = "User not found" });
                }

                var isAdmin = await _userManager.IsInRoleAsync(user, "Admin");
                if (isAdmin)
                {
                    return Json(new { success = false, message = "Cannot change Admin role" });
                }

                var currentRoles = await _userManager.GetRolesAsync(user);
                await _userManager.RemoveFromRolesAsync(user, currentRoles);

                if (!await _roleManager.RoleExistsAsync(role))
                {
                    await _roleManager.CreateAsync(new IdentityRole(role));
                }

                await _userManager.AddToRoleAsync(user, role);

                return Json(new { success = true, message = $"User role updated to {role} successfully" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        public async Task<IActionResult> Approve(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user != null && !await _userManager.IsInRoleAsync(user, "Admin"))
            {
                user.IsApproved = true;
                await _userManager.UpdateAsync(user);

                var existingCustomer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.Email == user.Email);
                if (existingCustomer == null)
                {
                    var bankCustomer = new BankCustomer
                    {
                        UserId = user.Id,
                        Email = user.Email,
                        FullName = user.FullName,
                        CustomerEmail = user.Email,
                        CustomerFullName = user.FullName,
                        AnnualIncome = 0,
                        EmploymentType = "Full-time",
                        NumberOfDependents = 0,
                        MaritalStatus = "Single",
                        HasBankAccount = false,
                        IsVerified = true,
                        IsApproved = true,
                        CreditScoreBand = "Fair",
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    };
                    _context.BankCustomers.Add(bankCustomer);
                    await _context.SaveChangesAsync();
                }

                TempData["Message"] = $"User {user.Email} has been approved.";
            }
            return RedirectToAction("Users");
        }

        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user != null && !await _userManager.IsInRoleAsync(user, "Admin"))
            {
                await _userManager.DeleteAsync(user);
                TempData["Message"] = $"User {user.Email} has been deleted.";
            }
            return RedirectToAction("Users");
        }

        // Single AdminDashboard method - no duplicate
        public async Task<IActionResult> AdminDashboard()
        {
            var totalUsers = await _userManager.Users.CountAsync();
            var totalPredictions = await _context.Predictions.CountAsync();
            var highRiskCount = await _context.Predictions.CountAsync(p => p.Result == 1 && p.Probability > 0.7);
            var mediumRiskCount = await _context.Predictions.CountAsync(p => p.Result == 1 && p.Probability <= 0.7 && p.Probability > 0.4);
            var lowRiskCount = await _context.Predictions.CountAsync(p => p.Result == 0 && p.Probability <= 0.4);
            var pendingCustomers = await _context.BankCustomers.CountAsync(c => !c.IsApproved);
            var creditOfficers = (await _userManager.GetUsersInRoleAsync("CreditOfficer")).Count;

            ViewBag.TotalUsers = totalUsers;
            ViewBag.TotalPredictions = totalPredictions;
            ViewBag.HighRiskCount = highRiskCount;
            ViewBag.MediumRiskCount = mediumRiskCount;
            ViewBag.LowRiskCount = lowRiskCount;
            ViewBag.PendingCustomers = pendingCustomers;
            ViewBag.CreditOfficers = creditOfficers;

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> ManageRates()
        {
            var rates = await _context.BankRates.OrderBy(r => r.RateType).ThenBy(r => r.Category).ToListAsync();
            return View(rates);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddRate(BankRate model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    model.EffectiveFrom = DateTime.Now;
                    model.IsActive = true;
                    model.CreatedAt = DateTime.Now;
                    model.UpdatedAt = DateTime.Now;
                    _context.BankRates.Add(model);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Rate for {model.Category} ({model.RateType}) added successfully";
                    return RedirectToAction("ManageRates");
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Error adding rate: {ex.Message}";
                }
            }
            else
            {
                TempData["Error"] = "Please fill all required fields correctly";
            }

            var rates = await _context.BankRates.ToListAsync();
            return View("ManageRates", rates);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateBankRate([FromBody] UpdateRateModel model)
        {
            try
            {
                var rate = await _context.BankRates.FindAsync(model.Id);
                if (rate == null)
                {
                    return Json(new { success = false, message = "Rate not found" });
                }

                rate.InterestRate = model.InterestRate;
                rate.SeniorCitizenRate = model.SeniorCitizenRate;
                rate.UpdatedAt = DateTime.Now;
                rate.EffectiveFrom = DateTime.Now;

                _context.BankRates.Update(rate);
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> DeactivateRate([FromBody] DeactivateRateModel model)
        {
            try
            {
                var rate = await _context.BankRates.FindAsync(model.Id);
                if (rate == null)
                {
                    return Json(new { success = false, message = "Rate not found" });
                }

                rate.IsActive = false;
                rate.EffectiveTo = DateTime.Now;
                rate.UpdatedAt = DateTime.Now;

                _context.BankRates.Update(rate);
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Reports(string riskLevel, DateTime? fromDate, DateTime? toDate, string currency)
        {
            var predictions = _context.Predictions
                .Include(p => p.User)
                .AsQueryable();

            if (!string.IsNullOrEmpty(riskLevel))
            {
                if (riskLevel == "High")
                    predictions = predictions.Where(p => p.Result == 1 && p.Probability > 0.7);
                else if (riskLevel == "Medium")
                    predictions = predictions.Where(p => p.Result == 1 && p.Probability <= 0.7 && p.Probability > 0.4);
                else if (riskLevel == "Low")
                    predictions = predictions.Where(p => p.Result == 0 && p.Probability <= 0.4);
            }

            if (fromDate.HasValue)
                predictions = predictions.Where(p => p.CreatedAt >= fromDate.Value);

            if (toDate.HasValue)
                predictions = predictions.Where(p => p.CreatedAt <= toDate.Value.AddDays(1));

            var resultList = new List<ReportViewModel>();
            var allPredictions = await predictions.ToListAsync();

            foreach (var p in allPredictions)
            {
                var inputData = JsonConvert.DeserializeObject<Dictionary<string, string>>(p.InputData);
                var reportCurrency = "LKR";

                if (!string.IsNullOrEmpty(currency) && reportCurrency != currency)
                    continue;

                decimal loanAmount = 0;
                if (inputData != null && inputData.ContainsKey("LoanAmount"))
                {
                    decimal.TryParse(inputData["LoanAmount"], out loanAmount);
                }

                resultList.Add(new ReportViewModel
                {
                    Id = p.Id,
                    UserEmail = p.User != null ? p.User.Email : "",
                    UserName = p.User != null ? p.User.FullName : "",
                    PredictionDate = p.CreatedAt,
                    Result = p.Result,
                    Probability = p.Probability,
                    RiskLevel = GetRiskLevel(p.Result, p.Probability),
                    InputData = p.InputData,
                    Currency = "LKR",
                    LoanAmount = loanAmount
                });
            }

            resultList = resultList.OrderByDescending(r => r.PredictionDate).ToList();

            ViewBag.RiskLevel = riskLevel;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Currency = currency;
            ViewBag.HighCount = await _context.Predictions.CountAsync(p => p.Result == 1 && p.Probability > 0.7);
            ViewBag.MediumCount = await _context.Predictions.CountAsync(p => p.Result == 1 && p.Probability <= 0.7 && p.Probability > 0.4);
            ViewBag.LowCount = await _context.Predictions.CountAsync(p => p.Result == 0 && p.Probability <= 0.4);
            ViewBag.TotalCount = await _context.Predictions.CountAsync();
            ViewBag.Currencies = new List<string> { "LKR" };

            return View(resultList);
        }

        [HttpPost]
        public async Task<IActionResult> DownloadReport(string riskLevel, DateTime? fromDate, DateTime? toDate, string currency)
        {
            var predictions = _context.Predictions
                .Include(p => p.User)
                .AsQueryable();

            if (!string.IsNullOrEmpty(riskLevel))
            {
                if (riskLevel == "High")
                    predictions = predictions.Where(p => p.Result == 1 && p.Probability > 0.7);
                else if (riskLevel == "Medium")
                    predictions = predictions.Where(p => p.Result == 1 && p.Probability <= 0.7 && p.Probability > 0.4);
                else if (riskLevel == "Low")
                    predictions = predictions.Where(p => p.Result == 0 && p.Probability <= 0.4);
            }

            if (fromDate.HasValue)
                predictions = predictions.Where(p => p.CreatedAt >= fromDate.Value);

            if (toDate.HasValue)
                predictions = predictions.Where(p => p.CreatedAt <= toDate.Value.AddDays(1));

            var resultList = new List<ReportViewModel>();
            var allPredictions = await predictions.ToListAsync();

            foreach (var p in allPredictions)
            {
                resultList.Add(new ReportViewModel
                {
                    Id = p.Id,
                    UserEmail = p.User != null ? p.User.Email : "",
                    UserName = p.User != null ? p.User.FullName : "",
                    PredictionDate = p.CreatedAt,
                    Result = p.Result,
                    Probability = p.Probability,
                    RiskLevel = GetRiskLevel(p.Result, p.Probability),
                    InputData = p.InputData,
                    Currency = "LKR"
                });
            }

            var csv = GenerateCsv(resultList);
            byte[] bytes = Encoding.UTF8.GetBytes(csv);
            string fileName = $"Reports_{DateTime.Now:yyyyMMdd_HHmmss}.csv";

            return File(bytes, "text/csv", fileName);
        }

        private string GetRiskLevel(int result, float probability)
        {
            if (result == 1 && probability > 0.7) return "High";
            if (result == 1 && probability <= 0.7 && probability > 0.4) return "Medium";
            return "Low";
        }

        private string GenerateCsv(List<ReportViewModel> reports)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ID,User Email,User Name,Date,Result,Probability,Risk Level,Currency");

            foreach (var r in reports)
            {
                sb.AppendLine($"{r.Id},{r.UserEmail},{r.UserName},{r.PredictionDate},{r.Result},{r.Probability},{r.RiskLevel},LKR");
            }

            return sb.ToString();
        }
    }

    public class UserApprovalViewModel
    {
        public string Id { get; set; }
        public string Email { get; set; }
        public string FullName { get; set; }
        public bool IsApproved { get; set; }
        public bool IsAdmin { get; set; }
        public bool IsCreditOfficer { get; set; }
        public bool IsCustomer { get; set; }
    }

    public class ReportViewModel
    {
        public int Id { get; set; }
        public string UserEmail { get; set; } = "";
        public string UserName { get; set; } = "";
        public DateTime PredictionDate { get; set; }
        public int Result { get; set; }
        public float Probability { get; set; }
        public string RiskLevel { get; set; } = "";
        public string InputData { get; set; } = "";
        public string Currency { get; set; } = "";
        public decimal LoanAmount { get; set; }
    }

    public class UpdateRateModel
    {
        public int Id { get; set; }
        public decimal InterestRate { get; set; }
        public decimal SeniorCitizenRate { get; set; }
    }

    public class DeactivateRateModel
    {
        public int Id { get; set; }
    }
}