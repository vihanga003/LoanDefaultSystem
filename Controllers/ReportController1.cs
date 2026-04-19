using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DinkToPdf;
using DinkToPdf.Contracts;
using LoanDefaultSystem.Data;
using LoanDefaultSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace LoanDefaultSystem.Controllers
{
    [Authorize]
    public class ReportController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IConverter _converter;

        public ReportController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IConverter converter)
        {
            _context = context;
            _userManager = userManager;
            _converter = converter;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DownloadPredictionReport(int predictionId)
        {
            var user = await _userManager.GetUserAsync(User);
            string userId = user?.Id ?? "";

            var prediction = await _context.Predictions
                .FirstOrDefaultAsync(p => p.Id == predictionId && p.UserId == userId);

            if (prediction == null)
            {
                TempData["Error"] = "Prediction record not found.";
                return RedirectToAction("History", "Prediction");
            }

            var inputData = JsonConvert.DeserializeObject<Dictionary<string, string>>(prediction.InputData);
            var html = GenerateReportHtml(prediction, inputData, user);

            try
            {
                var doc = new HtmlToPdfDocument()
                {
                    GlobalSettings = {
                        ColorMode = ColorMode.Color,
                        Orientation = Orientation.Portrait,
                        PaperSize = PaperKind.A4,
                        Margins = new MarginSettings { Top = 20, Bottom = 20, Left = 20, Right = 20 }
                    },
                    Objects = {
                        new ObjectSettings() {
                            HtmlContent = html,
                            WebSettings = { DefaultEncoding = "utf-8" },
                            HeaderSettings = { FontSize = 9, Right = "Page [page] of [toPage]", Line = true, Spacing = 2.812 }
                        }
                    }
                };

                byte[] pdf = _converter.Convert(doc);
                string fileName = $"LoanPredictionReport_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";

                return File(pdf, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                // Fallback to HTML download if PDF generation fails
                var bytes = Encoding.UTF8.GetBytes(html);
                string fileName = $"LoanPredictionReport_{DateTime.Now:yyyyMMdd_HHmmss}.html";
                return File(bytes, "text/html", fileName);
            }
        }

        [HttpGet]
        public async Task<IActionResult> DownloadCsvReport()
        {
            var user = await _userManager.GetUserAsync(User);
            string userId = user?.Id ?? "";

            var predictions = await _context.Predictions
                .Where(p => p.UserId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            if (!predictions.Any())
            {
                TempData["Error"] = "No prediction records found.";
                return RedirectToAction("History", "Prediction");
            }

            var csv = GenerateCsv(predictions);
            byte[] bytes = Encoding.UTF8.GetBytes(csv);
            string fileName = $"LoanPredictions_{DateTime.Now:yyyyMMdd_HHmmss}.csv";

            return File(bytes, "text/csv", fileName);
        }

        private string GenerateReportHtml(Prediction prediction, Dictionary<string, string> inputData, ApplicationUser user)
        {
            var resultText = prediction.Result == 1 ? "HIGH RISK - Default Predicted" : "LOW RISK - Safe";
            var resultColor = prediction.Result == 1 ? "#dc3545" : "#28a745";
            var probabilityPercent = (prediction.Probability * 100).ToString("F2");
            var riskScore = (int)(prediction.Probability * 1000);
            var confidenceLevel = prediction.Probability >= 0.8 ? "High Confidence" : (prediction.Probability >= 0.6 ? "Medium Confidence" : "Low Confidence");
            var confidenceIcon = prediction.Probability >= 0.8 ? "✓✓✓" : (prediction.Probability >= 0.6 ? "✓✓" : "✓");

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html>");
            sb.AppendLine("<head>");
            sb.AppendLine("<meta charset='UTF-8'>");
            sb.AppendLine("<title>Loan Default Prediction Report</title>");
            sb.AppendLine("<style>");
            sb.AppendLine(@"
                body {
                    font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
                    margin: 0;
                    padding: 20px;
                    background-color: white;
                }
                .container {
                    max-width: 900px;
                    margin: 0 auto;
                    background: white;
                }
                .header {
                    background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
                    color: white;
                    padding: 30px;
                    text-align: center;
                    border-radius: 10px 10px 0 0;
                }
                .header h1 {
                    margin: 0;
                    font-size: 28px;
                }
                .header p {
                    margin: 10px 0 0;
                    opacity: 0.9;
                }
                .content {
                    padding: 30px;
                }
                .result-box {
                    text-align: center;
                    padding: 20px;
                    margin-bottom: 30px;
                    border-radius: 8px;
                    background: #f8f9fa;
                    border: 2px solid " + resultColor + @";
                }
                .result-title {
                    color: " + resultColor + @";
                    font-size: 24px;
                    font-weight: bold;
                }
                .probability {
                    font-size: 48px;
                    font-weight: bold;
                    margin: 10px 0;
                    color: " + resultColor + @";
                }
                .confidence-box {
                    background: #e9ecef;
                    padding: 10px;
                    border-radius: 5px;
                    margin-top: 10px;
                }
                .section {
                    margin-bottom: 25px;
                }
                .section-title {
                    font-size: 18px;
                    font-weight: bold;
                    border-bottom: 2px solid #667eea;
                    padding-bottom: 8px;
                    margin-bottom: 15px;
                    color: #333;
                }
                .info-grid {
                    display: grid;
                    grid-template-columns: repeat(2, 1fr);
                    gap: 15px;
                }
                .info-item {
                    background: #f8f9fa;
                    padding: 10px;
                    border-radius: 5px;
                }
                .info-label {
                    font-weight: bold;
                    color: #555;
                    font-size: 11px;
                    text-transform: uppercase;
                }
                .info-value {
                    font-size: 14px;
                    color: #333;
                    margin-top: 5px;
                }
                .footer {
                    background: #f8f9fa;
                    padding: 20px;
                    text-align: center;
                    font-size: 10px;
                    color: #666;
                    border-top: 1px solid #dee2e6;
                }
                .badge {
                    display: inline-block;
                    padding: 3px 8px;
                    border-radius: 3px;
                    font-size: 11px;
                    font-weight: bold;
                }
                .badge-high { background: #dc3545; color: white; }
                .badge-medium { background: #ffc107; color: #333; }
                .badge-low { background: #28a745; color: white; }
            ");
            sb.AppendLine("</style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("<div class='container'>");

            sb.AppendLine("<div class='header'>");
            sb.AppendLine("<h1>Loan Default Prediction Report</h1>");
            sb.AppendLine($"<p>Generated on: {DateTime.Now:MMMM dd, yyyy HH:mm:ss}</p>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class='content'>");

            sb.AppendLine("<div class='result-box'>");
            sb.AppendLine($"<div class='result-title'>{resultText}</div>");
            sb.AppendLine($"<div class='probability'>{probabilityPercent}%</div>");
            sb.AppendLine("<div>Default Probability</div>");
            sb.AppendLine($"<div class='confidence-box'>");
            sb.AppendLine($"<strong>Confidence Level:</strong> {confidenceLevel} {confidenceIcon}<br/>");
            sb.AppendLine($"<strong>Risk Score:</strong> {riskScore} / 1000");
            sb.AppendLine("</div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class='section'>");
            sb.AppendLine("<div class='section-title'>Applicant Information</div>");
            sb.AppendLine("<div class='info-grid'>");
            sb.AppendLine($"<div class='info-item'><div class='info-label'>Full Name</div><div class='info-value'>{EscapeHtml(user?.FullName)}</div></div>");
            sb.AppendLine($"<div class='info-item'><div class='info-label'>Email</div><div class='info-value'>{EscapeHtml(user?.Email)}</div></div>");
            sb.AppendLine($"<div class='info-item'><div class='info-label'>Prediction Date</div><div class='info-value'>{prediction.CreatedAt:MMMM dd, yyyy HH:mm}</div></div>");
            sb.AppendLine($"<div class='info-item'><div class='info-label'>Report ID</div><div class='info-value'>#{prediction.Id}</div></div>");
            sb.AppendLine("</div>");
            sb.AppendLine("</div>");

            if (inputData != null)
            {
                sb.AppendLine("<div class='section'>");
                sb.AppendLine("<div class='section-title'>Loan Application Details</div>");
                sb.AppendLine("<div class='info-grid'>");

                var displayNames = new Dictionary<string, string>
                {
                    { "Age", "Age (Years)" },
                    { "Income", "Annual Income" },
                    { "LoanAmount", "Loan Amount" },
                    { "CreditScore", "Credit Score" },
                    { "MonthsEmployed", "Months Employed" },
                    { "NumCreditLines", "Number of Credit Lines" },
                    { "InterestRate", "Interest Rate (%)" },
                    { "LoanTerm", "Loan Term (Months)" },
                    { "DTIRatio", "Debt-to-Income Ratio" },
                    { "Education", "Education Level" },
                    { "EmploymentType", "Employment Type" },
                    { "MaritalStatus", "Marital Status" },
                    { "HasMortgage", "Has Mortgage" },
                    { "HasDependents", "Has Dependents" },
                    { "LoanPurpose", "Loan Purpose" },
                    { "HasCoSigner", "Has Co-signer" },
                    { "Currency", "Currency" }
                };

                foreach (var item in inputData)
                {
                    string displayName = displayNames.ContainsKey(item.Key) ? displayNames[item.Key] : item.Key;
                    string value = EscapeHtml(item.Value);
                    sb.AppendLine($"<div class='info-item'><div class='info-label'>{displayName}</div><div class='info-value'>{value}</div></div>");
                }

                sb.AppendLine("</div>");
                sb.AppendLine("</div>");
            }

            sb.AppendLine("<div class='section'>");
            sb.AppendLine("<div class='section-title'>Recommendation</div>");
            if (prediction.Result == 1)
            {
                sb.AppendLine("<p>Based on the analysis, this loan application presents a higher risk of default. Consider the following:</p>");
                sb.AppendLine("<ul>");
                sb.AppendLine("<li>Request additional collateral or guarantees</li>");
                sb.AppendLine("<li>Offer a higher interest rate to compensate for risk</li>");
                sb.AppendLine("<li>Reduce the loan amount or shorten the term</li>");
                sb.AppendLine("<li>Request a larger down payment</li>");
                sb.AppendLine("<li>Consider declining the application</li>");
                sb.AppendLine("</ul>");
            }
            else
            {
                sb.AppendLine("<p>This loan application shows good creditworthiness. The applicant appears capable of repaying the loan.</p>");
                sb.AppendLine("<ul>");
                sb.AppendLine("<li>Proceed with standard approval process</li>");
                sb.AppendLine("<li>Consider offering competitive interest rates</li>");
                sb.AppendLine("<li>Loan terms appear appropriate for the applicant's profile</li>");
                sb.AppendLine("</ul>");
            }
            sb.AppendLine("</div>");

            sb.AppendLine("<div class='footer'>");
            sb.AppendLine("Loan Default Prediction System | Powered by Machine Learning<br/>");
            sb.AppendLine("This report is generated automatically and should be used as a reference only.");
            sb.AppendLine("</div>");

            sb.AppendLine("</div>");
            sb.AppendLine("</div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            return sb.ToString();
        }

        private string GenerateCsv(List<Prediction> predictions)
        {
            var sb = new StringBuilder();

            sb.AppendLine("Date,Result,Probability,Risk Score,Confidence Level,Age,Income,LoanAmount,CreditScore,MonthsEmployed,NumCreditLines,InterestRate,LoanTerm,DTIRatio,Education,EmploymentType,MaritalStatus,HasMortgage,HasDependents,LoanPurpose,HasCoSigner,Currency");

            foreach (var pred in predictions)
            {
                try
                {
                    var inputData = JsonConvert.DeserializeObject<Dictionary<string, string>>(pred.InputData);
                    var result = pred.Result == 1 ? "Default" : "Safe";
                    var riskScore = (int)(pred.Probability * 1000);
                    var confidenceLevel = pred.Probability >= 0.8 ? "High" : (pred.Probability >= 0.6 ? "Medium" : "Low");

                    sb.Append($"{pred.CreatedAt:yyyy-MM-dd HH:mm},");
                    sb.Append($"{result},");
                    sb.Append($"{pred.Probability:F4},");
                    sb.Append($"{riskScore},");
                    sb.Append($"{confidenceLevel},");

                    string[] fields = { "Age", "Income", "LoanAmount", "CreditScore", "MonthsEmployed",
                                       "NumCreditLines", "InterestRate", "LoanTerm", "DTIRatio",
                                       "Education", "EmploymentType", "MaritalStatus", "HasMortgage",
                                       "HasDependents", "LoanPurpose", "HasCoSigner", "Currency" };

                    for (int i = 0; i < fields.Length; i++)
                    {
                        string field = fields[i];
                        string value = "";
                        if (inputData != null && inputData.ContainsKey(field))
                        {
                            value = inputData[field] ?? "";
                            if (value.Contains(",") || value.Contains("\""))
                            {
                                value = "\"" + value.Replace("\"", "\"\"") + "\"";
                            }
                        }
                        sb.Append(value);
                        if (i < fields.Length - 1)
                        {
                            sb.Append(",");
                        }
                    }

                    sb.AppendLine();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error processing prediction {pred.Id}: {ex.Message}");
                    sb.AppendLine($"{pred.CreatedAt:yyyy-MM-dd HH:mm},Error,{pred.Probability:F4},,,,,");
                }
            }

            return sb.ToString();
        }

        private string EscapeHtml(string input)
        {
            if (string.IsNullOrEmpty(input))
                return "";

            return input.Replace("&", "&amp;")
                       .Replace("<", "&lt;")
                       .Replace(">", "&gt;")
                       .Replace("\"", "&quot;")
                       .Replace("'", "&#39;");
        }
    }
}