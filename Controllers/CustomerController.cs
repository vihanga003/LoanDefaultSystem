using LoanDefaultSystem.Data;
using LoanDefaultSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LoanDefaultSystem.Controllers
{
    [Authorize]
    public class CustomerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CustomerController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var customers = await _context.CreditHistories.ToListAsync();
            return View(customers);
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View(new CreditHistory());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(CreditHistory model)
        {
            if (ModelState.IsValid)
            {
                var existing = await _context.CreditHistories
                    .FirstOrDefaultAsync(c => c.CustomerEmail == model.CustomerEmail);

                if (existing != null)
                {
                    ViewBag.Error = "Customer with this email already exists";
                    return View(model);
                }

                var user = await _userManager.GetUserAsync(User);
                model.UserId = user?.Id ?? "";
                model.CreatedAt = DateTime.Now;
                model.UpdatedAt = DateTime.Now;
                model.LastCreditCheck = DateTime.Now;

                _context.CreditHistories.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = $"Customer {model.CustomerFullName} registered successfully";
                return RedirectToAction("Index");
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var customer = await _context.CreditHistories.FindAsync(id);
            if (customer == null)
            {
                TempData["Error"] = "Customer not found";
                return RedirectToAction("Index");
            }
            return View(customer);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, CreditHistory model)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    model.UpdatedAt = DateTime.Now;
                    _context.Update(model);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Customer information updated successfully";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.CreditHistories.Any(e => e.Id == id))
                    {
                        return NotFound();
                    }
                    throw;
                }
                return RedirectToAction("Index");
            }
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var customer = await _context.CreditHistories.FindAsync(id);
            if (customer == null)
            {
                return NotFound();
            }
            return View(customer);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var customer = await _context.CreditHistories.FindAsync(id);
            if (customer != null)
            {
                _context.CreditHistories.Remove(customer);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Customer deleted successfully";
            }
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var customer = await _context.CreditHistories.FindAsync(id);
            if (customer == null)
            {
                TempData["Error"] = "Customer not found";
                return RedirectToAction("Index");
            }

            var monthlyDebt = CalculateMonthlyDebt(customer);
            ViewBag.MonthlyDebt = monthlyDebt;

            return View(customer);
        }

        [HttpGet]
        public async Task<IActionResult> GetCustomerByEmail(string email)
        {
            if (string.IsNullOrEmpty(email))
            {
                return Json(new { success = false, message = "Email required" });
            }

            var customer = await _context.CreditHistories
                .FirstOrDefaultAsync(c => c.CustomerEmail == email);

            if (customer == null)
            {
                return Json(new { success = false, message = "Customer not found" });
            }

            var monthlyDebt = customer.TotalOutstandingAmount / (customer.TotalLoansTaken * 12);
            if (monthlyDebt <= 0) monthlyDebt = 0;

            return Json(new
            {
                success = true,
                customerName = customer.CustomerFullName,
                monthlyDebt = monthlyDebt,
                creditScoreBand = customer.CreditScoreBand,
                totalLoans = customer.TotalLoansTaken,
                activeLoans = customer.ActiveLoans
            });
        }

        // Get messages with specific customer
        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpGet]
        public async Task<IActionResult> GetMessagesWithCustomer(int customerId)
        {
            var currentUserId = _userManager.GetUserId(User);
            var messages = await _context.CustomerMessages
                .Where(m => m.CustomerId == customerId && (m.SenderId == currentUserId || m.ReceiverId == currentUserId))
                .OrderBy(m => m.SentAt)
                .ToListAsync();

            return Json(messages);
        }

        // Send message to customer
        [Authorize(Roles = "CreditOfficer,Admin")]
        [HttpPost]
        public async Task<IActionResult> SendMessageToCustomer([FromBody] SendToCustomerModel model)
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

        // Helper model
        public class SendToCustomerModel
        {
            public int CustomerId { get; set; }
            public string Message { get; set; }
        }

        private decimal CalculateMonthlyDebt(CreditHistory customer)
        {
            if (customer.TotalLoansTaken == 0) return 0;
            return customer.TotalOutstandingAmount / (customer.TotalLoansTaken * 12);
        }
    }
}