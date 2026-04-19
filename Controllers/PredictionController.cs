using LoanDefaultSystem.Data;
using LoanDefaultSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace LoanDefaultSystem.Controllers
{
    [Authorize(Roles = "CreditOfficer,Admin")]
    public class PredictionController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<PredictionController> _logger;

        public PredictionController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IHttpClientFactory httpClientFactory,
            ILogger<PredictionController> logger)
        {
            _context = context;
            _userManager = userManager;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            string userId = user?.Id ?? "";
            var predictions = await _context.Predictions.Where(p => p.UserId == userId).ToListAsync();

            var stats = new DashboardStats
            {
                TotalPredictions = predictions.Count,
                HighRiskPredictions = predictions.Count(p => p.Result == 1 && p.Probability > 0.7),
                MediumRiskPredictions = predictions.Count(p => p.Result == 1 && p.Probability <= 0.7 && p.Probability > 0.4),
                LowRiskPredictions = predictions.Count(p => p.Result == 0 && p.Probability <= 0.4),
                AverageProbability = predictions.Any() ? predictions.Average(p => p.Probability) : 0,
                LastPredictionDate = predictions.Any() ? predictions.Max(p => p.CreatedAt) : DateTime.Now
            };

            ViewBag.Stats = stats;
            ViewBag.UserName = user?.FullName ?? "User";
            return View();
        }

        public IActionResult Predict()
        {
            ViewBag.Currencies = GetCurrencies();
            return View(new LoanApplication());
        }

        [HttpGet]
        public async Task<IActionResult> GetCustomerByEmail(string email)
        {
            if (string.IsNullOrEmpty(email))
                return Json(new { success = false });

            var customer = await _context.BankCustomers.FirstOrDefaultAsync(c => c.Email == email);
            if (customer == null)
                return Json(new { success = false });

            return Json(new
            {
                success = true,
                fullName = customer.FullName,
                annualIncome = customer.AnnualIncome,
                employmentType = customer.EmploymentType,
                maritalStatus = customer.MaritalStatus,
                dependents = customer.NumberOfDependents,
                creditScoreBand = customer.CreditScoreBand
            });
        }

        [HttpPost]
        public async Task<IActionResult> Predict(LoanApplication model)
        {
            ViewBag.Currencies = GetCurrencies();

            if (model == null)
            {
                model = new LoanApplication();
            }

            // Calculate Credit Score if Age, Income, EmploymentType, Education have values
            if (model.Age > 0 && model.Income > 0 && !string.IsNullOrEmpty(model.EmploymentType) && !string.IsNullOrEmpty(model.Education))
            {
                model.CreditScore = CalculateCreditScore(model);
            }
            else
            {
                model.CreditScore = 650; // Default credit score
            }

            // Calculate DTI if Income, LoanAmount, InterestRate, LoanTerm have values
            if (model.Income > 0 && model.LoanAmount > 0 && model.InterestRate > 0 && model.LoanTerm > 0)
            {
                model.DTIRatio = CalculateDTI(model);
            }
            else
            {
                model.DTIRatio = 0.3; // Default DTI ratio
            }

            // Validations - No DTI limit validation
            var errors = new List<string>();

            if (model.Age <= 0)
                errors.Add("Age is required");
            else if (model.Age < 18)
                errors.Add("Age must be 18 years or older");
            else if (model.Age > 100)
                errors.Add("Age cannot exceed 100 years");

            if (model.Income <= 0)
                errors.Add("Income is required and must be greater than 0");

            if (model.LoanAmount <= 0)
                errors.Add("Loan Amount is required");
            else if (model.LoanAmount < 1000)
                errors.Add("Minimum loan amount is LKR 1,000");
            else if (model.LoanAmount > 5000000)
                errors.Add("Maximum loan amount is LKR 5,000,000");

            if (model.LoanTerm <= 0)
                errors.Add("Loan Term is required");
            else if (model.LoanTerm < 12)
                errors.Add("Loan term must be at least 12 months");
            else if (model.LoanTerm > 360)
                errors.Add("Loan term cannot exceed 360 months");

            if (model.InterestRate <= 0)
                errors.Add("Interest Rate is required");
            else if (model.InterestRate < 5)
                errors.Add("Interest rate must be at least 5%");
            else if (model.InterestRate > 25)
                errors.Add("Interest rate cannot exceed 25%");

            if (string.IsNullOrEmpty(model.EmploymentType))
                errors.Add("Employment Type is required");

            if (string.IsNullOrEmpty(model.Education))
                errors.Add("Education is required");

            if (model.CreditScore > 0 && (model.CreditScore < 300 || model.CreditScore > 850))
                errors.Add("Credit score must be between 300 and 850");

            // DTI limit validation removed - any DTI value is allowed for prediction

            if (errors.Any())
            {
                foreach (var error in errors)
                {
                    ModelState.AddModelError("", error);
                }
                return View(model);
            }

            try
            {
                var formData = new Dictionary<string, string>
                {
                    { "Age", model.Age.ToString() },
                    { "Income", model.Income.ToString() },
                    { "LoanAmount", model.LoanAmount.ToString() },
                    { "CreditScore", model.CreditScore.ToString() },
                    { "MonthsEmployed", model.MonthsEmployed.ToString() },
                    { "NumCreditLines", model.NumCreditLines.ToString() },
                    { "InterestRate", model.InterestRate.ToString() },
                    { "LoanTerm", model.LoanTerm.ToString() },
                    { "DTIRatio", model.DTIRatio.ToString() },
                    { "Education", model.Education ?? "Bachelor's" },
                    { "EmploymentType", model.EmploymentType ?? "Full-time" },
                    { "MaritalStatus", model.MaritalStatus ?? "Single" },
                    { "HasMortgage", model.HasMortgage ?? "No" },
                    { "HasDependents", model.HasDependents ?? "No" },
                    { "LoanPurpose", model.LoanPurpose ?? "Personal" },
                    { "HasCoSigner", model.HasCoSigner ?? "No" },
                    { "Currency", "LKR" }
                };

                var json = JsonConvert.SerializeObject(formData);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                using (var client = _httpClientFactory.CreateClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    var response = await client.PostAsync("http://127.0.0.1:5000/predict", content);

                    if (!response.IsSuccessStatusCode)
                    {
                        ViewBag.Error = $"API Error: {response.StatusCode} - Please ensure the ML API is running at http://127.0.0.1:5000";
                        return View(model);
                    }

                    var resultString = await response.Content.ReadAsStringAsync();
                    dynamic resultJson = JsonConvert.DeserializeObject(resultString);

                    int prediction = resultJson.prediction;
                    float probability = resultJson.probability ?? 0.5f;

                    var user = await _userManager.GetUserAsync(User);
                    var predictionRecord = new Prediction
                    {
                        InputData = json,
                        Result = prediction,
                        Probability = probability,
                        UserId = user?.Id ?? "",
                        CreatedAt = DateTime.Now
                    };

                    _context.Predictions.Add(predictionRecord);
                    await _context.SaveChangesAsync();

                    ViewBag.PredictionId = predictionRecord.Id;

                    // Calculate additional metrics
                    decimal monthlyIncome = model.Income / 12;
                    decimal emi = CalculateEMI(model.LoanAmount, model.InterestRate, model.LoanTerm);
                    decimal affordabilityRatio = monthlyIncome > 0 ? (emi / monthlyIncome) * 100 : 0;
                    int percentile = (int)(probability * 100);

                    ViewBag.EMI = emi;
                    ViewBag.MonthlyIncome = monthlyIncome;
                    ViewBag.AffordabilityRatio = affordabilityRatio;
                    ViewBag.AffordabilityStatus = affordabilityRatio <= 30 ? "Excellent" : affordabilityRatio <= 40 ? "Good" : affordabilityRatio <= 50 ? "Moderate" : "High";
                    ViewBag.TotalInterest = (emi * model.LoanTerm) - model.LoanAmount;
                    ViewBag.RiskPercentile = percentile;
                    ViewBag.ComparisonText = percentile < 30 ? "Lower risk than most" : percentile < 70 ? "Average risk" : "Higher risk than most";
                    ViewBag.CurrencySymbol = "LKR";
                    ViewBag.SelectedCurrency = "LKR";
                    ViewBag.FormattedIncome = $"LKR {model.Income:N2}";
                    ViewBag.FormattedLoanAmount = $"LKR {model.LoanAmount:N2}";

                    ViewBag.Result = new PredictionResult
                    {
                        IsDefault = prediction == 1,
                        Probability = probability,
                        RiskScore = (int)(probability * 1000),
                        RiskGrade = probability < 0.3 ? "A" : probability < 0.5 ? "B" : probability < 0.7 ? "C" : "D",
                        RiskLabel = probability < 0.3 ? "Low Risk" : probability < 0.5 ? "Medium-Low Risk" : probability < 0.7 ? "Medium Risk" : "High Risk",
                        Message = prediction == 1 ? "⚠️ High Risk of Loan Default" : "✅ Low Risk - Loan Likely to be Repaid",
                        Recommendation = prediction == 1 ?
                            (probability > 0.7 ? "Decline application or request significant collateral" :
                             probability > 0.5 ? "Increase interest rate by 2-3% and request additional documentation" :
                             "Approve with modified terms") :
                            (probability < 0.2 ? "Fast-track approval with preferred interest rates" :
                             probability < 0.3 ? "Standard approval recommended" :
                             "Approve with standard terms, monitor closely")
                    };

                    TempData["Success"] = "Prediction completed successfully!";
                    return View(model);
                }
            }
            catch (HttpRequestException ex)
            {
                ViewBag.Error = $"Cannot connect to ML API. Please ensure the Python API is running at http://127.0.0.1:5000. Error: {ex.Message}";
                _logger.LogError(ex, "API connection error");
            }
            catch (Exception ex)
            {
                ViewBag.Error = $"Prediction error: {ex.Message}";
                _logger.LogError(ex, "Prediction error");
            }

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> QuickPredict([FromBody] Dictionary<string, string> formData)
        {
            try
            {
                var json = JsonConvert.SerializeObject(formData);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                using (var client = _httpClientFactory.CreateClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    var response = await client.PostAsync("http://127.0.0.1:5000/predict", content);
                    var resultString = await response.Content.ReadAsStringAsync();
                    return Content(resultString, "application/json");
                }
            }
            catch (Exception ex)
            {
                return Json(new { error = ex.Message, probability = 0.5, prediction = 0 });
            }
        }

        private int CalculateCreditScore(LoanApplication model)
        {
            // Only calculate if we have valid data
            if (model.Age <= 0 || model.Income <= 0 || string.IsNullOrEmpty(model.EmploymentType) || string.IsNullOrEmpty(model.Education))
            {
                return 650; // Return default score
            }

            int score = 650;

            // Age factor
            if (model.Age >= 25 && model.Age <= 40) score += 30;
            else if (model.Age > 40 && model.Age <= 55) score += 50;
            else if (model.Age > 55) score += 20;
            else if (model.Age < 25 && model.Age >= 18) score -= 10;

            // Income factor
            if (model.Income > 100000) score += 80;
            else if (model.Income > 75000) score += 60;
            else if (model.Income > 50000) score += 40;
            else if (model.Income > 30000) score += 20;
            else if (model.Income > 0) score += 10;

            // Employment factor
            if (model.EmploymentType == "Full-time") score += 30;
            else if (model.EmploymentType == "Self-employed") score += 15;
            else if (model.EmploymentType == "Unemployed") score -= 30;
            else if (model.EmploymentType == "Part-time") score -= 10;

            // Education factor
            if (model.Education == "PhD" || model.Education == "Master's") score += 20;
            else if (model.Education == "Bachelor's") score += 10;
            else if (model.Education == "High School") score -= 5;

            return Math.Clamp(score, 300, 850);
        }

        private double CalculateDTI(LoanApplication model)
        {
            if (model.Income <= 0 || model.LoanAmount <= 0 || model.InterestRate <= 0 || model.LoanTerm <= 0)
            {
                return 0.3; // Return default DTI
            }

            decimal monthlyIncome = model.Income / 12;
            decimal monthlyDebt = 0;
            decimal proposedEMI = CalculateEMI(model.LoanAmount, model.InterestRate, model.LoanTerm);
            decimal totalMonthlyObligation = monthlyDebt + proposedEMI;
            double dti = monthlyIncome > 0 ? (double)(totalMonthlyObligation / monthlyIncome) : 0.3;
            return Math.Round(dti, 4);
        }

        public async Task<IActionResult> History()
        {
            var user = await _userManager.GetUserAsync(User);
            var predictions = await _context.Predictions
                .Where(p => p.UserId == user.Id)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            var trendData = predictions.Select(p => new { Date = p.CreatedAt.ToString("MM/dd"), p.Probability }).ToList();
            ViewBag.TrendData = JsonConvert.SerializeObject(trendData);

            return View(predictions);
        }

        public IActionResult BatchPredict() => View();

        [HttpPost]
        public async Task<IActionResult> BatchPredict(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Please select a CSV file";
                return RedirectToAction("BatchPredict");
            }

            var results = new List<BatchResult>();
            int success = 0, failed = 0;
            DateTime startTime = DateTime.Now;
            var user = await _userManager.GetUserAsync(User);

            using (var reader = new StreamReader(file.OpenReadStream()))
            {
                var headerLine = await reader.ReadLineAsync();
                int row = 0;

                while (!reader.EndOfStream)
                {
                    row++;
                    var line = await reader.ReadLineAsync();
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var parts = line.Split(',');

                    try
                    {
                        int age = parts.Length > 0 ? int.Parse(parts[0]) : 30;
                        decimal income = parts.Length > 1 ? decimal.Parse(parts[1]) : 50000;
                        decimal loanAmount = parts.Length > 2 ? decimal.Parse(parts[2]) : 200000;
                        int creditScore = parts.Length > 3 ? int.Parse(parts[3]) : 700;
                        int loanTerm = parts.Length > 4 ? int.Parse(parts[4]) : 60;
                        double interestRate = parts.Length > 5 ? double.Parse(parts[5]) : 12;

                        var formData = new Dictionary<string, string>
                        {
                            { "Age", age.ToString() },
                            { "Income", income.ToString() },
                            { "LoanAmount", loanAmount.ToString() },
                            { "CreditScore", creditScore.ToString() },
                            { "LoanTerm", loanTerm.ToString() },
                            { "InterestRate", interestRate.ToString() },
                            { "Education", "Bachelor's" },
                            { "EmploymentType", "Full-time" },
                            { "MaritalStatus", "Single" },
                            { "Currency", "LKR" }
                        };

                        var json = JsonConvert.SerializeObject(formData);
                        var content = new StringContent(json, Encoding.UTF8, "application/json");

                        using (var client = _httpClientFactory.CreateClient())
                        {
                            client.Timeout = TimeSpan.FromSeconds(30);
                            var response = await client.PostAsync("http://127.0.0.1:5000/predict", content);

                            if (response.IsSuccessStatusCode)
                            {
                                var resultString = await response.Content.ReadAsStringAsync();
                                dynamic result = JsonConvert.DeserializeObject(resultString);

                                var predictionRecord = new Prediction
                                {
                                    InputData = json,
                                    Result = result.prediction,
                                    Probability = result.probability ?? 0.5f,
                                    UserId = user?.Id ?? "",
                                    CreatedAt = DateTime.Now
                                };
                                _context.Predictions.Add(predictionRecord);
                                await _context.SaveChangesAsync();

                                results.Add(new BatchResult
                                {
                                    Row = row,
                                    Status = "Success",
                                    Age = age,
                                    Income = income,
                                    LoanAmount = loanAmount,
                                    Prediction = result.prediction == 1 ? "Default" : "Safe",
                                    Probability = result.probability ?? 0.5f
                                });
                                success++;
                            }
                            else
                            {
                                results.Add(new BatchResult { Row = row, Status = "Failed", Prediction = "Error", Probability = 0 });
                                failed++;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        results.Add(new BatchResult { Row = row, Status = "Failed", Prediction = "Error", Probability = 0 });
                        failed++;
                    }
                }
            }

            ViewBag.Results = results.OrderBy(r => r.Row).ToList();
            ViewBag.Summary = $"Success: {success}, Failed: {failed}";
            ViewBag.TotalTime = (DateTime.Now - startTime).TotalSeconds;
            ViewBag.TotalApplications = success + failed;
            TempData["Success"] = $"Batch prediction completed. Success: {success}, Failed: {failed}";
            return View();
        }

        public IActionResult ModelPerformance() => View();
        public IActionResult DataInsights() => View();
        public IActionResult Index() => RedirectToAction("Dashboard");

        private List<CurrencyInfo> GetCurrencies()
        {
            return new List<CurrencyInfo>
            {
                new CurrencyInfo { Code = "LKR", Name = "Sri Lankan Rupee", Symbol = "LKR" }
            };
        }

        private decimal CalculateEMI(decimal principal, double rate, int months)
        {
            if (months == 0) return 0;
            if (rate == 0) return principal / months;
            double monthlyRate = rate / 12 / 100;
            double emi = (double)principal * monthlyRate * Math.Pow(1 + monthlyRate, months) / (Math.Pow(1 + monthlyRate, months) - 1);
            if (double.IsNaN(emi) || double.IsInfinity(emi))
                return principal / months;
            return (decimal)emi;
        }
    }

    public class LoanApplication
    {
        public string CustomerEmail { get; set; } = "";
        public int Age { get; set; }
        public decimal Income { get; set; }
        public decimal LoanAmount { get; set; }
        public int CreditScore { get; set; }
        public int MonthsEmployed { get; set; }
        public int NumCreditLines { get; set; }
        public double InterestRate { get; set; }
        public int LoanTerm { get; set; }
        public double DTIRatio { get; set; }
        public string Education { get; set; } = "";
        public string EmploymentType { get; set; } = "";
        public string MaritalStatus { get; set; } = "";
        public string HasMortgage { get; set; } = "No";
        public string HasDependents { get; set; } = "No";
        public string LoanPurpose { get; set; } = "Personal";
        public string HasCoSigner { get; set; } = "No";
        public string Currency { get; set; } = "LKR";
    }

    public class CurrencyInfo
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string Symbol { get; set; } = "";
    }

    public class PredictionResult
    {
        public bool IsDefault { get; set; }
        public float Probability { get; set; }
        public int RiskScore { get; set; }
        public string RiskGrade { get; set; } = "";
        public string RiskLabel { get; set; } = "";
        public string Message { get; set; } = "";
        public string Recommendation { get; set; } = "";
    }

    public class DashboardStats
    {
        public int TotalPredictions { get; set; }
        public int HighRiskPredictions { get; set; }
        public int MediumRiskPredictions { get; set; }
        public int LowRiskPredictions { get; set; }
        public double AverageProbability { get; set; }
        public DateTime LastPredictionDate { get; set; }
    }

    public class BatchResult
    {
        public int Row { get; set; }
        public string Status { get; set; } = "";
        public int Age { get; set; }
        public decimal Income { get; set; }
        public decimal LoanAmount { get; set; }
        public string Prediction { get; set; } = "";
        public float Probability { get; set; }
    }
}